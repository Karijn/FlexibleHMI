using CommunicationManager;
using CommunicationManager.UI;
using System.Text;
using System.Text.Json;
using System.Windows.Threading;
using VariabeleManager;
using VariabeleManager.Interfaces;

internal static class MqttPayloadMappingChecks
{
    public static void Run()
    {
        var variables = new VariableHandler();
        variables.Set("Temperature", 20);
        variables.Set("Label", "old");
        var transport = new FakeTransport();
        using var connection = new MqttConnectionViewModel(variables, new StructTypeRegistry(variables), _ => { },
            () => new MqttRuntimeClient(transport));
        connection.Mappings.Add(new MqttMappingViewModel { Topic = "sensor/json", PropertyName = "Temperature", Format = "Json", Selector = "/values/0", Send = true });
        connection.Mappings.Add(new MqttMappingViewModel { Topic = "sensor/json", PropertyName = "Label", Format = "Json", Selector = "/label", Send = true });
        connection.Mappings.Add(new MqttMappingViewModel { Topic = "sensor/csv", PropertyName = "Temperature", Format = "Delimited", Selector = "0", Send = true });
        connection.Mappings.Add(new MqttMappingViewModel { Topic = "sensor/csv", PropertyName = "Label", Format = "Delimited", Selector = "1", Send = true });
        connection.Mappings.Add(new MqttMappingViewModel { Topic = "sensor/named", PropertyName = "Temperature", Format = "Named", Selector = "temperature", Send = true });
        connection.Mappings.Add(new MqttMappingViewModel { Topic = "sensor/named", PropertyName = "Label", Format = "Named", Selector = "label", Send = true });
        connection.ConnectCommand.Execute(null);
        WaitFor(() => transport.Published.Count == 3, "one initial payload per topic");
        Check(transport.Subscribed.Count == 3, "each topic is subscribed once");
        CheckJson(transport.Published.Single(p => p.Topic == "sensor/json").Payload, 20, "old");
        Check(transport.Published.Single(p => p.Topic == "sensor/csv").Payload == "20,old", "initial delimited output");
        Check(transport.Published.Single(p => p.Topic == "sensor/named").Payload == "temperature=20&label=old", "initial named output");
        transport.Receive("sensor/json", "{\"values\":[31],\"label\":\"new\"}");
        WaitFor(() => variables.Get<int>("Temperature") == 31 && variables.Get<string>("Label") == "new", "JSON updates both variables");
        Pump();
        Check(transport.Published.Count == 3, "incoming payload does not echo mapped variables");
        transport.Receive("sensor/csv", "32,\"hello, world\"");
        WaitFor(() => variables.Get<int>("Temperature") == 32 && variables.Get<string>("Label") == "hello, world", "CSV quoted parameters update variables");
        transport.Receive("sensor/named", "temperature=33&label=hello%20world");
        WaitFor(() => variables.Get<int>("Temperature") == 33 && variables.Get<string>("Label") == "hello world", "named parameters update variables");
        transport.Receive("sensor/json", "{\"values\":[\"bad\"],\"label\":\"changed\"}");
        WaitFor(() => connection.Status.Contains("Unable to apply"), "invalid mapping is reported");
        Check(variables.Get<int>("Temperature") == 33 && variables.Get<string>("Label") == "hello world", "invalid payload does not partially update variables");
        variables.Set("Label", "new,value");
        WaitFor(() => transport.Published.Count == 6, "variable change publishes one combined payload per topic");
        CheckJson(transport.Published.Last(p => p.Topic == "sensor/json").Payload, 33, "new,value");
        Check(transport.Published.Last(p => p.Topic == "sensor/csv").Payload == "33,\"new,value\"", "CSV output escapes delimiters");
        Check(transport.Published.Last(p => p.Topic == "sensor/named").Payload == "temperature=33&label=new%2Cvalue", "named output escapes delimiters");
        CheckPayloadFormats();
        CheckSampleMappings();
        var invalidTransport = new FakeTransport();
        using var invalid = new MqttConnectionViewModel(variables, new StructTypeRegistry(variables), _ => { }, () => new MqttRuntimeClient(invalidTransport));
        invalid.Mappings.Add(new MqttMappingViewModel { Topic = "conflict", PropertyName = "Temperature", Format = "Json", Selector = "/a" });
        invalid.Mappings.Add(new MqttMappingViewModel { Topic = "conflict", PropertyName = "Label", Format = "Json", Selector = "/a/b" });
        invalid.ConnectCommand.Execute(null);
        WaitFor(() => invalid.Status.Contains("Unable to connect"), "overlapping pointers fail before connecting");
        Check(!invalidTransport.IsConnected && invalid.Status.Contains("overlapping"), "mapping error is surfaced and no connection opens");
    }

