using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Controls.UI;
using OscilloscopeControl;
using PropertyManager;

internal static class ScopeSelectorChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    public static void Run()
    {
        var variables = new VariableHandler();
        variables.Set("grid", 4); variables.Set("vertical", 6d); variables.Set("rate", 0.25d); variables.Set("input", 7d);
        var model = new ScopeViewModel(variables);
        var channel = model.AddChannel();
        var details = new ScopeDetails { DataContext = model };
        var window = new Window { Content = details, Width = 900, Height = 900, ShowInTaskbar = false };
        model.OnDocumentItemReattached(); window.Show();
        try
        {
            Pump();
            var speed = (PropertyValueSelector)details.FindName("SpeedSelector");
            var horizontal = (PropertyValueSelector)details.FindName("HorizontalSelector");
            var vertical = (PropertyValueSelector)details.FindName("VerticalSelector");
            horizontal.SetCurrentValue(PropertyValueSelector.LiteralValueProperty, "8");
            Check(model.HorizontalDivisions == 8, "editing a selector updates the direct grid value");
            horizontal.SetCurrentValue(PropertyValueSelector.PropertyNameProperty, "grid");
            vertical.SetCurrentValue(PropertyValueSelector.PropertyNameProperty, "vertical");
            speed.SetCurrentValue(PropertyValueSelector.PropertyNameProperty, "rate");
            Check(model.EffectiveHorizontalDivisions == 4 && model.EffectiveVerticalDivisions == 6 && model.EffectiveSpeed == 0.25, "selected sources drive the effective values");
            variables.Set("grid", 9); Check(model.EffectiveHorizontalDivisions == 9, "live grid changes are applied");
            variables.Set("grid", 101); Check(model.EffectiveHorizontalDivisions == 8 && model.HorizontalStatus.Length > 0, "invalid bound grid reports and uses direct fallback");
            horizontal.SetCurrentValue(PropertyValueSelector.PropertyNameProperty, "");
            Check(model.EffectiveHorizontalDivisions == 8, "switching to direct retains its value");
            var selectors = Descendants(details).OfType<PropertyValueSelector>().Where(s => ReferenceEquals(s.DataContext, channel)).ToArray();
            Check(selectors.Length == 5 && selectors.All(s => ReferenceEquals(s.Variables, variables)), "all channel settings use connected selectors");
            var input = selectors[1];
            input.SetCurrentValue(PropertyValueSelector.LiteralValueProperty, "2.5");
            Check(channel.DirectSignal == 2.5, "selector edits direct signal");
            var tick = typeof(ScopeViewModel).GetMethod("Tick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            tick.Invoke(model, null);
            Check(model.Traces[0].Samples[^1].Value == 2.5, "direct signal is sampled");
            input.SetCurrentValue(PropertyValueSelector.PropertyNameProperty, "input");
            Check(channel.SignalProperty == "input" && channel.DirectSignal == 2.5, "selected signal retains direct value");
            tick.Invoke(model, null);
            Check(model.Traces[0].Samples[^1].Value == 7, "property signal is sampled");
            selectors[2].SetCurrentValue(PropertyValueSelector.LiteralValueProperty, "#FFFF0000");
            Check(channel.Color == Colors.Red, "direct color edits update the channel");
            Check(model.GetPropertyReferences().Any(r => r.PropertyName == "vertical"), "grid source appears in property usages");
            channel.AmplitudeText = "-1"; Check(channel.Amplitude == 1 && channel.AmplitudeInputStatus.Length > 0, "invalid amplitude is reported without replacing valid value");
            channel.AmplitudeProperty = "input"; Check(channel.AmplitudeInputStatus.Length == 0, "inactive literal error is hidden");
            var json = model.SaveDocumentData();
            var copy = (ScopeViewModel)model.Copy();
            Check(copy.SaveDocumentData().GetRawText() == json.GetRawText(), "selectors and direct values survive copy");
            var legacy = JsonNode.Parse(json.GetRawText())!.AsObject();
            legacy.Remove("HorizontalDivisionsProperty"); legacy.Remove("VerticalDivisionsProperty");
            legacy["Channels"]![0]!.AsObject().Remove("DirectSignal");
            var restored = new ScopeViewModel(variables);
            restored.LoadDocumentData(JsonSerializer.SerializeToElement(legacy));
            Check(restored.HorizontalDivisionsProperty == "" && restored.Channels[0].DirectSignal is null, "older documents retain unbound signal behavior");
        }
        finally { model.OnDocumentItemDetached(); window.Close(); }
    }
}
