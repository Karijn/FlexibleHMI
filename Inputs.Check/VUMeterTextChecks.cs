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

internal static class VUMeterTextChecks
{
    private static object Get(object item, string name) => item.GetType().GetProperty(name)!.GetValue(item)!;
    private static void Set(object item, string name, object value) => item.GetType().GetProperty(name)!.SetValue(item, value);
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }
    private static void Select(PropertyValueSelector selector, string name)
    {
        var combo = (ComboBox)selector.FindName("SourceSelector");
        combo.SelectedItem = combo.Items.Cast<object>().Single(item => (string)Get(item, "DisplayName") == name);
        Pump();
    }
    private static Color ColorOf(TextBlock text) => ((SolidColorBrush)text.Foreground).Color;

    public static void Run(TreeItemNode model, VariableHandler variables, VUMeterView view, VUMeterDetails details, Panel layout)
    {
        var document = (ITreeItemDocumentData)model;
        var original = document.SaveDocumentData();
        var dirty = 0;
        ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
        var labels = (Canvas)view.FindName("ScaleLabels");
        TextBlock Title() => labels.Children.OfType<TextBlock>().Single(label => label.Name == "MeterTitle");
        TextBlock Subtitle() => labels.Children.OfType<TextBlock>().Single(label => label.Name == "MeterSubtitle");
        TextBlock Peak() => Descendants(view).OfType<TextBlock>().Single(label => label.Text == "PEAK");
        var textSelector = (PropertyValueSelector)details.FindName("TitleSelector");
        var colorSelector = (PropertyValueSelector)details.FindName("TextColorSelector");
        var titleColorSelector = (PropertyValueSelector)details.FindName("TitleColorSelector");
        var subtitleColorSelector = (PropertyValueSelector)details.FindName("SubtitleColorSelector");
        var editor = (TextBox)textSelector.FindName("LiteralEditor");
        var picker = (SingleColorPicker)colorSelector.FindName("ColorEditor");
        Check(textSelector.Kind == PropertyValueKind.String && colorSelector.Kind == PropertyValueKind.Color && Title().Text == "VU" && ColorOf(Title()) == Colors.Black, "text defaults and typed selectors");
        var center = Canvas.GetLeft(Title()) + Title().ActualWidth / 2;
        editor.Text = "Long meter caption";
        picker.SetCurrentValue(PickerControlBase.SelectedColorProperty, Color.FromArgb(0x80, 1, 2, 3));
        ((SingleColorPicker)titleColorSelector.FindName("ColorEditor")).SetCurrentValue(PickerControlBase.SelectedColorProperty, Color.FromArgb(0x80, 1, 2, 3));
        ((SingleColorPicker)subtitleColorSelector.FindName("ColorEditor")).SetCurrentValue(PickerControlBase.SelectedColorProperty, Color.FromArgb(0x80, 1, 2, 3));
        Pump();
        Check((string)Get(model, "Title") == "Long meter caption" && Title().Text == "Long meter caption" && Math.Abs(Canvas.GetLeft(Title()) + Title().ActualWidth / 2 - center) < 0.1, "direct text renders centered after changing size");
        Check(ColorOf(Title()) == Color.FromArgb(0x80, 1, 2, 3) && ColorOf(Subtitle()) == ColorOf(Title()) && ColorOf(Peak()) == ColorOf(Title()), "direct color applies to meter text");
        Set(model, "ShowLegend", true);
        Pump();
        Check(Descendants(view).OfType<TextBlock>().Any(label => label.Text == "level" && ColorOf(label) == ColorOf(Title())), "legend text uses text color");
        editor.Text = "";
        Pump();
        Check((string)Get(model, "Title") == "" && Title().Text == "", "empty direct text is preserved");
        editor.Text = "Retained caption";
        var subtitleSelector = (PropertyValueSelector)details.FindName("SubtitleSelector");
        var subtitleEditor = (TextBox)subtitleSelector.FindName("LiteralEditor");
        var subtitleCenter = Canvas.GetLeft(Subtitle()) + Subtitle().ActualWidth / 2;
        subtitleEditor.Text = "Retained subtitle";
        var titleFont = (ComboBox)details.FindName("TitleFontSelector");
        var subtitleFont = (ComboBox)details.FindName("SubtitleFontSelector");
        var selectedTitleFont = titleFont.Items.Cast<string>().First(name => name != (string)Get(model, "TitleFont"));
        var selectedSubtitleFont = subtitleFont.Items.Cast<string>().First(name => name != (string)Get(model, "SubtitleFont"));
        titleFont.SelectedItem = selectedTitleFont;
        subtitleFont.SelectedItem = selectedSubtitleFont;
        var titleSizeSelector = (PropertyValueSelector)details.FindName("TitleFontSizeSelector");
        var subtitleSizeSelector = (PropertyValueSelector)details.FindName("SubtitleFontSizeSelector");
        var titleSize = (TextBox)titleSizeSelector.FindName("LiteralEditor");
        var subtitleSize = (TextBox)subtitleSizeSelector.FindName("LiteralEditor");
        void Commit(TextBox box, string text) { Check(box.Focus(), "font size editor focus"); box.Text = text; Check(editor.Focus(), "font size editor commits on focus loss"); Pump(); }
        Commit(titleSize, "32");
        Commit(subtitleSize, "16");
        Pump();
        Check(Title().FontFamily.Source == selectedTitleFont && Subtitle().FontFamily.Source == selectedSubtitleFont && (string)Get(model, "TitleFont") == selectedTitleFont && (string)Get(model, "SubtitleFont") == selectedSubtitleFont && Title().FontSize == 32 && Subtitle().FontSize == 16, "independent font selectors and sizes render");
        Check(Math.Abs(Canvas.GetLeft(Subtitle()) + Subtitle().ActualWidth / 2 - subtitleCenter) < 0.1, "subtitle remains centered after changing text and font");
        Commit(titleSize, "0");
        Check(((string)Get(model, "TitleFontSizeStatus")).Length > 0 && (double)Get(model, "TitleFontSize") == 32, "invalid font size is rejected");
        Commit(titleSize, "32");
        variables.Set("captionSource", new StructValue("Caption", new Dictionary<string, object?> { ["text"] = "Property caption", ["subtitle"] = "Property subtitle", ["color"] = System.Drawing.Color.Blue }));
        Pump();
        Select(textSelector, "Property: captionSource.text");
        Select(subtitleSelector, "Property: captionSource.subtitle");
        Select(colorSelector, "Property: captionSource.color");
        Select(titleColorSelector, "Property: captionSource.color");
        Select(subtitleColorSelector, "Property: captionSource.color");
        Check(Title().Text == "Property caption" && Subtitle().Text == "Property subtitle" && ColorOf(Title()) == Colors.Blue && (string)Get(model, "Title") == "Retained caption", "struct fields drive captions and color while direct title is retained");
        var saved = document.SaveDocumentData();
        Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "text and color survive copy");
        var references = ((IPropertyUsageProvider)model).GetPropertyReferences().ToArray();
        Check(references.Any(r => r.PropertyName == "captionSource.text" && r.RootPropertyName == "captionSource") && references.Any(r => r.PropertyName == "captionSource.subtitle" && r.RootPropertyName == "captionSource") && references.Any(r => r.PropertyName == "captionSource.color" && r.RootPropertyName == "captionSource"), "caption and color property usages include struct root");
        var before = dirty;
        layout.Children.Remove(details);
        Pump();
        Task.Run(() => variables.TrySetStructField("captionSource", "text", "Live caption")).GetAwaiter().GetResult();
        variables.TrySetStructField("captionSource", "subtitle", "Live subtitle");
        variables.TrySetStructField("captionSource", "color", System.Drawing.Color.Green);
        Pump();
        Check(Title().Text == "Live caption" && Subtitle().Text == "Live subtitle" && ColorOf(Title()) == Colors.Green && dirty == before, "live values update without settings view or document change");
        Set(model, "ScaleSteps", 10);
        Set(model, "ShowScale", false);
        Pump();
        Check(Title().Text == "Live caption" && ColorOf(Title()) == Colors.Green && Title().Visibility == Visibility.Visible, "text remains visible and bound after a hidden scale redraw");
        var lifecycle = (IDocumentItemDetached)model;
        lifecycle.OnDocumentItemDetached();
        variables.TrySetStructField("captionSource", "text", "Reattached caption");
        variables.TrySetStructField("captionSource", "subtitle", "Reattached subtitle");
        variables.TrySetStructField("captionSource", "color", System.Drawing.Color.Purple);
        Pump();
        Check(Title().Text == "Live caption" && Subtitle().Text == "Live subtitle" && ColorOf(Title()) == Colors.Green, "detached meter ignores updates");
        lifecycle.OnDocumentItemReattached();
        Pump();
        Check(Title().Text == "Reattached caption" && Subtitle().Text == "Reattached subtitle" && ColorOf(Title()) == Colors.Purple, "reattachment refreshes captions and color");
        layout.Children.Add(details);
        Pump();
        variables.Set("captionSource", new StructValue("Caption", new Dictionary<string, object?> { ["text"] = 42, ["subtitle"] = 42, ["color"] = true }));
        Pump();
        Check(Title().Text == "Retained caption" && Subtitle().Text == "Retained subtitle" && ColorOf(Title()) == Color.FromArgb(0x80, 1, 2, 3) && ((string)Get(model, "TitleStatus")).Length > 0 && ((string)Get(model, "SubtitleStatus")).Length > 0 && ((string)Get(Get(model, "TextColor"), "Status")).Length > 0, "wrong types report errors and use direct values");
        variables.Remove("captionSource");
        Pump();
        Check(!textSelector.IsValid && !subtitleSelector.IsValid && !colorSelector.IsValid && Title().Text == "Retained caption", "missing properties remain selected and use fallback");
        document.LoadDocumentData(saved);
        Pump();
        Check((string)Get(model, "TitleProperty") == "captionSource.text" && (string)Get(model, "SubtitleProperty") == "captionSource.subtitle" && (string)Get(Get(model, "TextColor"), "PropertyName") == "captionSource.color" && Title().FontSize == 32 && Subtitle().FontSize == 16 && Title().FontFamily.Source == selectedTitleFont && Subtitle().FontFamily.Source == selectedSubtitleFont, "caption sources and fonts restore");
        variables.Set("captionSource", new StructValue("Caption", new Dictionary<string, object?> { ["text"] = "Restored", ["subtitle"] = "Restored subtitle", ["color"] = System.Drawing.Color.Red }));
        Pump();
        Check(Title().Text == "Restored" && ColorOf(Title()) == Colors.Red, "restored properties recover");
        variables.Set("captionSource.text", "Exact name");
        Pump();
        Check(Title().Text == "Exact name", "exact top-level text name takes precedence over struct field");
        variables.Remove("captionSource.text");
        Pump();
        Check(Title().Text == "Restored", "struct field resumes when exact name is removed");
        Select(textSelector, "Direct value");
        Select(subtitleSelector, "Direct value");
        Select(colorSelector, "Direct value");
        Select(titleColorSelector, "Direct value");
        Select(subtitleColorSelector, "Direct value");
        Check(Title().Text == "Retained caption" && Subtitle().Text == "Retained subtitle" && ColorOf(Title()) == Color.FromArgb(0x80, 1, 2, 3), "switching back restores retained direct values");
        using var previous = JsonDocument.Parse("{\"Text\":\"Old title\",\"TextProperty\":\"captionSource.text\"}");
        document.LoadDocumentData(previous.RootElement);
        Pump();
        Check((string)Get(model, "Title") == "Old title" && (string)Get(model, "TitleProperty") == "captionSource.text" && Title().Text == "Restored", "legacy text and property migrate to title");
        Check(!document.SaveDocumentData().TryGetProperty("Text", out _) && document.SaveDocumentData().TryGetProperty("Title", out _), "saved data uses renamed title key");
        using var missingFont = JsonDocument.Parse("{\"TitleFont\":\"A font unavailable on this machine\"}");
        document.LoadDocumentData(missingFont.RootElement);
        Pump();
        Check((string)Get(model, "TitleFont") == "A font unavailable on this machine" && (string)titleFont.SelectedItem == "A font unavailable on this machine", "unavailable saved font remains selected");
        var beforeBadSize = document.SaveDocumentData().GetRawText();
        using var badSize = JsonDocument.Parse("{\"SubtitleFontSize\":201}");
        var rejectedSize = false;
        try { document.LoadDocumentData(badSize.RootElement); }
        catch (System.IO.InvalidDataException) { rejectedSize = true; }
        Check(rejectedSize && document.SaveDocumentData().GetRawText() == beforeBadSize, "invalid saved font size does not change settings");
        using var legacy = JsonDocument.Parse("{}");
        document.LoadDocumentData(legacy.RootElement);
        Pump();
        Check(Title().Text == "VU" && Subtitle().Text == "NEEDLE ANGLE" && Title().FontSize == 26 && Subtitle().FontSize == 10 && ColorOf(Title()) == Colors.Black && (string)Get(model, "TitleProperty") == "", "legacy document restores default captions and fonts");
        var beforeInvalid = document.SaveDocumentData().GetRawText();
        using var invalid = JsonDocument.Parse("{\"Text\":null}");
        var rejected = false;
        try { document.LoadDocumentData(invalid.RootElement); }
        catch (System.IO.InvalidDataException) { rejected = true; }
        Check(rejected && document.SaveDocumentData().GetRawText() == beforeInvalid, "invalid saved text is rejected before changing settings");
        document.LoadDocumentData(original);
        variables.Remove("captionSource");
        Pump();
    }
}
