using System.Globalization;
using System.Text.Json;
using VariabeleManager.Interfaces;

namespace VariabeleManager;

/// <summary>Parses and formats portable HMI document variables.</summary>
public static class DocumentVariables
{
    public static object ParseValue(string type, string text, IStructTypeRegistry registry, IEnumerable<StructTypeDefinition>? definitions = null)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(registry);
        if (type.StartsWith("Struct:", StringComparison.Ordinal))
            return definitions is null ? registry.ParseValue(type[7..], text) : registry.ParseValue(type[7..], text, definitions);
        if (type.StartsWith("Array:", StringComparison.Ordinal))
            return definitions is null ? registry.ParseTypedValue(type[6..] + "[]", text) : registry.ParseTypedValue(type[6..] + "[]", text, definitions);
        if (type == "Matrix") return MatrixValue.Parse(text);
        return type switch
        {
            "Integer" when int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) => value,
            "Double" when double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value) => value,
            "Boolean" when BooleanValueParser.TryParse(text, out var value) => value,
            "String" => text,
            "DateTime" when DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var value) => value,
            "TimeSpan" when TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out var value) => value,
            "Color" when ColorValue.TryParse(text, out var value) => value,
            "Brush" => throw new InvalidDataException("Brush variables are not supported in MAUI."),
            _ => throw new InvalidDataException($"Invalid or unsupported {type} value.")
        };
    }

    public static (string Type, string Text) FormatValue(object value, IStructTypeRegistry registry) => value switch
    {
        int v => ("Integer", v.ToString(CultureInfo.InvariantCulture)),
        double v when double.IsFinite(v) => ("Double", v.ToString("R", CultureInfo.InvariantCulture)),
        bool v => ("Boolean", v.ToString()),
        string v => ("String", v),
        DateTime v => ("DateTime", v.ToString("O", CultureInfo.InvariantCulture)),
        TimeSpan v => ("TimeSpan", v.ToString("c", CultureInfo.InvariantCulture)),
        System.Drawing.Color v => ("Color", ColorValue.Format(v)),
        MatrixValue v => ("Matrix", v.ToJson()),
        StructValue v => ($"Struct:{v.TypeName}", registry.SerializeValue(v)),
        ArrayValue v => ($"Array:{v.ElementTypeName}", registry.SerializeTypedValue(v.ElementTypeName + "[]", v)),
        _ => throw new InvalidDataException($"Variable type '{value.GetType().Name}' is not supported by this editor.")
    };

    /// <summary>Validates every definition and value before replacing the current store.</summary>
    public static void Load(JsonElement properties, IVariableHandler variables, IStructTypeRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(variables);
        ArgumentNullException.ThrowIfNull(registry);
        if (properties.ValueKind == JsonValueKind.Undefined) properties = JsonSerializer.SerializeToElement(Array.Empty<object>());
        if (properties.ValueKind != JsonValueKind.Array) throw new InvalidDataException("Document properties must be an array.");
        var records = new List<(string Name, string Type, string Value)>();
        foreach (var item in properties.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("Name", out var name) || name.ValueKind != JsonValueKind.String ||
                !item.TryGetProperty("Type", out var type) || type.ValueKind != JsonValueKind.String ||
                !item.TryGetProperty("Value", out var value) || value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(name.GetString()))
                throw new InvalidDataException("A document variable is missing its name, type, or value.");
            records.Add((name.GetString()!, type.GetString()!, value.GetString()!));
        }
        var definitions = new List<StructTypeDefinition>();
        foreach (var record in records.Where(item => item.Type == "StructDefinition"))
        {
            StructTypeDefinition definition;
            try { definition = JsonSerializer.Deserialize<StructTypeDefinition>(record.Value) ?? throw new InvalidDataException("Definition is null."); }
            catch (Exception exception) when (exception is JsonException or ArgumentException)
            { throw new InvalidDataException($"Invalid struct definition '{record.Name}': {exception.Message}", exception); }
            if (!string.Equals(record.Name, definition.Name, StringComparison.Ordinal)) throw new InvalidDataException($"Struct definition '{record.Name}' has a mismatched name.");
            if (definition.Fields.Any(field => field is null)) throw new InvalidDataException($"Struct definition '{record.Name}' has invalid fields.");
            definitions.Add(definition);
        }
        var allDefinitions = StructTypeRegistry.MergeBuiltInDefinitions(definitions);
        registry.ValidateDefinitions(allDefinitions);
        var values = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var record in records.Where(item => item.Type != "StructDefinition"))
        {
            object value;
            try { value = ParseValue(record.Type, record.Value, registry, allDefinitions); }
            catch (Exception exception) when (exception is FormatException or InvalidDataException or JsonException or ArgumentException)
            { throw new InvalidDataException($"Variable '{record.Name}': {exception.Message}", exception); }
            if (!values.TryAdd(record.Name, value)) throw new InvalidDataException($"Duplicate variable '{record.Name}'.");
        }
        foreach (var name in variables.GetVariableNames().ToArray()) variables.Remove(name);
        registry.ReplaceDefinitions(definitions);
        foreach (var (name, value) in values) variables.Set(name, value);
    }
}
