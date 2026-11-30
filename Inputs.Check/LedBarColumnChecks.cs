using System.Collections;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using FlexibleHMI.Interfaces;
using PropertyManager;
using VUMeter.UI;

internal static class LedBarColumnChecks
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static object Get(object item, string name) => item.GetType().GetProperty(name)!.GetValue(item)!;
    private static void Set(object item, string name, object value) => item.GetType().GetProperty(name)!.SetValue(item, value);
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index); yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }
    private static ComboBox Editor(ListBox list, int number) => Descendants(list).OfType<ComboBox>().Single(editor => editor.Name == "PropertySelector" && (int)Get(editor.DataContext, "Number") == number);
    private static void Edit(ComboBox editor, string value) { editor.Text = value; editor.GetBindingExpression(ComboBox.TextProperty)!.UpdateSource(); Pump(); }
    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var variables = new VariableHandler(); variables.Set("first", 10d); variables.Set("second", 20); variables.Set("third", 30d);
        var type = typeof(LedBarView).Assembly.GetType("VUMeter.UI.LedBarViewModel", true)!;
        var model = (TreeItemNode)Activator.CreateInstance(type, variables)!;
        var life = (IDocumentItemDetached)model; life.OnDocumentItemReattached();
        Set(model, "ColumnCount", 3);
        var details = new LedBarDetails { DataContext = model };
        var window = new Window { Width = 450, Height = 1000, Content = details, ShowInTaskbar = false }; window.Show();
        try
        {
            Pump();
            var group = (Expander)details.FindName("ColumnsGroup"); var list = (ListBox)details.FindName("ColumnSettingsList");
            Check(group.IsExpanded && list.Items.Count == 3 && Enumerable.Range(1, 3).All(number => Editor(list, number).IsVisible), "all columns have visible editors");
            Edit(Editor(list, 1), "first"); Edit(Editor(list, 2), "second");
            var thirdEditor = Editor(list, 3); thirdEditor.SelectedItem = "third"; thirdEditor.GetBindingExpression(ComboBox.TextProperty)!.UpdateSource(); Pump();
            var rows = (IList)Get(model, "Columns");
            Check(Enumerable.Range(0, 3).Select(index => (string)Get(rows[index]!, "PropertyName")).SequenceEqual(new[] { "first", "second", "third" }), "independent assignments from editors");
            Check((string)Get(model, "PropertyName") == "first" && (int)Get(model, "LitSegments") == 1, "first column continues to drive selected status");
            Set(model, "SelectedColumn", 2); Check((string)Get(model, "PropertyName") == "second" && (int)Get(model, "LitSegments") == 2, "column sources update display");
            Set(model, "PropertyName", "first"); Pump(); Check(Editor(list, 2).Text == "first", "selected-column changes refresh row");
            Edit(Editor(list, 2), "second");
            var dirty = 0; ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
            variables.Set("second", 200); Pump(); Check(((string)Get(rows[1]!, "Status")).Contains("clamped") && dirty == 0, "live row status without dirtying");
            variables.Remove("second"); Pump(); Check(((string)Get(rows[1]!, "Status")).Contains("unavailable") && Editor(list, 2).Text == "second", $"missing source retained and reported: property={Get(rows[1]!, "PropertyName")}, status={Get(rows[1]!, "Status")}, editor={Editor(list, 2).Text}, dirty={dirty}");
            Task.Run(() => variables.Set("second", 25)).GetAwaiter().GetResult(); Pump();
            Check(Editor(list, 2).Text == "second" && ((string)Get(rows[1]!, "Status")).Contains("25") && dirty == 0, "worker-thread source recovery updates row without dirtying");
            Set(model, "ColumnCount", 2); Pump(); Check(list.Items.Count == 2, "decreasing count updates list");
            Set(model, "ColumnCount", 3); Pump(); Check(Editor(list, 3).Text == "third", "restoring count preserves hidden assignment");
            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Edit(Editor(list, 3), "first"); ((ITreeItemDocumentData)model).LoadDocumentData(saved); Pump();
            Check(Editor(list, 3).Text == "third" && ((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "reload and copy retain all assignments");
            using var legacy = JsonDocument.Parse("{\"PropertyName\":\"first\",\"SegmentCount\":10,\"Minimum\":0,\"Maximum\":100,\"ColumnCount\":3}");
            ((ITreeItemDocumentData)model).LoadDocumentData(legacy.RootElement); Pump();
            Check(Enumerable.Range(1, 3).All(number => Editor(list, number).Text == "first"), "legacy shared property appears on each row");
            Edit(Editor(list, 2), "third"); Check(Editor(list, 1).Text == "first" && Editor(list, 3).Text == "first", "editing a legacy column leaves others unchanged");
            group.IsExpanded = false; Pump(); Check(!list.IsVisible, "column group collapses"); group.IsExpanded = true; Pump();
            var countEditor = (TextBox)details.FindName("ColumnCountEditor");
            countEditor.Text = "15"; countEditor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource(); Pump();
            Check(!Validation.GetHasError(countEditor) && list.Items.Count == 15 && details.FindName("ColumnPageEditor") is null, "maximum count appears in one list");
            var savedBeforeScrolling = ((ITreeItemDocumentData)model).SaveDocumentData().GetRawText();
            var last = ((IList)Get(model, "Columns"))[14]!;
            list.ScrollIntoView(last); Pump();
            Check(((ITreeItemDocumentData)model).SaveDocumentData().GetRawText() == savedBeforeScrolling, "scrolling does not modify settings");
            Edit(Editor(list, 15), "third");
            list.ScrollIntoView(((IList)Get(model, "Columns"))[0]); Pump();
            list.ScrollIntoView(last); Pump(); Check(Editor(list, 15).Text == "third", "last column remains editable after scrolling");
            countEditor.Text = "16"; countEditor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Validation.GetHasError(countEditor) && (int)Get(model, "ColumnCount") == 15 && list.Items.Count == 15, "above maximum is rejected in editor");
            countEditor.Text = "0"; countEditor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Validation.GetHasError(countEditor) && (int)Get(model, "ColumnCount") == 15, "below minimum is rejected in editor");
            countEditor.Text = "1"; countEditor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource(); Pump();
            Check(!Validation.GetHasError(countEditor) && list.Items.Count == 1, "minimum count is accepted");
            countEditor.Text = "15"; countEditor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource(); Pump();
            list.ScrollIntoView(((IList)Get(model, "Columns"))[14]); Pump(); Check(Editor(list, 15).Text == "third", "hidden last column assignment is preserved");
            var savedMaximum = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == savedMaximum.GetRawText(), "maximum count and assignments survive copy");
            var restored = (TreeItemNode)Activator.CreateInstance(type, variables)!;
            ((ITreeItemDocumentData)restored).LoadDocumentData(savedMaximum);
            Check(((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == savedMaximum.GetRawText(), "maximum count and assignments survive reload");
            using (var previouslyHidden = JsonDocument.Parse("{\"PropertyName\":\"first\",\"SegmentCount\":10,\"Minimum\":0,\"Maximum\":100,\"ColumnCount\":1,\"LegacyColumnCount\":16,\"Columns\":[{\"Column\":16,\"PropertyName\":\"third\"}]}"))
            {
                ((ITreeItemDocumentData)restored).LoadDocumentData(previouslyHidden.RootElement);
                var hiddenSaved = ((ITreeItemDocumentData)restored).SaveDocumentData();
                Check(hiddenSaved.GetProperty("LegacyColumnCount").GetInt32() == 16 && hiddenSaved.GetProperty("Columns")[0].GetProperty("Column").GetInt32() == 16 && hiddenSaved.GetProperty("Columns")[0].GetProperty("PropertyName").GetString() == "third", "previously hidden out-of-range assignments are retained");
            }
            foreach (var invalidCount in new[] { 0, 16, int.MaxValue })
            {
                var invalid = System.Text.Json.Nodes.JsonNode.Parse(savedMaximum.GetRawText())!.AsObject(); invalid["ColumnCount"] = invalidCount; invalid["Minimum"] = 42;
                using var bad = JsonDocument.Parse(invalid.ToJsonString());
                var rejected = false; try { ((ITreeItemDocumentData)model).LoadDocumentData(bad.RootElement); } catch (System.IO.InvalidDataException ex) { rejected = ex.Message.Contains("1 and 15"); }
                Check(rejected && ((ITreeItemDocumentData)model).SaveDocumentData().GetRawText() == savedMaximum.GetRawText(), "invalid saved column count is rejected atomically");
            }
            Set(model, "ColumnCount", 3); Pump(); Check(list.Items.Count == 3, "shrinking count updates list");
        }
        finally { life.OnDocumentItemDetached(); window.Close(); }
    }
}
