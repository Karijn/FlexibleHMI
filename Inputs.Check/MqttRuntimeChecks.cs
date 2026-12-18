using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Channels;
using CommunicationManager;
using VariabeleManager;
using VariabeleManager.Interfaces;

internal static class MqttRuntimeChecks
{
    public static void Run() => Task.Run(RunAsync).GetAwaiter().GetResult();

    private static async Task RunAsync()
    {
        await CheckTransportAsync();
        CheckCodec();
    }

    private static async Task CheckTransportAsync()
    {
        var transport = new FakeMqttTransport();
        await using var client = new MqttRuntimeClient(transport);
        var connected = Channel.CreateUnbounded<bool>();
        var disconnected = Channel.CreateUnbounded<MqttDisconnectedEventArgs>();
        var messages = Channel.CreateUnbounded<MqttMessageEventArgs>();
        var errors = Channel.CreateUnbounded<Exception>();
        client.Connected += (_, _) => connected.Writer.TryWrite(true);
        client.Disconnected += (_, e) => disconnected.Writer.TryWrite(e);
        client.MessageReceived += (_, e) => messages.Writer.TryWrite(e);
        client.Error += (_, e) => errors.Writer.TryWrite(e.Exception);

        var options = new MqttConnectionOptions("localhost", 1884, "check-client", "user", "secret");
        await client.ConnectAsync(options);
        Check(await Next(connected) && client.IsConnected && transport.Options == options, "connect passes settings to the transport and raises Connected");
        await client.SubscribeAsync("sensors/temperature");
        Check(transport.SubscribedTopic == "sensors/temperature", "subscribe passes the exact topic");
        await client.PublishAsync("sensors/temperature", "caf\u00e9 \u6e29\u5ea6");
        Check(transport.PublishedTopic == "sensors/temperature" && transport.PublishedPayload!.SequenceEqual(Encoding.UTF8.GetBytes("caf\u00e9 \u6e29\u5ea6")), "publish sends UTF-8 bytes to the exact topic");
        transport.Receive("sensors/temperature", Encoding.UTF8.GetBytes("\u6e29\u5ea6"));
        var message = await Next(messages);
        Check(message.Topic == "sensors/temperature" && message.Payload == "\u6e29\u5ea6", "receive decodes UTF-8 and preserves topic");
        await client.UnsubscribeAsync("sensors/temperature");
        Check(transport.UnsubscribedTopic == "sensors/temperature", "unsubscribe passes the exact topic");

        foreach (var topic in new[] { "", "a/+", "a/#", "a\0b", "\ud800", new string('\u00e9', 32768) })
        {
            Throws<ArgumentException>(() => client.SubscribeAsync(topic), "invalid subscription topic rejected");
            Throws<ArgumentException>(() => client.PublishAsync(topic, "value"), "invalid publication topic rejected");
            Throws<ArgumentException>(() => client.UnsubscribeAsync(topic), "invalid unsubscription topic rejected");
        }
        Throws<ArgumentNullException>(() => client.SubscribeAsync(null!), "null topic rejected");
        MqttRuntimeClient.ValidateTopic("/sensors//\u00e9");
        MqttRuntimeClient.ValidateTopic(new string('a', 65535));
        Check(transport.SubscribedTopic == "sensors/temperature" && transport.PublishedTopic == "sensors/temperature" && transport.UnsubscribedTopic == "sensors/temperature", "invalid topics never reach the transport");
        transport.Receive("sensors/temperature", [0xff]);
        Check(await Next(errors) is DecoderFallbackException, "malformed UTF-8 reports a decoding error");
        transport.Receive("sensors/+", Encoding.UTF8.GetBytes("bad topic"));
        Check(await Next(errors) is ArgumentException, "invalid incoming topic reports an error");
        transport.Receive("sensors/temperature", Encoding.UTF8.GetBytes("after errors"));
        message = await Next(messages);
        Check(message.Payload == "after errors", "malformed messages are not delivered and later messages still arrive");

        var lost = new IOException("connection lost");
        transport.Drop(lost, "network failure");
        var drop = await Next(disconnected);
        Check(drop.IsUnexpected && ReferenceEquals(drop.Exception, lost) && drop.Reason == "network failure" && !client.IsConnected, "unexpected disconnect reports its cause and updates state");
        Check(ReferenceEquals(await Next(errors), lost), "unexpected transport exception raises Error");
        await client.ConnectAsync(options);
        Check(await Next(connected) && client.IsConnected, "reconnect succeeds after a drop");
        await client.DisconnectAsync();
        var normal = await Next(disconnected);
        Check(!normal.IsUnexpected && !client.IsConnected && transport.DisconnectCalls == 1, "explicit disconnect is reported as expected");
        await client.DisposeAsync();
        Check(transport.Disposed, "disposing the wrapper disposes its transport");
        await ThrowsAsync<ObjectDisposedException>(() => client.ConnectAsync(options), "disposed client rejects operations");

        var blocking = new FakeMqttTransport { BlockSubscription = true };
        var cancellable = new MqttRuntimeClient(blocking);
        await cancellable.ConnectAsync(options);
        var pending = cancellable.SubscribeAsync("wait");
        await blocking.SubscriptionStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await cancellable.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        await ThrowsAsync<OperationCanceledException>(() => pending, "dispose cancels an active operation");
        Check(blocking.Disposed, "dispose releases a transport after cancelling an operation");
    }

