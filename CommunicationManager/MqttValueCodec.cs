using System.Drawing;
using System.Globalization;
using VariabeleManager.Interfaces;

namespace CommunicationManager;

/// <summary>Converts existing top-level variables to and from MQTT text payloads.</summary>
public sealed class MqttValueCodec
{
    private readonly IVariableHandler _variables;
    private readonly IStructTypeRegistry _registry;

    public MqttValueCodec(IVariableHandler variables, IStructTypeRegistry registry)
    {
        _variables = variables ?? throw new ArgumentNullException(nameof(variables));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
    }

    /// <summary>Formats the current value; throws when it is missing or unsupported.</summary>
    public string Encode(string variableName)
    {
        ArgumentException.ThrowIfNullOrEmpty(variableName);
        if (!_variables.TryGet<object>(variableName, out var value))
            throw new InvalidDataException($"Variable '{variableName}' does not exist.");
        return EncodeValue(variableName, value);
    }

    /// <summary>Formats a variable change without rereading a newer value.</summary>
    public string EncodeValue(string variableName, object? value)
    {
        ArgumentException.ThrowIfNullOrEmpty(variableName);
        return value switch
        {
            int integer => integer.ToString(CultureInfo.InvariantCulture),
            double number when double.IsFinite(number) => number.ToString("R", CultureInfo.InvariantCulture),
            bool boolean => boolean ? "True" : "False",
            string text => text,
            DateTime dateTime => dateTime.ToString("O", CultureInfo.InvariantCulture),
            TimeSpan timeSpan => timeSpan.ToString("c", CultureInfo.InvariantCulture),
            Color color => ColorValue.Format(color),
            StructValue structure => _registry.SerializeValue(structure),
            ArrayValue array => _registry.SerializeTypedValue($"{array.ElementTypeName}[]", array),
            _ => throw new InvalidDataException($"Variable '{variableName}' has an unsupported value.")
        };
    }

    /// <summary>Parses and applies a payload according to the existing variable's type.</summary>
    public void DecodeAndSet(string variableName, string payload)
    {
        ArgumentException.ThrowIfNullOrEmpty(variableName);
        ArgumentNullException.ThrowIfNull(payload);
        if (_variables.TryGet<int>(variableName, out _))
        {
            if (int.TryParse(payload, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)) { _variables.Set(variableName, value); return; }
        }
        else if (_variables.TryGet<double>(variableName, out _))
        {
            if (double.TryParse(payload, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value)) { _variables.Set(variableName, value); return; }
        }
        else if (_variables.TryGet<bool>(variableName, out _))
        {
            if (BooleanValueParser.TryParseWithBinaryDigits(payload, out var value)) { _variables.Set(variableName, value); return; }
        }
        else if (_variables.TryGet<string>(variableName, out _)) { _variables.Set(variableName, payload); return; }
        else if (_variables.TryGet<DateTime>(variableName, out _))
        {
            if (DateTime.TryParse(payload, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var value)) { _variables.Set(variableName, value); return; }
        }
        else if (_variables.TryGet<TimeSpan>(variableName, out _))
        {
            if (TimeSpan.TryParse(payload, CultureInfo.InvariantCulture, out var value)) { _variables.Set(variableName, value); return; }
        }
        else if (_variables.TryGet<Color>(variableName, out _))
        {
            if (ColorValue.TryParse(payload, out var value)) { _variables.Set(variableName, value); return; }
        }
        else if (_variables.TryGet<StructValue>(variableName, out var structure) && structure is not null)
        {
            _variables.Set(variableName, _registry.ParseValue(structure.TypeName, payload)); return;
        }
        else if (_variables.TryGet<ArrayValue>(variableName, out var array) && array is not null)
        {
            var value = _registry.ParseTypedValue($"{array.ElementTypeName}[]", payload);
            _variables.Set(variableName, (ArrayValue)value); return;
        }
        throw new InvalidDataException($"Payload is invalid for variable '{variableName}', or the variable is missing or unsupported.");
    }
}
