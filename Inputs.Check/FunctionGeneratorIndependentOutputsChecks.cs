using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Controls.UI;
using FunctionGenerator;
using FunctionGenerator.UI;
using FunctionGenerator.ViewModels;
using VariabeleManager;

internal static class FunctionGeneratorIndependentOutputsChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private static void Pump(int milliseconds = 1)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start(); Dispatcher.PushFrame(frame);
    }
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
        variables.Set("Gain", 3d);
        var model = new FunctionGeneratorViewModel(variables);
        model.OnDocumentItemReattached();
        var channel = model.Outputs[0];
        channel.PropertyName = "Sine"; channel.Frequency = 2; channel.Amplitude = 2; channel.Offset = 0; channel.UpdateIntervalMilliseconds = 10;
        var scaled = new FunctionDestination("Scaled") { Waveform = SignalWaveform.Sinus, Amplitude = 7, AmplitudePropertyName = "Gain" };
        var cosine = new FunctionDestination("Cosine") { Waveform = SignalWaveform.Cosinus, Amplitude = 4, Offset = 8 };
        channel.AdditionalDestinations.Add(scaled); channel.AdditionalDestinations.Add(cosine);
        int changes = 0; model.DocumentDataChanged += (_, _) => changes++;
        var view = new FunctionGeneratorView { DataContext = model };
        var window = new Window { Content = view, Width = 1200, Height = 800, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            Check(!Descendants(view).OfType<CheckBox>().Any(item => Equals(item.Content, "Use channel waveform and amplitude")), "shared settings checkbox is removed");
            var waveform = Descendants(view).OfType<ComboBox>().Single(item => ReferenceEquals(item.DataContext, scaled) && ReferenceEquals(item.ItemsSource, scaled.Waveforms));
            var amplitude = Descendants(view).OfType<PropertyValueSelector>().Single(item => ReferenceEquals(item.DataContext, scaled) && item.GetBindingExpression(PropertyValueSelector.PropertyNameProperty)?.ParentBinding.Path.Path == "AmplitudePropertyName");
            var offset = Descendants(view).OfType<PropertyValueSelector>().Single(item => ReferenceEquals(item.DataContext, scaled) && item.GetBindingExpression(PropertyValueSelector.PropertyNameProperty)?.ParentBinding.Path.Path == "OffsetPropertyName");
            var output = Descendants(view).OfType<ComboBox>().Single(item => ReferenceEquals(item.DataContext, scaled) && item.IsEditable);
            Check(waveform.IsEnabled && amplitude.IsEnabled && offset.IsEnabled && amplitude.PropertyName == "Gain", "independent output editors show the configured settings");
            Check(Grid.GetColumn(output) == 0 && Grid.GetColumn(waveform) == 1 && Grid.GetColumn(amplitude) == 2 && Grid.GetColumn(offset) == 3 && ReferenceEquals(output.Parent, waveform.Parent) && ReferenceEquals(waveform.Parent, amplitude.Parent) && ReferenceEquals(amplitude.Parent, offset.Parent), "output, signal, amplitude and offset share aligned columns");
            var primaryOutput = Descendants(view).OfType<ComboBox>().Single(item => ReferenceEquals(item.DataContext, channel) && item.IsEditable);
            var primaryWaveform = Descendants(view).OfType<ComboBox>().Single(item => ReferenceEquals(item.DataContext, channel) && ReferenceEquals(item.ItemsSource, channel.Waveforms));
            var primaryAmplitude = Descendants(view).OfType<PropertyValueSelector>().Single(item => ReferenceEquals(item.DataContext, channel) && item.GetBindingExpression(PropertyValueSelector.PropertyNameProperty)?.ParentBinding.Path.Path == "AmplitudePropertyName");
            var primaryOffset = Descendants(view).OfType<PropertyValueSelector>().Single(item => ReferenceEquals(item.DataContext, channel) && item.GetBindingExpression(PropertyValueSelector.PropertyNameProperty)?.ParentBinding.Path.Path == "OffsetPropertyName");
            Check(new (FrameworkElement Primary, FrameworkElement Additional)[] { (primaryOutput, output), (primaryWaveform, waveform), (primaryAmplitude, amplitude), (primaryOffset, offset) }.All(pair => Math.Abs(pair.Primary.TranslatePoint(new Point(), view).X - pair.Additional.TranslatePoint(new Point(), view).X) < 0.1), "primary and additional output columns align vertically");
            waveform.SelectedItem = SignalWaveform.Block; Pump();
            Check(scaled.Waveform == SignalWaveform.Block && changes > 0, "waveform selection updates the output and marks the document changed");
            waveform.SelectedItem = SignalWaveform.Sinus; Pump();
            scaled.OffsetPropertyName = "Shift"; variables.Set("Shift", 2d);
            Check(model.GetPropertyReferences().Any(item => item.PropertyName == "Gain" && item.Location.Contains("amplitude")) && model.GetPropertyReferences().Any(item => item.PropertyName == "Shift" && item.Location.Contains("offset")), "independent amplitude and offset appear in property usages");
            var saved = model.SaveDocumentData();
            var restored = new FunctionGeneratorViewModel(variables); restored.LoadDocumentData(saved);
            var restoredOutput = restored.Outputs[0].AdditionalDestinations[0];
            Check(restoredOutput.Waveform == SignalWaveform.Sinus && restoredOutput.Amplitude == 7 && restoredOutput.AmplitudePropertyName == "Gain" && restoredOutput.OffsetPropertyName == "Shift", "independent settings persist");
            var copy = (FunctionGeneratorViewModel)model.Copy();
            Check(copy.Outputs[0].AdditionalDestinations[1].Waveform == SignalWaveform.Cosinus && copy.Outputs[0].AdditionalDestinations[1].Amplitude == 4 && copy.Outputs[0].AdditionalDestinations[1].Offset == 8, "independent settings are copied");
            var legacy = JsonNode.Parse(saved.GetRawText())!;
            legacy["Outputs"]![0]!.AsObject().Remove("DestinationSettings");
            using (var doc = System.Text.Json.JsonDocument.Parse(legacy.ToJsonString())) restored.LoadDocumentData(doc.RootElement);
            Check(restored.Outputs[0].AdditionalDestinations.All(item => item.Waveform == channel.Waveform && item.Amplitude == channel.Amplitude && item.Offset == channel.Offset), "legacy destinations inherit primary settings");
            var oldSettings = JsonNode.Parse(saved.GetRawText())!;
            oldSettings["Outputs"]![0]!["Offset"] = 6;
            oldSettings["Outputs"]![0]!["OffsetPropertyName"] = "OldShift";
            oldSettings["Outputs"]![0]!["DestinationSettings"]![0]!["UseChannelSettings"] = true;
            foreach (var item in oldSettings["Outputs"]![0]!["DestinationSettings"]!.AsArray()) { item!.AsObject().Remove("Offset"); item.AsObject().Remove("OffsetPropertyName"); }
            using (var doc = System.Text.Json.JsonDocument.Parse(oldSettings.ToJsonString())) restored.LoadDocumentData(doc.RootElement);
            Check(restored.Outputs[0].AdditionalDestinations[0].Amplitude == channel.Amplitude && restored.Outputs[0].AdditionalDestinations.All(item => item.Offset == 6 && item.OffsetPropertyName == "OldShift"), "previous shared and independent outputs retain the old shared offset and binding");

            var samples = new ConcurrentQueue<(string Name, double Value)>();
            variables.VariableChanged += (_, change) => { if (change.Name is "Sine" or "Scaled" or "Cosine" && change.NewValue is double value) samples.Enqueue((change.Name, value)); };
            channel.StartGeneration(); Pump(100); channel.StopGeneration();
            var values = samples.ToArray();
            Check(values.Length >= 6 && values.Length % 3 == 0, "each update writes all independent outputs");
            for (int i = 0; i < values.Length; i += 3)
            {
                var sine = values[i]; var scale = values[i + 1]; var cos = values[i + 2];
                Check(sine.Name == "Sine" && scale.Name == "Scaled" && cos.Name == "Cosine" && Math.Abs(scale.Value - 2 - sine.Value * 1.5) < 1e-10 && Math.Abs(Math.Pow(sine.Value / 2, 2) + Math.Pow((cos.Value - 8) / 4, 2) - 1) < 1e-10, "different functions and amplitudes share the same phase");
            }
            while (samples.TryDequeue(out _)) { }
            channel.StartGeneration(); Pump(40); variables.Set("Gain", 5d); Pump(60); channel.StopGeneration();
            values = samples.ToArray();
            Check(Enumerable.Range(0, values.Length / 3).Any(i => Math.Abs(values[3 * i + 1].Value - 2 - values[3 * i].Value * 2.5) < 1e-10 && Math.Abs(values[3 * i].Value) > 0.01), "bound independent amplitude updates live");
            channel.StartGeneration(); Pump(20); variables.Set("Shift", 5d); Pump(40); channel.StopGeneration();
            Check(Math.Abs(variables.Get<double>("Scaled") - 5 - variables.Get<double>("Sine") * 2.5) < 1e-10, "bound output offset updates live independently");
            variables.Set("Shift", 2d);
            channel.StartGeneration(); Pump(20); variables.Remove("Shift"); Pump(40);
            Check(!channel.IsRunning && channel.Status.Contains("Scaled") && channel.Status.Contains("offset"), "missing live output offset stops channel and identifies output");
            variables.Set("Shift", 2d);
            variables.Remove("Gain"); channel.StartGeneration();
            Check(!channel.IsRunning && channel.Status.Contains("amplitude"), "missing amplitude rejects start");
            variables.Set("Gain", 3d); channel.StartGeneration(); Pump(30); variables.Remove("Gain"); Pump(50);
            Check(!channel.IsRunning && channel.Status.Contains("Scaled") && channel.Status.Contains("amplitude"), "invalid live amplitude stops channel and identifies output");
            variables.Set("Gain", 3d); channel.StartGeneration(); Pump(30);
            scaled.Waveform = SignalWaveform.Block; Pump(30);
            while (samples.TryDequeue(out _)) { }
            Pump(30); channel.StopGeneration();
            values = samples.ToArray();
            Check(values.Length >= 3 && Enumerable.Range(0, values.Length / 3).All(i => Math.Abs(values[3 * i + 1].Value - 2 - values[3 * i].Value * 1.5) < 1e-10), "editing waveform while running retains the active waveform");
            while (samples.TryDequeue(out _)) { }
            channel.StartGeneration(); Pump(40); channel.StopGeneration();
            Check(Math.Abs(Math.Abs(variables.Get<double>("Scaled") - 2) - 3) < 1e-10, "waveform change applies after restart");
        }
        finally { channel.StopGeneration(); window.Close(); model.OnDocumentItemDetached(); }
    }
}
