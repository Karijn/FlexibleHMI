using CommunicationManager.Interfaces;
using CommunicationManager.UI;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using VariabeleManager;
using VariabeleManager.Interfaces;
using RuntimeManager = CommunicationManager.CommunicationManager;

internal static class CommunicationConnectionNameChecks
{
    public static void Run()
    {
        var variables = new VariableHandler();
        var registry = new StructTypeRegistry(variables);
        var devices = new List<FakeSerialPort>();
        var manager = new CommunicationManagerViewModel(() =>
        {
            var device = new FakeSerialPort();
            devices.Add(device);
            return new RuntimeManager(variables, registry, device);
        }, variables, new DirectMessageHistoryStore());
        manager.AddChannelCommand.Execute(null);
        var first = manager.Channels[0];
        var second = manager.Channels[1];
        first.PortName = "one";
        second.PortName = "two";
        var changes = 0;
        manager.DocumentDataChanged += (_, _) => changes++;
        first.ConnectionName = " Machine_A ";
        second.ConnectionName = "Machine_B";
        Check(changes == 2, "connection name edits notify the document");
        variables.Set("Shared", 10);
        first.Mappings.Add(new CommunicationMappingViewModel("Shared", "explicit"));
        var window = new Window { Content = new CommunicationManagerView { DataContext = manager }, Width = 900, Height = 700, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var nameEditor = Descendants(window).OfType<TextBox>().Single(box => ReferenceEquals(box.DataContext, first) && box.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "ConnectionName");
            Check(nameEditor.IsEnabled, "connection name is editable when disconnected");
            first.StartCommand.Execute(null);
            second.StartCommand.Execute(null);
            Pump();
            Check(first.IsRunning && second.IsRunning && !nameEditor.IsEnabled, "connection name is disabled while connected");
            devices[0].Receive("!explicit:11");
            Check(variables.Get<int>("Shared") == 11, "explicit mapping remains unchanged");
            devices[0].Receive("!Temperature_Avg:12");
            devices[1].Receive("!Temperature_Avg:20");
            Pump();
            var firstReview = first.PendingComplexValues.Single();
            var secondReview = second.PendingComplexValues.Single();
            Check(firstReview.PropertyName == "Machine_A_Temperature Avg" && secondReview.PropertyName == "Machine_B_Temperature Avg", "reviews show normalized, distinct property names");
            first.AcceptComplexValueCommand.Execute(firstReview);
            second.AcceptComplexValueCommand.Execute(secondReview);
            Pump();
            Check(variables.Get<int>("Machine_A_Temperature Avg") == 12 && variables.Get<int>("Machine_B_Temperature Avg") == 20, "each connection creates its own property");
            Check(VariableNameGrouping.GetGroup(firstReview.PropertyName) == "Machine_A" && VariableNameGrouping.GetDisplayName(firstReview.PropertyName) == "Temperature Avg", "generated property appears in the named group");
            var route = first.Mappings.Single(item => item.ExternalName == "Temperature_Avg");
            Check(route.PropertyName == firstReview.PropertyName && first.Status.Contains(firstReview.PropertyName), "mapping and status use the proposed property name");
            devices[0].Receive("!Temperature_Avg:13");
            Check(variables.Get<int>(firstReview.PropertyName) == 13 && variables.Get<int>(secondReview.PropertyName) == 20, "updates use the external name and affect only its connection");
            route.SendUpdates = true;
            first.ApplyMappingsCommand.Execute(null);
            variables.Set(firstReview.PropertyName, 14);
            Check(devices[0].Written.Contains("!Temperature_Avg:14"), "outgoing protocol name remains unchanged");
            devices[0].Receive("!Temperature Avg:99");
            Pump();
            var collision = first.PendingComplexValues.Single();
            first.AcceptComplexValueCommand.Execute(collision);
            Check(collision.Error.Contains("already exists") && variables.Get<int>(firstReview.PropertyName) == 14, "normalized name collisions do not overwrite existing properties");
            first.Mappings.Add(new CommunicationMappingViewModel("Shared", "Temperature Avg"));
            first.ApplyMappingsCommand.Execute(null);
            Check(first.PendingComplexValues.Count == 0, "an explicit mapping resolves a collision");
            devices[0].Receive("!Temperature Avg:15");
            Check(variables.Get<int>("Shared") == 15, "explicit mapping can resolve a colliding external name");
            devices[0].Receive("!state_data:{\"Value\":1}");
            Pump();
            var complex = first.PendingComplexValues.Single();
            first.AcceptComplexValueCommand.Execute(complex);
            Check(variables.TryGet<StructValue>("Machine_A_state data", out _) && first.Mappings.Any(item => item.ExternalName == "state_data" && item.PropertyName == "Machine_A_state data"), "complex reviews use the grouped property name");
            devices[0].Receive("!___:1");
            Check(first.Status.Contains("explicit mapping") && first.PendingComplexValues.Count == 0, "empty normalized names report a mapping error");
            var saved = manager.SaveDocumentData();
            Check(saved.GetProperty("Channels")[0].GetProperty("ConnectionName").GetString() == " Machine_A ", "connection name is serialized");
            var copy = (CommunicationManagerViewModel)manager.Copy();
            Check(copy.Channels[0].ConnectionName == first.ConnectionName && copy.Channels[1].ConnectionName == second.ConnectionName, "copy retains names");
            copy.StopRuntimeActivity();
            var old = JsonNode.Parse(saved.GetRawText())!;
            foreach (var channel in old["Channels"]!.AsArray()) channel!.AsObject().Remove("ConnectionName");
            using var oldDocument = JsonDocument.Parse(old.ToJsonString());
            var restored = new CommunicationManagerViewModel(() => new RuntimeManager(variables, registry, new FakeSerialPort()), variables, new DirectMessageHistoryStore());
            restored.LoadDocumentData(oldDocument.RootElement);
            Check(restored.Channels.All(channel => channel.ConnectionName == ""), "old settings load with blank names");
            restored.LoadDocumentData(saved);
            Check(restored.Channels[0].ConnectionName == first.ConnectionName && restored.Channels[1].ConnectionName == second.ConnectionName, "saved names restore");
            var restoredChanges = 0;
            restored.DocumentDataChanged += (_, _) => restoredChanges++;
            restored.Channels[0].ConnectionName = "Renamed";
            Check(restoredChanges == 1, "restored channels notify the document of name edits");
            restored.StopRuntimeActivity();
            first.StopCommand.Execute(null);
            Pump();
            Check(nameEditor.IsEnabled, "connection name becomes editable after disconnecting");
        }
        finally
        {
            window.Close();
            manager.StopRuntimeActivity();
        }
        CheckLegacyDiscovery();
    }

