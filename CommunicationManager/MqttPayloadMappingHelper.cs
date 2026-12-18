using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using VariabeleManager.Interfaces;

namespace CommunicationManager;

/// <summary>Defines how selectors in one MQTT send or receive mapping group address a payload.</summary>
public enum MqttPayloadFormat
{
    /// <summary>The entire payload is one text value; the group must contain exactly one mapping with an empty selector.</summary>
    Text,
    /// <summary>RFC 4180 CSV text. Selectors are zero-based field indexes.</summary>
    Delimited,
    /// <summary>URI query-style key=value pairs separated by ampersands. Selectors are decoded keys.</summary>
    Named,
    /// <summary>JSON values selected by RFC 6901 JSON Pointers. An empty pointer selects the whole document.</summary>
    Json
}

/// <summary>Maps one payload selector to an existing top-level variable name.</summary>
/// <param name="Selector">Empty for the whole Text payload; CSV field index; Named key; or JSON Pointer.</param>
/// <param name="PropertyName">The existing top-level variable name.</param>
public sealed record MqttPayloadMapping(string Selector, string PropertyName);

/// <summary>A group of mappings sharing one format. Use separate groups for send and receive.</summary>
/// <param name="Format">The payload format used by every mapping in this group.</param>
/// <param name="Mappings">Mappings for existing top-level variables.</param>
public sealed record MqttPayloadGroup(MqttPayloadFormat Format, IReadOnlyList<MqttPayloadMapping> Mappings);

/// <summary>A fully parsed update. Parsing does not mutate variables or raise variable-change events.</summary>
public sealed record MqttPayloadUpdate(string PropertyName, object Value);

