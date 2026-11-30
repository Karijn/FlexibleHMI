using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Containers.UI;
using Controls.UI;
using FlexibleHMI.Interfaces;
using PropertyManager;
using PropertyManager.Interfaces;

internal static class GridAppearanceChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static object Get(object item, string name) => item.GetType().GetProperty(name)!.GetValue(item)!;
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static void Select(PropertyValueSelector selector, string label)
    {
        var combo = (ComboBox)selector.FindName("SourceSelector"); combo.SelectedItem = combo.Items.Cast<object>().Single(item => (string)Get(item, "DisplayName") == label); Pump();
    }
    private static void Edit(PropertyValueSelector selector, string text)
    {
        var editor = (TextBox)selector.FindName("LiteralEditor"); editor.Text = text; editor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource(); Pump();
    }
    private static Color ColorOf(Brush brush) => ((SolidColorBrush)brush).Color;
    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var variables = new VariableHandler();
        var type = typeof(GridContainerView).Assembly.GetType("Containers.UI.GridContainerViewModel", true)!;
        var model = (TreeItemNode)Activator.CreateInstance(type, variables)!;
        var life = (IDocumentItemDetached)model; life.OnDocumentItemReattached();
        type.GetProperty("Width")!.SetValue(model, 260d); type.GetProperty("Height")!.SetValue(model, 170d);
        var view = new GridContainerView { DataContext = model }; var details = new GridContainerDetails { DataContext = model };
        var host = new Grid(); host.ColumnDefinitions.Add(new ColumnDefinition()); host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(300) }); host.Children.Add(view); Grid.SetColumn(details, 1); host.Children.Add(details);
        var window = new Window { Content = host, Width = 700, Height = 500, ShowInTaskbar = false }; window.Show();
        try
        {
            Pump();
            var outer = (Border)view.FindName("OuterSurface"); var content = (Grid)view.FindName("GridContent"); var background = (Border)view.FindName("GridBackground"); var border = (Border)view.FindName("GridBorder");
            Check(ColorOf(outer.Background).A == 0 && ColorOf(background.Background).A == 0 && border.BorderThickness.Left == 0 && border.CornerRadius.TopLeft == 0, "legacy appearance remains transparent and borderless");
            var names = new[] { "OuterColor", "BackgroundColor", "BorderColor", "BorderWidth", "CornerRadius" };
            var selectors = names.Select(name => (PropertyValueSelector)details.FindName(name + "Selector")).ToArray();
            var colors = new[] { Colors.Red, Colors.Blue, Colors.Green };
            for (var i = 0; i < colors.Length; i++) ((SingleColorPicker)selectors[i].FindName("ColorEditor")).SetCurrentValue(SingleColorPicker.SelectedColorProperty, colors[i]);
            Edit(selectors[3], "6"); Edit(selectors[4], "15");
            Check(ColorOf(outer.Background) == Colors.Red && ColorOf(background.Background) == Colors.Blue && ColorOf(border.BorderBrush) == Colors.Green && border.BorderThickness.Left == 6 && background.CornerRadius.TopLeft == 15 && border.CornerRadius.TopLeft == 15, "direct settings render");
            Check(Math.Abs(content.ActualWidth - 260) < .1 && Math.Abs(content.ActualHeight - 170) < .1 && !outer.IsHitTestVisible && !background.IsHitTestVisible && !border.IsHitTestVisible, "appearance preserves grid dimensions and hit testing");
            Edit(selectors[3], "1001"); Edit(selectors[4], "-1");
            Check(border.BorderThickness.Left == 6 && border.CornerRadius.TopLeft == 15 && ((string)Get(Get(model, "BorderWidth"), "Status")).Length > 0 && ((string)Get(Get(model, "CornerRadius"), "Status")).Length > 0, "invalid direct sizes report errors and retain values");
            Edit(selectors[3], "0"); Check(border.BorderThickness.Left == 0, "zero width accepted"); Edit(selectors[3], "1000"); Check(border.BorderThickness.Left == 1000, "maximum width accepted"); Edit(selectors[3], "6");
            variables.Set("appearance", new StructValue("Appearance", new Dictionary<string, object?> { ["outer"] = System.Drawing.Color.Orange, ["background"] = System.Drawing.Color.Aqua, ["border"] = System.Drawing.Color.Purple, ["width"] = 3, ["radius"] = 8d })); Pump();
            var fields = new[] { "outer", "background", "border", "width", "radius" };
            for (var i = 0; i < names.Length; i++) Select(selectors[i], "Property: appearance." + fields[i]);
            Check(ColorOf(outer.Background) == Colors.Orange && ColorOf(background.Background) == Colors.Aqua && ColorOf(border.BorderBrush) == Colors.Purple && border.BorderThickness.Left == 3 && border.CornerRadius.TopLeft == 8, "struct sources drive all appearance");
            Check(((IPropertyUsageProvider)model).GetPropertyReferences().Count(reference => reference.RootPropertyName == "appearance") == 5, "all struct roots reported");
            var dirty = 0; ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
            Check(Task.Run(() => variables.TrySetStructField("appearance", "outer", System.Drawing.Color.Pink)).GetAwaiter().GetResult(), "worker color update succeeds");
            Check(variables.TrySetStructField("appearance", "radius", 20d), "numeric update succeeds"); Pump();
            Check(ColorOf(outer.Background) == Colors.Pink && border.CornerRadius.TopLeft == 20 && dirty == 0, "live updates render without dirtying");
            life.OnDocumentItemDetached(); variables.TrySetStructField("appearance", "radius", 25d); Pump(); Check(border.CornerRadius.TopLeft == 20, "detached update ignored");
            life.OnDocumentItemReattached(); Pump(); Check(border.CornerRadius.TopLeft == 25 && dirty == 0, "reattach refreshes");
            variables.Set("appearance", new StructValue("Appearance", new Dictionary<string, object?> { ["outer"] = false, ["background"] = "bad", ["border"] = 0, ["width"] = double.NaN, ["radius"] = -1d })); Pump();
            Check(ColorOf(outer.Background) == Colors.Red && ColorOf(background.Background) == Colors.Blue && ColorOf(border.BorderBrush) == Colors.Green && border.BorderThickness.Left == 6 && border.CornerRadius.TopLeft == 15, "invalid bindings fall back to direct values");
            Check(names.All(name => ((string)Get(Get(model, name), "Status")).Length > 0), "invalid bindings report status");
            variables.Remove("appearance"); Pump(); Check(names.All(name => ((string)Get(Get(model, name), "Status")).Length > 0) && selectors.All(selector => !selector.IsValid) && dirty == 0, "missing sources report status without dirtying");
            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "copy retains appearance");
            var restored = (TreeItemNode)Activator.CreateInstance(type, variables)!; ((ITreeItemDocumentData)restored).LoadDocumentData(saved);
            Check(((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText(), "appearance round trips");
            foreach (var (name, field, invalidValue) in new[] { ("BorderColor", "Value", (JsonNode?)JsonValue.Create("bad")), ("BorderWidth", "Value", JsonValue.Create(-1)), ("CornerRadius", "Value", JsonValue.Create(1001)) })
            {
                var invalid = JsonNode.Parse(saved.GetRawText())!.AsObject(); invalid[name]![field] = invalidValue;
                using var json = JsonDocument.Parse(invalid.ToJsonString()); var rejected = false;
                try { ((ITreeItemDocumentData)restored).LoadDocumentData(json.RootElement); } catch (System.IO.InvalidDataException) { rejected = true; }
                Check(rejected && ((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText(), name + " invalid load rejected atomically");
            }
            var old = JsonNode.Parse(saved.GetRawText())!.AsObject(); foreach (var name in names) old.Remove(name);
            using (var json = JsonDocument.Parse(old.ToJsonString())) ((ITreeItemDocumentData)restored).LoadDocumentData(json.RootElement);
            Check((string)Get(Get(restored, "OuterColor"), "Value") == "Transparent" && (string)Get(Get(restored, "BackgroundColor"), "Value") == "Transparent" && (double)Get(Get(restored, "BorderWidth"), "Value") == 0 && (double)Get(Get(restored, "CornerRadius"), "Value") == 0, "old documents restore appearance defaults");
        }
        finally { life.OnDocumentItemDetached(); window.Close(); }
    }
}
