using System.Text;

namespace CommunicationManager;

public sealed class MqttMessageEventArgs(string topic, string payload) : EventArgs
{
    public string Topic { get; } = topic;
    public string Payload { get; } = payload;
}

public sealed class MqttDisconnectedEventArgs(bool isUnexpected, Exception? exception = null, string? reason = null) : EventArgs
{
    public bool IsUnexpected { get; } = isUnexpected;
    public Exception? Exception { get; } = exception;
    public string? Reason { get; } = reason;
}

public sealed class MqttErrorEventArgs(Exception exception) : EventArgs
{
    public Exception Exception { get; } = exception;
}

/// <summary>Async QoS 0 MQTT client over TCP. Notifications are delivered asynchronously in order.</summary>
public sealed class MqttRuntimeClient : IDisposable, IAsyncDisposable
{
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private readonly IMqttTransport _transport;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly CancellationTokenSource _lifetime = new();
    private readonly CancellationToken _lifetimeToken;
    private readonly object _stateLock = new();
    private readonly object _eventLock = new();
    private Task _eventTail = Task.CompletedTask;
    private Task? _disposeTask;
    private bool _connected;
    private bool _disconnecting;
    private bool _disposed;

    public MqttRuntimeClient() : this(new MqttNetTransport()) { }
    /// <summary>Creates a client which owns and disposes the supplied transport.</summary>
    public MqttRuntimeClient(IMqttTransport transport)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        _lifetimeToken = _lifetime.Token;
        _transport.MessageReceived += OnMessage;
        _transport.Disconnected += OnDisconnected;
    }

    public bool IsConnected { get { lock (_stateLock) return !_disposed && _connected && _transport.IsConnected; } }
    public event EventHandler? Connected;
    public event EventHandler<MqttDisconnectedEventArgs>? Disconnected;
    public event EventHandler<MqttMessageEventArgs>? MessageReceived;
    public event EventHandler<MqttErrorEventArgs>? Error;

    public Task ConnectAsync(MqttConnectionOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.Host);
        if (options.Port is < 1 or > 65535) throw new ArgumentOutOfRangeException(nameof(options), "Port must be between 1 and 65535.");
        if (options.Password is not null && options.Username is null) throw new ArgumentException("A password requires a username.", nameof(options));
        return ExecuteAsync(async token =>
        {
            lock (_stateLock) { if (_connected) throw new InvalidOperationException("Already connected."); }
            await _transport.ConnectAsync(options, token).ConfigureAwait(false);
            lock (_stateLock)
            {
                if (!_transport.IsConnected) throw new IOException("MQTT disconnected during connection.");
                _connected = true;
                QueueEvent(() => Raise(Connected, EventArgs.Empty));
            }
        }, cancellationToken);
    }

    public Task DisconnectAsync(CancellationToken cancellationToken = default) => ExecuteAsync(async token =>
    {
        lock (_stateLock)
        {
            if (!_connected) return;
            _disconnecting = true;
        }
        try { await _transport.DisconnectAsync(token).ConfigureAwait(false); }
        finally
        {
            lock (_stateLock)
            {
                _disconnecting = false;
                if (_connected && !_transport.IsConnected)
                {
                    _connected = false;
                    QueueEvent(() => Raise(Disconnected, new MqttDisconnectedEventArgs(false)));
                }
            }
        }
    }, cancellationToken);

    public Task SubscribeAsync(string topic, CancellationToken cancellationToken = default)
    {
        ValidateTopic(topic);
        return ExecuteAsync(token => _transport.SubscribeAsync(topic, token), cancellationToken);
    }
    public Task UnsubscribeAsync(string topic, CancellationToken cancellationToken = default)
    {
        ValidateTopic(topic);
        return ExecuteAsync(token => _transport.UnsubscribeAsync(topic, token), cancellationToken);
    }
    public Task PublishAsync(string topic, string payload, CancellationToken cancellationToken = default)
    {
        ValidateTopic(topic);
        ArgumentNullException.ThrowIfNull(payload);
        var bytes = Utf8.GetBytes(payload);
        return ExecuteAsync(token => _transport.PublishAsync(topic, bytes, token), cancellationToken);
    }

    /// <summary>Validates an exact MQTT topic name, including its UTF-8 encoded length.</summary>
    public static void ValidateTopic(string topic)
    {
        ArgumentNullException.ThrowIfNull(topic);
        if (topic.Length == 0 || topic.IndexOfAny(['\0', '+', '#']) >= 0)
            throw new ArgumentException("An exact MQTT topic must be nonempty and cannot contain NUL or wildcards.", nameof(topic));
        try
        {
            if (Utf8.GetByteCount(topic) > 65535) throw new ArgumentException("MQTT topics cannot exceed 65535 UTF-8 bytes.", nameof(topic));
        }
        catch (EncoderFallbackException ex) { throw new ArgumentException("The topic must be valid UTF-8.", nameof(topic), ex); }
    }

    private async Task ExecuteAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken)
    {
        lock (_stateLock) { ObjectDisposedException.ThrowIf(_disposed, this); }
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetimeToken);
        var entered = false;
        try
        {
            await _gate.WaitAsync(linked.Token).ConfigureAwait(false);
            entered = true;
            linked.Token.ThrowIfCancellationRequested();
            await action(linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (linked.IsCancellationRequested) { throw; }
        catch (Exception ex) { QueueError(ex); throw; }
        finally { if (entered) _gate.Release(); }
    }

    private void OnMessage(object? sender, MqttTransportMessageEventArgs args)
    {
        try
        {
            ValidateTopic(args.Topic);
            var text = Utf8.GetString(args.Payload);
            QueueEvent(() => Raise(MessageReceived, new MqttMessageEventArgs(args.Topic, text)));
        }
        catch (Exception ex) when (ex is ArgumentException or DecoderFallbackException)
        {
            QueueError(ex);
        }
    }
    private void OnDisconnected(object? sender, MqttTransportDisconnectedEventArgs args)
    {
        lock (_stateLock)
        {
            if (!_connected || _disconnecting || _disposed) return;
            _connected = false;
            QueueEvent(() => Raise(Disconnected, new MqttDisconnectedEventArgs(true, args.Exception, args.Reason)));
            if (args.Exception is not null) QueueError(args.Exception);
        }
    }
    private void QueueError(Exception exception) => QueueEvent(() => Raise(Error, new MqttErrorEventArgs(exception)));
    private void QueueEvent(Action action)
    {
        lock (_eventLock)
            _eventTail = _eventTail.ContinueWith(_ => action(), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
    }
    private void Raise<T>(EventHandler<T>? handlers, T args) where T : EventArgs
    {
        if (handlers is null) return;
        foreach (EventHandler<T> handler in handlers.GetInvocationList())
        {
            try { handler(this, args); }
            catch (Exception exception) { System.Diagnostics.Trace.TraceError("MQTT event subscriber failed: {0}", exception); }
        }
    }
    private void Raise(EventHandler? handlers, EventArgs args)
    {
        if (handlers is null) return;
        foreach (EventHandler handler in handlers.GetInvocationList())
        {
            try { handler(this, args); }
            catch (Exception exception) { System.Diagnostics.Trace.TraceError("MQTT event subscriber failed: {0}", exception); }
        }
    }

    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();
    public ValueTask DisposeAsync()
    {
        lock (_stateLock)
        {
            if (_disposeTask is not null) return new ValueTask(_disposeTask);
            _disposed = true;
            _disposeTask = Task.Run(DisposeCoreAsync);
            return new ValueTask(_disposeTask);
        }
    }
    private async Task DisposeCoreAsync()
    {
        try { _lifetime.Cancel(); }
        catch (AggregateException ex) { QueueError(ex); }
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            _transport.MessageReceived -= OnMessage;
            _transport.Disconnected -= OnDisconnected;
            if (_transport.IsConnected)
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                try { await _transport.DisconnectAsync(timeout.Token).ConfigureAwait(false); }
                catch (Exception ex)
                {
                    System.Diagnostics.Trace.TraceError("MQTT disconnect failed: {0}", ex);
                    QueueError(ex);
                }
            }
            _transport.Dispose();
        }
        finally { _gate.Release(); _lifetime.Dispose(); }
    }
}
