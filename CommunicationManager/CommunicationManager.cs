using CommunicationManager.Interfaces;
using VariabeleManager.Interfaces;
using System.Globalization;
using System.Text.Json;

namespace CommunicationManager;

/// <summary>Exchanges mapped property values with external devices over a serial connection.</summary>
/// <remarks>Lines use the <c>!externalName:value</c> format. Incoming values update matching properties; optionally, initial values and subsequent property changes are sent to the device. Supported values include primitive, date/time, color, struct, and typed-array properties.</remarks>
public sealed class CommunicationManager : IDisposable
{
    private readonly IVariableHandler _variableHandler;
    private readonly IStructTypeRegistry _structTypeRegistry;
    private readonly ISerialPortDevice _serialPortDevice;
    private readonly object _syncRoot = new();
    private readonly object _reviewGate = new();
    private readonly AsyncLocal<string?> _propertyBeingUpdatedByDevice = new();
    private CommunicationPropertyRoute[] _routes = [];
    private string _connectionName = string.Empty;
    private readonly Dictionary<string, CommunicationComplexValueEventArgs> _pendingComplexValues = new(StringComparer.Ordinal);
    private readonly HashSet<string> _dismissedComplexValues = new(StringComparer.Ordinal);
    private bool _isRunning;
    private bool _disposed;

    /// <summary>Creates a manager using the shared property store, struct registry, and serial device.</summary>
    /// <param name="variableHandler">The document property store to read and update.</param>
    /// <param name="structTypeRegistry">The registry used to parse and serialize structured values.</param>
    /// <param name="serialPortDevice">The serial device used for port discovery and communication.</param>
    /// <exception cref="ArgumentNullException">A dependency is null.</exception>
    public CommunicationManager(
        IVariableHandler variableHandler,
        IStructTypeRegistry structTypeRegistry,
        ISerialPortDevice serialPortDevice)
    {
        _variableHandler = variableHandler ?? throw new ArgumentNullException(nameof(variableHandler));
        _structTypeRegistry = structTypeRegistry ?? throw new ArgumentNullException(nameof(structTypeRegistry));
        _serialPortDevice = serialPortDevice ?? throw new ArgumentNullException(nameof(serialPortDevice));
    }

    /// <summary>Occurs when a communication or value-conversion error is reported.</summary>
    public event EventHandler<CommunicationErrorEventArgs>? ErrorOccurred;

    /// <summary>Occurs when a complete incoming serial line is received while running.</summary>
    public event EventHandler<CommunicationMessageEventArgs>? MessageReceived;

    /// <summary>Occurs when a serial line is successfully written.</summary>
    public event EventHandler<CommunicationMessageEventArgs>? MessageSent;

    /// <summary>Occurs when an unmapped incoming message creates or identifies a property route.</summary>
    public event EventHandler<CommunicationPropertyDiscoveredEventArgs>? PropertyDiscovered;

    /// <summary>Occurs when an incoming value needs review before a property is created.</summary>
    public event EventHandler<CommunicationComplexValueEventArgs>? ComplexValueDiscovered;

    /// <summary>Gets serial ports currently available on the system.</summary>
    /// <returns>The available port names.</returns>
    public IReadOnlyList<string> GetPortNames() => _serialPortDevice.GetPortNames();

    /// <summary>Gets whether this manager currently has an active serial connection.</summary>
    public bool IsRunning
    {
        get
        {
            lock (_syncRoot)
            {
                return _isRunning;
            }
        }
    }

