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

internal static class GridCaptionAppearanceChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static object Get(object item, string name) => item.GetType().GetProperty(name)!.GetValue(item)!;
    private static void Set(object item, string name, object value) => item.GetType().GetProperty(name)!.SetValue(item, value);
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static void Select(PropertyValueSelector selector, string label)
    {
        var combo = (ComboBox)selector.FindName("SourceSelector");
        combo.SelectedItem = combo.Items.Cast<object>().Single(item => (string)Get(item, "DisplayName") == label); Pump();
    }
    private static void Edit(PropertyValueSelector selector, string text)
    {
        var editor = (TextBox)selector.FindName("LiteralEditor"); editor.Text = text; editor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource(); Pump();
    }
    private static void Position(FrameworkElement view, TextBlock caption, FrameworkElement grid, string placement)
    {
        var point = caption.TranslatePoint(new Point(), view); var bounds = grid.TranslatePoint(new Point(), view);
        var align = placement.EndsWith("left", StringComparison.Ordinal) ? HorizontalAlignment.Left : placement.EndsWith("right", StringComparison.Ordinal) ? HorizontalAlignment.Right : HorizontalAlignment.Center;
        var x = align == HorizontalAlignment.Left ? bounds.X : align == HorizontalAlignment.Right ? bounds.X + grid.ActualWidth - caption.ActualWidth : bounds.X + (grid.ActualWidth - caption.ActualWidth) / 2;
        Check(caption.IsVisible && caption.HorizontalAlignment == align && Math.Abs(point.X - x) < 1, placement + " aligned to grid");
        Check(placement.StartsWith("Above", StringComparison.Ordinal) ? point.Y + caption.ActualHeight <= bounds.Y + .1 : point.Y >= bounds.Y + grid.ActualHeight - .1, placement + " outside grid");
    }
    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var variables = new VariableHandler();
        variables.Set("caption", new StructValue("Caption", new Dictionary<string, object?> { ["font"] = "Consolas", ["size"] = 22, ["titlePos"] = "Below right", ["subtitlePos"] = "Above center", ["color"] = System.Drawing.Color.Red, ["text"] = "Bound" }));
        var type = typeof(GridContainerView).Assembly.GetType("Containers.UI.GridContainerViewModel", true)!;
        var model = (TreeItemNode)Activator.CreateInstance(type, variables)!;
        var life = (IDocumentItemDetached)model; life.OnDocumentItemReattached();
        Set(model, "Width", 250d); Set(model, "Height", 150d);
        var titleSource = Get(model, "Title"); var subtitleSource = Get(model, "Subtitle");
        Set(titleSource, "Value", "Title"); Set(subtitleSource, "Value", "Subtitle");
        var view = new GridContainerView { DataContext = model }; var details = new GridContainerDetails { DataContext = model };
        var panel = new Grid(); panel.ColumnDefinitions.Add(new ColumnDefinition()); panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) }); panel.Children.Add(view); Grid.SetColumn(details, 1); panel.Children.Add(details);
        var window = new Window { Content = panel, Width = 800, Height = 600, FontFamily = new FontFamily("Consolas"), FontSize = 19, ShowInTaskbar = false }; window.Show();
        try
        {
            Pump();
            var title = (TextBlock)view.FindName("TitleText"); var subtitle = (TextBlock)view.FindName("SubtitleText"); var grid = (FrameworkElement)view.FindName("GridContent");
            Check(title.FontSize == 16 && subtitle.FontSize == 19 && title.FontFamily.Source == "Consolas" && subtitle.FontFamily.Source == "Consolas", "legacy typography inherits host");
            var titleEditor = (GridCaptionAppearanceEditor)details.FindName("TitleAppearanceEditor"); var subtitleEditor = (GridCaptionAppearanceEditor)details.FindName("SubtitleAppearanceEditor");
            var titlePicker = (ComboBox)titleEditor.FindName("PlacementSelector"); var subtitlePicker = (ComboBox)subtitleEditor.FindName("PlacementSelector");
            foreach (var placement in new[] { "Above left", "Above center", "Above right", "Below left", "Below center", "Below right" })
            {
                titlePicker.SelectedItem = placement; subtitlePicker.SelectedItem = placement; Pump();
                Position(view, title, grid, placement); Position(view, subtitle, grid, placement);
                Check(title.TranslatePoint(new Point(), view).Y + title.ActualHeight <= subtitle.TranslatePoint(new Point(), view).Y + .1, "captions do not overlap");
            }
            titlePicker.SelectedItem = "Above left"; subtitlePicker.SelectedItem = "Below right"; Pump();
            Position(view, title, grid, "Above left"); Position(view, subtitle, grid, "Below right");
            var fontPicker = (ComboBox)titleEditor.FindName("FontSelector"); var font = fontPicker.Items.Cast<string>().First(name => name != "Consolas"); fontPicker.SelectedItem = font;
            var subtitleFontPicker = (ComboBox)subtitleEditor.FindName("FontSelector"); var subtitleFont = subtitleFontPicker.Items.Cast<string>().First(name => name != font && name != "Consolas"); subtitleFontPicker.SelectedItem = subtitleFont;
            var titleSize = (PropertyValueSelector)titleEditor.FindName("SizeSelector"); var subtitleSize = (PropertyValueSelector)subtitleEditor.FindName("SizeSelector");
            Edit(titleSize, "24"); Edit(subtitleSize, "14");
            Check(title.FontFamily.Source == font && subtitle.FontFamily.Source == subtitleFont && title.FontSize == 24 && subtitle.FontSize == 14, "direct typography renders independently");
            Set(titleSource, "FontConfigured", false); Set(titleSource, "SizeConfigured", false); Pump();
            Check(title.FontFamily.Source == "Consolas" && title.FontSize == 16 && (string)Get(titleSource, "Font") == font && (double)Get(titleSource, "Size") == 24, "inherit typography retains selections");
            Set(titleSource, "FontConfigured", true); Set(titleSource, "SizeConfigured", true); Pump();
            Check(title.FontFamily.Source == font && title.FontSize == 24, "retained typography is restored");
            Edit(titleSize, "201"); Check(title.FontSize == 24 && ((string)Get(titleSource, "SizeStatus")).Length > 0, "invalid direct size is rejected");
            Edit(titleSize, "1"); Check(title.FontSize == 1, "minimum size accepted");
            Edit(titleSize, "200"); Check(title.FontSize == 200, "maximum size accepted"); Edit(titleSize, "24");
            foreach (var editor in new[] { titleEditor, subtitleEditor })
            {
                Select((PropertyValueSelector)editor.FindName("FontSourceSelector"), "Property: caption.font");
                Select((PropertyValueSelector)editor.FindName("SizeSelector"), "Property: caption.size");
            }
            Select((PropertyValueSelector)titleEditor.FindName("PlacementSourceSelector"), "Property: caption.titlePos");
            Select((PropertyValueSelector)subtitleEditor.FindName("PlacementSourceSelector"), "Property: caption.subtitlePos");
            Check(title.FontFamily.Source == "Consolas" && subtitle.FontFamily.Source == "Consolas" && title.FontSize == 22 && subtitle.FontSize == 22, "bound typography renders");
            Position(view, title, grid, "Below right"); Position(view, subtitle, grid, "Above center");
            Check(((IPropertyUsageProvider)model).GetPropertyReferences().Count(reference => reference.RootPropertyName == "caption") == 6, "struct usages recorded");
            var dirty = 0; ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
            Task.Run(() => variables.TrySetStructField("caption", "titlePos", "above RIGHT")).GetAwaiter().GetResult();
            Check(variables.TrySetStructField("caption", "size", 30), "numeric update succeeds"); Pump();
            Position(view, title, grid, "Above right"); Check(title.FontSize == 30 && dirty == 0, $"worker updates do not dirty: size={title.FontSize}, dirty={dirty}");
            life.OnDocumentItemDetached(); variables.TrySetStructField("caption", "titlePos", "Below center"); Pump(); Check(title.HorizontalAlignment == HorizontalAlignment.Right, "detached update ignored");
            life.OnDocumentItemReattached(); Pump(); Position(view, title, grid, "Below center"); Check(dirty == 0, "reattach refreshes without dirtying");
            variables.Set("caption", new StructValue("Caption", new Dictionary<string, object?> { ["font"] = "", ["size"] = double.NaN, ["titlePos"] = "invalid", ["subtitlePos"] = false })); Pump();
            Check(title.FontFamily.Source == font && title.FontSize == 24 && ((string)Get(titleSource, "FontStatus")).Length > 0 && ((string)Get(titleSource, "SizeStatus")).Length > 0 && ((string)Get(titleSource, "PlacementStatus")).Length > 0, "invalid sources use direct fallbacks");
            Position(view, title, grid, "Above left"); Position(view, subtitle, grid, "Below right");
            variables.Remove("caption"); Pump(); Check(((string)Get(titleSource, "PlacementStatus")).Length > 0 && dirty == 0, "missing sources report error");
            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "copy preserves captions");
            var restored = (TreeItemNode)Activator.CreateInstance(type, variables)!; ((ITreeItemDocumentData)restored).LoadDocumentData(saved);
            Check(((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText(), "caption roundtrip");
            var invalid = JsonNode.Parse(saved.GetRawText())!.AsObject(); invalid["Subtitle"]!["Placement"] = "invalid";
            using (var json = JsonDocument.Parse(invalid.ToJsonString())) { var rejected = false; try { ((ITreeItemDocumentData)restored).LoadDocumentData(json.RootElement); } catch (System.IO.InvalidDataException) { rejected = true; } Check(rejected && ((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText(), "invalid settings rejected atomically"); }
            var old = JsonNode.Parse(saved.GetRawText())!.AsObject();
            foreach (var name in new[] { "Title", "Subtitle" }) foreach (var field in new[] { "Font", "FontProperty", "Size", "SizeProperty", "Placement", "PlacementProperty", "FontConfigured", "SizeConfigured" }) old[name]!.AsObject().Remove(field);
            using (var json = JsonDocument.Parse(old.ToJsonString())) ((ITreeItemDocumentData)restored).LoadDocumentData(json.RootElement);
            Check(!(bool)Get(Get(restored, "Title"), "FontConfigured") && !(bool)Get(Get(restored, "Subtitle"), "SizeConfigured") && (string)Get(Get(restored, "Title"), "Placement") == "Above left", "old settings preserve inherited typography and placement");
        }
        finally { life.OnDocumentItemDetached(); window.Close(); }
    }
}
