using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ColorPicker;
using Controls.UI;
using FlexibleHMI.Interfaces;
using PropertyManager;
using PropertyManager.Interfaces;
using VUMeter.UI;

internal static class VUMeterTypographyChecks
{
    private static object Get(object item, string name) => item.GetType().GetProperty(name)!.GetValue(item)!;
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }
    private static void Select(PropertyValueSelector selector, string name)
    {
        var combo = (ComboBox)selector.FindName("SourceSelector");
        combo.SelectedItem = combo.Items.Cast<object>().Single(item => (string)Get(item, "DisplayName") == name);
        Pump();
    }
    private static Color ColorOf(TextBlock block) => ((SolidColorBrush)block.Foreground).Color;

    public static void Run(TreeItemNode model, VariableHandler variables, VUMeterView view, VUMeterDetails details, Panel layout)
    {
        var document = (ITreeItemDocumentData)model;
        var original = document.SaveDocumentData();
        var labels = (Canvas)view.FindName("ScaleLabels");
        TextBlock Title() => labels.Children.OfType<TextBlock>().Single(t => t.Name == "MeterTitle");
        TextBlock Subtitle() => labels.Children.OfType<TextBlock>().Single(t => t.Name == "MeterSubtitle");
        var titleColor = (PropertyValueSelector)details.FindName("TitleColorSelector");
        var subtitleColor = (PropertyValueSelector)details.FindName("SubtitleColorSelector");
        var titleFont = (PropertyValueSelector)details.FindName("TitleFontSourceSelector");
        var subtitleFont = (PropertyValueSelector)details.FindName("SubtitleFontSourceSelector");
        var titleSize = (PropertyValueSelector)details.FindName("TitleFontSizeSelector");
        var subtitleSize = (PropertyValueSelector)details.FindName("SubtitleFontSizeSelector");
        var titleFontPicker = (ComboBox)details.FindName("TitleFontSelector");
        var subtitleFontPicker = (ComboBox)details.FindName("SubtitleFontSelector");
        ((SingleColorPicker)titleColor.FindName("ColorEditor")).SetCurrentValue(PickerControlBase.SelectedColorProperty, Colors.Red);
        ((SingleColorPicker)subtitleColor.FindName("ColorEditor")).SetCurrentValue(PickerControlBase.SelectedColorProperty, Colors.Blue);
        Pump();
        foreach (var (source, picker) in new[] { (titleFont, titleFontPicker), (subtitleFont, subtitleFontPicker) })
        {
            var sourceBounds = source.TransformToAncestor(details).TransformBounds(new Rect(source.RenderSize));
            var pickerBounds = picker.TransformToAncestor(details).TransformBounds(new Rect(picker.RenderSize));
            Check(pickerBounds.Left >= sourceBounds.Right && pickerBounds.Top < sourceBounds.Bottom && pickerBounds.Bottom > sourceBounds.Top && pickerBounds.Width > 0, "direct font picker appears to the right of its source");
        }
        Check(ColorOf(Title()) == Colors.Red && ColorOf(Subtitle()) == Colors.Blue, "caption direct colors are independent");
        var directTitleFont = (string)Get(model, "TitleFont");
        var directSubtitleFont = (string)Get(model, "SubtitleFont");
        variables.Set("typography", new StructValue("Typography", new Dictionary<string, object?> {
            ["titleFont"] = "Arial", ["subtitleFont"] = "Consolas", ["titleSize"] = 42.5d, ["subtitleSize"] = 14,
            ["titleColor"] = System.Drawing.Color.Green, ["subtitleColor"] = System.Drawing.Color.Orange }));
        Pump();
        Select(titleColor, "Property: typography.titleColor");
        Select(subtitleColor, "Property: typography.subtitleColor");
        Select(titleFont, "Property: typography.titleFont");
        Select(subtitleFont, "Property: typography.subtitleFont");
        Select(titleSize, "Property: typography.titleSize");
        Select(subtitleSize, "Property: typography.subtitleSize");
        Check(ColorOf(Title()) == Colors.Green && ColorOf(Subtitle()) == Colors.Orange && Title().FontFamily.Source == "Arial" && Subtitle().FontFamily.Source == "Consolas" && Title().FontSize == 42.5 && Subtitle().FontSize == 14, "independent struct typography sources render");
        Check(titleFontPicker.Visibility == Visibility.Collapsed && subtitleFontPicker.Visibility == Visibility.Collapsed && ((TextBox)titleFont.FindName("LiteralEditor")).Visibility == Visibility.Collapsed, "direct font pickers are hidden in property mode");
        var references = ((IPropertyUsageProvider)model).GetPropertyReferences().ToArray();
        foreach (var name in new[] { "titleFont", "subtitleFont", "titleSize", "subtitleSize", "titleColor", "subtitleColor" })
            Check(references.Any(r => r.PropertyName == "typography." + name && r.RootPropertyName == "typography"), name + " property usage");
        var saved = document.SaveDocumentData();
        Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "typography sources and direct values survive copy");
        var dirty = 0;
        ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
        layout.Children.Remove(details);
        Pump();
        Task.Run(() => variables.TrySetStructField("typography", "titleSize", 50d)).GetAwaiter().GetResult();
        variables.TrySetStructField("typography", "subtitleFont", "Arial");
        variables.TrySetStructField("typography", "titleColor", System.Drawing.Color.Purple);
        Pump();
        Check(Title().FontSize == 50 && Subtitle().FontFamily.Source == "Arial" && ColorOf(Title()) == Colors.Purple && dirty == 0, "live typography updates without settings view or document change");
        var lifecycle = (IDocumentItemDetached)model;
        lifecycle.OnDocumentItemDetached();
        variables.TrySetStructField("typography", "titleSize", 22d);
        variables.TrySetStructField("typography", "subtitleColor", System.Drawing.Color.Black);
        Pump();
        Check(Title().FontSize == 50 && ColorOf(Subtitle()) == Colors.Orange, "detached typography remains unchanged");
        lifecycle.OnDocumentItemReattached();
        Pump();
        Check(Title().FontSize == 22 && ColorOf(Subtitle()) == Colors.Black, "reattachment refreshes typography");
        layout.Children.Add(details);
        Pump();
        variables.TrySetStructField("typography", "titleSize", 1d);
        variables.TrySetStructField("typography", "subtitleSize", 200);
        Pump();
        Check(Title().FontSize == 1 && Subtitle().FontSize == 200, "inclusive font size boundaries render");
        variables.Set("typography", new StructValue("Typography", new Dictionary<string, object?> {
            ["titleFont"] = " ", ["subtitleFont"] = 1, ["titleSize"] = double.NaN, ["subtitleSize"] = 201,
            ["titleColor"] = 1, ["subtitleColor"] = true }));
        Pump();
        Check(Title().FontFamily.Source == directTitleFont && Subtitle().FontFamily.Source == directSubtitleFont && Title().FontSize == 26 && Subtitle().FontSize == 10 && ColorOf(Title()) == Colors.Red && ColorOf(Subtitle()) == Colors.Blue, "invalid property values use retained direct typography");
        foreach (var status in new[] { "TitleFontStatus", "SubtitleFontStatus", "TitleFontSizeStatus", "SubtitleFontSizeStatus" }) Check(((string)Get(model, status)).Length > 0, status + " reports invalid input");
        Check(((string)Get(Get(model, "TitleColor"), "Status")).Length > 0 && ((string)Get(Get(model, "SubtitleColor"), "Status")).Length > 0, "invalid colors report errors");
        variables.Remove("typography");
        Pump();
        Check(!titleFont.IsValid && !subtitleSize.IsValid && ((string)Get(model, "TitleFontStatus")).Length > 0, "missing sources remain selected and report errors");
        document.LoadDocumentData(saved);
        Pump();
        Check((string)Get(model, "TitleFontProperty") == "typography.titleFont" && (string)Get(model, "SubtitleFontSizeProperty") == "typography.subtitleSize" && (string)Get(Get(model, "TitleColor"), "PropertyName") == "typography.titleColor", "sources restore while unavailable");
        var beforeInvalid = document.SaveDocumentData().GetRawText();
        using var invalid = JsonDocument.Parse("{\"TitleFontProperty\":null}");
        var rejected = false;
        try { document.LoadDocumentData(invalid.RootElement); }
        catch (System.IO.InvalidDataException) { rejected = true; }
        Check(rejected && document.SaveDocumentData().GetRawText() == beforeInvalid, "invalid saved font source is rejected without applying settings");
        Select(titleFont, "Direct value");
        Select(subtitleFont, "Direct value");
        Select(titleSize, "Direct value");
        Select(subtitleSize, "Direct value");
        Select(titleColor, "Direct value");
        Select(subtitleColor, "Direct value");
        Check(titleFontPicker.Visibility == Visibility.Visible && subtitleFontPicker.Visibility == Visibility.Visible && Title().FontFamily.Source == directTitleFont && ColorOf(Subtitle()) == Colors.Blue, "switching to direct values restores retained fonts and colors");
        variables.Set("legacyColor", System.Drawing.Color.Cyan);
        using var legacy = JsonDocument.Parse("{\"TextColor\":{\"Value\":\"Red\",\"PropertyName\":\"legacyColor\"}}");
        document.LoadDocumentData(legacy.RootElement);
        Pump();
        Check(ColorOf(Title()) == Colors.Cyan && ColorOf(Subtitle()) == Colors.Cyan && (string)Get(Get(model, "TitleColor"), "PropertyName") == "legacyColor" && (string)Get(Get(model, "SubtitleColor"), "Value") == "Red", "old shared color source and direct value migrate to both captions");
        variables.Set("legacyColor", System.Drawing.Color.Yellow);
        Pump();
        Check(ColorOf(Title()) == Colors.Yellow && ColorOf(Subtitle()) == Colors.Yellow, "migrated color sources remain live");
        document.LoadDocumentData(original);
        variables.Remove("legacyColor");
        Pump();
    }
}
