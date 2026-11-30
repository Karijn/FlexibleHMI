using System.Collections;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Controls.UI;
using FlexibleHMI.Interfaces;
using PropertyManager;
using PropertyManager.Interfaces;
using VUMeter.UI;

internal static class LedBarCaptionChecks
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static object Get(object item, string name) => item.GetType().GetProperty(name)!.GetValue(item)!;
    private static void Set(object item, string name, object value) => item.GetType().GetProperty(name)!.SetValue(item, value);
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static void Edit(PropertyValueSelector selector, string value) { var editor = (TextBox)selector.FindName("LiteralEditor"); editor.Text = value; editor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource(); Pump(); }
    private static void Select(PropertyValueSelector selector, string value) { var source = (ComboBox)selector.FindName("SourceSelector"); source.SelectedItem = source.Items.Cast<object>().Single(item => (string)Get(item, "DisplayName") == value); Pump(); }
    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var variables = new VariableHandler();
        var type = typeof(LedBarView).Assembly.GetType("VUMeter.UI.LedBarViewModel", true)!;
        var model = (TreeItemNode)Activator.CreateInstance(type, variables)!;
        var life = (IDocumentItemDetached)model; life.OnDocumentItemReattached();
        var view = new LedBarView { DataContext = model };
        var details = new LedBarDetails { DataContext = model, Width = 350 };
        var panel = new StackPanel(); panel.Children.Add(view); panel.Children.Add(details);
        var window = new Window { Content = panel, Width = 900, Height = 1000, ShowInTaskbar = false, Foreground = Brushes.White }; window.Show();
        try
        {
            Pump();
            var title = (TextBlock)view.FindName("TitleText"); var subtitle = (TextBlock)view.FindName("SubtitleText"); var legend = (ListBox)view.FindName("LegendList");
            Check(title.Visibility == Visibility.Collapsed && subtitle.Visibility == Visibility.Collapsed && legend.Visibility == Visibility.Collapsed, "legacy appearance has no captions or legend");
            var titleGroup = (Expander)details.FindName("TitleGroup"); var subtitleGroup = (Expander)details.FindName("SubtitleGroup");
            titleGroup.IsExpanded = false; subtitleGroup.IsExpanded = false; Pump();
            Check(!((FrameworkElement)details.FindName("TitleSelector")).IsVisible && !((FrameworkElement)details.FindName("SubtitleSelector")).IsVisible, "caption groups collapse");
            titleGroup.IsExpanded = true; subtitleGroup.IsExpanded = true; Pump();
            var titleSelector = (PropertyValueSelector)details.FindName("TitleSelector"); var subtitleSelector = (PropertyValueSelector)details.FindName("SubtitleSelector");
            var titleFont = (PropertyValueSelector)details.FindName("TitleFontSourceSelector"); var subtitleFont = (PropertyValueSelector)details.FindName("SubtitleFontSourceSelector");
            var titleSize = (PropertyValueSelector)details.FindName("TitleSizeSelector"); var subtitleSize = (PropertyValueSelector)details.FindName("SubtitleSizeSelector"); var legendSelector = (PropertyValueSelector)details.FindName("LegendSelector");
            Edit(titleSelector, "Direct title"); Edit(subtitleSelector, "Direct subtitle"); Edit(titleSize, "24"); Edit(subtitleSize, "11");
            var picker = (ComboBox)details.FindName("TitleFontSelector"); var font = picker.Items.Cast<string>().First(item => item != title.FontFamily.Source); picker.SelectedItem = font;
            var subtitlePicker = (ComboBox)details.FindName("SubtitleFontSelector"); var subtitleFontName = subtitlePicker.Items.Cast<string>().First(item => item != font && item != subtitle.FontFamily.Source); subtitlePicker.SelectedItem = subtitleFontName;
            ((CheckBox)legendSelector.FindName("BooleanEditor")).IsChecked = true;
            Set(model, "ColumnCount", 2); Set(model, "PropertyName", "first"); Set(model, "SelectedColumn", 2); Set(model, "PropertyName", "second"); Pump();
            Check(title.Text == "Direct title" && subtitle.Text == "Direct subtitle" && title.IsVisible && subtitle.IsVisible && title.FontSize == 24 && subtitle.FontSize == 11 && title.FontFamily.Source == font && subtitle.FontFamily.Source == subtitleFontName && ((SolidColorBrush)title.Foreground).Color == Colors.White, "direct captions and independent fonts render with theme foreground");
            Check(legend.IsVisible && legend.Items.Cast<string>().SequenceEqual(new[] { "Column 1: first", "Column 2: second" }), "legend displays configured columns");
            Edit(titleSize, "201"); Check(title.FontSize == 24 && ((string)Get(Get(model, "Title"), "SizeStatus")).Length > 0, "invalid direct size is rejected");
            Edit(titleSize, "1"); Check(title.FontSize == 1, "minimum size accepted"); Edit(titleSize, "200"); Check(title.FontSize == 200, "maximum size accepted"); Edit(titleSize, "24");
            variables.Set("caption", new StructValue("Caption", new Dictionary<string, object?> { ["title"] = "Bound", ["subtitle"] = "Sub", ["font"] = "Consolas", ["size"] = 20, ["show"] = true })); Pump();
            Select(titleSelector, "Property: caption.title"); Select(subtitleSelector, "Property: caption.subtitle");
            foreach (var selector in new[] { titleFont, subtitleFont }) Select(selector, "Property: caption.font");
            foreach (var selector in new[] { titleSize, subtitleSize }) Select(selector, "Property: caption.size");
            Select(legendSelector, "Property: caption.show");
            Check(title.Text == "Bound" && subtitle.Text == "Sub" && title.FontFamily.Source == "Consolas" && subtitle.FontFamily.Source == "Consolas" && title.FontSize == 20 && subtitle.FontSize == 20 && legend.IsVisible, "bound struct fields render");
            Check(((IPropertyUsageProvider)model).GetPropertyReferences().Count(reference => reference.RootPropertyName == "caption") == 7, "all caption and legend sources report struct usage");
            var dirty = 0; ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
            Check(Task.Run(() => variables.TrySetStructField("caption", "title", "Live")).GetAwaiter().GetResult(), "worker update succeeds");
            Check(variables.TrySetStructField("caption", "size", 30) && variables.TrySetStructField("caption", "show", false), "struct updates succeed"); Pump();
            Check(title.Text == "Live" && subtitle.FontSize == 30 && legend.Visibility == Visibility.Collapsed && dirty == 0, "worker updates render without dirtying");
            variables.Set("caption", new StructValue("Caption", new Dictionary<string, object?> { ["title"] = "Live", ["subtitle"] = "Sub", ["font"] = "Consolas", ["size"] = 30.5, ["show"] = false })); Pump();
            Check(subtitle.FontSize == 30.5 && dirty == 0, "double font size renders");
            life.OnDocumentItemDetached(); variables.TrySetStructField("caption", "title", "Reattached"); Pump(); Check(title.Text == "Live", "detached view ignores updates");
            life.OnDocumentItemReattached(); Pump(); Check(title.Text == "Reattached" && dirty == 0, "reattachment refreshes");
            variables.Set("caption", new StructValue("Caption", new Dictionary<string, object?> { ["title"] = 1, ["subtitle"] = false, ["font"] = "", ["size"] = double.NaN, ["show"] = "yes" })); Pump();
            Check(title.Text == "Direct title" && subtitle.Text == "Direct subtitle" && title.FontFamily.Source == font && title.FontSize == 24 && legend.Visibility == Visibility.Collapsed && ((string)Get(Get(model, "Title"), "Status")).Length > 0 && ((string)Get(Get(model, "Title"), "FontStatus")).Length > 0 && ((string)Get(Get(model, "Title"), "SizeStatus")).Length > 0 && ((string)Get(model, "LegendStatus")).Length > 0, "invalid bound fields report errors and fall back");
            variables.Remove("caption"); Pump(); Check(!titleSelector.IsValid && !legendSelector.IsValid && title.Text == "Direct title", "missing bindings remain selected");
            variables.Set("caption", new StructValue("Caption", new Dictionary<string, object?> { ["title"] = "Recovered", ["subtitle"] = "Sub", ["font"] = "Consolas", ["size"] = 20, ["show"] = true })); Pump();
            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "copy retains settings");
            var restored = (TreeItemNode)Activator.CreateInstance(type, variables)!; ((ITreeItemDocumentData)restored).LoadDocumentData(saved);
            Check(((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText() && (string)Get(Get(restored, "Title"), "Effective") == "Recovered", "save and load retain bindings");
            var invalid = JsonNode.Parse(saved.GetRawText())!.AsObject(); invalid["Subtitle"]!["Size"] = 0;
            using (var bad = JsonDocument.Parse(invalid.ToJsonString())) { var rejected = false; try { ((ITreeItemDocumentData)restored).LoadDocumentData(bad.RootElement); } catch (System.IO.InvalidDataException) { rejected = true; } Check(rejected && ((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText(), "invalid settings rejected atomically"); }
            var legacy = JsonNode.Parse(saved.GetRawText())!.AsObject(); foreach (var name in new[] { "Title", "Subtitle", "ShowLegend", "ShowLegendProperty", "Columns" }) legacy.Remove(name);
            legacy["PropertyName"] = "shared"; legacy["ColumnCount"] = 15;
            using (var old = JsonDocument.Parse(legacy.ToJsonString())) ((ITreeItemDocumentData)restored).LoadDocumentData(old.RootElement);
            Check((string)Get(Get(restored, "Title"), "Effective") == "" && !(bool)Get(restored, "EffectiveShowLegend") && ((IEnumerable)Get(restored, "LegendEntries")).Cast<string>().SequenceEqual(new[] { "Columns 1-15: shared" }), "legacy settings and maximum column legend");
            Set(restored, "SelectedColumn", 2); Set(restored, "PropertyName", "override");
            Check(((IEnumerable)Get(restored, "LegendEntries")).Cast<string>().SequenceEqual(new[] { "Column 1: shared", "Column 2: override", "Columns 3-15: shared" }), "legacy legend accounts for overrides");
            foreach (var selector in new[] { titleSelector, subtitleSelector, titleFont, subtitleFont, titleSize, subtitleSize, legendSelector }) Select(selector, "Direct value");
            Check(title.Text == "Direct title" && subtitle.Text == "Direct subtitle" && title.FontFamily.Source == font && subtitle.FontFamily.Source == subtitleFontName && title.FontSize == 24 && subtitle.FontSize == 11 && legend.IsVisible, "switching restores direct values");
            Set(model, "ColumnCount", 1); Pump(); Check(legend.Items.Cast<string>().SequenceEqual(new[] { "Column 1: first" }), "legend updates when column count shrinks");
        }
        finally { life.OnDocumentItemDetached(); window.Close(); }
    }
}
