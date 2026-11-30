using System.Collections;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using ColorPicker;
using Controls.UI;
using FlexibleHMI.Interfaces;
using PropertyManager;
using PropertyManager.Interfaces;
using VUMeter.UI;

internal static class OscilloscopeSelectorChecks
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static object? Get(object item, string name) => item.GetType().GetProperty(name)!.GetValue(item);
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }
    private static void Select(PropertyValueSelector selector, string name)
    {
        var combo = (ComboBox)selector.FindName("SourceSelector");
        combo.SelectedItem = combo.Items.Cast<object>().Single(item => (string)Get(item, "DisplayName")! == name);
        Pump();
    }
    private static void Edit(PropertyValueSelector selector, string text)
    {
        var editor = (TextBox)selector.FindName("LiteralEditor");
        editor.Text = text;
        editor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        Pump();
    }
    public static void Run()
    {
        var variables = new VariableHandler();
        variables.Set("values", new StructValue("Values", new Dictionary<string, object?> { ["number"] = 2d, ["flag"] = false, ["color"] = System.Drawing.Color.Blue }));
        var type = typeof(OscilloscopeView).Assembly.GetType("VUMeter.UI.OscilloscopeViewModel", true)!;
        var model = (TreeItemNode)Activator.CreateInstance(type, variables)!;
        ((IDocumentItemDetached)model).OnDocumentItemReattached();
        var details = new OscilloscopeDetails { DataContext = model, Width = 350 };
        var view = new OscilloscopeView { DataContext = model };
        var panel = new StackPanel(); panel.Children.Add(view); panel.Children.Add(details);
        var window = new Window { Content = panel, Width = 900, Height = 800, ShowInTaskbar = false, DataContext = new { IsEditMode = true } };
        window.Show();
        try
        {
            Pump();
            PropertyValueSelector Selector(string name) => (PropertyValueSelector)details.FindName(name);
            var title = Selector("TitleSelector"); var subtitle = Selector("SubtitleSelector");
            var titleText = (TextBlock)view.FindName("TitleText"); var subtitleText = (TextBlock)view.FindName("SubtitleText");
            Check(title.Kind == PropertyValueKind.String && subtitle.Kind == PropertyValueKind.String && titleText.Text == "Oscilloscope" && subtitleText.Text == "" && subtitleText.Visibility == Visibility.Collapsed, "default captions preserve the old heading");
            model.Name = "Renamed scope"; Pump();
            Check(titleText.Text == "Renamed scope" && ((TextBox)title.FindName("LiteralEditor")).Text == "Renamed scope", "unconfigured title follows item name");
            Edit(title, "Direct title"); Edit(subtitle, "Direct subtitle");
            model.Name = "Tree name"; Pump();
            Check(titleText.Text == "Direct title" && subtitleText.Text == "Direct subtitle" && subtitleText.IsVisible, "direct captions render independently of item name");
            variables.Set("captions", new StructValue("Captions", new Dictionary<string, object?> { ["title"] = "Bound title", ["subtitle"] = "Bound subtitle" })); Pump();
            Select(title, "Property: captions.title"); Select(subtitle, "Property: captions.subtitle");
            Check(titleText.Text == "Bound title" && subtitleText.Text == "Bound subtitle" && (string)Get(model, "Title")! == "Direct title", "struct properties drive captions while retaining direct text");
            var captionDirty = 0; ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => captionDirty++;
            panel.Children.Remove(details); Pump();
            Task.Run(() => variables.TrySetStructField("captions", "title", "Live title")).GetAwaiter().GetResult();
            variables.TrySetStructField("captions", "subtitle", "Live subtitle"); Pump();
            Check(titleText.Text == "Live title" && subtitleText.Text == "Live subtitle" && captionDirty == 0, "caption updates render without details or dirtying document");
            panel.Children.Add(details); Pump();
            Check(((IPropertyUsageProvider)model).GetPropertyReferences().Count(r => r.RootPropertyName == "captions" && (r.Location == "Title" || r.Location == "Subtitle")) == 2, "caption property usages include struct roots");
            ((IDocumentItemDetached)model).OnDocumentItemDetached();
            variables.TrySetStructField("captions", "title", "Reattached title"); Pump();
            Check(titleText.Text == "Live title", "detached oscilloscope ignores caption notifications");
            ((IDocumentItemDetached)model).OnDocumentItemReattached(); Pump();
            Check(titleText.Text == "Reattached title" && captionDirty == 0, "reattachment refreshes captions");
            variables.Set("captions", new StructValue("Captions", new Dictionary<string, object?> { ["title"] = 1, ["subtitle"] = false })); Pump();
            Check(titleText.Text == "Direct title" && subtitleText.Text == "Direct subtitle" && ((string)Get(model, "TitleStatus")!).Length > 0 && ((string)Get(model, "SubtitleStatus")!).Length > 0, "wrong type captions report errors and use direct text");
            variables.Remove("captions"); Pump();
            Check(!title.IsValid && !subtitle.IsValid && (string)Get(model, "TitleProperty")! == "captions.title", "missing captions remain selected");
            variables.Set("captions", new StructValue("Captions", new Dictionary<string, object?> { ["title"] = "Recovered title", ["subtitle"] = "Recovered subtitle" })); Pump();
            Check(titleText.Text == "Recovered title" && subtitleText.Text == "Recovered subtitle", "caption properties recover");
            var captionSaved = ((ITreeItemDocumentData)model).SaveDocumentData();
            var captionCopy = model.Copy();
            Check(((ITreeItemDocumentData)captionCopy).SaveDocumentData().GetRawText() == captionSaved.GetRawText() && (string)Get(captionCopy, "EffectiveTitle")! == "Recovered title", "caption settings survive copy");
            var captionRestored = (TreeItemNode)Activator.CreateInstance(type, variables)!;
            ((ITreeItemDocumentData)captionRestored).LoadDocumentData(captionSaved);
            Check(((ITreeItemDocumentData)captionRestored).SaveDocumentData().GetRawText() == captionSaved.GetRawText() && (string)Get(captionRestored, "EffectiveSubtitle")! == "Recovered subtitle", "caption settings survive save and load");
            var badCaption = JsonNode.Parse(captionSaved.GetRawText())!.AsObject(); badCaption["SubtitleProperty"] = null;
            using (var invalidCaption = JsonDocument.Parse(badCaption.ToJsonString()))
            {
                var rejected = false;
                try { ((ITreeItemDocumentData)captionRestored).LoadDocumentData(invalidCaption.RootElement); }
                catch (System.IO.InvalidDataException) { rejected = true; }
                Check(rejected && ((ITreeItemDocumentData)captionRestored).SaveDocumentData().GetRawText() == captionSaved.GetRawText(), "invalid caption settings are rejected without changing the model");
            }
            var oldCaption = JsonNode.Parse(captionSaved.GetRawText())!.AsObject();
            oldCaption.Remove("Title"); oldCaption.Remove("TitleProperty"); oldCaption.Remove("Subtitle"); oldCaption.Remove("SubtitleProperty");
            using (var legacyCaption = JsonDocument.Parse(oldCaption.ToJsonString())) { captionRestored.Name = "Legacy name"; ((ITreeItemDocumentData)captionRestored).LoadDocumentData(legacyCaption.RootElement); }
            Check((string)Get(captionRestored, "EffectiveTitle")! == "Legacy name" && (string)Get(captionRestored, "EffectiveSubtitle")! == "", "old documents retain their item name heading");
            Select(title, "Direct value"); Select(subtitle, "Direct value");
            Check(titleText.Text == "Direct title" && subtitleText.Text == "Direct subtitle", "direct captions restore after source switching");
            Edit(title, ""); Edit(subtitle, "");
            Check(titleText.Text == "" && subtitleText.Text == "" && subtitleText.Visibility == Visibility.Collapsed, "empty direct captions are supported");
            var width = Selector("WidthSelector"); var height = Selector("HeightSelector"); var aspect = Selector("AspectSelector");
            var speed = Selector("SpeedSelector"); var enabled = Selector("TriggerEnabledSelector");
            var trigger = Selector("TriggerSourceSelector"); var level = Selector("TriggerLevelSelector"); var edge = Selector("EdgeSelector");
            var channel = ((IList)Get(model, "Channels")!)[0]!;
            var channelSelectors = Descendants(details).OfType<PropertyValueSelector>().Where(c => ReferenceEquals(c.DataContext, channel)).ToArray();
            var numeric = channelSelectors.Where(c => c.Kind == PropertyValueKind.Number).ToArray();
            var input = numeric[0]; var amplitude = numeric[1]; var offset = numeric[2];
            var color = channelSelectors.Single(c => c.Kind == PropertyValueKind.Color);
            Check(numeric.Length == 3 && width.Kind == PropertyValueKind.Number && aspect.Kind == PropertyValueKind.Boolean && enabled.Kind == PropertyValueKind.Boolean && edge.Kind == PropertyValueKind.Boolean, "typed oscilloscope selectors");
            Edit(speed, "0"); Check(((string)Get(model, "SpeedInputStatus")!).Length > 0 && (double)Get(model, "Speed")! == 0.2, "out of range speed retains previous value");
            Edit(speed, "0.5"); Edit(level, "1.5"); Edit(input, "7.25"); Edit(amplitude, "2"); Edit(offset, "-3");
            Check((double)Get(model, "Speed")! == 0.5 && (double)Get(model, "TriggerLevel")! == 1.5 && (double)Get(channel, "DirectInput")! == 7.25 && (double)Get(channel, "Amplitude")! == 2 && (double)Get(channel, "Offset")! == -3, "direct numeric edits reach oscilloscope settings");
            var speedEditor = (TextBox)speed.FindName("LiteralEditor");
            Check(speedEditor.Focus(), "speed editor receives focus");
            speedEditor.Text = "0.25";
            Check(((ComboBox)speed.FindName("SourceSelector")).Focus(), "leaving speed editor commits text");
            Pump(); Check((double)Get(model, "Speed")! == 0.25, "speed commits on focus loss");
            Edit(speed, "0.5");
            Edit(amplitude, "0"); Check(((string)Get(channel, "AmplitudeInputStatus")!).Length > 0 && (double)Get(channel, "Amplitude")! == 2, "invalid direct amplitude is reported"); Edit(amplitude, "2");
            ((SingleColorPicker)color.FindName("ColorEditor")).SetCurrentValue(PickerControlBase.SelectedColorProperty, Color.FromArgb(128, 1, 2, 3));
            Pump(); Check((string)Get(channel, "Color")! == "#80010203", "arbitrary direct ARGB color accepted");
            var sample = type.GetMethod("Sample", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            sample.Invoke(model, [100d]);
            var samples = (IList)Get(channel, "Samples")!;
            Check(samples.Count > 0 && (double)Get(samples[samples.Count - 1]!, "Value")! == 7.25 && (double)Get(channel, "EffectiveAmplitude")! == 2 && (double)Get(channel, "EffectiveOffset")! == -3, "direct input is sampled with direct amplitude and offset");
            Edit(trigger, "4.5"); ((CheckBox)enabled.FindName("BooleanEditor")).IsChecked = true; ((CheckBox)edge.FindName("BooleanEditor")).IsChecked = false; Pump();
            sample.Invoke(model, [101d]);
            Check((double)Get(model, "DirectTrigger")! == 4.5 && (bool)Get(model, "TriggerEnabled")! && !(bool)Get(model, "RisingEdge")! && (string)Get(model, "Status")! == "Waiting for trigger", "direct trigger settings drive triggering");
            Select(width, "Property: values.number"); Select(height, "Property: values.number"); Select(aspect, "Property: values.flag");
            Select(speed, "Property: values.number"); Select(enabled, "Property: values.flag"); Select(trigger, "Property: values.number"); Select(level, "Property: values.number"); Select(edge, "Property: values.flag");
            Select(input, "Property: values.number"); Select(color, "Property: values.color"); Select(amplitude, "Property: values.number"); Select(offset, "Property: values.number");
            var dirty = 0; ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
            Task.Run(() => variables.TrySetStructField("values", "number", 4d)).GetAwaiter().GetResult(); Pump(); sample.Invoke(model, [102d]);
            var plot = Descendants(view).OfType<OscilloscopePlot>().Single();
            Check((double)Get(model, "EffectiveWidth")! == 4 && (double)Get(model, "EffectiveHeight")! == 4 && Math.Abs(plot.ActualWidth - 4) < 0.1 && Math.Abs(plot.ActualHeight - 4) < 0.1 && !(bool)Get(model, "EffectiveAspectRatio")! && !(bool)Get(model, "CanResize")! && !((Thumb)view.FindName("ResizeGrip")).IsVisible, "bound dimensions and aspect update layout and disable resize");
            samples = (IList)Get(channel, "Samples")!;
            Check(samples.Count > 0 && (double)Get(samples[samples.Count - 1]!, "Value")! == 4 && (double)Get(channel, "EffectiveAmplitude")! == 4 && (double)Get(channel, "EffectiveOffset")! == 4 && (System.Drawing.Color)Get(channel, "EffectiveColor")! == System.Drawing.Color.Blue && dirty == 0, "property values update sampling without document changes");
            variables.TrySetStructField("values", "number", 0d); Pump(); sample.Invoke(model, [103d]);
            Check((double)Get(model, "EffectiveWidth")! == 500 && ((string)Get(model, "WidthStatus")!).Length > 0 && ((string)Get(model, "Status")!).Contains("Speed") && Get(channel, "EffectiveAmplitude") is null, "invalid property values report errors and preserve direct size");
            variables.Remove("values"); Pump(); sample.Invoke(model, [104d]);
            Check(!input.IsValid && !color.IsValid && !(bool)Get(model, "EffectiveAspectRatio")! && ((string)Get(model, "AspectStatus")!).Length > 0 && Get(channel, "EffectiveColor") is null, "missing sources report errors and stay selected");
            variables.Set("values", new StructValue("Values", new Dictionary<string, object?> { ["number"] = 2d, ["flag"] = false, ["color"] = System.Drawing.Color.Blue })); Pump();
            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            var copy = model.Copy();
            Check(((ITreeItemDocumentData)copy).SaveDocumentData().GetRawText() == saved.GetRawText(), "selector sources and direct values survive copy");
            var restored = (TreeItemNode)Activator.CreateInstance(type, variables)!;
            ((ITreeItemDocumentData)restored).LoadDocumentData(saved);
            var restoredChannel = ((IList)Get(restored, "Channels")!)[0]!;
            Check(((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText() && (double)Get(restoredChannel, "DirectInput")! == 7.25 && (double)Get(restored, "DirectTrigger")! == 4.5 && (string)Get(restored, "AspectProperty")! == "values.flag", "save and load retain sources and direct values");
            var references = ((IPropertyUsageProvider)model).GetPropertyReferences().ToArray();
            Check(references.Any(r => r.Location == "Plot width" && r.RootPropertyName == "values") && references.Any(r => r.Location == "Plot aspect ratio" && r.RootPropertyName == "values"), "size property references include struct roots");
            Select(level, "Direct value"); Select(edge, "Direct value"); Select(speed, "Direct value");
            ((CheckBox)edge.FindName("BooleanEditor")).IsChecked = true;
            ((IDocumentItemDetached)model).OnDocumentItemDetached();
            variables.TrySetStructField("values", "flag", true);
            variables.TrySetStructField("values", "number", 1d); sample.Invoke(model, [105d]);
            variables.TrySetStructField("values", "number", 2d); sample.Invoke(model, [105.01d]);
            Check((string)Get(model, "Status")! == "Triggered sweep", "bound trigger source and enable start a sweep on a rising crossing");
            ((IDocumentItemDetached)model).OnDocumentItemReattached();
            foreach (var selector in new[] { width, height, aspect, speed, enabled, trigger, input, color, amplitude, offset }) Select(selector, "Direct value");
            Pump(); sample.Invoke(model, [106d]);
            Check((double)Get(model, "PlotWidth")! == 500 && (double)Get(model, "Speed")! == 0.5 && (double)Get(model, "DirectTrigger")! == 4.5 && (double)Get(channel, "DirectInput")! == 7.25 && (string)Get(channel, "Color")! == "#80010203", "switching sources restores retained direct values");
            var legacy = JsonNode.Parse(saved.GetRawText())!.AsObject();
            legacy.Remove("WidthProperty"); legacy.Remove("HeightProperty"); legacy.Remove("AspectProperty"); legacy.Remove("DirectTrigger");
            foreach (var item in legacy["Channels"]!.AsArray()) item!.AsObject().Remove("DirectInput");
            using var old = JsonDocument.Parse(legacy.ToJsonString());
            ((ITreeItemDocumentData)model).LoadDocumentData(old.RootElement);
            Check(Get(((IList)Get(model, "Channels")!)[0]!, "DirectInput") is null && Get(model, "DirectTrigger") is null && (string)Get(model, "WidthProperty")! == "", "old unconfigured direct inputs remain unconfigured");
        }
        finally { ((IDocumentItemDetached)model).OnDocumentItemDetached(); window.Close(); }
    }
}