    private static void CheckSampleMappings()
    {
        var variables = new VariableHandler();
        variables.Set("Temperature", 0);
        variables.Set("Label", "");
        var transport = new FakeTransport();
        using var connection = new MqttConnectionViewModel(variables, new StructTypeRegistry(variables), _ => { }, () => new MqttRuntimeClient(transport));
        connection.ConnectCommand.Execute(null);
        WaitFor(() => connection.IsRunning && connection.Status == "Connected", "monitor connection starts without mappings");
        connection.MonitorTopic = "new/topic";
        connection.MonitorTopicCommand.Execute(null);
        WaitFor(() => transport.Subscribed.Contains("new/topic"), "unmapped topic is monitored");
        var payload = "{\"sensor\":{\"Temperature\":25,\"Label\":\"A\"},\"values\":[1,null,3],\"a/b~c\":true}";
        transport.Receive("new/topic", payload);
        WaitFor(() => connection.ReceivedSamples.Count == 1, "unmapped message is available as sample");
        connection.SelectedSample = connection.ReceivedSamples.Single();
        Check(connection.SampleTopic == "new/topic" && connection.SampleJson == payload, "selecting received message loads topic and payload");
        connection.AddJsonMappingsCommand.Execute(null);
        Check(connection.Mappings.Count == 0 && connection.Status.Contains("Disconnect"), "generation is rejected while connected");
        connection.StopRuntimeActivity();
        connection.AddJsonMappingsCommand.Execute(null);
        Check(connection.Mappings.Count == 5 && connection.Status.Contains("1 null"), "nested fields and array values create rows while nulls are reported");
        Check(connection.Mappings.Single(m => m.Selector == "/sensor/Temperature").PropertyName == "Temperature" &&
              connection.Mappings.Single(m => m.Selector == "/sensor/Label").PropertyName == "Label", "matching compatible variable names are selected");
        Check(connection.Mappings.Any(m => m.Selector == "/values/0" && m.PropertyName == "") &&
              connection.Mappings.Any(m => m.Selector == "/values/2") &&
              connection.Mappings.Any(m => m.Selector == "/a~1b~0c"), "array indexes and escaped JSON names use correct pointers");
        Check(connection.Mappings.All(m => m.Topic == "new/topic" && m.Format == "Json" && m.Receive && !m.Send), "generated mappings default to receive");
        connection.AddJsonMappingsCommand.Execute(null);
        Check(connection.Mappings.Count == 5 && connection.Status.Contains("5 overlapping"), "repeat generation skips existing mappings");
        connection.SampleJson = "{\"duplicate\":1,\"duplicate\":2}";
        connection.AddJsonMappingsCommand.Execute(null);
        Check(connection.Mappings.Count == 5 && connection.Status.Contains("Duplicate"), "duplicate object properties fail without adding rows");
        connection.SampleJson = "{invalid}";
        connection.AddJsonMappingsCommand.Execute(null);
        Check(connection.Mappings.Count == 5 && connection.Status.Contains("Unable to add"), "invalid JSON does not change mappings");
        connection.SampleTopic = "invalid/+";
        connection.AddJsonMappingsCommand.Execute(null);
        Check(connection.Mappings.Count == 5 && connection.Status.Contains("Unable to add"), "invalid topic is reported");
    }

