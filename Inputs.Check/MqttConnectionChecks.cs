using CommunicationManager;
using CommunicationManager.UI;
using CommunicationManager.ViewModels;
using System.Text;
using System.Windows.Threading;
using VariabeleManager;

internal static class MqttConnectionChecks
{
    public static void Run()
    {
        var variables = new VariableHandler();
        variables.Set("Temperature", 10);
        var transport = new FakeTransport();
        var log = new List<CommunicationLogEntry>();
        using var connection = new MqttConnectionViewModel(variables, new StructTypeRegistry(variables), log.Add,
            () => new MqttRuntimeClient(transport));
        connection.Mappings.Add(new MqttMappingViewModel { PropertyName = "Temperature", Topic = "sensor/temp:1", Receive = true, Send = true });
        connection.ConnectCommand.Execute(null);
        WaitFor(() => connection.Status == "Connected", "connection completes");
        Check(transport.Options is { Username: null, Password: null }, "anonymous connection sends no credentials");
        Check(transport.Subscribed.SequenceEqual(["sensor/temp:1"]), "exact topic subscribed");
        Check(transport.Published.SequenceEqual([("sensor/temp:1", "10")]), "current value sent on connect");
        transport.Receive("sensor/temp:1", "25");
        WaitFor(() => variables.Get<int>("Temperature") == 25, "incoming message updates the variable");
        Pump();
        Check(transport.Published.Count == 1, "incoming updates are not echoed");
        variables.Set("Temperature", 30);
        WaitFor(() => transport.Published.Count == 2, "outgoing variable update is published");
        Check(transport.Published.Last() == ("sensor/temp:1", "30"), "outgoing payload has expected value");
        variables.Set("Temperature", 31);
        variables.Set("Temperature", 32);
        WaitFor(() => transport.Published.Count == 4, "rapid changes are published");
        Check(transport.Published.Skip(2).SequenceEqual([("sensor/temp:1", "31"), ("sensor/temp:1", "32")]), "each publication contains its own changed value");
        Check(log.Any(item => item.Direction == "Incoming" && item.Topic == "sensor/temp:1") &&
              log.Any(item => item.Direction == "Outgoing" && item.Topic == "sensor/temp:1"), "both directions enter the log with the exact topic");
        transport.Receive("sensor/temp:1", "invalid");
        WaitFor(() => connection.Status.Contains("Unable to apply"), "invalid payload is reported");
        Check(variables.Get<int>("Temperature") == 32, "invalid payload does not change the variable");
        transport.LoseConnection();
        WaitFor(() => !connection.IsRunning && connection.Status.Contains("disconnected"), "unexpected disconnection is reflected in the editor");
        connection.Mappings[0].Topic = "bad/+";
        connection.ConnectCommand.Execute(null);
        WaitFor(() => connection.Status.Contains("Unable to connect"), "wildcard topic is rejected");

        var authenticatedTransport = new FakeTransport();
        using var authenticated = new MqttConnectionViewModel(variables, new StructTypeRegistry(variables), log.Add,
            () => new MqttRuntimeClient(authenticatedTransport));
        authenticated.Password = "test-password";
        authenticated.ConnectCommand.Execute(null);
        WaitFor(() => authenticated.Status.Contains("Enter a username"), "password without username is rejected");
        Check(!authenticatedTransport.ConnectStarted, "invalid credentials do not open a connection");
        authenticated.Username = " user ";
        authenticated.ConnectCommand.Execute(null);
        WaitFor(() => authenticated.Status == "Connected", "authenticated connection completes");
        Check(authenticatedTransport.Options is { Username: " user ", Password: "test-password" }, "username and password are passed without trimming");
        authenticated.StopRuntimeActivity();
        Check(authenticated.Password == "test-password", "password remains available for reconnecting in this session");
        authenticated.Dispose();
        Check(authenticated.Password == string.Empty, "disposing clears the session password");

        var rejectedTransport = new FakeTransport { RejectConnect = true };
        using var rejected = new MqttConnectionViewModel(variables, new StructTypeRegistry(variables), log.Add,
            () => new MqttRuntimeClient(rejectedTransport)) { Username = "username-only" };
        rejected.ConnectCommand.Execute(null);
        WaitFor(() => rejected.Status.Contains("authentication rejected"), "broker rejection is shown");
        Check(!rejected.IsRunning && rejectedTransport.Options is { Username: "username-only", Password: null }, "username-only authentication is sent and rejection leaves the connection stopped");

        var pendingTransport = new FakeTransport { BlockConnect = true };
        using var pending = new MqttConnectionViewModel(variables, new StructTypeRegistry(variables), log.Add,
            () => new MqttRuntimeClient(pendingTransport));
        pending.ConnectCommand.Execute(null);
        WaitFor(() => pendingTransport.ConnectStarted, "connection starts asynchronously");
        pending.StopRuntimeActivity();
        WaitFor(() => pendingTransport.Disposed, "stopping cancels and disposes an in-flight connection");
        Check(!pending.IsRunning && pending.Status == "Disconnected", "a cancelled connection cannot reopen after shutdown");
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

    private sealed class FakeTransport : IMqttTransport
    {
        public bool IsConnected { get; private set; }
        public bool BlockConnect { get; init; }
        public bool RejectConnect { get; init; }
        public bool ConnectStarted { get; private set; }
        public bool Disposed { get; private set; }
        public MqttConnectionOptions? Options { get; private set; }
        public List<string> Subscribed { get; } = [];
        public List<(string Topic, string Payload)> Published { get; } = [];
        public event EventHandler<MqttTransportMessageEventArgs>? MessageReceived;
        public event EventHandler<MqttTransportDisconnectedEventArgs>? Disconnected;
        public Task ConnectAsync(MqttConnectionOptions options, CancellationToken token)
        {
            ConnectStarted = true;
            Options = options;
            if (BlockConnect) return Task.Delay(Timeout.Infinite, token);
            if (RejectConnect) throw new InvalidOperationException("authentication rejected");
            IsConnected = true;
            return Task.CompletedTask;
        }
        public Task DisconnectAsync(CancellationToken token) { IsConnected = false; return Task.CompletedTask; }
        public Task SubscribeAsync(string topic, CancellationToken token) { Subscribed.Add(topic); return Task.CompletedTask; }
        public Task UnsubscribeAsync(string topic, CancellationToken token) => Task.CompletedTask;
        public Task PublishAsync(string topic, byte[] payload, CancellationToken token) { Published.Add((topic, Encoding.UTF8.GetString(payload))); return Task.CompletedTask; }
        public void Receive(string topic, string payload) => MessageReceived?.Invoke(this, new(topic, Encoding.UTF8.GetBytes(payload)));
        public void LoseConnection() { IsConnected = false; Disconnected?.Invoke(this, new(true, reason: "connection lost")); }
        public void Dispose() { IsConnected = false; Disposed = true; }
    }
}
