using CommunicationManager;
using CommunicationManager.Interfaces;
using VariabeleManager;
using SerialManager = CommunicationManager.CommunicationManager;

internal static class ManualCommunicationPortableChecks
{
    public static void Run()
    {
        var variables = new VariableHandler();
        variables.Set("speed", 2);
        variables.Set("name", "old");
        var routes = SerialMappingText.Parse("  rpm = speed\r\n\n label=name ", true, variables);
        Check(routes.Count == 2 && routes[0] == new CommunicationPropertyRoute("rpm", "speed", true) && routes[1].ExternalName == "label", "mapping syntax and ordering");
        foreach (var text in new[] { "rpm", "=speed", "rpm= ", "rpm=missing" })
        {
            try { SerialMappingText.Parse(text, false, variables); throw new Exception("invalid mapping accepted"); }
            catch (InvalidDataException) { }
        }
        var serial = new FakeSerial();
        using var manager = new SerialManager(variables, new StructTypeRegistry(variables), serial);
        manager.Start("test", 115200, routes);
        Check(serial.Messages.SequenceEqual(["!rpm:2", "!label:old"]), "serial sends initial values");
        variables.Set("speed", 4);
        Check(serial.Messages.Last() == "!rpm:4", "serial sends changed variable");
        int before = serial.Messages.Count;
        serial.Receive("!rpm:11");
        Check(variables.Get<int>("speed") == 11 && serial.Messages.Count == before, "serial receives without echoing");
        string? error = null;
        manager.ErrorOccurred += (_, e) => error = e.Message;
        serial.Receive("!rpm:bad");
        Check(variables.Get<int>("speed") == 11 && error is not null, "invalid input is reported and leaves value unchanged");
        manager.Stop();
        variables.Set("speed", 13);
        Check(serial.Messages.Count == before && !manager.IsRunning, "stopped session does not send updates");
    }

    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private sealed class FakeSerial : ISerialPortDevice
    {
        public event EventHandler<CommunicationMessageEventArgs>? MessageReceived;
        public event EventHandler<CommunicationMessageEventArgs>? MessageSent;
        public event EventHandler<CommunicationErrorEventArgs>? ErrorOccurred { add { } remove { } }
        public List<string> Messages { get; } = [];
        public IReadOnlyList<string> GetPortNames() => ["test"];
        public void Open(string portName, int baudRate) { }
        public void Close() { }
        public void Dispose() { }
        public void WriteLine(string message) { Messages.Add(message); MessageSent?.Invoke(this, new CommunicationMessageEventArgs(message)); }
        public void Receive(string message) => MessageReceived?.Invoke(this, new CommunicationMessageEventArgs(message));
    }
}