    private static void CheckPayloadFormats()
    {
        var variables = new VariableHandler();
        var registry = new StructTypeRegistry(variables);
        registry.ReplaceDefinitions([new StructTypeDefinition("Point", [new StructFieldDefinition("X", "Integer")])]);
        variables.Set("Point", registry.CreateDefaultValue("Point"));
        variables.Set("Value", 4);
        variables.Set("Text", "line\nquote\"end");
        var helper = new MqttPayloadMappingHelper(variables, registry);
        var json = new MqttPayloadGroup(MqttPayloadFormat.Json, [new("/a~1b/2", "Point"), new("/value", "Value")]);
        using (var document = JsonDocument.Parse(helper.Compose(json)))
        {
            var items = document.RootElement.GetProperty("a/b");
            Check(items[0].ValueKind == JsonValueKind.Null && items[1].ValueKind == JsonValueKind.Null && items[2].GetProperty("X").GetInt32() == 0, "sparse JSON arrays contain null placeholders and struct values");
        }
        helper.Apply(json, "{\"a/b\":[null,null,{\"X\":9}],\"value\":7}");
        Check((int)variables.Get<StructValue>("Point").Fields["X"]! == 9 && variables.Get<int>("Value") == 7, "JSON pointer receives a struct and scalar");
        var whole = new MqttPayloadGroup(MqttPayloadFormat.Json, [new("", "Point")]);
        using (var document = JsonDocument.Parse(helper.Compose(whole)))
            Check(document.RootElement.GetProperty("X").GetInt32() == 9, "whole JSON struct publishes as an object");
        helper.Apply(whole, "{\"X\":11}");
        Check((int)variables.Get<StructValue>("Point").Fields["X"]! == 11, "whole JSON struct receives");
        var csv = new MqttPayloadGroup(MqttPayloadFormat.Delimited, [new("2", "Text")]);
        var csvPayload = helper.Compose(csv);
        Check(csvPayload.StartsWith(",,\"", StringComparison.Ordinal), "sparse CSV fields are empty");
        variables.Set("Text", "other");
        helper.Apply(csv, csvPayload);
        Check(variables.Get<string>("Text") == "line\nquote\"end", "quoted CSV newlines and quotes round trip");
        Throws(() => MqttPayloadMappingHelper.Validate(new(MqttPayloadFormat.Json, [new("/a", "Value"), new("/a/b", "Text")])), "overlapping JSON paths are rejected");
        Throws(() => helper.Parse(new(MqttPayloadFormat.Named, [new("a", "Value")]), "a=1&a=2"), "duplicate named parameters are rejected");
        Throws(() => helper.Parse(new(MqttPayloadFormat.Named, [new("a", "Value")]), "a=%ZZ"), "invalid percent encoding is rejected");
    }

    private static void Throws(Action action, string message)
    {
        try { action(); }
        catch (System.IO.InvalidDataException) { return; }
        throw new InvalidOperationException(message);
    }

    private static void CheckJson(string payload, int value, string label)
    {
        using var document = JsonDocument.Parse(payload);
        Check(document.RootElement.GetProperty("values")[0].GetInt32() == value && document.RootElement.GetProperty("label").GetString() == label, "JSON output contains mapped values");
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
    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private sealed class FakeTransport : IMqttTransport
    {
        public bool IsConnected { get; private set; }
        public List<string> Subscribed { get; } = [];
        public List<(string Topic, string Payload)> Published { get; } = [];
        public event EventHandler<MqttTransportMessageEventArgs>? MessageReceived;
        public event EventHandler<MqttTransportDisconnectedEventArgs>? Disconnected { add { } remove { } }
        public Task ConnectAsync(MqttConnectionOptions options, CancellationToken token) { IsConnected = true; return Task.CompletedTask; }
        public Task DisconnectAsync(CancellationToken token) { IsConnected = false; return Task.CompletedTask; }
        public Task SubscribeAsync(string topic, CancellationToken token) { Subscribed.Add(topic); return Task.CompletedTask; }
        public Task UnsubscribeAsync(string topic, CancellationToken token) => Task.CompletedTask;
        public Task PublishAsync(string topic, byte[] payload, CancellationToken token) { Published.Add((topic, Encoding.UTF8.GetString(payload))); return Task.CompletedTask; }
        public void Receive(string topic, string payload) => MessageReceived?.Invoke(this, new(topic, Encoding.UTF8.GetBytes(payload)));
        public void Dispose() => IsConnected = false;
    }
}