    /// <summary>Opens a serial connection and applies the supplied property mappings.</summary>
    /// <param name="portName">The name of the serial port to open.</param>
    /// <param name="baudRate">The communication rate, in bits per second.</param>
    /// <param name="routes">Mappings between protocol names and document properties. Each external name must be unique, trimmed, and omit protocol delimiters and line breaks.</param>
    /// <param name="connectionName">Optional group name for newly discovered properties.</param>
    /// <exception cref="ObjectDisposedException">The manager has been disposed.</exception>
    /// <exception cref="ArgumentException">The port name or a route name is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The baud rate is not positive.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="routes"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The manager is already running.</exception>
    /// <exception cref="IOException">The serial port could not be opened.</exception>
    /// <exception cref="UnauthorizedAccessException">Access to the serial port is denied.</exception>
    /// <exception cref="PlatformNotSupportedException">Serial communication is not supported on this platform.</exception>
    public void Start(
        string portName,
        int baudRate,
        IEnumerable<CommunicationPropertyRoute> routes,
        string? connectionName = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(portName);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(baudRate);
        ArgumentNullException.ThrowIfNull(routes);
        connectionName = connectionName?.Trim() ?? string.Empty;
        if (connectionName.Contains('\r') || connectionName.Contains('\n'))
            throw new ArgumentException("The connection name cannot contain line breaks.", nameof(connectionName));

        var configuredRoutes = routes.ToArray();
        ValidateRoutes(configuredRoutes);

        lock (_syncRoot)
        {
            if (_isRunning)
            {
                throw new InvalidOperationException("The communication manager is already running.");
            }

            _routes = configuredRoutes;
            _connectionName = connectionName;
            _isRunning = true;
            _variableHandler.VariableChanged += OnVariableChanged;
        }

        _serialPortDevice.MessageReceived += OnMessageReceived;
        _serialPortDevice.MessageSent += OnMessageSent;
        _serialPortDevice.ErrorOccurred += OnDeviceErrorOccurred;
        try
        {
            _serialPortDevice.Open(portName, baudRate);
        }
        catch
        {
            _serialPortDevice.MessageReceived -= OnMessageReceived;
            _serialPortDevice.MessageSent -= OnMessageSent;
            _serialPortDevice.ErrorOccurred -= OnDeviceErrorOccurred;
            lock (_syncRoot)
            {
                _routes = [];
                _isRunning = false;
                _variableHandler.VariableChanged -= OnVariableChanged;
            }

            throw;
        }

        foreach (var route in configuredRoutes.Where(route => route.SendUpdates && !route.IsNotMapped))
        {
            SendCurrentValue(route);
        }
    }

