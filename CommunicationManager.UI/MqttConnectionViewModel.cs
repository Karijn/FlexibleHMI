using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MQTTnet.Exceptions;
using VariabeleManager.Interfaces;
using MqttClient = global::CommunicationManager.MqttRuntimeClient;
using MqttCodec = global::CommunicationManager.MqttValueCodec;
using MqttOptions = global::CommunicationManager.MqttConnectionOptions;
using MqttMessage = global::CommunicationManager.MqttMessageEventArgs;
using MqttDisconnect = global::CommunicationManager.MqttDisconnectedEventArgs;
using MqttError = global::CommunicationManager.MqttErrorEventArgs;

namespace CommunicationManager.UI;

public sealed partial class MqttConnectionViewModel : ObservableObject, IDisposable
{
    private readonly IVariableHandler _variables;
    private readonly MqttCodec _codec;
    private readonly global::CommunicationManager.MqttPayloadMappingHelper _payloads;
    private readonly Action<CommunicationLogEntry> _log;
    private readonly Func<MqttClient> _clientFactory;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly HashSet<MqttMappingViewModel> _observed = [];
    private readonly AsyncLocal<HashSet<string>?> _incomingProperties = new();
    private MqttClient? _client;
    private CancellationTokenSource? _cancellation;
    private TopicRoute[] _receiveRoutes = [];
    private TopicRoute[] _sendRoutes = [];
    private bool _disposed;
    private bool _busy;
    private bool _bindingActive;
    private int _bindingVersion;

    private sealed record TopicRoute(string Topic, global::CommunicationManager.MqttPayloadGroup Group);

    public MqttConnectionViewModel(IVariableHandler variables, IStructTypeRegistry registry,
        Action<CommunicationLogEntry> log, Func<MqttClient>? clientFactory = null)
    {
        _variables = variables;
        _codec = new MqttCodec(variables, registry);
        _payloads = new global::CommunicationManager.MqttPayloadMappingHelper(variables, registry);
        _log = log;
        _clientFactory = clientFactory ?? (() => new MqttClient());
        Mappings.CollectionChanged += MappingsChanged;
        RefreshProperties();
    }

    public event EventHandler? SettingsChanged;
    public ObservableCollection<MqttMappingViewModel> Mappings { get; } = [];
    public ObservableCollection<string> PropertyNames { get; } = [];
    public IReadOnlyList<string> PayloadFormats { get; } = ["Text", "Delimited", "Named", "Json"];
    public ObservableCollection<MqttReceivedSample> ReceivedSamples { get; } = [];

    [ObservableProperty] private MqttReceivedSample? _selectedSample;
    [ObservableProperty] private string _sampleTopic = string.Empty;
    [ObservableProperty] private string _sampleJson = string.Empty;
    [ObservableProperty] private string _monitorTopic = string.Empty;
    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private string _host = "localhost";
    [ObservableProperty] private int _port = 1883;
    [ObservableProperty] private string _username = string.Empty;
    [ObservableProperty] private string _connectionControlPropertyName = string.Empty;
    [ObservableProperty] private string _connectionControlStatus = string.Empty;
    [ObservableProperty] private bool _isRunning;
    [ObservableProperty] private string _status = "Disconnected";

    public string Password { get; set; } = string.Empty;
    public IVariableHandler Variables => _variables;
    public bool IsManualConnectionControl => string.IsNullOrWhiteSpace(ConnectionControlPropertyName);
    public bool DirectConnected
    {
        get => _client is not null;
        set
        {
            if (value && CanConnect()) _ = StartConnectionAsync();
            else if (!value && CanDisconnect()) StopConnection();
            OnPropertyChanged();
        }
    }

    public bool CanConfigure => !IsRunning && !_busy;
    partial void OnNameChanged(string value) => SettingsChanged?.Invoke(this, EventArgs.Empty);
    partial void OnHostChanged(string value) => SettingsChanged?.Invoke(this, EventArgs.Empty);
    partial void OnPortChanged(int value) => SettingsChanged?.Invoke(this, EventArgs.Empty);
    partial void OnUsernameChanged(string value) => SettingsChanged?.Invoke(this, EventArgs.Empty);
    partial void OnIsRunningChanged(bool value) => UpdateCommands();
    partial void OnConnectionControlPropertyNameChanged(string value)
    {
        SettingsChanged?.Invoke(this, EventArgs.Empty);
        OnPropertyChanged(nameof(IsManualConnectionControl));
        UpdateCommands();
        ApplyConnectionControl();
    }
    partial void OnSelectedSampleChanged(MqttReceivedSample? value)
    {
        if (value is null) return;
        SampleTopic = value.Topic;
        SampleJson = value.Payload;
    }

