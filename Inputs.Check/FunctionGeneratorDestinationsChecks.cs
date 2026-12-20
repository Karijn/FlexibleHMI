using System.Collections.Concurrent;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using FlexibleHMI.Interfaces;
using FunctionGenerator;
using FunctionGenerator.UI;
using FunctionGenerator.ViewModels;
using VariabeleManager;
using VariabeleManager.Interfaces;

internal static class FunctionGeneratorDestinationsChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private static void Pump(int milliseconds = 0)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Math.Max(1, milliseconds)) };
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
        var generator = new FunctionGeneratorViewModel(variables);
        generator.OnDocumentItemReattached();
        var channel = generator.Outputs[0];
        channel.PropertyName = "First";
        channel.UpdateIntervalMilliseconds = 10;
        channel.Amplitude = 0;
        channel.Offset = 4.7;
        variables.Set("Device", new StructValue("Device", new Dictionary<string, object?> { ["number"] = 0, ["value"] = 0d, ["enabled"] = false }));
        int dirty = 0; generator.DocumentDataChanged += (_, _) => dirty++;
        var view = new FunctionGeneratorView { DataContext = generator };
        var window = new Window { Content = view, Width = 1000, Height = 750, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var add = Descendants(view).OfType<Button>().Single(button => Equals(button.Content, "Add output property"));
            var addCommand = add.Command ?? throw new InvalidOperationException("add button has no command");
            Check(addCommand.CanExecute(add.CommandParameter), "add button has an enabled command");
            addCommand.Execute(add.CommandParameter); Pump();
            Check(channel.AdditionalDestinations.Count == 1 && dirty > 0, "adding a destination marks the document changed");
            var incomplete = new FunctionGeneratorViewModel(variables); incomplete.LoadDocumentData(generator.SaveDocumentData());
            Check(incomplete.Outputs[0].AdditionalDestinations.Count == 1 && incomplete.Outputs[0].AdditionalDestinations[0].PropertyName == "", "unfinished destination survives document reload");
            var destination = channel.AdditionalDestinations[0];
            var editor = Descendants(view).OfType<ComboBox>().Single(combo => ReferenceEquals(combo.DataContext, destination) && combo.IsEditable);
            editor.Text = "Second"; Pump();
            Check(destination.PropertyName == "Second" && dirty >= 2, "editable destination updates the model and marks it changed");
            var remove = Descendants(view).OfType<Button>().Single(button => ReferenceEquals(button.DataContext, destination) && Equals(button.Content, "Remove"));
            var removeCommand = remove.Command ?? throw new InvalidOperationException("remove button has no command");
            Check(removeCommand.CanExecute(remove.CommandParameter), "remove button has an enabled command");
            removeCommand.Execute(remove.CommandParameter); Pump();
            Check(channel.AdditionalDestinations.Count == 0 && dirty >= 3, "remove button removes destination and marks document changed");
            channel.AdditionalDestinations.Add(new FunctionDestination("Second") { Amplitude = 0, Offset = 4.7 });
            channel.AdditionalDestinations.Add(new FunctionDestination("Device.number") { Amplitude = 0, Offset = 4.7 });
            channel.AdditionalDestinations.Add(new FunctionDestination("Device.value") { Amplitude = 0, Offset = 4.7 });
            generator.AddOutputCommand.Execute(null); Pump();
            var otherChannel = generator.Outputs[1];
            var otherAdd = Descendants(view).OfType<Button>().Single(button => Equals(button.Content, "Add output property") && ReferenceEquals(button.DataContext, otherChannel));
            (otherAdd.Command ?? throw new InvalidOperationException("second channel has no add command")).Execute(null); Pump();
            Check(channel.AdditionalDestinations.Count == 3 && otherChannel.AdditionalDestinations.Count == 1, "destination controls operate on their own channel");
            generator.RemoveOutputCommand.Execute(otherChannel); Pump();
            Check(channel.PropertyName == "First" && channel.AdditionalDestinations.Select(item => item.PropertyName).SequenceEqual(new[] { "Second", "Device.number", "Device.value" }), "destination editors retain independent values");
            Check(generator.GetPropertyReferences().Any(item => item.PropertyName == "Device.number" && item.RootPropertyName == "Device"), "all output destinations participate in usage search");
            var saved = generator.SaveDocumentData();
            var restored = new FunctionGeneratorViewModel(variables); restored.LoadDocumentData(saved);
            var copy = (FunctionGeneratorViewModel)generator.Copy();
            Check(restored.Outputs[0].AdditionalDestinations.Select(item => item.PropertyName).SequenceEqual(new[] { "Second", "Device.number", "Device.value" }), "all destinations survive save and load");
            copy.Outputs[0].AdditionalDestinations[0].PropertyName = "CopyOnly";
            Check(channel.AdditionalDestinations[0].PropertyName == "Second", "copy owns independent destinations");
            using var legacy = JsonDocument.Parse("[{\"PropertyName\":\"Old\",\"Waveform\":0,\"Frequency\":1,\"Amplitude\":1,\"Offset\":0,\"UpdateIntervalMilliseconds\":50}]");
            restored.LoadDocumentData(legacy.RootElement);
            Check(restored.Outputs[0].PropertyName == "Old" && restored.Outputs[0].AdditionalDestinations.Count == 0, "legacy single-output documents load");
            channel.StartGeneration(); Pump(100);
            Check(channel.IsRunning, $"channel starts with multiple destinations: {channel.Status}; primary={channel.PropertyName}, additional={string.Join(",", channel.AdditionalDestinations.Select(item => item.PropertyName))}");
            channel.StopGeneration();
            Check(variables.Get<double>("First") == 4.7 && variables.Get<double>("Second") == 4.7 && VariabeleBinding.TryGet<int>(variables, "Device.number", out var number) && number == 5 && VariabeleBinding.TryGet<double>(variables, "Device.value", out var value) && value == 4.7, "channel writes all destinations including numeric fields");
            channel.AdditionalDestinations[0].PropertyName = " First "; channel.StartGeneration();
            Check(!channel.IsRunning && channel.Status.Contains("distinct"), "duplicate destinations are rejected");
            channel.AdditionalDestinations[0].PropertyName = ""; channel.StartGeneration();
            Check(!channel.IsRunning && channel.Status.Contains("property name"), "empty destination is rejected");
            channel.AdditionalDestinations[0].PropertyName = "Device.enabled"; channel.RunningPropertyName = "Device.enabled";
            channel.StartGeneration();
            Check(!channel.IsRunning && channel.Status.Contains("start/stop"), "additional destination cannot be a control property");
            channel.RunningPropertyName = ""; channel.AdditionalDestinations[0].PropertyName = "Second";
            channel.StartGeneration(); Pump(30);
            generator.StartStopPropertyName = "Second"; Pump();
            Check(!channel.IsRunning && generator.ControlStatus.Contains("stopped"), "changing global control to an active additional output stops the channel");
            generator.StartStopPropertyName = "";
            channel.StartGeneration(); Pump(30);
            channel.RunningPropertyName = "Second"; Pump();
            Check(!channel.IsRunning && channel.Status.Contains("cannot write"), "changing per-channel control to an active additional output stops the channel");
            channel.RunningPropertyName = "";
            channel.StartGeneration(); Pump(30);
            channel.AdditionalDestinations[0].PropertyName = "Later"; Pump(30);
            Check(!variables.GetVariableNames().Contains("Later"), "editing destinations while running does not redirect active writes");
            channel.StopGeneration(); channel.StartGeneration(); Pump(50); channel.StopGeneration();
            Check(variables.Get<double>("Later") == 4.7, "destination edits take effect after restart");
            channel.AdditionalDestinations[0].PropertyName = "Device.missing";
            channel.StartGeneration(); Pump(60);
            Check(!channel.IsRunning && channel.Status.Contains("Device.missing") && !variables.GetVariableNames().Contains("Device.missing"), "missing additional struct field stops the channel with an error");
            channel.AdditionalDestinations.Clear();
            channel.AdditionalDestinations.Add(new FunctionDestination("NoiseB") { Waveform = SignalWaveform.WhiteNoise, Amplitude = 1 });
            channel.PropertyName = "NoiseA"; channel.Waveform = SignalWaveform.WhiteNoise; channel.Amplitude = 1;
            var changes = new ConcurrentQueue<(string Name, double Value)>();
            variables.VariableChanged += (_, change) => { if ((change.Name == "NoiseA" || change.Name == "NoiseB") && change.NewValue is double sample) changes.Enqueue((change.Name, sample)); };
            channel.StartGeneration(); Pump(100); channel.StopGeneration();
            var pairs = changes.ToArray();
            Check(pairs.Length >= 4 && pairs.Length % 2 == 0 && Enumerable.Range(0, pairs.Length / 2).All(i => pairs[2 * i].Name == "NoiseA" && pairs[2 * i + 1].Name == "NoiseB") && Enumerable.Range(0, pairs.Length / 2).Any(i => pairs[2 * i].Value != pairs[2 * i + 1].Value), "noise outputs have independent samples on the same updates");
        }
        finally { channel.StopGeneration(); window.Close(); generator.OnDocumentItemDetached(); }
    }
}
