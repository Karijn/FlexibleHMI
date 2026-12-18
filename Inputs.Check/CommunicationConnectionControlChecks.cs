using CommunicationManager.Interfaces;
using CommunicationManager.UI;
using Controls.UI;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using VariabeleManager;
using VariabeleManager.Interfaces;
using RuntimeManager = CommunicationManager.CommunicationManager;

internal static class CommunicationConnectionControlChecks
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
        var channel = manager.Channels[0];
        channel.PortName = "test";
        variables.Set("Connect", true);
        var changes = 0;
        manager.DocumentDataChanged += (_, _) => changes++;
        channel.ConnectionControlPropertyName = "Connect";
        Check(!channel.IsRunning && devices[0].Opens == 0 && changes == 1, "detached binding is persisted without opening a port");
        Check(manager.GetPropertyReferences().Any(reference => reference.PropertyName == "Connect" && reference.Location.Contains("connection control")), "connection source appears in property usages");
        var saved = manager.SaveDocumentData();
        var copy = (CommunicationManagerViewModel)manager.Copy();
        Check(copy.Channels[0].ConnectionControlPropertyName == "Connect" && !copy.Channels[0].IsRunning && devices[1].Opens == 0, "copy retains the binding without connecting");
        copy.StopRuntimeActivity();
        var window = new Window { Content = new CommunicationManagerView { DataContext = manager }, Width = 900, Height = 700, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var selector = Descendants(window).OfType<PropertyValueSelector>().Single(item => ReferenceEquals(item.DataContext, channel) && item.GetBindingExpression(PropertyValueSelector.PropertyNameProperty)?.ParentBinding.Path.Path == "ConnectionControlPropertyName");
            var direct = Descendants(window).OfType<CheckBox>().Single(item => ReferenceEquals(item.DataContext, channel) && item.GetBindingExpression(CheckBox.IsCheckedProperty)?.ParentBinding.Path.Path == "DirectConnected");
            Check(selector.Kind == VariabeleValueKind.Boolean && selector.PropertyName == "Connect" && direct.Visibility == Visibility.Collapsed, "Boolean control selector hides direct control when bound");
            Check(!Descendants(window).OfType<Button>().Any(item => ReferenceEquals(item.DataContext, channel) && item.Content is string text && text is "Connect" or "Disconnect"), "serial connect and disconnect buttons are absent");
            manager.OnDocumentItemReattached();
            Check(channel.IsRunning && devices[0].Opens == 1 && !channel.StopCommand.CanExecute(null), "attach applies true and disables manual controls");
            Task.Run(() => variables.Set("Connect", false)).GetAwaiter().GetResult();
            Pump();
            Check(!channel.IsRunning && devices[0].Closes > 0 && !channel.StartCommand.CanExecute(null), "worker-thread false disconnects");
            variables.Set("Connect", true);
            Pump();
            Check(channel.IsRunning && devices[0].Opens == 2, "true reconnects");
            Check(changes == 1, "live connection changes do not mark the binding configuration dirty");
            variables.Remove("Connect");
            Pump();
            Check(!channel.IsRunning && channel.ConnectionControlStatus.Contains("unavailable"), "removing the source stops and reports the error");
            variables.Set("Connect", 1);
            Pump();
            Check(!channel.IsRunning && channel.ConnectionControlStatus.Contains("not Boolean"), "wrong source type is reported");
            variables.Set("Connect", true);
            Pump();
            Check(channel.IsRunning && channel.ConnectionControlStatus == "", "a restored Boolean resumes control");
            variables.Set("Device", new StructValue("DeviceType", new Dictionary<string, object?> { ["Enabled"] = false }));
            channel.ConnectionControlPropertyName = "Device.Enabled";
            Check(!channel.IsRunning && manager.GetPropertyReferences().Any(reference => reference.PropertyName == "Device.Enabled" && reference.RootPropertyName == "Device"), "struct Boolean controls the connection and references its root");
            Check(variables.TrySetStructField("Device", "Enabled", true), "struct field can be updated");
            Pump();
            Check(channel.IsRunning, "struct field changes connect");
            channel.ConnectionControlPropertyName = "";
            Pump();
            Check(channel.IsRunning && direct.Visibility == Visibility.Visible && direct.IsChecked == true, "direct checkbox retains the existing connection");
            Toggle(direct);
            Pump();
            Check(!channel.IsRunning && direct.IsChecked == false, "direct checkbox disconnects");
            devices[0].FailOpen = true;
            Toggle(direct);
            Pump();
            Check(!channel.IsRunning && direct.IsChecked == false && channel.Status.Contains("Unable to connect"), "failed direct connection resets the checkbox and reports the error");
            devices[0].FailOpen = false;
            Toggle(direct);
            Pump();
            Check(channel.IsRunning && direct.IsChecked == true, "direct checkbox reconnects");
            Toggle(direct);
            Pump();
            devices[0].FailOpen = true;
            channel.ConnectionControlPropertyName = "Connect";
            Check(!channel.IsRunning && channel.Status.Contains("Unable to connect"), "connection failures remain visible");
            devices[0].FailOpen = false;
            variables.Set("Connect", false);
            Pump();
            variables.Set("Connect", true);
            Pump();
            Check(channel.IsRunning, "a later transition retries after an open failure");
            manager.AddChannelCommand.Execute(null);
            var other = manager.Channels[1];
            other.PortName = "other";
            variables.Set("OtherConnect", false);
            other.ConnectionControlPropertyName = "OtherConnect";
            variables.Set("OtherConnect", true);
            Pump();
            Check(other.IsRunning && channel.IsRunning, "each connection independently follows its Boolean source");
            channel.Mappings.Add(new CommunicationMappingViewModel("Connect", "switch"));
            channel.ApplyMappingsCommand.Execute(null);
            devices[0].Receive("!switch:0");
            Pump();
            Check(!channel.IsRunning && other.IsRunning && !variables.Get<bool>("Connect"), "an incoming control value disconnects only its connection");
            variables.Set("Connect", true);
            Pump();
            Check(channel.IsRunning, "connection can restart after an incoming control update");
            variables.Set("Connect", false);
            manager.OnDocumentItemDetached();
            variables.Set("Connect", true);
            Pump();
            Check(!channel.IsRunning, "detachment invalidates queued changes and prevents reconnection");
            manager.OnDocumentItemReattached();
            Check(channel.IsRunning, "reattachment applies the current value");
            manager.StopRuntimeActivity();
            manager.OnDocumentItemReattached();
            Check(channel.IsRunning, "a stopped manager can reattach after a failed document replacement");
            manager.OnDocumentItemDetached();
            manager.LoadDocumentData(saved);
            Check(manager.Channels[0].ConnectionControlPropertyName == "Connect" && !manager.Channels[0].IsRunning, "restoring settings remains inactive before attachment");
            manager.OnDocumentItemReattached();
            Check(manager.Channels[0].IsRunning, "restored settings connect on attachment");
            manager.OnDocumentItemDetached();
            var old = JsonNode.Parse(saved.GetRawText())!;
            old["Channels"]![0]!.AsObject().Remove("ConnectionControlPropertyName");
            using var oldDocument = JsonDocument.Parse(old.ToJsonString());
            manager.LoadDocumentData(oldDocument.RootElement);
            Check(manager.Channels[0].ConnectionControlPropertyName == "" && manager.Channels[0].StartCommand.CanExecute(null), "legacy documents retain manual control");
        }
        finally
        {
            window.Close();
            manager.StopRuntimeActivity();
        }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    private static void Toggle(CheckBox checkbox) =>
        ((IToggleProvider)new CheckBoxAutomationPeer(checkbox).GetPattern(PatternInterface.Toggle)!).Toggle();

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
        public event EventHandler<CommunicationMessageEventArgs>? MessageSent { add { } remove { } }
        public event EventHandler<CommunicationErrorEventArgs>? ErrorOccurred { add { } remove { } }
        public int Opens { get; private set; }
        public int Closes { get; private set; }
        public bool FailOpen { get; set; }
        public IReadOnlyList<string> GetPortNames() => ["test"];
        public void Open(string portName, int baudRate) { Opens++; if (FailOpen) throw new IOException("Port unavailable"); }
        public void Close() => Closes++;
        public void Dispose() { }
        public void WriteLine(string message) { }
        public void Receive(string message) => MessageReceived?.Invoke(this, new CommunicationMessageEventArgs(message));
    }
}