/// <summary>
/// Composes MQTT payloads from existing variables and parses incoming payloads into validated updates.
/// Call <see cref="Parse"/> to validate a complete receive group before calling <see cref="Apply"/>;
/// Apply parses the full group first, then stores each value. The variable store has no multi-variable
/// transaction API, so concurrent removal or a failure during Set can still leave a partial application.
/// </summary>
public sealed class MqttPayloadMappingHelper
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };
    private readonly IVariableHandler _variables;
    private readonly IStructTypeRegistry _registry;
    private readonly MqttValueCodec _codec;

    public MqttPayloadMappingHelper(IVariableHandler variables, IStructTypeRegistry registry)
    {
        _variables = variables ?? throw new ArgumentNullException(nameof(variables));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _codec = new MqttValueCodec(variables, registry);
    }

    /// <summary>Composes a complete payload from the current values of all mapped existing variables.</summary>
    public string Compose(MqttPayloadGroup group) => ComposeCore(group, null);

    /// <summary>
    /// Composes a payload using a pending value for one mapped property without storing it first.
    /// Useful for rapid change notifications where the variable store may not yet reflect the event value.
    /// </summary>
    public string Compose(MqttPayloadGroup group, string changedPropertyName, object? changedValue)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(changedPropertyName);
        return ComposeCore(group, new Dictionary<string, object?>(StringComparer.Ordinal) { [changedPropertyName] = changedValue });
    }

    private string ComposeCore(MqttPayloadGroup group, IReadOnlyDictionary<string, object?>? overrides)
    {
        var mappings = ValidateGroup(group);
        if (overrides is not null && mappings.All(mapping => mapping.PropertyName != overrides.Keys.Single()))
            throw new InvalidDataException("The changed property must be mapped in the payload group.");
        return group.Format switch
        {
            MqttPayloadFormat.Text => Encode(mappings[0].PropertyName, overrides),
            MqttPayloadFormat.Delimited => ComposeDelimited(mappings, overrides),
            MqttPayloadFormat.Named => ComposeNamed(mappings, overrides),
            MqttPayloadFormat.Json => ComposeJson(mappings, overrides),
            _ => throw new InvalidDataException("The MQTT payload format is unsupported.")
        };
    }

    /// <summary>
    /// Parses and type-checks every mapped value without changing variables or firing their events.
    /// Callers may inspect or defer the returned operations before applying them.
    /// </summary>
    public IReadOnlyList<MqttPayloadUpdate> Parse(MqttPayloadGroup group, string payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        var mappings = ValidateGroup(group);
        Dictionary<MqttPayloadMapping, object> selected = group.Format switch
        {
            MqttPayloadFormat.Text => new() { [mappings[0]] = payload },
            MqttPayloadFormat.Delimited => ParseDelimited(mappings, payload).ToDictionary(pair => pair.Key, pair => (object)pair.Value),
            MqttPayloadFormat.Named => ParseNamed(mappings, payload).ToDictionary(pair => pair.Key, pair => (object)pair.Value),
            MqttPayloadFormat.Json => ParseJson(mappings, payload).ToDictionary(pair => pair.Key, pair => (object)pair.Value),
            _ => throw new InvalidDataException("The MQTT payload format is unsupported.")
        };

        var updates = new List<MqttPayloadUpdate>(mappings.Count);
        foreach (var mapping in mappings)
        {
            if (!selected.TryGetValue(mapping, out var raw))
                throw new InvalidDataException($"The payload does not contain selector '{mapping.Selector}'.");
            if (!_variables.TryGet<object>(mapping.PropertyName, out var current) || current is null)
                throw new InvalidDataException($"Variable '{mapping.PropertyName}' does not exist or has no value.");
            var value = group.Format == MqttPayloadFormat.Json
                ? ParseJsonValue(mapping.PropertyName, current, (JsonElement)raw)
                : ParseTextValue(mapping.PropertyName, current, (string)raw);
            updates.Add(new MqttPayloadUpdate(mapping.PropertyName, value));
        }
        return updates.AsReadOnly();
    }

    /// <summary>Parses and validates the whole group before applying any variable updates.</summary>
    public void Apply(MqttPayloadGroup group, string payload)
    {
        var updates = Parse(group, payload);
        foreach (var update in updates)
            _variables.Set(update.PropertyName, update.Value);
    }

    /// <summary>Validates selectors and mapping relationships without applying a payload.</summary>
    public static void Validate(MqttPayloadGroup group) => ValidateGroup(group);

    private static List<MqttPayloadMapping> ValidateGroup(MqttPayloadGroup group)
    {
        ArgumentNullException.ThrowIfNull(group);
        if (group.Mappings is null || group.Mappings.Count == 0 || group.Mappings.Any(mapping => mapping is null))
            throw new InvalidDataException("A mapping group must contain at least one valid mapping.");
        if (!Enum.IsDefined(group.Format))
            throw new InvalidDataException("The MQTT payload format is unsupported.");

        var mappings = group.Mappings.ToList();
        if (mappings.Any(mapping => string.IsNullOrWhiteSpace(mapping.PropertyName) || mapping.Selector is null))
            throw new InvalidDataException("Each mapping needs a selector and an existing top-level property name.");
        if (mappings.Select(mapping => mapping.PropertyName).Distinct(StringComparer.Ordinal).Count() != mappings.Count)
            throw new InvalidDataException("A property can be mapped only once in a group.");

        switch (group.Format)
        {
            case MqttPayloadFormat.Text:
                if (mappings.Count != 1 || mappings[0].Selector.Length != 0)
                    throw new InvalidDataException("Text format requires exactly one mapping with an empty selector.");
                break;
            case MqttPayloadFormat.Delimited:
                foreach (var mapping in mappings)
                    if (!TryParseFieldIndex(mapping.Selector, out _))
                        throw new InvalidDataException($"CSV selector '{mapping.Selector}' must be a nonnegative zero-based field index.");
                EnsureUniqueSelectors(mappings);
                break;
            case MqttPayloadFormat.Named:
                if (mappings.Any(mapping => mapping.Selector.Length == 0))
                    throw new InvalidDataException("Named selectors must be nonempty decoded keys.");
                EnsureUniqueSelectors(mappings);
                break;
            case MqttPayloadFormat.Json:
                var paths = mappings.Select(mapping => ParsePointer(mapping.Selector)).ToList();
                for (var i = 0; i < paths.Count; i++)
                for (var j = i + 1; j < paths.Count; j++)
                    if (IsPrefix(paths[i], paths[j]) || IsPrefix(paths[j], paths[i]))
                        throw new InvalidDataException("JSON mappings cannot use duplicate or overlapping pointers.");
                break;
        }
        return mappings;
    }

    private static void EnsureUniqueSelectors(IReadOnlyList<MqttPayloadMapping> mappings)
    {
        if (mappings.Select(mapping => mapping.Selector).Distinct(StringComparer.Ordinal).Count() != mappings.Count)
            throw new InvalidDataException("A payload selector can be mapped only once.");
    }

    private string ComposeDelimited(IReadOnlyList<MqttPayloadMapping> mappings, IReadOnlyDictionary<string, object?>? overrides)
    {
        var indexed = mappings.Select(mapping => (Mapping: mapping, Index: ParseFieldIndex(mapping.Selector))).ToArray();
        var maximum = indexed.Max(item => item.Index);
        if (maximum > 4095) throw new InvalidDataException("CSV output indexes must not exceed 4095.");
        var fields = Enumerable.Repeat(string.Empty, maximum + 1).ToArray();
        foreach (var item in indexed) fields[item.Index] = CsvEscape(Encode(item.Mapping.PropertyName, overrides));
        return string.Join(",", fields);
    }

    private string ComposeNamed(IReadOnlyList<MqttPayloadMapping> mappings, IReadOnlyDictionary<string, object?>? overrides) => string.Join("&", mappings.Select(mapping =>
        PercentEncode(mapping.Selector) + "=" + PercentEncode(Encode(mapping.PropertyName, overrides))));

    private string ComposeJson(IReadOnlyList<MqttPayloadMapping> mappings, IReadOnlyDictionary<string, object?>? overrides)
    {
        var root = new JsonBranch();
        foreach (var mapping in mappings)
        {
            var path = ParsePointer(mapping.Selector);
            var current = root;
            foreach (var segment in path)
            {
                if (!current.Children.TryGetValue(segment, out var child))
                    current.Children.Add(segment, child = new JsonBranch());
                current = child;
            }
            current.Mapping = mapping;
        }
        return BuildJsonNode(root, overrides).ToJsonString(JsonOptions);
    }

    private JsonNode BuildJsonNode(JsonBranch branch, IReadOnlyDictionary<string, object?>? overrides)
    {
        if (branch.Mapping is not null)
            return JsonNode.Parse(SerializeJsonValue(branch.Mapping.PropertyName, overrides)) ?? throw new InvalidDataException("A mapped JSON value cannot be null.");
        if (branch.Children.Count == 0)
            throw new InvalidDataException("JSON mapping paths cannot end at an unmapped node.");

        var numeric = branch.Children.Keys.All(IsArrayIndexToken);
        if (!numeric)
        {
            var obj = new JsonObject();
            foreach (var child in branch.Children)
                obj.Add(child.Key, BuildJsonNode(child.Value, overrides));
            return obj;
        }

        var indexes = branch.Children.Keys.Select(ParseArrayIndex).ToArray();
        var maximum = indexes.Max();
        if (maximum > 4095) throw new InvalidDataException("JSON output array indexes must not exceed 4095.");
        var array = new JsonArray();
        for (var index = 0; index <= maximum; index++)
            array.Add(branch.Children.TryGetValue(index.ToString(CultureInfo.InvariantCulture), out var child)
                ? BuildJsonNode(child, overrides) : null);
        return array;
    }

    private string SerializeJsonValue(string name, IReadOnlyDictionary<string, object?>? overrides)
    {
        object? value;
        if (overrides is not null && overrides.TryGetValue(name, out var changedValue)) value = changedValue;
        else if (!_variables.TryGet<object>(name, out value))
            throw new InvalidDataException($"Variable '{name}' does not exist.");
        if (value is null)
            throw new InvalidDataException($"Variable '{name}' has no supported value.");
        return value switch
        {
            StructValue structure => _registry.SerializeValue(structure),
            ArrayValue array => _registry.SerializeTypedValue($"{array.ElementTypeName}[]", array),
            string text => JsonSerializer.Serialize(text, JsonOptions),
            bool boolean => boolean ? "true" : "false",
            int integer => integer.ToString(CultureInfo.InvariantCulture),
            double number when double.IsFinite(number) => number.ToString("R", CultureInfo.InvariantCulture),
            DateTime or TimeSpan or System.Drawing.Color => JsonSerializer.Serialize(_codec.EncodeValue(name, value), JsonOptions),
            _ => throw new InvalidDataException($"Variable '{name}' has an unsupported JSON value type.")
        };
    }

    private string Encode(string name, IReadOnlyDictionary<string, object?>? overrides) =>
        overrides is not null && overrides.TryGetValue(name, out var value)
            ? _codec.EncodeValue(name, value)
            : _codec.Encode(name);

    private static Dictionary<MqttPayloadMapping, string> ParseDelimited(IReadOnlyList<MqttPayloadMapping> mappings, string payload)
    {
        var fields = ParseCsv(payload);
        var selected = new Dictionary<MqttPayloadMapping, string>();
        foreach (var mapping in mappings)
        {
            var index = ParseFieldIndex(mapping.Selector);
            if (index >= fields.Count)
                throw new InvalidDataException($"CSV field index {index} is missing.");
            selected.Add(mapping, fields[index]);
        }
        return selected;
    }

    private static Dictionary<MqttPayloadMapping, string> ParseNamed(IReadOnlyList<MqttPayloadMapping> mappings, string payload)
    {
        var pairs = new Dictionary<string, string>(StringComparer.Ordinal);
        if (payload.Length != 0)
        {
            foreach (var pair in payload.Split('&'))
            {
                var separator = pair.IndexOf('=');
                if (separator <= 0)
                    throw new InvalidDataException("Each named payload item must contain a nonempty key followed by '='.");
                var key = PercentDecode(pair[..separator]);
                var value = PercentDecode(pair[(separator + 1)..]);
                if (key.Length == 0 || !pairs.TryAdd(key, value))
                    throw new InvalidDataException($"Named payload key '{key}' is empty or duplicated.");
            }
        }
        var result = new Dictionary<MqttPayloadMapping, string>();
        foreach (var mapping in mappings)
        {
            if (!pairs.TryGetValue(mapping.Selector, out var value))
                throw new InvalidDataException($"Named payload key '{mapping.Selector}' is missing.");
            result.Add(mapping, value);
        }
        return result;
    }

    private static Dictionary<MqttPayloadMapping, JsonElement> ParseJson(IReadOnlyList<MqttPayloadMapping> mappings, string payload)
    {
        JsonDocument document;
        try { document = JsonDocument.Parse(payload); }
        catch (JsonException exception) { throw new InvalidDataException("The MQTT payload is not valid JSON.", exception); }
        using (document)
        {
            var result = new Dictionary<MqttPayloadMapping, JsonElement>();
            foreach (var mapping in mappings)
            {
                var element = document.RootElement;
                foreach (var segment in ParsePointer(mapping.Selector))
                {
                    if (element.ValueKind == JsonValueKind.Object)
                    {
                        if (!element.TryGetProperty(segment, out element))
                            throw new InvalidDataException($"JSON pointer '{mapping.Selector}' does not exist in the payload.");
                    }
                    else if (element.ValueKind == JsonValueKind.Array)
                    {
                        if (!IsArrayIndexToken(segment) || !int.TryParse(segment, NumberStyles.None, CultureInfo.InvariantCulture, out var index) || index >= element.GetArrayLength())
                            throw new InvalidDataException($"JSON pointer '{mapping.Selector}' contains an invalid or missing array index.");
                        element = element[index];
                    }
                    else
                        throw new InvalidDataException($"JSON pointer '{mapping.Selector}' traverses a scalar value.");
                }
                result.Add(mapping, element.Clone());
            }
            return result;
        }
    }

    private object ParseJsonValue(string name, object current, JsonElement element)
    {
        if (current is StructValue structure)
            return _registry.ParseTypedValue(structure.TypeName, element.GetRawText());
        if (current is ArrayValue array)
            return _registry.ParseTypedValue($"{array.ElementTypeName}[]", element.GetRawText());
        if (current is string)
        {
            if (element.ValueKind != JsonValueKind.String) throw JsonTypeError(name, "a JSON string");
            return element.GetString()!;
        }
        if (current is bool)
        {
            if (element.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) throw JsonTypeError(name, "a JSON boolean");
            return element.GetBoolean();
        }
        if (current is int)
        {
            if (element.ValueKind != JsonValueKind.Number || !element.TryGetInt32(out var value)) throw JsonTypeError(name, "a 32-bit JSON integer");
            return value;
        }
        if (current is double)
        {
            if (element.ValueKind != JsonValueKind.Number || !element.TryGetDouble(out var value) || !double.IsFinite(value)) throw JsonTypeError(name, "a finite JSON number");
            return value;
        }
        if (current is DateTime or TimeSpan or System.Drawing.Color)
        {
            if (element.ValueKind != JsonValueKind.String) throw JsonTypeError(name, "a JSON string");
            return ParseTextValue(name, current, element.GetString()!);
        }
        throw new InvalidDataException($"Variable '{name}' has an unsupported JSON value type.");
    }

    private object ParseTextValue(string name, object current, string text)
    {
        if (current is int && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var integer)) return integer;
        if (current is double && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number)) return number;
        if (current is bool && BooleanValueParser.TryParseWithBinaryDigits(text, out var boolean)) return boolean;
        if (current is string) return text;
        if (current is DateTime && DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dateTime)) return dateTime;
        if (current is TimeSpan && TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out var timeSpan)) return timeSpan;
        if (current is System.Drawing.Color && ColorValue.TryParse(text, out var color)) return color;
        if (current is StructValue structure) return _registry.ParseValue(structure.TypeName, text);
        if (current is ArrayValue array) return _registry.ParseTypedValue($"{array.ElementTypeName}[]", text);
        throw new InvalidDataException($"Payload value is invalid for variable '{name}', or the variable type is unsupported.");
    }

    private static List<string> ParseCsv(string text)
    {
        var fields = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        var closedQuote = false;
        var recordEnded = false;
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (quoted)
            {
                if (character == '"')
                {
                    if (index + 1 < text.Length && text[index + 1] == '"') { field.Append('"'); index++; }
                    else { quoted = false; closedQuote = true; }
                }
                else field.Append(character);
                continue;
            }
            if (closedQuote && character != ',' && character != '\r' && character != '\n')
                throw new InvalidDataException("Unexpected characters follow a quoted CSV field.");
            if (character == ',' )
            {
                fields.Add(field.ToString()); field.Clear(); closedQuote = false; recordEnded = false;
            }
            else if (character == '\r' || character == '\n')
            {
                if (character != '\r' || index + 1 >= text.Length || text[index + 1] != '\n')
                    throw new InvalidDataException("CSV records must use CRLF line endings.");
                index++;
                fields.Add(field.ToString()); field.Clear(); closedQuote = false;
                if (index != text.Length - 1) throw new InvalidDataException("Only one CSV record is supported per MQTT payload.");
                recordEnded = true;
            }
            else if (character == '"')
            {
                if (field.Length != 0 || closedQuote) throw new InvalidDataException("A quote may appear only at the start of a CSV field.");
                quoted = true;
            }
            else
            {
                if (closedQuote) throw new InvalidDataException("Unexpected characters follow a quoted CSV field.");
                field.Append(character);
            }
        }
        if (quoted) throw new InvalidDataException("The CSV payload contains an unterminated quoted field.");
        if (!recordEnded) fields.Add(field.ToString());
        return fields;
    }

    private static string CsvEscape(string value) => value.IndexOfAny([',', '"', '\r', '\n']) < 0
        ? value
        : "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    private static string PercentEncode(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        var result = new StringBuilder(bytes.Length);
        foreach (var item in bytes)
            if ((item >= (byte)'A' && item <= (byte)'Z') || (item >= (byte)'a' && item <= (byte)'z') ||
                (item >= (byte)'0' && item <= (byte)'9') || item is (byte)'-' or (byte)'_' or (byte)'.' or (byte)'~')
                result.Append((char)item);
            else result.Append('%').Append(item.ToString("X2", CultureInfo.InvariantCulture));
        return result.ToString();
    }

    private static string PercentDecode(string value)
    {
        using var bytes = new MemoryStream();
        for (var index = 0; index < value.Length; index++)
        {
            var character = value[index];
            if (character == '+') { bytes.WriteByte((byte)' '); continue; }
            if (character == '%')
            {
                if (index + 2 >= value.Length || !byte.TryParse(value.AsSpan(index + 1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var decoded))
                    throw new InvalidDataException("The named payload contains malformed percent encoding.");
                bytes.WriteByte(decoded); index += 2;
            }
            else
            {
                if (character > 0x7f) throw new InvalidDataException("Non-ASCII named payload characters must be percent-encoded as UTF-8.");
                bytes.WriteByte((byte)character);
            }
        }
        try { return new UTF8Encoding(false, true).GetString(bytes.ToArray()); }
        catch (DecoderFallbackException exception) { throw new InvalidDataException("The named payload contains invalid UTF-8 percent encoding.", exception); }
    }

    private static List<string> ParsePointer(string pointer)
    {
        if (pointer.Length == 0) return [];
        if (pointer[0] != '/') throw new InvalidDataException($"JSON pointer '{pointer}' must be empty or begin with '/'.");
        return pointer[1..].Split('/').Select(segment =>
        {
            var decoded = new StringBuilder(segment.Length);
            for (var index = 0; index < segment.Length; index++)
            {
                if (segment[index] != '~') { decoded.Append(segment[index]); continue; }
                if (++index >= segment.Length || segment[index] is not ('0' or '1'))
                    throw new InvalidDataException($"JSON pointer '{pointer}' contains an invalid '~' escape.");
                decoded.Append(segment[index] == '0' ? '~' : '/');
            }
            return decoded.ToString();
        }).ToList();
    }

    private static bool IsPrefix(IReadOnlyList<string> first, IReadOnlyList<string> second) =>
        first.Count <= second.Count && first.SequenceEqual(second.Take(first.Count), StringComparer.Ordinal);

    private static bool TryParseFieldIndex(string selector, out int index) =>
        int.TryParse(selector, NumberStyles.None, CultureInfo.InvariantCulture, out index) && index >= 0 && selector == index.ToString(CultureInfo.InvariantCulture);

    private static int ParseFieldIndex(string selector) =>
        TryParseFieldIndex(selector, out var index) ? index : throw new InvalidDataException($"CSV selector '{selector}' is invalid.");

    private static bool IsArrayIndexToken(string token) =>
        int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index >= 0 && token == index.ToString(CultureInfo.InvariantCulture);

    private static int ParseArrayIndex(string token) =>
        IsArrayIndexToken(token) ? int.Parse(token, CultureInfo.InvariantCulture) : throw new InvalidDataException($"JSON path segment '{token}' is not an array index.");

    private static InvalidDataException JsonTypeError(string name, string expected) =>
        new($"JSON value for variable '{name}' must be {expected}.");

    private sealed class JsonBranch
    {
        internal Dictionary<string, JsonBranch> Children { get; } = new(StringComparer.Ordinal);
        internal MqttPayloadMapping? Mapping { get; set; }
    }
}
