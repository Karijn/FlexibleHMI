using CommunicationManager.Interfaces;
using CommunicationManager.UI;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using VariabeleManager;
using RuntimeManager = CommunicationManager.CommunicationManager;

internal static class MqttPersistenceChecks
{
    public static void Run()
    {
        var variables = new VariableHandler();
        var registry = new StructTypeRegistry(variables);
        CommunicationManagerViewModel Create() => new(() => new RuntimeManager(variables, registry, new FakeSerialPort()),
            variables, new DirectMessageHistoryStore(), registry);
        var manager = Create();
        var changes = 0;
        manager.DocumentDataChanged += (_, _) => changes++;
        manager.AddMqttConnectionCommand.Execute(null);
        var connection = manager.MqttConnections.Single();
        connection.Name = "Broker";
        connection.Host = "localhost";
        connection.Port = 1884;
        var beforeUsername = changes;
        connection.Username = "mqtt-user";
        Check(changes == beforeUsername + 1, "username edits mark the document changed");
        connection.Password = "test-password";
        Check(changes == beforeUsername + 1, "session password edits do not mark the document changed");
        connection.Mappings.Add(new MqttMappingViewModel { PropertyName = "Value", Topic = "sensor/a:b", Receive = true, Send = true, Format = "Json", Selector = "/values/0" });
        var beforeMappingEdit = changes;
        connection.Mappings[0].Selector = "/values/1";
        Check(changes == beforeMappingEdit + 1, "mapping selector edits mark the document changed");
        Check(changes >= 4, "MQTT settings and mappings mark the document changed");
        Check(manager.GetPropertyReferences().Any(reference => reference.PropertyName == "Value" && reference.Location.Contains("sensor/a:b")), "MQTT mappings report variable usage");
        var saved = manager.SaveDocumentData();
        Check(!saved.GetRawText().Contains("test-password", StringComparison.Ordinal), "password is not serialized");
        var restored = Create();
        restored.LoadDocumentData(saved);
        var loaded = restored.MqttConnections.Single();
        Check(loaded.Name == "Broker" && loaded.Host == "localhost" && loaded.Port == 1884, "broker settings round trip");
        Check(loaded.Username == "mqtt-user" && loaded.Password == string.Empty, "username persists but password does not");
        Check(loaded.Mappings.Single().PropertyName == "Value" && loaded.Mappings[0].Topic == "sensor/a:b" && loaded.Mappings[0].Receive && loaded.Mappings[0].Send, "MQTT mapping round trips");
        Check(loaded.Mappings[0].Format == "Json" && loaded.Mappings[0].Selector == "/values/1", "payload format and selector round trip");
        connection.Port = 0;
        restored.LoadDocumentData(manager.SaveDocumentData());
        Check(restored.MqttConnections.Single().Port == 0, "invalid draft port remains editable after reopening");
        connection.Port = 1884;
        var copy = (CommunicationManagerViewModel)manager.Copy();
        Check(copy.MqttConnections.Single().Mappings.Single().Topic == "sensor/a:b" && !copy.MqttConnections.Single().IsRunning, "copy retains settings without connecting");
        Check(copy.MqttConnections.Single().Username == "mqtt-user" && copy.MqttConnections.Single().Password == string.Empty, "copy does not retain password");
        var oldDocument = JsonSerializer.SerializeToElement(new { Channels = Array.Empty<object>(), MqttConnections = new[] { new { Name = "old", Host = "localhost", Port = 1883, Mappings = new[] { new { PropertyName = "Value", Topic = "old", Receive = true, Send = false } } } }, IsManagerExpanded = true, IsLogExpanded = true });
        restored.LoadDocumentData(oldDocument);
        Check(restored.MqttConnections.Single().Username == string.Empty && restored.MqttConnections.Single().Password == string.Empty, "older MQTT settings remain anonymous");
        Check(restored.MqttConnections.Single().Mappings.Single().Format == "Text" && restored.MqttConnections.Single().Mappings.Single().Selector == string.Empty, "older mappings default to whole-payload text");
        oldDocument = JsonSerializer.SerializeToElement(new { Channels = Array.Empty<object>(), IsManagerExpanded = true, IsLogExpanded = true });
        restored.LoadDocumentData(oldDocument);
        Check(restored.MqttConnections.Count == 0, "old documents load without MQTT settings");
        var mapping = connection.Mappings.Single();
        connection.Mappings.Remove(mapping);
        var before = changes;
        mapping.Topic = "removed";
        Check(changes == before, "removed MQTT mappings no longer notify the document");
        var view = new CommunicationManagerView { DataContext = manager };
        var window = new Window { Content = view, Width = 900, Height = 800, ShowInTaskbar = false };
        window.Show();
        try
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
            var passwordBox = Descendants(view).OfType<PasswordBox>().Single(item => ReferenceEquals(item.DataContext, connection));
            Check(passwordBox.Password == "test-password", "recreated editor restores the session password");
            passwordBox.Password = "new-password";
            Check(connection.Password == "new-password", "masked password editor updates session credentials");
            var expander = Descendants(view).OfType<Expander>().Single(item => ReferenceEquals(item.DataContext, connection) && Equals(item.Header, "Add mappings from JSON message"));
            expander.IsExpanded = true;
            frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
            connection.SampleTopic = "generated";
            connection.SampleJson = "{\"a\":1,\"b\":2}";
            var generate = Descendants(view).OfType<Button>().Single(item => ReferenceEquals(item.DataContext, connection) && Equals(item.Content, "Add JSON field mappings"));
            Check(generate.Command?.CanExecute(generate.CommandParameter) == true, "JSON generator button is bound");
            generate.Command!.Execute(generate.CommandParameter);
            Check(connection.Mappings.Select(item => item.Selector).SequenceEqual(["/a", "/b"]), "JSON generator button adds field rows");
            restored.LoadDocumentData(manager.SaveDocumentData());
            Check(restored.MqttConnections.Single().Mappings.Select(item => item.Selector).SequenceEqual(["/a", "/b"]), "generated rows persist with the document");
            var button = Descendants(view).OfType<Button>().Single(item => ReferenceEquals(item.DataContext, connection) && Equals(item.Content, "Remove connection"));
            Check(button.Command?.CanExecute(button.CommandParameter) == true, "MQTT remove button is bound to the manager command");
            button.Command!.Execute(button.CommandParameter);
            Check(manager.MqttConnections.Count == 0, "MQTT remove button removes the connection");
        }
        finally { window.Close(); }
        manager.StopRuntimeActivity();
        restored.StopRuntimeActivity();
        copy.StopRuntimeActivity();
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

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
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