    private void UpdateCommands()
    {
        OnPropertyChanged(nameof(CanConfigure));
        OnPropertyChanged(nameof(DirectConnected));
        ConnectCommand.NotifyCanExecuteChanged();
        DisconnectCommand.NotifyCanExecuteChanged();
        MonitorTopicCommand.NotifyCanExecuteChanged();
    }

    private void MappingsChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        foreach (var item in _observed) item.PropertyChanged -= MappingChanged;
        _observed.Clear();
        foreach (var item in Mappings)
            if (_observed.Add(item)) item.PropertyChanged += MappingChanged;
        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }
    private void MappingChanged(object? sender, PropertyChangedEventArgs args) => SettingsChanged?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void RefreshProperties()
    {
        var names = _variables.GetVariableNames().Concat(Mappings.Select(m => m.PropertyName))
            .Where(name => !string.IsNullOrWhiteSpace(name)).Distinct(StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ThenBy(name => name, StringComparer.Ordinal).ToArray();
        PropertyNames.Clear();
        foreach (var name in names) PropertyNames.Add(name);
    }
    [RelayCommand]
    private void AddMapping()
    {
        RefreshProperties();
        Mappings.Add(new MqttMappingViewModel { PropertyName = PropertyNames.FirstOrDefault() ?? string.Empty });
    }
    [RelayCommand]
    private void RemoveMapping(MqttMappingViewModel? mapping)
    {
        if (mapping is not null) Mappings.Remove(mapping);
    }

    private bool CanMonitorTopic() => !_disposed && IsRunning && !_busy;

    [RelayCommand(CanExecute = nameof(CanMonitorTopic))]
    private async Task MonitorTopicAsync()
    {
        var client = _client;
        var cancellation = _cancellation;
        if (client is null || cancellation is null) return;
        var token = cancellation.Token;
        try
        {
            var topic = MonitorTopic;
            MqttClient.ValidateTopic(topic);
            await client.SubscribeAsync(topic, token);
            if (ReferenceEquals(client, _client)) Status = $"Monitoring topic '{topic}' until disconnect.";
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or IOException or MqttCommunicationException or MqttConfigurationException or MqttProtocolViolationException)
        {
            if (ReferenceEquals(client, _client)) Status = $"Unable to monitor topic: {exception.Message}";
        }
    }

    [RelayCommand]
    private void AddJsonMappings()
    {
        if (!CanConfigure)
        {
            Status = "Disconnect before adding mappings.";
            return;
        }
        try
        {
            MqttClient.ValidateTopic(SampleTopic);
            var existing = Mappings.Where(mapping => mapping.Topic == SampleTopic).ToArray();
            if (existing.Any(mapping => mapping.Format != "Json"))
                throw new InvalidDataException("Existing mappings for this topic must use Json format.");
            using var document = JsonDocument.Parse(SampleJson);
            var leaves = new List<(string Pointer, string Name, JsonValueKind Kind)>();
            var nullCount = 0;
            CollectJsonLeaves(document.RootElement, string.Empty, string.Empty, leaves, ref nullCount);
            var usedNames = existing.Where(mapping => mapping.Receive).Select(mapping => mapping.PropertyName)
                .Where(name => !string.IsNullOrWhiteSpace(name)).ToHashSet(StringComparer.Ordinal);
            var available = _variables.GetVariableNames().ToHashSet(StringComparer.Ordinal);
            var uniqueNames = leaves.Where(leaf => leaf.Name.Length > 0).GroupBy(leaf => leaf.Name, StringComparer.Ordinal)
                .Where(group => group.Count() == 1).Select(group => group.Key).ToHashSet(StringComparer.Ordinal);
            var skipped = 0;
            var added = 0;
            foreach (var leaf in leaves)
            {
                if (existing.Any(mapping => mapping.Receive && PointersOverlap(mapping.Selector, leaf.Pointer)))
                {
                    skipped++;
                    continue;
                }
                var name = uniqueNames.Contains(leaf.Name) && available.Contains(leaf.Name) && !usedNames.Contains(leaf.Name) && IsCompatibleSample(leaf.Name, leaf.Kind)
                    ? leaf.Name : string.Empty;
                if (name.Length != 0) usedNames.Add(name);
                Mappings.Add(new MqttMappingViewModel { Topic = SampleTopic, Format = "Json", Selector = leaf.Pointer, PropertyName = name });
                added++;
            }
            RefreshProperties();
            Status = $"Added {added} JSON mapping(s); {skipped} overlapping mapping(s) and {nullCount} null value(s) skipped. Select a property for each blank row.";
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidDataException or JsonException)
        {
            Status = $"Unable to add JSON mappings: {exception.Message}";
        }
    }

    private static bool PointersOverlap(string first, string second) =>
        first == second || first.Length == 0 || second.Length == 0 ||
        first.StartsWith(second + "/", StringComparison.Ordinal) || second.StartsWith(first + "/", StringComparison.Ordinal);

    private bool IsCompatibleSample(string name, JsonValueKind kind)
    {
        if (!_variables.TryGet<object>(name, out var value)) return false;
        return kind switch
        {
            JsonValueKind.String => value is string or DateTime or TimeSpan or System.Drawing.Color,
            JsonValueKind.Number => value is int or double,
            JsonValueKind.True or JsonValueKind.False => value is bool,
            JsonValueKind.Object => value is StructValue,
            JsonValueKind.Array => value is ArrayValue,
            _ => false
        };
    }

    private static void CollectJsonLeaves(JsonElement element, string pointer, string name,
        List<(string Pointer, string Name, JsonValueKind Kind)> leaves, ref int nullCount)
    {
        if (element.ValueKind == JsonValueKind.Null) { nullCount++; return; }
        if (element.ValueKind == JsonValueKind.Object)
        {
            var properties = element.EnumerateObject().ToArray();
            if (properties.Select(property => property.Name).Distinct(StringComparer.Ordinal).Count() != properties.Length)
                throw new InvalidDataException($"Duplicate JSON property at '{pointer}'.");
            if (properties.Length > 0)
            {
                foreach (var property in properties)
                {
                    var token = property.Name.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);
                    CollectJsonLeaves(property.Value, pointer + "/" + token, property.Name, leaves, ref nullCount);
                }
                return;
            }
        }
        else if (element.ValueKind == JsonValueKind.Array && element.GetArrayLength() > 0)
        {
            var index = 0;
            foreach (var item in element.EnumerateArray())
                CollectJsonLeaves(item, pointer + "/" + (index++).ToString(System.Globalization.CultureInfo.InvariantCulture), string.Empty, leaves, ref nullCount);
            return;
        }
        if (leaves.Count >= 512) throw new InvalidDataException("A JSON sample may contain at most 512 non-null fields.");
        leaves.Add((pointer, name, element.ValueKind));
    }

    private static TopicRoute[] CreateRoutes(IEnumerable<MqttMappingViewModel> mappings, bool sending)
    {
        var result = new List<TopicRoute>();
        foreach (var topic in mappings.GroupBy(mapping => mapping.Topic, StringComparer.Ordinal))
        {
            var format = Enum.Parse<global::CommunicationManager.MqttPayloadFormat>(topic.First().Format);
            var selections = topic.Select(mapping => new global::CommunicationManager.MqttPayloadMapping(mapping.Selector, mapping.PropertyName.Trim())).ToArray();
            if (sending && format == global::CommunicationManager.MqttPayloadFormat.Text)
                result.AddRange(selections.Select(selection => new TopicRoute(topic.Key, new(format, [selection]))));
            else
                result.Add(new TopicRoute(topic.Key, new(format, selections)));
        }
        return result.ToArray();
    }

    internal void ActivateConnectionControl()
    {
        if (_disposed || _bindingActive) return;
        _bindingActive = true;
        Interlocked.Increment(ref _bindingVersion);
        _variables.VariableChanged += OnConnectionControlVariableChanged;
        ApplyConnectionControl();
    }

    private void SuspendConnectionControl()
    {
        if (!_bindingActive) return;
        _bindingActive = false;
        Interlocked.Increment(ref _bindingVersion);
        _variables.VariableChanged -= OnConnectionControlVariableChanged;
    }

    private void OnConnectionControlVariableChanged(object? sender, VariableChanged change)
    {
        var version = Volatile.Read(ref _bindingVersion);
        _dispatcher.BeginInvoke(() =>
        {
            if (!_disposed && _bindingActive && version == Volatile.Read(ref _bindingVersion) &&
                VariabeleBinding.IsAffected(ConnectionControlPropertyName.Trim(), change.Name))
                ApplyConnectionControl();
        });
    }

    private void ApplyConnectionControl()
    {
        if (!_bindingActive || _disposed) return;
        var name = ConnectionControlPropertyName.Trim();
        if (name.Length == 0)
        {
            ConnectionControlStatus = string.Empty;
            return;
        }
        if (!VariabeleBinding.TryGet<bool>(_variables, name, out var connect))
        {
            ConnectionControlStatus = $"Connection property '{name}' is unavailable or not Boolean; the connection is stopped.";
            if (_client is not null) StopConnection();
            return;
        }
        ConnectionControlStatus = string.Empty;
        if (connect && _client is null) _ = StartConnectionAsync();
        else if (!connect && _client is not null) StopConnection();
    }

    private bool CanConnect() => !_disposed && CanConfigure && IsManualConnectionControl;
    private bool CanDisconnect() => !_disposed && (IsRunning || _busy) && IsManualConnectionControl;

    [RelayCommand(CanExecute = nameof(CanConnect), AllowConcurrentExecutions = true)]
    private Task ConnectAsync() => StartConnectionAsync();

    private async Task StartConnectionAsync()
    {
        MqttClient? client = null;
        try
        {
            if (string.IsNullOrWhiteSpace(Host)) throw new ArgumentException("Enter a broker host.");
            if (Port is < 1 or > 65535) throw new ArgumentException("Port must be between 1 and 65535.");
            if (string.IsNullOrWhiteSpace(Username) && Password.Length > 0)
                throw new ArgumentException("Enter a username when using a password.");
            var mappings = Mappings.ToArray();
            foreach (var mapping in mappings)
            {
                MqttClient.ValidateTopic(mapping.Topic);
                if (!mapping.Receive && !mapping.Send) throw new ArgumentException("Select Receive or Send for each mapping.");
                if (!Enum.TryParse<global::CommunicationManager.MqttPayloadFormat>(mapping.Format, out var format) || !Enum.IsDefined(format))
                    throw new ArgumentException($"Unsupported MQTT payload format '{mapping.Format}'.");
                _codec.Encode(mapping.PropertyName.Trim());
            }
            if (mappings.GroupBy(m => m.Topic, StringComparer.Ordinal).Any(group => group.Select(m => m.Format).Distinct(StringComparer.Ordinal).Count() != 1))
                throw new ArgumentException("Mappings on the same topic must use the same format.");
            var receiveRoutes = CreateRoutes(mappings.Where(m => m.Receive), false);
            var sendRoutes = CreateRoutes(mappings.Where(m => m.Send), true);
            foreach (var route in receiveRoutes) global::CommunicationManager.MqttPayloadMappingHelper.Validate(route.Group);
            foreach (var route in sendRoutes) _payloads.Compose(route.Group);
            client = _clientFactory();
            _client = client;
            _receiveRoutes = receiveRoutes;
            _sendRoutes = sendRoutes;
            _cancellation = new CancellationTokenSource();
            var token = _cancellation.Token;
            client.MessageReceived += OnMessage;
            client.Disconnected += OnDisconnected;
            client.Error += OnError;
            _busy = true;
            UpdateCommands();
            Status = "Connecting...";
            var username = string.IsNullOrWhiteSpace(Username) ? null : Username;
            await client.ConnectAsync(new MqttOptions(Host.Trim(), Port, Username: username,
                Password: Password.Length == 0 ? null : Password), token);
            if (!ReferenceEquals(client, _client)) return;
            _variables.VariableChanged += OnVariableChanged;
            foreach (var route in receiveRoutes)
            {
                await client.SubscribeAsync(route.Topic, token);
                if (!ReferenceEquals(client, _client)) return;
            }
            if (!client.IsConnected) throw new IOException("MQTT disconnected during connection setup.");
            IsRunning = true;
            Status = "Connected";
            foreach (var route in sendRoutes)
            {
                await PublishAsync(client, route, token);
                if (!ReferenceEquals(client, _client)) return;
            }
        }
        catch (OperationCanceledException) when (client is not null && !ReferenceEquals(client, _client)) { }
        catch (ObjectDisposedException) when (client is not null && !ReferenceEquals(client, _client)) { }
        catch (Exception exception) when (exception is ArgumentException or InvalidDataException or InvalidOperationException or IOException or MqttCommunicationException or MqttConfigurationException or MqttProtocolViolationException or JsonException or OperationCanceledException)
        {
            if (client is null || ReferenceEquals(client, _client))
            {
                StopConnection();
                Status = $"Unable to connect: {exception.Message}";
            }
        }
        finally
        {
            if (client is null || ReferenceEquals(client, _client))
            {
                _busy = false;
                UpdateCommands();
            }
        }
    }

    [RelayCommand(CanExecute = nameof(CanDisconnect))]
    private void Disconnect() => StopConnection();

    public void StopRuntimeActivity()
    {
        SuspendConnectionControl();
        StopConnection();
    }

    private void StopConnection()
    {
        var client = _client;
        _client = null;
        _variables.VariableChanged -= OnVariableChanged;
        _receiveRoutes = [];
        _sendRoutes = [];
        _cancellation?.Cancel();
        _cancellation?.Dispose();
        _cancellation = null;
        _busy = false;
        IsRunning = false;
        UpdateCommands();
        Status = "Disconnected";
        if (client is not null)
        {
            client.MessageReceived -= OnMessage;
            client.Disconnected -= OnDisconnected;
            client.Error -= OnError;
            _ = DisposeClientAsync(client);
        }
    }

    private async Task DisposeClientAsync(MqttClient client)
    {
        try { await client.DisposeAsync(); }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or MqttCommunicationException)
        {
            if (!_disposed) Status = $"Unable to close MQTT connection: {exception.Message}";
        }
    }

    private void OnMessage(object? sender, MqttMessage args)
    {
        _dispatcher.BeginInvoke(() =>
        {
            if (_disposed || !ReferenceEquals(sender, _client)) return;
            _log(new CommunicationLogEntry(DateTime.Now, DisplayName, "Incoming", $"{args.Topic}: {args.Payload}") { Topic = args.Topic });
            ReceivedSamples.Add(new MqttReceivedSample(args.Topic, args.Payload));
            if (ReceivedSamples.Count > 50) ReceivedSamples.RemoveAt(0);
            var route = _receiveRoutes.FirstOrDefault(route => route.Topic == args.Topic);
            if (route is null) return;
            try
            {
                var updates = _payloads.Parse(route.Group, args.Payload);
                _incomingProperties.Value = updates.Select(update => update.PropertyName).ToHashSet(StringComparer.Ordinal);
                foreach (var update in updates) _variables.Set(update.PropertyName, update.Value);
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidDataException or InvalidOperationException or JsonException)
            {
                Status = $"Unable to apply topic '{args.Topic}': {exception.Message}";
            }
            finally { _incomingProperties.Value = null; }
        });
    }

    private void OnVariableChanged(object? sender, VariableChanged change)
    {
        if (_incomingProperties.Value?.Contains(change.Name) == true) return;
        var sourceClient = _client;
        _dispatcher.BeginInvoke(async () =>
        {
            var cancellation = _cancellation;
            if (_disposed || sourceClient is null || !ReferenceEquals(sourceClient, _client) || cancellation is null || !IsRunning) return;
            var token = cancellation.Token;
            foreach (var route in _sendRoutes.Where(route => route.Group.Mappings.Any(mapping => mapping.PropertyName == change.Name)).ToArray())
                await PublishAsync(sourceClient, route, token, change.Name, change.NewValue);
        });
    }

    private async Task PublishAsync(MqttClient client, TopicRoute route, CancellationToken token, string? changedName = null, object? value = null)
    {
        try
        {
            var payload = changedName is null ? _payloads.Compose(route.Group) : _payloads.Compose(route.Group, changedName, value);
            await client.PublishAsync(route.Topic, payload, token);
            if (ReferenceEquals(client, _client))
                _log(new CommunicationLogEntry(DateTime.Now, DisplayName, "Outgoing", $"{route.Topic}: {payload}") { Topic = route.Topic });
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception exception) when (exception is ArgumentException or InvalidDataException or InvalidOperationException or IOException or MqttCommunicationException or MqttConfigurationException or MqttProtocolViolationException or JsonException)
        {
            if (ReferenceEquals(client, _client)) Status = $"Unable to publish topic '{route.Topic}': {exception.Message}";
        }
    }

    private string DisplayName => string.IsNullOrWhiteSpace(Name) ? $"MQTT {Host}:{Port}" : Name;
    private void OnDisconnected(object? sender, MqttDisconnect args) => _dispatcher.BeginInvoke(() =>
    {
        if (_disposed || !ReferenceEquals(sender, _client)) return;
        StopConnection();
        Status = $"MQTT disconnected: {args.Exception?.Message ?? args.Reason ?? "connection closed"}";
    });
    private void OnError(object? sender, MqttError args) => _dispatcher.BeginInvoke(() =>
    {
        if (!_disposed && ReferenceEquals(sender, _client)) Status = $"MQTT error: {args.Exception.Message}";
    });

    public void Dispose()
    {
        if (_disposed) return;
        StopRuntimeActivity();
        Password = string.Empty;
        _disposed = true;
        Mappings.CollectionChanged -= MappingsChanged;
        foreach (var item in _observed) item.PropertyChanged -= MappingChanged;
        _observed.Clear();
    }
}
