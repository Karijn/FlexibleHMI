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
            var speed = Selector("SpeedSelector"); var enabled = Selector("TriggerEnabledSelector");
            var trigger = Selector("TriggerSourceSelector"); var level = Selector("TriggerLevelSelector"); var edge = Selector("EdgeSelector");
            var channel = ((IList)Get(model, "Channels")!)[0]!;
            var channelSelectors = Descendants(details).OfType<PropertyValueSelector>().Where(c => ReferenceEquals(c.DataContext, channel)).ToArray();
            var numeric = channelSelectors.Where(c => c.Kind == PropertyValueKind.Number).ToArray();
            var input = numeric[0]; var amplitude = numeric[1]; var offset = numeric[2];
            var color = channelSelectors.Single(c => c.Kind == PropertyValueKind.Color);
            Check(numeric.Length == 3 && enabled.Kind == PropertyValueKind.Boolean && edge.Kind == PropertyValueKind.Boolean, "typed oscilloscope selectors");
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
            
            Select(speed, "Property: values.number"); Select(enabled, "Property: values.flag"); Select(trigger, "Property: values.number"); Select(level, "Property: values.number"); Select(edge, "Property: values.flag");
            Select(input, "Property: values.number"); Select(color, "Property: values.color"); Select(amplitude, "Property: values.number"); Select(offset, "Property: values.number");
            var dirty = 0; ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
            Task.Run(() => variables.TrySetStructField("values", "number", 4d)).GetAwaiter().GetResult(); Pump(); sample.Invoke(model, [102d]);
            var plot = Descendants(view).OfType<OscilloscopePlot>().Single();
            samples = (IList)Get(channel, "Samples")!;
            Check(samples.Count > 0 && (double)Get(samples[samples.Count - 1]!, "Value")! == 4 && (double)Get(channel, "EffectiveAmplitude")! == 4 && (double)Get(channel, "EffectiveOffset")! == 4 && (System.Drawing.Color)Get(channel, "EffectiveColor")! == System.Drawing.Color.Blue && dirty == 0, "property values update sampling without document changes");
            variables.TrySetStructField("values", "number", 0d); Pump(); sample.Invoke(model, [103d]);
            Check(((string)Get(model, "Status")!).Contains("Speed") && Get(channel, "EffectiveAmplitude") is null, "invalid property values report errors and stop the amplitude");
            variables.Remove("values"); Pump(); sample.Invoke(model, [104d]);
            Check(!input.IsValid && !color.IsValid && Get(channel, "EffectiveColor") is null, "missing sources report errors and stay selected");
            variables.Set("values", new StructValue("Values", new Dictionary<string, object?> { ["number"] = 2d, ["flag"] = false, ["color"] = System.Drawing.Color.Blue })); Pump();
            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            var copy = model.Copy();
            Check(((ITreeItemDocumentData)copy).SaveDocumentData().GetRawText() == saved.GetRawText(), "selector sources and direct values survive copy");
            var restored = (TreeItemNode)Activator.CreateInstance(type, variables)!;
            ((ITreeItemDocumentData)restored).LoadDocumentData(saved);
            var restoredChannel = ((IList)Get(restored, "Channels")!)[0]!;
            Check(((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText() && (double)Get(restoredChannel, "DirectInput")! == 7.25 && (double)Get(restored, "DirectTrigger")! == 4.5, "save and load retain sources and direct values");
            var references = ((IPropertyUsageProvider)model).GetPropertyReferences().ToArray();
            Select(level, "Direct value"); Select(edge, "Direct value"); Select(speed, "Direct value");
            ((CheckBox)edge.FindName("BooleanEditor")).IsChecked = true;
            ((IDocumentItemDetached)model).OnDocumentItemDetached();
            variables.TrySetStructField("values", "flag", true);
            variables.TrySetStructField("values", "number", 1d); sample.Invoke(model, [105d]);
            variables.TrySetStructField("values", "number", 2d); sample.Invoke(model, [105.01d]);
            Check((string)Get(model, "Status")! == "Triggered sweep", "bound trigger source and enable start a sweep on a rising crossing");
            ((IDocumentItemDetached)model).OnDocumentItemReattached();
            foreach (var selector in new[] { speed, enabled, trigger, input, color, amplitude, offset }) Select(selector, "Direct value");
            Pump(); sample.Invoke(model, [106d]);
            Check((double)Get(model, "Speed")! == 0.5 && (double)Get(model, "DirectTrigger")! == 4.5 && (double)Get(channel, "DirectInput")! == 7.25 && (string)Get(channel, "Color")! == "#80010203", "switching sources restores retained direct values");
            var legacy = JsonNode.Parse(saved.GetRawText())!.AsObject();
            legacy.Remove("DirectTrigger");
            foreach (var item in legacy["Channels"]!.AsArray()) item!.AsObject().Remove("DirectInput");
            using var old = JsonDocument.Parse(legacy.ToJsonString());
            ((ITreeItemDocumentData)model).LoadDocumentData(old.RootElement);
            Check(Get(((IList)Get(model, "Channels")!)[0]!, "DirectInput") is null && Get(model, "DirectTrigger") is null, "old unconfigured direct inputs remain unconfigured");
        }
        finally { ((IDocumentItemDetached)model).OnDocumentItemDetached(); window.Close(); }
    }
}