    /// <summary>Atomically replaces the mappings of a running connection.</summary>
    /// <param name="routes">The complete edited mapping list.</param>
    /// <param name="knownExternalNames">Active mapping names already observed by the editor.</param>
    /// <returns>Pending message names resolved by explicit mappings.</returns>
    public IReadOnlyList<string> ApplyRoutes(IEnumerable<CommunicationPropertyRoute> routes, IReadOnlyCollection<string> knownExternalNames)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(routes);
        ArgumentNullException.ThrowIfNull(knownExternalNames);
        var configuredRoutes = routes.ToArray();
        ValidateRoutes(configuredRoutes);
        CommunicationPropertyRoute[] previous;
        string[] resolved;
        lock (_reviewGate)
        lock (_syncRoot)
        {
            if (!_isRunning) throw new InvalidOperationException("Connect before applying mappings.");
            var names = configuredRoutes.Select(route => route.ExternalName).ToHashSet(StringComparer.Ordinal);
            if (_routes.Any(route => !names.Contains(route.ExternalName) && !knownExternalNames.Contains(route.ExternalName, StringComparer.Ordinal)))
                throw new InvalidOperationException("A new mapping was discovered while editing. Wait for it to appear and apply again.");
            var ignored = configuredRoutes.FirstOrDefault(route => !route.IsNotMapped && _dismissedComplexValues.Contains(route.ExternalName));
            if (ignored is not null)
                throw new InvalidOperationException($"Message '{ignored.ExternalName}' is ignored until reconnect.");
            var pendingRoutes = configuredRoutes.Where(route => _pendingComplexValues.ContainsKey(route.ExternalName)).ToArray();
            var properties = _variableHandler.GetVariableNames().ToHashSet(StringComparer.Ordinal);
            var missing = pendingRoutes.FirstOrDefault(route => !route.IsNotMapped && !properties.Contains(route.PropertyName));
            if (missing is not null)
                throw new InvalidOperationException($"Message '{missing.ExternalName}' is awaiting review; map it to an existing property or complete the review.");
            resolved = pendingRoutes.Select(route => route.ExternalName).ToArray();
            foreach (var name in resolved) _pendingComplexValues.Remove(name);
            foreach (var route in configuredRoutes.Where(route => route.IsNotMapped)) _dismissedComplexValues.Remove(route.ExternalName);
            previous = _routes;
            _routes = configuredRoutes;
        }
        foreach (var route in configuredRoutes.Where(route => route.SendUpdates && !route.IsNotMapped))
        {
            var old = previous.FirstOrDefault(item => item.ExternalName == route.ExternalName);
            if (old is null || old.IsNotMapped || !old.SendUpdates || old.PropertyName != route.PropertyName || !SameArrayMapping(old.ArrayMapping, route.ArrayMapping))
                SendCurrentValue(route);
        }
        return resolved;
    }

    private static bool SameArrayMapping(CommunicationArrayStructMapping? left, CommunicationArrayStructMapping? right) =>
        left is null ? right is null : right is not null && left.SendAsArray == right.SendAsArray && left.Fields.SequenceEqual(right.Fields);

    /// <summary>Sends a direct, unmapped line to the connected device.</summary>
    /// <param name="message">The message text, without line breaks.</param>
    /// <exception cref="ObjectDisposedException">The manager has been disposed.</exception>
    /// <exception cref="ArgumentException">The message is empty or contains a line break.</exception>
    /// <exception cref="InvalidOperationException">The manager is not connected.</exception>
    /// <exception cref="IOException">The message could not be written to the serial device.</exception>
    /// <exception cref="UnauthorizedAccessException">Access to the serial device is denied.</exception>
    public void SendMessage(string message)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        if (message.Contains('\r') || message.Contains('\n'))
        {
            throw new ArgumentException("A direct message must not contain a line break.", nameof(message));
        }

        if (!IsRunning)
        {
            throw new InvalidOperationException("Connect to a serial port before sending a direct message.");
        }

        _serialPortDevice.WriteLine(message);
    }

    /// <summary>Stops communication, clears the active mappings, and closes the serial device.</summary>
    public void Stop()
    {
        lock (_reviewGate)
        {
            lock (_syncRoot)
            {
                _isRunning = false;
                _variableHandler.VariableChanged -= OnVariableChanged;
                _routes = [];
                _pendingComplexValues.Clear();
                _dismissedComplexValues.Clear();
            }
        }

        _serialPortDevice.MessageReceived -= OnMessageReceived;
        _serialPortDevice.MessageSent -= OnMessageSent;
        _serialPortDevice.ErrorOccurred -= OnDeviceErrorOccurred;
        _serialPortDevice.Close();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            Stop();
        }
        finally
        {
            _variableHandler.VariableChanged -= OnVariableChanged;
            _serialPortDevice.Dispose();
            _disposed = true;
        }
    }

    private void ValidateRoutes(IReadOnlyCollection<CommunicationPropertyRoute> routes)
    {
        var externalNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var route in routes)
        {
            ArgumentNullException.ThrowIfNull(route);
            ArgumentException.ThrowIfNullOrWhiteSpace(route.ExternalName);
            if (!route.IsNotMapped) ArgumentException.ThrowIfNullOrWhiteSpace(route.PropertyName);

            if (route.ExternalName != route.ExternalName.Trim() ||
                route.ExternalName.IndexOfAny(['!', ':', '\r', '\n']) >= 0)
            {
                throw new ArgumentException(
                    $"External name '{route.ExternalName}' must not contain '!', ':', or line breaks, and must not have surrounding whitespace.",
                    nameof(routes));
            }

            if (!externalNames.Add(route.ExternalName))
            {
                throw new ArgumentException($"External name '{route.ExternalName}' is configured more than once.", nameof(routes));
            }
            if (!route.IsNotMapped && route.ArrayMapping is not null)
            {
                if (!_variableHandler.TryGet<StructValue>(route.PropertyName, out var structure) || structure is null)
                    throw new InvalidDataException($"Array mapping for '{route.PropertyName}' requires an existing struct property.");
                var definition = _structTypeRegistry.GetDefinitions().FirstOrDefault(item => item.Name == structure.TypeName)
                    ?? throw new InvalidDataException($"Struct type '{structure.TypeName}' no longer exists.");
                ArrayStructConversion.Validate(route.ArrayMapping, definition);
            }
        }
    }

    private void OnMessageReceived(object? sender, CommunicationMessageEventArgs eventArgs)
    {
        if (!IsRunning)
        {
            return;
        }

        MessageReceived?.Invoke(this, eventArgs);
        var line = eventArgs.Message;
        if (!line.StartsWith('!'))
        {
            ReportError("Received a serial message that does not start with '!'.");
            return;
        }

        var separatorIndex = line.IndexOf(':');
        if (separatorIndex < 2)
        {
            ReportError("Received a serial message without an external name and ':'.");
            return;
        }

        var externalName = line[1..separatorIndex].Trim();
        if (externalName.Length == 0)
        {
            ReportError("Received a serial message with an empty external name.");
            return;
        }

        var arguments = line[(separatorIndex + 1)..].Trim();
        if (arguments.Length == 0)
        {
            return;
        }

        var route = GetRoutes().FirstOrDefault(candidate =>
            string.Equals(candidate.ExternalName, externalName, StringComparison.Ordinal));
        if (route is null)
        {
            route = DiscoverPropertyRoute(externalName, arguments);
        }

        if (route is not null && !route.IsNotMapped) ApplyIncomingValue(route, arguments);
    }

    private CommunicationPropertyRoute? DiscoverPropertyRoute(string externalName, string arguments)
    {
        lock (_syncRoot)
        {
            if (!_isRunning) return null;
            var existingRoute = _routes.FirstOrDefault(candidate =>
                string.Equals(candidate.ExternalName, externalName, StringComparison.Ordinal));
            if (existingRoute is not null)
            {
                return existingRoute;
            }

            if (_pendingComplexValues.ContainsKey(externalName) || _dismissedComplexValues.Contains(externalName)) return null;
            var propertyName = GetDiscoveredPropertyName(externalName);
            if (_connectionName.Length > 0 && string.IsNullOrWhiteSpace(externalName.Replace('_', ' ')))
            {
                ReportError($"Message '{externalName}' cannot form a property name after replacing underscores with spaces; add an explicit mapping.");
                return null;
            }
            var propertyNames = _variableHandler.GetVariableNames().ToHashSet(StringComparer.Ordinal);
            if (_connectionName.Length > 0 || !propertyNames.Contains(propertyName))
            {
                if (_pendingComplexValues.Count + _dismissedComplexValues.Count >= 100)
                {
                    ReportError("The connection has reached its limit of 100 message names; reconnect to review new names.");
                    return null;
                }
                var pending = new CommunicationComplexValueEventArgs(externalName, arguments, IsComplexJson(arguments));
                _pendingComplexValues.Add(externalName, pending);
                ComplexValueDiscovered?.Invoke(this, pending);
                ReportError($"Message '{externalName}' is waiting for review in Communication Manager or Communication Log.", pending);
                return null;
            }

            var discoveredRoute = new CommunicationPropertyRoute(propertyName, propertyName, false);
            _routes = [.. _routes, discoveredRoute];
            PropertyDiscovered?.Invoke(this, new CommunicationPropertyDiscoveredEventArgs(externalName, propertyName));
            return discoveredRoute;
        }
    }

    /// <summary>Returns the property name proposed for an incoming message on the active connection.</summary>
    public string GetDiscoveredPropertyName(string externalName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(externalName);
        lock (_syncRoot)
            return _connectionName.Length == 0 ? externalName : $"{_connectionName}_{externalName.Replace('_', ' ').Trim()}";
    }

    private static bool IsComplexJson(string arguments)
    {
        if (arguments[0] is not ('{' or '[')) return false;
        try
        {
            using var document = JsonDocument.Parse(arguments);
            return document.RootElement.ValueKind is JsonValueKind.Object or JsonValueKind.Array;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>Gets the current struct definitions for preparing a review.</summary>
    public IReadOnlyList<StructTypeDefinition> GetStructDefinitions() => _structTypeRegistry.GetDefinitions();

    /// <summary>Checks whether the given review is still pending.</summary>
    public bool IsComplexValuePending(CommunicationComplexValueEventArgs value)
    {
        lock (_syncRoot) return _pendingComplexValues.TryGetValue(value.ExternalName, out var pending) && pending.Id == value.Id;
    }

    /// <summary>Dismisses a pending message until this connection is restarted.</summary>
    public void DismissComplexValue(string externalName)
    {
        lock (_reviewGate)
        lock (_syncRoot)
        {
            if (!_pendingComplexValues.Remove(externalName)) throw new InvalidOperationException("The message is no longer awaiting review.");
            _dismissedComplexValues.Add(externalName);
        }
    }

    /// <summary>Persistently ignores an incoming name without creating a property.</summary>
    public void IgnoreComplexValue(string externalName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(externalName);
        lock (_reviewGate)
        lock (_syncRoot)
        {
            if (!_isRunning || !_pendingComplexValues.Remove(externalName))
                throw new InvalidOperationException("The message is no longer awaiting review.");
            _routes = [.. _routes, new CommunicationPropertyRoute(externalName, string.Empty, false, IsNotMapped: true)];
        }
        PropertyDiscovered?.Invoke(this, new CommunicationPropertyDiscoveredEventArgs(externalName, string.Empty, IsNotMapped: true));
    }

    /// <summary>Creates a reviewed property and route from the first pending message.</summary>
    public void AcceptComplexValue(string externalName, string typeName, IReadOnlyList<StructTypeDefinition> newDefinitions, bool asText = false, CommunicationArrayStructMapping? arrayMapping = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(externalName);
        ArgumentNullException.ThrowIfNull(newDefinitions);
        lock (_reviewGate)
        lock (_structTypeRegistry)
        {
            CommunicationComplexValueEventArgs pending;
            lock (_syncRoot)
            {
                if (!_isRunning || !_pendingComplexValues.TryGetValue(externalName, out pending!))
                    throw new InvalidOperationException("The message is no longer awaiting review. Reconnect and receive it again.");
            }
            var propertyName = GetDiscoveredPropertyName(externalName);
            if (_variableHandler.GetVariableNames().Contains(propertyName, StringComparer.Ordinal))
                throw new InvalidOperationException($"Property '{propertyName}' already exists; no property was created. Add an explicit mapping to use an existing property.");
            var existing = _structTypeRegistry.GetDefinitions();
            var names = existing.Select(definition => definition.Name).ToHashSet(StringComparer.Ordinal);
            if (newDefinitions.Any(definition => !names.Add(definition.Name.Trim())))
                throw new InvalidDataException("A proposed struct type name is already in use or appears more than once.");
            var definitions = existing.Concat(newDefinitions).ToArray();
            object value;
            if (asText)
            {
                if (newDefinitions.Count != 0 || arrayMapping is not null) throw new InvalidDataException("Text properties cannot add struct definitions or array mappings.");
                value = pending.Json;
            }
            else
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(typeName);
                if (pending.IsComplex)
                {
                    var json = pending.Json;
                    if (arrayMapping is not null)
                    {
                        var definition = definitions.FirstOrDefault(item => item.Name == typeName.Trim()) ?? throw new InvalidDataException("Select a defined struct type for the array mapping.");
                        json = ArrayStructConversion.ToObject(json, arrayMapping, definition);
                    }
                    value = _structTypeRegistry.ParseTypedValue(typeName.Trim(), json, definitions);
                    if (value is not (StructValue or ArrayValue)) throw new InvalidDataException("Choose a struct or array type.");
                }
                else
                {
                    if (newDefinitions.Count != 0 || arrayMapping is not null) throw new InvalidDataException("Scalar properties cannot add struct definitions or array mappings.");
                    value = ParseScalarValue(typeName.Trim(), pending.Json);
                }
            }
            if (newDefinitions.Count != 0) _structTypeRegistry.AddDefinitions(newDefinitions, existing);
            bool added;
            _propertyBeingUpdatedByDevice.Value = propertyName;
            try { added = _variableHandler.TryAdd(propertyName, value); }
            finally { _propertyBeingUpdatedByDevice.Value = null; }
            if (!added)
            {
                if (newDefinitions.Count != 0)
                {
                    try { RemoveProposedDefinitions(newDefinitions); }
                    catch (InvalidOperationException exception)
                    {
                        throw new InvalidOperationException($"Property '{propertyName}' was created elsewhere. Proposed struct definitions could not be removed: {exception.Message}", exception);
                    }
                }
                throw new InvalidOperationException($"Property '{propertyName}' already exists; no property was created. Add an explicit mapping to use an existing property.");
            }
            lock (_syncRoot)
            {
                _routes = [.. _routes, new CommunicationPropertyRoute(externalName, propertyName, false, arrayMapping)];
                _pendingComplexValues.Remove(externalName);
            }
            PropertyDiscovered?.Invoke(this, new CommunicationPropertyDiscoveredEventArgs(externalName, propertyName, arrayMapping));
        }
    }

    private void RemoveProposedDefinitions(IReadOnlyList<StructTypeDefinition> definitions)
    {
        var remaining = definitions.ToList();
        while (remaining.Count > 0)
        {
            var removed = false;
            InvalidOperationException? lastError = null;
            foreach (var proposed in remaining.ToArray())
            {
                var current = _structTypeRegistry.GetDefinitions().FirstOrDefault(item => item.Name == proposed.Name.Trim());
                if (current is not null && !current.Fields.SequenceEqual(proposed.Fields.Select(field => new StructFieldDefinition(field.Name.Trim(), field.TypeName.Trim()))))
                    throw new InvalidOperationException($"Struct type '{current.Name}' was changed during review.");
                try
                {
                    _structTypeRegistry.RemoveDefinition(proposed.Name.Trim());
                    remaining.Remove(proposed);
                    removed = true;
                }
                catch (InvalidOperationException exception) { lastError = exception; }
            }
            if (!removed) throw new InvalidOperationException("The proposed types are now in use.", lastError);
        }
    }

    /// <summary>Suggests a scalar property type using the serial protocol's inference rules.</summary>
    public static string InferScalarType(string arguments)
    {
        if (BooleanValueParser.TryParse(arguments, out _)) return "Boolean";
        if (int.TryParse(arguments, NumberStyles.Integer, CultureInfo.InvariantCulture, out _)) return "Integer";
        if (double.TryParse(arguments, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number)) return "Double";
        if (DateTime.TryParse(arguments, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out _) &&
            arguments.IndexOfAny(['-', '/', 'T']) >= 0) return "DateTime";
        if (TimeSpan.TryParse(arguments, CultureInfo.InvariantCulture, out _) && arguments.Contains(':')) return "TimeSpan";
        if (ColorValue.TryParse(arguments, out _)) return "Color";
        return "String";
    }

    private static object ParseScalarValue(string typeName, string arguments)
    {
        if (typeName == "String") return arguments;
        if (typeName == "Boolean" && BooleanValueParser.TryParseWithBinaryDigits(arguments, out var boolean)) return boolean;
        if (typeName == "Integer" && int.TryParse(arguments, NumberStyles.Integer, CultureInfo.InvariantCulture, out var integer)) return integer;
        if (typeName == "Double" && double.TryParse(arguments, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number)) return number;
        if (typeName == "DateTime" && DateTime.TryParse(arguments, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dateTime)) return dateTime;
        if (typeName == "TimeSpan" && TimeSpan.TryParse(arguments, CultureInfo.InvariantCulture, out var timeSpan)) return timeSpan;
        if (typeName == "Color" && ColorValue.TryParse(arguments, out var color)) return color;
        throw new InvalidDataException($"'{arguments}' is not a valid value for type '{typeName}'.");
    }

    private void ApplyIncomingValue(CommunicationPropertyRoute route, string arguments)
    {
        var propertyName = route.PropertyName;
        try
        {
            _propertyBeingUpdatedByDevice.Value = propertyName;
            if (route.ArrayMapping is not null)
            {
                try
                {
                    if (!_variableHandler.TryGet<StructValue>(propertyName, out var mappedStruct) || mappedStruct is null)
                        throw new InvalidDataException("The mapped property is not a struct.");
                    var definition = _structTypeRegistry.GetDefinitions().FirstOrDefault(item => item.Name == mappedStruct.TypeName)
                        ?? throw new InvalidDataException($"Struct type '{mappedStruct.TypeName}' no longer exists.");
                    var json = ArrayStructConversion.ToObject(arguments, route.ArrayMapping, definition);
                    _variableHandler.Set(propertyName, _structTypeRegistry.ParseValue(mappedStruct.TypeName, json));
                }
                catch (Exception exception) when (exception is JsonException or InvalidDataException or InvalidOperationException)
                {
                    ReportError($"Cannot apply array mapping for '{propertyName}': {exception.Message}");
                }
                return;
            }
            if (_variableHandler.TryGet<int>(propertyName, out _) &&
                int.TryParse(arguments, NumberStyles.Integer, CultureInfo.InvariantCulture, out var integer))
            {
                _variableHandler.Set(propertyName, integer);
                return;
            }

            if (_variableHandler.TryGet<double>(propertyName, out _) &&
                double.TryParse(arguments, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) &&
                double.IsFinite(number))
            {
                _variableHandler.Set(propertyName, number);
                return;
            }

            if (_variableHandler.TryGet<bool>(propertyName, out _) &&
                BooleanValueParser.TryParseWithBinaryDigits(arguments, out var boolean))
            {
                _variableHandler.Set(propertyName, boolean);
                return;
            }

            if (_variableHandler.TryGet<string>(propertyName, out _))
            {
                _variableHandler.Set(propertyName, arguments);
                return;
            }

            if (_variableHandler.TryGet<DateTime>(propertyName, out _) &&
                DateTime.TryParse(arguments, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dateTime))
            {
                _variableHandler.Set(propertyName, dateTime);
                return;
            }

            if (_variableHandler.TryGet<TimeSpan>(propertyName, out _) &&
                TimeSpan.TryParse(arguments, CultureInfo.InvariantCulture, out var timeSpan))
            {
                _variableHandler.Set(propertyName, timeSpan);
                return;
            }

            if (_variableHandler.TryGet<System.Drawing.Color>(propertyName, out _) && ColorValue.TryParse(arguments, out var color))
            {
                _variableHandler.Set(propertyName, color);
                return;
            }

            if (_variableHandler.TryGet<StructValue>(propertyName, out var structure) && structure is not null)
            {
                try
                {
                    _variableHandler.Set(propertyName, _structTypeRegistry.ParseValue(structure.TypeName, arguments));
                    return;
                }
                catch (Exception exception) when (exception is JsonException or InvalidDataException or InvalidOperationException)
                {
                    ReportError($"'{arguments}' is not a valid value for struct property '{propertyName}': {exception.Message}");
                    return;
                }
            }

            if (_variableHandler.TryGet<ArrayValue>(propertyName, out var array) && array is not null)
            {
                try
                {
                    _variableHandler.Set(propertyName, _structTypeRegistry.ParseTypedValue(
                        $"{array.ElementTypeName}[]", arguments));
                    return;
                }
                catch (Exception exception) when (exception is JsonException or InvalidDataException or InvalidOperationException)
                {
                    ReportError($"'{arguments}' is not a valid value for array property '{propertyName}': {exception.Message}");
                    return;
                }
            }

            if (_variableHandler.GetVariableNames().Contains(propertyName, StringComparer.Ordinal))
            {
                ReportError($"'{arguments}' is not a valid value for property '{propertyName}'.");
            }
            else
            {
                ReportError($"Property '{propertyName}' does not exist.");
            }
        }
        finally
        {
            _propertyBeingUpdatedByDevice.Value = null;
        }
    }

    private void OnVariableChanged(object? sender, VariableChanged change)
    {
        if (change.NewValue is null || !IsRunning)
        {
            return;
        }

        var propertyBeingUpdatedByDevice = _propertyBeingUpdatedByDevice.Value;
        var isIncomingValue = string.Equals(propertyBeingUpdatedByDevice, change.Name, StringComparison.Ordinal);
        var routes = GetRoutes().Where(route => route.SendUpdates && !route.IsNotMapped).ToArray();
        var matchingRoutes = routes.Where(route =>
            string.Equals(route.PropertyName, change.Name, StringComparison.Ordinal)).ToArray();
        if (!isIncomingValue && matchingRoutes.Length > 0 &&
            !(propertyBeingUpdatedByDevice?.StartsWith($"{change.Name}.", StringComparison.Ordinal) ?? false))
        {
            foreach (var route in matchingRoutes)
            {
                SendValue(route, change.NewValue);
            }
        }

        var candidates = new List<(string PropertyName, StructValue Value, string MemberPath)>();
        foreach (var propertyName in routes.Select(route => route.PropertyName).Distinct(StringComparer.Ordinal))
        {
            if (!_variableHandler.TryGet<StructValue>(propertyName, out var structure) || structure is null)
            {
                continue;
            }

            var memberName = change.Name.StartsWith($"{propertyName}.", StringComparison.Ordinal)
                ? change.Name[(propertyName.Length + 1)..]
                : change.Name;
            candidates.AddRange(_structTypeRegistry.FindMemberPaths(structure, memberName)
                .Select(memberPath => (propertyName, structure, memberPath)));
        }

        var distinctCandidates = candidates
            .DistinctBy(candidate => (candidate.PropertyName, candidate.MemberPath))
            .ToArray();
        if (distinctCandidates.Length == 0)
        {
            return;
        }

        if (distinctCandidates.Length > 1)
        {
            ReportError($"Member property '{change.Name}' matches more than one field in mapped structs; use a qualified member name.");
            return;
        }

        var candidate = distinctCandidates[0];
        var previousPropertyBeingUpdatedByDevice = _propertyBeingUpdatedByDevice.Value;
        try
        {
            if (previousPropertyBeingUpdatedByDevice is not null)
            {
                _propertyBeingUpdatedByDevice.Value = $"{candidate.PropertyName}.{candidate.MemberPath}";
            }

            _variableHandler.Set(candidate.PropertyName,
                _structTypeRegistry.UpdateMemberValue(candidate.Value, candidate.MemberPath, change.NewValue));
        }
        catch (InvalidDataException exception)
        {
            ReportError($"Unable to update mapped struct '{candidate.PropertyName}' from member '{change.Name}': {exception.Message}");
        }
        finally
        {
            _propertyBeingUpdatedByDevice.Value = previousPropertyBeingUpdatedByDevice;
        }
    }

    private void SendCurrentValue(CommunicationPropertyRoute route)
    {
        if (_variableHandler.TryGet<int>(route.PropertyName, out var integer))
        {
            SendValue(route, integer);
        }
        else if (_variableHandler.TryGet<double>(route.PropertyName, out var number))
        {
            SendValue(route, number);
        }
        else if (_variableHandler.TryGet<bool>(route.PropertyName, out var boolean))
        {
            SendValue(route, boolean);
        }
        else if (_variableHandler.TryGet<string>(route.PropertyName, out var text))
        {
            SendValue(route, text);
        }
        else if (_variableHandler.TryGet<DateTime>(route.PropertyName, out var dateTime))
        {
            SendValue(route, dateTime);
        }
        else if (_variableHandler.TryGet<TimeSpan>(route.PropertyName, out var timeSpan))
        {
            SendValue(route, timeSpan);
        }
        else if (_variableHandler.TryGet<System.Drawing.Color>(route.PropertyName, out var color))
        {
            SendValue(route, color);
        }
        else if (_variableHandler.TryGet<StructValue>(route.PropertyName, out var structure) && structure is not null)
        {
            SendValue(route, structure);
        }
        else if (_variableHandler.TryGet<ArrayValue>(route.PropertyName, out var array) && array is not null)
        {
            SendValue(route, array);
        }
        else
        {
            ReportError($"Property '{route.PropertyName}' does not exist or has an unsupported type.");
        }
    }

    private void SendValue(CommunicationPropertyRoute route, object? value)
    {
        string? formattedValue;
        try
        {
            if (route.ArrayMapping is not null && value is not StructValue)
                throw new InvalidDataException("An array-to-struct mapping requires a struct property.");
            formattedValue = value switch
            {
                int integer => integer.ToString(CultureInfo.InvariantCulture),
                double number when double.IsFinite(number) => number.ToString("R", CultureInfo.InvariantCulture),
                bool boolean => boolean ? "True" : "False",
                string text => text,
                DateTime dateTime => dateTime.ToString("O", CultureInfo.InvariantCulture),
                TimeSpan timeSpan => timeSpan.ToString("c", CultureInfo.InvariantCulture),
                System.Drawing.Color color => ColorValue.Format(color),
                StructValue structure when route.ArrayMapping?.SendAsArray == true => ArrayStructConversion.ToArray(
                    _structTypeRegistry.SerializeValue(structure), route.ArrayMapping,
                    _structTypeRegistry.GetDefinitions().FirstOrDefault(item => item.Name == structure.TypeName)
                        ?? throw new InvalidDataException($"Struct type '{structure.TypeName}' no longer exists.")),
                StructValue structure => _structTypeRegistry.SerializeValue(structure),
                ArrayValue array => _structTypeRegistry.SerializeTypedValue($"{array.ElementTypeName}[]", array),
                _ => null
            };
        }
        catch (Exception exception) when (exception is InvalidDataException or InvalidOperationException or NotSupportedException)
        {
            ReportError($"Property '{route.PropertyName}' cannot be sent: {exception.Message}");
            return;
        }

        if (formattedValue is null)
        {
            ReportError($"Property '{route.PropertyName}' has a value that cannot be sent.");
            return;
        }

        try
        {
            _serialPortDevice.WriteLine($"!{route.ExternalName}:{formattedValue}");
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            ReportError(exception.Message);
        }
    }

    private CommunicationPropertyRoute[] GetRoutes()
    {
        lock (_syncRoot)
        {
            return _routes;
        }
    }

    private void OnMessageSent(object? sender, CommunicationMessageEventArgs eventArgs) => MessageSent?.Invoke(this, eventArgs);

    private void OnDeviceErrorOccurred(object? sender, CommunicationErrorEventArgs eventArgs) => ReportError(eventArgs.Message);

    private void ReportError(string message, CommunicationComplexValueEventArgs? pendingReview = null) =>
        ErrorOccurred?.Invoke(this, new CommunicationErrorEventArgs(message, pendingReview));
}
