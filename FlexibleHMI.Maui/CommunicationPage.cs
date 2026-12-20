using System.Globalization;
using CommunicationManager;
using CommunicationManager.Interfaces;
using MQTTnet.Exceptions;
using VariabeleManager.Interfaces;
using SerialManager = CommunicationManager.CommunicationManager;

namespace FlexibleHMI.Maui;

/// <summary>Manual serial and MQTT connections using the shared variable store.</summary>
public sealed class CommunicationPage : ContentPage, IDisposable
{
    private readonly IVariableHandler _variables;
    private readonly SerialManager? _serial;
    private readonly MqttRuntimeClient _mqtt = new();
    private readonly MqttValueCodec _codec;
    private readonly AsyncLocal<bool> _receivingMqtt = new();
    private readonly Entry _serialPort = new() { Placeholder = "Port, e.g. COM3" };
    private readonly Entry _baud = new() { Text = "115200", Keyboard = Keyboard.Numeric };
    private readonly Editor _serialMappings = new() { Placeholder = "One mapping per line: external-name=variable-name", HeightRequest = 100 };
    private readonly Switch _serialSend = new();
    private readonly Entry _serialMessage = new() { Placeholder = "Direct serial message" };
    private readonly Entry _host = new() { Text = "localhost", Placeholder = "Broker host" };
    private readonly Entry _mqttPort = new() { Text = "1883", Keyboard = Keyboard.Numeric };
    private readonly Entry _username = new() { Placeholder = "Username (optional)" };
    private readonly Entry _password = new() { Placeholder = "Password (memory only)", IsPassword = true };
    private readonly Entry _topic = new() { Placeholder = "Exact MQTT topic" };
    private readonly Entry _property = new() { Placeholder = "Existing variable name" };
    private readonly Switch _receive = new() { IsToggled = true };
    private readonly Switch _send = new();
    private readonly Label _serialStatus = new() { Text = "Disconnected" };
    private readonly Label _mqttStatus = new() { Text = "Disconnected" };
    private readonly Label _log = new();
    private readonly Queue<string> _messages = new();
    private readonly Button _serialConnect = new() { Text = "Connect serial" };
    private readonly Button _serialDisconnect = new() { Text = "Disconnect serial" };
    private readonly Button _mqttConnect = new() { Text = "Connect MQTT" };
    private readonly Button _mqttDisconnect = new() { Text = "Disconnect MQTT" };
    private readonly VerticalStackLayout _serialConfig;
    private readonly VerticalStackLayout _mqttConfig;
    private volatile string? _activeTopic;
    private volatile string? _activeProperty;
    private volatile bool _sendUpdates;
    private bool _busy;
    private volatile bool _disposed;

    public bool HasActiveConnections => _busy || _mqtt.IsConnected || _serial?.IsRunning == true;

