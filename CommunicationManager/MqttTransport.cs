using MQTTnet;
using MQTTnet.Client;
using MQTTnet.Protocol;

namespace CommunicationManager;

/// <summary>TCP connection settings. Credentials are optional.</summary>
public sealed record MqttConnectionOptions(string Host, int Port = 1883, string? ClientId = null, string? Username = null, string? Password = null);

/// <summary>Raw received MQTT message for an injectable transport.</summary>
public sealed class MqttTransportMessageEventArgs(string topic, byte[] payload) : EventArgs
{
    public string Topic { get; } = topic;
    public byte[] Payload { get; } = payload;
}

/// <summary>Transport-level disconnect information.</summary>
public sealed class MqttTransportDisconnectedEventArgs(bool wasConnected, Exception? exception = null, string? reason = null) : EventArgs
{
    public bool WasConnected { get; } = wasConnected;
    public Exception? Exception { get; } = exception;
    public string? Reason { get; } = reason;
}

/// <summary>Injectable MQTT transport. Implementations must support cancellation and own their resources.</summary>
public interface IMqttTransport : IDisposable
{
    bool IsConnected { get; }
    event EventHandler<MqttTransportMessageEventArgs>? MessageReceived;
    event EventHandler<MqttTransportDisconnectedEventArgs>? Disconnected;
    Task ConnectAsync(MqttConnectionOptions options, CancellationToken cancellationToken);
    Task DisconnectAsync(CancellationToken cancellationToken);
    Task SubscribeAsync(string topic, CancellationToken cancellationToken);
    Task UnsubscribeAsync(string topic, CancellationToken cancellationToken);
    Task PublishAsync(string topic, byte[] payload, CancellationToken cancellationToken);
}

internal sealed class MqttNetTransport : IMqttTransport
{
    private readonly IMqttClient _client = new MqttFactory().CreateMqttClient();
    public MqttNetTransport()
    {
        _client.ApplicationMessageReceivedAsync += OnMessage;
        _client.DisconnectedAsync += OnDisconnected;
    }
    public bool IsConnected => _client.IsConnected;
    public event EventHandler<MqttTransportMessageEventArgs>? MessageReceived;
    public event EventHandler<MqttTransportDisconnectedEventArgs>? Disconnected;

    public async Task ConnectAsync(MqttConnectionOptions options, CancellationToken cancellationToken)
    {
        var builder = new MqttClientOptionsBuilder().WithTcpServer(options.Host, options.Port).WithCleanSession();
        if (options.ClientId is not null) builder.WithClientId(options.ClientId);
        if (options.Username is not null) builder.WithCredentials(options.Username, options.Password);
        var result = await _client.ConnectAsync(builder.Build(), cancellationToken).ConfigureAwait(false);
        if (result.ResultCode != MqttClientConnectResultCode.Success)
            throw new InvalidOperationException($"MQTT connection rejected: {result.ResultCode}.");
    }
    public Task DisconnectAsync(CancellationToken cancellationToken) => _client.DisconnectAsync(new MqttClientDisconnectOptionsBuilder().Build(), cancellationToken);
    public async Task SubscribeAsync(string topic, CancellationToken cancellationToken)
    {
        var options = new MqttClientSubscribeOptionsBuilder().WithTopicFilter(f => f.WithTopic(topic).WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtMostOnce)).Build();
        var result = await _client.SubscribeAsync(options, cancellationToken).ConfigureAwait(false);
        if (result.Items.Count != 1 || result.Items.First().ResultCode != MqttClientSubscribeResultCode.GrantedQoS0)
            throw new InvalidOperationException("MQTT subscription was not granted at QoS 0.");
    }
    public async Task UnsubscribeAsync(string topic, CancellationToken cancellationToken)
    {
        var options = new MqttClientUnsubscribeOptionsBuilder().WithTopicFilter(topic).Build();
        var result = await _client.UnsubscribeAsync(options, cancellationToken).ConfigureAwait(false);
        if (result.Items.Any(item => (int)item.ResultCode >= 128))
            throw new InvalidOperationException("MQTT unsubscription was rejected.");
    }
    public async Task PublishAsync(string topic, byte[] payload, CancellationToken cancellationToken)
    {
        var message = new MqttApplicationMessageBuilder().WithTopic(topic).WithPayload(payload)
            .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtMostOnce).WithRetainFlag(false).Build();
        var result = await _client.PublishAsync(message, cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess) throw new InvalidOperationException($"MQTT publish failed: {result.ReasonCode}.");
    }
    private Task OnMessage(MqttApplicationMessageReceivedEventArgs args)
    {
        var message = args.ApplicationMessage;
        MessageReceived?.Invoke(this, new MqttTransportMessageEventArgs(message.Topic, message.PayloadSegment.ToArray()));
        return Task.CompletedTask;
    }
    private Task OnDisconnected(MqttClientDisconnectedEventArgs args)
    {
        Disconnected?.Invoke(this, new MqttTransportDisconnectedEventArgs(args.ClientWasConnected, args.Exception, args.ReasonString ?? args.Reason.ToString()));
        return Task.CompletedTask;
    }
    public void Dispose()
    {
        _client.ApplicationMessageReceivedAsync -= OnMessage;
        _client.DisconnectedAsync -= OnDisconnected;
        _client.Dispose();
    }
}