    private static void CheckLegacyDiscovery()
    {
        var variables = new VariableHandler();
        variables.Set("Existing_Name", 1);
        var device = new FakeSerialPort();
        using var runtime = new RuntimeManager(variables, new StructTypeRegistry(variables), device);
        CommunicationPropertyDiscoveredEventArgs? discovered = null;
        runtime.PropertyDiscovered += (_, args) => discovered = args;
        runtime.Start("test", 9600, []);
        device.Receive("!Existing_Name:2");
        Check(variables.Get<int>("Existing_Name") == 2 && discovered?.PropertyName == "Existing_Name", "unnamed connections retain existing discovery behavior");
        runtime.Stop();
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class FakeSerialPort : ISerialPortDevice
    {
        public event EventHandler<CommunicationMessageEventArgs>? MessageReceived;
        public event EventHandler<CommunicationMessageEventArgs>? MessageSent;
        public event EventHandler<CommunicationErrorEventArgs>? ErrorOccurred { add { } remove { } }
        public List<string> Written { get; } = [];
        public IReadOnlyList<string> GetPortNames() => ["test"];
        public void Open(string portName, int baudRate) { }
        public void Close() { }
        public void Dispose() { }
        public void WriteLine(string message) { Written.Add(message); MessageSent?.Invoke(this, new CommunicationMessageEventArgs(message)); }
        public void Receive(string message) => MessageReceived?.Invoke(this, new CommunicationMessageEventArgs(message));
    }
}