    public CommunicationPage(IVariableHandler variables, IStructTypeRegistry registry)
    {
        _variables = variables;
        _codec = new MqttValueCodec(variables, registry);
        if (OperatingSystem.IsWindows())
        {
            _serial = new SerialManager(variables, registry, new SerialPortDevice());
            _serial.ErrorOccurred += SerialError;
            _serial.MessageReceived += SerialReceived;
            _serial.MessageSent += SerialSent;
        }
        _mqtt.MessageReceived += MqttReceived;
        _mqtt.Disconnected += MqttDisconnected;
        _mqtt.Error += MqttError;
        _variables.VariableChanged += VariableChanged;
        Title = "Communication";
        _serialConnect.Clicked += SerialConnectClicked;
        _serialDisconnect.Clicked += SerialDisconnectClicked;
        _mqttConnect.Clicked += MqttConnectClicked;
        _mqttDisconnect.Clicked += MqttDisconnectClicked;
        var sendMessage = new Button { Text = "Send serial message" };
        sendMessage.Clicked += SendSerialClicked;
        var clearLog = new Button { Text = "Clear log" };
        clearLog.Clicked += (_, _) => { _messages.Clear(); _log.Text = ""; };
        _serialConfig = new VerticalStackLayout { Spacing = 6, Children = { _serialPort, _baud, _serialMappings, Row("Send mapped variable updates", _serialSend) } };
        _mqttConfig = new VerticalStackLayout { Spacing = 6, Children = { _host, _mqttPort, _username, _password, _topic, _property, Row("Receive into variable", _receive), Row("Send variable updates", _send) } };
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 16, Spacing = 8,
                Children =
                {
                    new Label { Text = "Communication", FontSize = 24 },
                    new Label { Text = "Manual sessions only. Settings are not loaded from or saved to HMI documents. Connections do not start automatically." },
                    new Label { Text = "Serial (Windows only)", FontSize = 20 }, _serialConfig,
                    new HorizontalStackLayout { Spacing = 8, Children = { _serialConnect, _serialDisconnect } }, _serialStatus,
                    _serialMessage, sendMessage,
                    new Label { Text = "MQTT", FontSize = 20 },
                    new Label { Text = "Unencrypted TCP: use only on a trusted network. Credentials and messages are visible on the network." },
                    _mqttConfig, new HorizontalStackLayout { Spacing = 8, Children = { _mqttConnect, _mqttDisconnect } }, _mqttStatus,
                    new Label { Text = "Communication log (last 200 messages)", FontSize = 18 }, clearLog, _log
                }
            }
        };
        UpdateControls();
    }

    private static View Row(string label, Switch toggle) => new HorizontalStackLayout { Spacing = 8, Children = { toggle, new Label { Text = label, VerticalOptions = LayoutOptions.Center } } };

    private void UpdateControls()
    {
        bool serialRunning = _serial?.IsRunning == true;
        bool mqttRunning = _mqtt.IsConnected;
        _serialConfig.IsEnabled = _serial is not null && !serialRunning;
        _serialConnect.IsEnabled = _serial is not null && !serialRunning;
        _serialDisconnect.IsEnabled = serialRunning;
        _mqttConfig.IsEnabled = !_busy && !mqttRunning;
        _mqttConnect.IsEnabled = !_busy && !mqttRunning;
        _mqttDisconnect.IsEnabled = !_busy && mqttRunning;
        if (_serial is null) _serialStatus.Text = "Serial ports are not supported by this MAUI implementation on this platform.";
    }

    private void SerialConnectClicked(object? sender, EventArgs e)
    {
        if (_serial is null) return;
        try
        {
            if (!int.TryParse(_baud.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var baud) || baud <= 0) throw new InvalidDataException("Baud rate must be a positive integer.");
            var routes = SerialMappingText.Parse(_serialMappings.Text ?? "", _serialSend.IsToggled, _variables);
            _serial.Start(_serialPort.Text?.Trim() ?? "", baud, routes);
            _serialStatus.Text = "Connected";
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException or NotSupportedException)
        { _serialStatus.Text = $"Serial connection failed: {exception.Message}"; }
        UpdateControls();
    }

    private void SerialDisconnectClicked(object? sender, EventArgs e)
    {
        try { _serial?.Stop(); _serialStatus.Text = "Disconnected"; }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or UnauthorizedAccessException) { _serialStatus.Text = $"Serial disconnect failed: {exception.Message}"; }
        UpdateControls();
    }

    private void SendSerialClicked(object? sender, EventArgs e)
    {
        try { if (_serial is null) throw new InvalidOperationException("Serial is not supported on this platform."); _serial.SendMessage(_serialMessage.Text ?? ""); }
        catch (Exception exception) when (exception is ArgumentException or IOException or InvalidOperationException or UnauthorizedAccessException) { _serialStatus.Text = $"Send failed: {exception.Message}"; }
    }

    private async void MqttConnectClicked(object? sender, EventArgs e)
    {
        if (_busy) return;
        _busy = true; UpdateControls();
        try
        {
            if (!int.TryParse(_mqttPort.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var port) || port is < 1 or > 65535) throw new InvalidDataException("Port must be between 1 and 65535.");
            string topic = _topic.Text ?? "", property = _property.Text?.Trim() ?? "";
            MqttRuntimeClient.ValidateTopic(topic);
            if (!_receive.IsToggled && !_send.IsToggled) throw new InvalidDataException("Enable receive, send, or both.");
            _ = _codec.Encode(property);
            string? username = string.IsNullOrWhiteSpace(_username.Text) ? null : _username.Text;
            string? password = string.IsNullOrEmpty(_password.Text) ? null : _password.Text;
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await _mqtt.ConnectAsync(new MqttConnectionOptions(_host.Text?.Trim() ?? "", port, Username: username, Password: password), timeout.Token);
            _activeTopic = topic; _activeProperty = property;
            if (_receive.IsToggled) await _mqtt.SubscribeAsync(topic, timeout.Token);
            _sendUpdates = _send.IsToggled;
            if (_sendUpdates) await _mqtt.PublishAsync(topic, _codec.Encode(property), timeout.Token);
            _mqttStatus.Text = "Connected";
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or IOException or MqttCommunicationException or MqttConfigurationException or MqttProtocolViolationException or System.Net.Sockets.SocketException or OperationCanceledException or TimeoutException)
        {
            _activeTopic = null; _activeProperty = null; _sendUpdates = false;
            _mqttStatus.Text = $"MQTT connection failed: {exception.Message}";
            if (_mqtt.IsConnected)
            {
                try { await _mqtt.DisconnectAsync(); }
                catch (Exception disconnect) when (disconnect is InvalidOperationException or IOException or MqttCommunicationException or MqttProtocolViolationException or System.Net.Sockets.SocketException or OperationCanceledException or TimeoutException) { _mqttStatus.Text += $" Disconnect failed: {disconnect.Message}"; }
            }
        }
        finally { _busy = false; UpdateControls(); }
    }

    private async void MqttDisconnectClicked(object? sender, EventArgs e)
    {
        if (_busy) return;
        _busy = true; UpdateControls();
        _activeTopic = null; _activeProperty = null; _sendUpdates = false;
        try { await _mqtt.DisconnectAsync(); _mqttStatus.Text = "Disconnected"; }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or MqttCommunicationException or MqttProtocolViolationException or System.Net.Sockets.SocketException or OperationCanceledException or TimeoutException) { _mqttStatus.Text = $"MQTT disconnect failed: {exception.Message}"; }
        finally { _busy = false; UpdateControls(); }
    }

    private void MqttReceived(object? sender, MqttMessageEventArgs e)
    {
        Log($"MQTT received [{e.Topic}]: {e.Payload}");
        var property = _activeProperty;
        if (property is null || e.Topic != _activeTopic) return;
        try { _receivingMqtt.Value = true; _codec.DecodeAndSet(property, e.Payload); }
        catch (Exception exception) when (exception is InvalidDataException or FormatException or ArgumentException or System.Text.Json.JsonException) { Status($"MQTT receive failed: {exception.Message}"); }
        finally { _receivingMqtt.Value = false; }
    }

    private async void VariableChanged(object? sender, VariableChanged e)
    {
        var topic = _activeTopic;
        if (_receivingMqtt.Value || !_sendUpdates || topic is null || e.Name != _activeProperty) return;
        try
        {
            string payload = _codec.EncodeValue(e.Name, e.NewValue);
            await _mqtt.PublishAsync(topic, payload);
            Log($"MQTT sent [{topic}]: {payload}");
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or IOException or MqttCommunicationException or MqttProtocolViolationException or System.Net.Sockets.SocketException or OperationCanceledException or TimeoutException)
        { Status($"MQTT publish failed: {exception.Message}"); }
    }

    private void SerialReceived(object? sender, CommunicationMessageEventArgs e) => Log($"Serial received: {e.Message}");
    private void SerialSent(object? sender, CommunicationMessageEventArgs e) => Log($"Serial sent: {e.Message}");
    private void SerialError(object? sender, CommunicationErrorEventArgs e) => MainThread.BeginInvokeOnMainThread(() => { if (!_disposed) { _serialStatus.Text = e.Message; AddLog($"Serial: {e.Message}"); } });
    private void MqttError(object? sender, MqttErrorEventArgs e) => Status($"MQTT: {e.Exception.Message}");
    private void MqttDisconnected(object? sender, MqttDisconnectedEventArgs e) => MainThread.BeginInvokeOnMainThread(() =>
    {
        if (_disposed || !e.IsUnexpected || _mqtt.IsConnected) return;
        _activeTopic = null; _activeProperty = null; _sendUpdates = false;
        _mqttStatus.Text = $"Disconnected: {e.Reason ?? e.Exception?.Message ?? "connection lost"}";
        UpdateControls();
    });
    private void Status(string text) => MainThread.BeginInvokeOnMainThread(() => { if (!_disposed) { _mqttStatus.Text = text; AddLog(text); } });
    private void Log(string text) => MainThread.BeginInvokeOnMainThread(() => { if (!_disposed) AddLog(text); });
    private void AddLog(string text) { _messages.Enqueue(text.Length > 4096 ? text[..4096] + "..." : text); while (_messages.Count > 200) _messages.Dequeue(); _log.Text = string.Join(Environment.NewLine, _messages); }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _variables.VariableChanged -= VariableChanged;
        _mqtt.MessageReceived -= MqttReceived;
        _mqtt.Disconnected -= MqttDisconnected;
        _mqtt.Error -= MqttError;
        try
        {
            if (_serial is not null)
            {
                _serial.ErrorOccurred -= SerialError; _serial.MessageReceived -= SerialReceived; _serial.MessageSent -= SerialSent;
                _serial.Dispose();
            }
        }
        finally { _mqtt.Dispose(); }
    }
}
