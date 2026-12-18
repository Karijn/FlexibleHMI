using CommunicationManager;
using CommunicationManager.Interfaces;
using CommunicationManager.UI;
using Controls.UI;
using System.Text;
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

internal static class MqttConnectionControlChecks
{
    public static void Run()
    {
        var variables = new VariableHandler();
        var registry = new StructTypeRegistry(variables);
        var manager = new CommunicationManagerViewModel(() => new RuntimeManager(variables, registry, new FakeSerialPort()), variables, new DirectMessageHistoryStore(), registry);
        manager.AddMqttConnectionCommand.Execute(null);
        var connection = manager.MqttConnections.Single();
        variables.Set("Connect", true);
        var changes = 0;
        manager.DocumentDataChanged += (_, _) => changes++;
        connection.ConnectionControlPropertyName = "Connect";
        Check(changes == 1 && !connection.IsRunning, "detached binding is saved without connecting");
        Check(manager.GetPropertyReferences().Any(item => item.PropertyName == "Connect" && item.Location.Contains("MQTT") && item.Location.Contains("connection control")), "control variable appears in usages");
        var saved = manager.SaveDocumentData();
        var copy = (CommunicationManagerViewModel)manager.Copy();
        Check(copy.MqttConnections.Single().ConnectionControlPropertyName == "Connect" && !copy.MqttConnections.Single().IsRunning, "copy retains binding but does not connect");
        copy.StopRuntimeActivity();
        manager.OnDocumentItemDetached();
        manager.LoadDocumentData(saved);
        Check(manager.MqttConnections.Single().ConnectionControlPropertyName == "Connect" && !manager.MqttConnections.Single().IsRunning, "restored binding remains inactive");
        var old = JsonNode.Parse(saved.GetRawText())!;
        old["MqttConnections"]![0]!.AsObject().Remove("ConnectionControlPropertyName");
        using (var document = JsonDocument.Parse(old.ToJsonString()))
        {
            var legacy = (CommunicationManagerViewModel)manager.Copy();
            legacy.LoadDocumentData(document.RootElement);
            Check(legacy.MqttConnections.Single().ConnectionControlPropertyName == "" && legacy.MqttConnections.Single().ConnectCommand.CanExecute(null), "old settings preserve manual control");
            legacy.StopRuntimeActivity();
        }
        variables.Set("Connect", false);
        manager.OnDocumentItemReattached();
        manager.LoadDocumentData(saved);
        Check(!manager.MqttConnections.Single().IsRunning, "loading into an attached manager applies false");
        variables.Remove("Connect");
        WaitFor(() => manager.MqttConnections.Single().ConnectionControlStatus.Contains("unavailable"), "loaded binding observes later changes while attached");
        manager.OnDocumentItemDetached();
        variables.Set("Connect", true);
        manager.RemoveMqttConnectionCommand.Execute(manager.MqttConnections.Single());

        var transports = new List<FakeTransport>();
        using var controlled = new MqttConnectionViewModel(variables, registry, _ => { }, () =>
        {
            var transport = new FakeTransport();
            transports.Add(transport);
            return new MqttRuntimeClient(transport);
        });
        manager.MqttConnections.Add(controlled);
        controlled.ConnectionControlPropertyName = "Connect";
        controlled.Mappings.Add(new MqttMappingViewModel { Topic = "switch", PropertyName = "Connect" });
        var view = new CommunicationManagerView { DataContext = manager };
        var window = new Window { Content = view, Width = 900, Height = 750, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var selector = Descendants(view).OfType<PropertyValueSelector>().Single(item => ReferenceEquals(item.DataContext, controlled) && item.GetBindingExpression(PropertyValueSelector.PropertyNameProperty)?.ParentBinding.Path.Path == "ConnectionControlPropertyName");
            var direct = Descendants(view).OfType<CheckBox>().Single(item => ReferenceEquals(item.DataContext, controlled) && item.GetBindingExpression(CheckBox.IsCheckedProperty)?.ParentBinding.Path.Path == "DirectConnected");
            Check(selector.Kind == VariabeleValueKind.Boolean && selector.PropertyName == "Connect" && direct.Visibility == Visibility.Collapsed, "MQTT selector hides direct control when bound");
            Check(!Descendants(view).OfType<Button>().Any(item => ReferenceEquals(item.DataContext, controlled) && item.Content is string text && text is "Connect" or "Disconnect"), "MQTT connect and disconnect buttons are absent");
            manager.OnDocumentItemReattached();
            WaitFor(() => controlled.IsRunning, "attachment applies true");
            Check(!controlled.ConnectCommand.CanExecute(null) && !controlled.DisconnectCommand.CanExecute(null), "manual controls disabled while bound");
            transports.Last().Receive("switch", "false");
            WaitFor(() => !controlled.IsRunning && !variables.Get<bool>("Connect"), "incoming message can disconnect its own connection");
            variables.Set("Connect", true);
            WaitFor(() => controlled.IsRunning && transports.Count == 2, "true reconnects");
            transports.Last().LoseConnection();
            WaitFor(() => !controlled.IsRunning && controlled.Status.Contains("disconnected"), "unexpected disconnect is reported");
            var afterDisconnect = transports.Count;
            Pump();
            Check(transports.Count == afterDisconnect, "unexpected disconnect does not retry automatically");
            variables.Set("Connect", false);
            Pump();
            variables.Set("Connect", true);
            WaitFor(() => controlled.IsRunning && transports.Count == afterDisconnect + 1, "toggle reconnects after unexpected disconnect");
            variables.Remove("Connect");
            WaitFor(() => !controlled.IsRunning && controlled.ConnectionControlStatus.Contains("unavailable"), "missing source disconnects with error");
            variables.Set("Connect", 1);
            WaitFor(() => controlled.ConnectionControlStatus.Contains("not Boolean"), "wrong type remains reported");
            variables.Set("Connect", true);
            WaitFor(() => controlled.IsRunning, "restored Boolean reconnects");
            variables.Set("Device", new StructValue("DeviceType", new Dictionary<string, object?> { ["Enabled"] = false }));
            controlled.ConnectionControlPropertyName = "Device.Enabled";
            WaitFor(() => !controlled.IsRunning, "Boolean struct field controls disconnect");
            Check(manager.GetPropertyReferences().Any(item => item.PropertyName == "Device.Enabled" && item.RootPropertyName == "Device"), "struct field reference includes root");
            Check(variables.TrySetStructField("Device", "Enabled", true), "struct Boolean can be updated");
            WaitFor(() => controlled.IsRunning, "struct field controls connection");
            controlled.ConnectionControlPropertyName = "";
            WaitFor(() => direct.Visibility == Visibility.Visible && direct.IsChecked == true, "direct checkbox retains the existing connection");
            Toggle(direct);
            WaitFor(() => !controlled.IsRunning && direct.IsChecked == false, "direct checkbox disconnects");
            Toggle(direct);
            WaitFor(() => controlled.IsRunning && direct.IsChecked == true, "direct checkbox reconnects");
            transports.Last().LoseConnection();
            WaitFor(() => !controlled.IsRunning && direct.IsChecked == false, "unexpected disconnect clears the checkbox");
            Toggle(direct);
            WaitFor(() => controlled.IsRunning && direct.IsChecked == true, "direct checkbox reconnects after disconnect");
            controlled.ConnectionControlPropertyName = "Connect";
            variables.Set("Connect", false);
            manager.OnDocumentItemDetached();
            variables.Set("Connect", true);
            Pump();
            Check(!controlled.IsRunning, "detachment invalidates queued changes");
            manager.OnDocumentItemReattached();
            WaitFor(() => controlled.IsRunning, "reattachment applies current value");
        }
        finally { window.Close(); manager.StopRuntimeActivity(); }
        manager.MqttConnections.Remove(controlled);

        var attempts = new List<FakeTransport>();
        using var pending = new MqttConnectionViewModel(variables, registry, _ => { }, () =>
        {
            var transport = new FakeTransport { BlockConnect = attempts.Count == 0, RejectConnect = attempts.Count == 2 };
            attempts.Add(transport);
            return new MqttRuntimeClient(transport);
        });
        manager.MqttConnections.Add(pending);
        pending.ConnectionControlPropertyName = "Connect";
        manager.OnDocumentItemReattached();
        WaitFor(() => attempts.Count == 1 && attempts[0].Started, "controlled connection can remain in flight");
        pending.ConnectionControlPropertyName = "";
        Check(pending.DirectConnected && pending.DisconnectCommand.CanExecute(null), "switching to direct mode retains a pending connection");
        pending.ConnectionControlPropertyName = "Connect";
        variables.Set("Connect", false);
        WaitFor(() => pending.CanConfigure, "false cancels an in-flight connection");
        Check(!attempts[0].Disposed, "old transport remains in flight while cancellation completes");
        variables.Set("Connect", true);
        WaitFor(() => attempts.Count == 2 && pending.IsRunning, "true reconnects before the cancelled operation finishes");
        attempts[0].ReleaseConnect();
        WaitFor(() => attempts[0].Disposed, "cancelled transport is disposed after it completes");
        Check(pending.IsRunning && pending.Status == "Connected", "stale completion does not disrupt the new connection");
        variables.Set("Connect", false);
        WaitFor(() => !pending.IsRunning, "false disconnects before failure test");
        variables.Set("Connect", true);
        WaitFor(() => pending.Status.Contains("authentication rejected"), "connection failure is reported");
        Pump();
        Check(attempts.Count == 3 && !pending.IsRunning, "failed connection does not retry automatically");
        variables.Set("Connect", false);
        Pump();
        variables.Set("Connect", true);
        WaitFor(() => attempts.Count == 4 && pending.IsRunning, "toggle retries a failed connection");
        pending.ConnectionControlPropertyName = "";
        pending.DisconnectCommand.Execute(null);
        manager.StopRuntimeActivity();
        manager.MqttConnections.Remove(pending);

        var subscribingTransport = new FakeTransport { BlockSubscribe = true };
        variables.Set("Value", 1);
        using var subscribing = new MqttConnectionViewModel(variables, registry, _ => { }, () => new MqttRuntimeClient(subscribingTransport));
        subscribing.Mappings.Add(new MqttMappingViewModel { Topic = "value", PropertyName = "Value" });
        subscribing.ConnectCommand.Execute(null);
        WaitFor(() => subscribingTransport.SubscribeStarted, "subscription can remain in flight");
        Check(!subscribing.IsRunning, "connection remains busy until subscriptions complete");
        subscribingTransport.Receive("value", "7");
        WaitFor(() => variables.Get<int>("Value") == 7, "messages received during setup are applied");
        subscribingTransport.ReleaseSubscribe();
        WaitFor(() => subscribing.IsRunning, "connection completes after subscription");
        subscribing.StopRuntimeActivity();

        var manualAttempts = new List<FakeTransport>();
        using var manual = new MqttConnectionViewModel(variables, registry, _ => { }, () =>
        {
            var transport = new FakeTransport { BlockConnect = manualAttempts.Count == 0, RejectConnect = manualAttempts.Count == 2 };
            manualAttempts.Add(transport);
            return new MqttRuntimeClient(transport);
        });
        var manualView = new MqttConnectionView { DataContext = manual };
        var manualWindow = new Window { Content = manualView, Width = 900, Height = 750, ShowInTaskbar = false };
        manualWindow.Show();
        try
        {
            Pump();
            var direct = Descendants(manualView).OfType<CheckBox>().Single(item => item.GetBindingExpression(CheckBox.IsCheckedProperty)?.ParentBinding.Path.Path == "DirectConnected");
            Check(direct.IsChecked == false && direct.Visibility == Visibility.Visible, "manual checkbox initially shows disconnected");
            Toggle(direct);
            WaitFor(() => manualAttempts.Count == 1 && manualAttempts[0].Started && direct.IsChecked == true, "manual checkbox remains checked while connection is in flight");
            Toggle(direct);
            WaitFor(() => !manual.DirectConnected && direct.IsChecked == false, "manual checkbox cancels an in-flight connection");
            Toggle(direct);
            WaitFor(() => manualAttempts.Count == 2 && manual.IsRunning && direct.IsChecked == true, "manual retry starts without waiting for the old operation");
            manualAttempts[0].ReleaseConnect();
            WaitFor(() => manualAttempts[0].Disposed, "cancelled manual transport is disposed");
            Check(manual.IsRunning && manual.Status == "Connected", "stale manual completion preserves the current connection");
            Toggle(direct);
            WaitFor(() => !manual.IsRunning && direct.IsChecked == false, "manual checkbox disconnects");
            Toggle(direct);
            WaitFor(() => manual.Status.Contains("authentication rejected") && direct.IsChecked == false, "broker rejection clears checkbox and reports the error");
            Toggle(direct);
            WaitFor(() => manualAttempts.Count == 4 && manual.IsRunning && direct.IsChecked == true, "direct checkbox retries after broker rejection");
            Toggle(direct);
            WaitFor(() => !manual.IsRunning && direct.IsChecked == false, "manual checkbox disconnects after retry");
            manual.Host = "";
            Toggle(direct);
            WaitFor(() => manual.Status.Contains("Enter a broker host") && direct.IsChecked == false, "invalid direct connection clears checkbox and reports the error");
        }
        finally { manualWindow.Close(); }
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
    private static void WaitFor(Func<bool> condition, string message)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
            timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }
        Check(condition(), message);
    }
    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private sealed class FakeTransport : IMqttTransport
    {
        public bool IsConnected { get; private set; }
        private readonly TaskCompletionSource _releaseConnect = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _releaseSubscribe = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool BlockConnect { get; init; }
        public bool BlockSubscribe { get; init; }
        public bool RejectConnect { get; init; }
        public bool Started { get; private set; }
        public bool SubscribeStarted { get; private set; }
        public bool Disposed { get; private set; }
        public event EventHandler<MqttTransportMessageEventArgs>? MessageReceived;
        public event EventHandler<MqttTransportDisconnectedEventArgs>? Disconnected;
        public async Task ConnectAsync(MqttConnectionOptions options, CancellationToken token)
        {
            Started = true;
            if (BlockConnect) await _releaseConnect.Task.ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (RejectConnect) throw new InvalidOperationException("authentication rejected");
            IsConnected = true;
        }
        public Task DisconnectAsync(CancellationToken token) { IsConnected = false; return Task.CompletedTask; }
        public Task SubscribeAsync(string topic, CancellationToken token)
        {
            SubscribeStarted = true;
            return BlockSubscribe ? _releaseSubscribe.Task.WaitAsync(token) : Task.CompletedTask;
        }
        public Task UnsubscribeAsync(string topic, CancellationToken token) => Task.CompletedTask;
        public Task PublishAsync(string topic, byte[] payload, CancellationToken token) => Task.CompletedTask;
        public void Receive(string topic, string payload) => MessageReceived?.Invoke(this, new(topic, Encoding.UTF8.GetBytes(payload)));
        public void LoseConnection() { IsConnected = false; Disconnected?.Invoke(this, new(true, reason: "connection lost")); }
        public void ReleaseConnect() => _releaseConnect.TrySetResult();
        public void ReleaseSubscribe() => _releaseSubscribe.TrySetResult();
        public void Dispose() { Disposed = true; IsConnected = false; }
    }
    private sealed class FakeSerialPort : ISerialPortDevice
    {
        public event EventHandler<CommunicationMessageEventArgs>? MessageReceived { add { } remove { } }
        public event EventHandler<CommunicationMessageEventArgs>? MessageSent { add { } remove { } }
        public event EventHandler<CommunicationErrorEventArgs>? ErrorOccurred { add { } remove { } }
        public IReadOnlyList<string> GetPortNames() => [];
        public void Open(string portName, int baudRate) { }
        public void Close() { }
        public void Dispose() { }
        public void WriteLine(string message) { }
    }
}