    private static void CheckCodec()
    {
        var variables = new VariableHandler();
        var registry = new StructTypeRegistry(variables);
        registry.ReplaceDefinitions([new StructTypeDefinition("Point", [new StructFieldDefinition("X", "Integer"), new StructFieldDefinition("Label", "String")])]);
        variables.Set("int", 0);
        variables.Set("double", 0d);
        variables.Set("bool", false);
        variables.Set("string", "old");
        variables.Set("date", DateTime.UnixEpoch);
        variables.Set("duration", TimeSpan.Zero);
        variables.Set("color", Color.Black);
        variables.Set("struct", registry.CreateDefaultValue("Point"));
        variables.Set("array", new ArrayValue("Integer", []));
        var codec = new MqttValueCodec(variables, registry);
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            codec.DecodeAndSet("int", "-42");
            codec.DecodeAndSet("double", "12.5");
            codec.DecodeAndSet("bool", "1");
            codec.DecodeAndSet("string", "hello: \u6e29\u5ea6");
            codec.DecodeAndSet("date", "2024-01-02T03:04:05.0000000Z");
            codec.DecodeAndSet("duration", "1.02:03:04");
            codec.DecodeAndSet("color", "#80112233");
            codec.DecodeAndSet("struct", "{\"X\":7,\"Label\":\"A\"}");
            codec.DecodeAndSet("array", "[1,-2,3]");
            Check(variables.Get<int>("int") == -42 && codec.Encode("int") == "-42", "integer uses invariant text");
            Check(variables.Get<double>("double") == 12.5 && codec.Encode("double") == "12.5", "double uses invariant text");
            Check(variables.Get<bool>("bool") && codec.Encode("bool") == "True", "binary boolean is parsed and formatted");
            codec.DecodeAndSet("bool", "off");
            Check(!variables.Get<bool>("bool") && codec.Encode("bool") == "False", "boolean aliases are parsed");
            Check(variables.Get<string>("string") == "hello: \u6e29\u5ea6" && codec.Encode("string") == "hello: \u6e29\u5ea6", "string payload is preserved");
            Check(variables.Get<DateTime>("date") == new DateTime(2024, 1, 2, 3, 4, 5, DateTimeKind.Utc) && variables.Get<DateTime>("date").Kind == DateTimeKind.Utc && codec.Encode("date") == "2024-01-02T03:04:05.0000000Z", "date preserves UTC kind and round-trip format");
            Check(variables.Get<TimeSpan>("duration") == new TimeSpan(1, 2, 3, 4) && codec.Encode("duration") == "1.02:03:04", "duration uses constant format");
            Check(variables.Get<Color>("color").ToArgb() == unchecked((int)0x80112233) && codec.Encode("color") == "#80112233", "color uses ARGB text");
            var structure = variables.Get<StructValue>("struct");
            Check(structure.TypeName == "Point" && (int)structure.Fields["X"]! == 7 && (string)structure.Fields["Label"]! == "A", "struct payload uses registered definition");
            var parsedStruct = registry.ParseValue("Point", codec.Encode("struct"));
            Check((int)parsedStruct.Fields["X"]! == 7 && (string)parsedStruct.Fields["Label"]! == "A", "struct encoding retains fields");
            var array = variables.Get<ArrayValue>("array");
            Check(array.ElementTypeName == "Integer" && array.Items.Cast<int>().SequenceEqual([1, -2, 3]) && codec.Encode("array") == "[1,-2,3]", "typed array parses and encodes JSON");
            Throws<InvalidDataException>(() => codec.DecodeAndSet("double", "NaN"), "non-finite double is rejected");
            Throws<InvalidDataException>(() => codec.DecodeAndSet("int", "1.5"), "invalid integer is rejected");
            Throws<InvalidDataException>(() => codec.DecodeAndSet("bool", "2"), "invalid boolean is rejected");
            Throws<InvalidDataException>(() => codec.DecodeAndSet("missing", "1"), "missing variable is rejected");
            Check(variables.Get<double>("double") == 12.5 && variables.Get<int>("int") == -42 && !variables.Get<bool>("bool"), "invalid payloads leave prior values unchanged");
        }
        finally { CultureInfo.CurrentCulture = previousCulture; }
    }

    private static async Task<T> Next<T>(Channel<T> channel) => await channel.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private static void Throws<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException(message);
    }
    private static async Task ThrowsAsync<T>(Func<Task> action, string message) where T : Exception
    {
        try { await action(); }
        catch (T) { return; }
        throw new InvalidOperationException(message);
    }

    private sealed class FakeMqttTransport : IMqttTransport
    {
        public bool IsConnected { get; private set; }
        public bool Disposed { get; private set; }
        public MqttConnectionOptions? Options { get; private set; }
        public string? SubscribedTopic { get; private set; }
        public string? UnsubscribedTopic { get; private set; }
        public string? PublishedTopic { get; private set; }
        public byte[]? PublishedPayload { get; private set; }
        public int DisconnectCalls { get; private set; }
        public bool BlockSubscription { get; init; }
        public TaskCompletionSource SubscriptionStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public event EventHandler<MqttTransportMessageEventArgs>? MessageReceived;
        public event EventHandler<MqttTransportDisconnectedEventArgs>? Disconnected;
        public Task ConnectAsync(MqttConnectionOptions options, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Options = options;
            IsConnected = true;
            return Task.CompletedTask;
        }
        public Task DisconnectAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DisconnectCalls++;
            IsConnected = false;
            Disconnected?.Invoke(this, new MqttTransportDisconnectedEventArgs(true));
            return Task.CompletedTask;
        }
        public Task SubscribeAsync(string topic, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SubscribedTopic = topic;
            SubscriptionStarted.TrySetResult();
            return BlockSubscription ? Task.Delay(Timeout.Infinite, cancellationToken) : Task.CompletedTask;
        }
        public Task UnsubscribeAsync(string topic, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            UnsubscribedTopic = topic;
            return Task.CompletedTask;
        }
        public Task PublishAsync(string topic, byte[] payload, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            PublishedTopic = topic;
            PublishedPayload = payload.ToArray();
            return Task.CompletedTask;
        }
        public void Receive(string topic, byte[] payload) => MessageReceived?.Invoke(this, new MqttTransportMessageEventArgs(topic, payload));
        public void Drop(Exception exception, string reason)
        {
            IsConnected = false;
            Disconnected?.Invoke(this, new MqttTransportDisconnectedEventArgs(true, exception, reason));
        }
        public void Dispose() => Disposed = true;
    }
}
