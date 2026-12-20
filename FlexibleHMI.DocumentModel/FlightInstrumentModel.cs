using System.Globalization;
using System.Text.Json;
using VariabeleManager.Interfaces;

namespace FlexibleHMI.DocumentModel;

/// <summary>Reads the portable flight inputs in a version 1 WPF instrument item.</summary>
public sealed class FlightInstrumentModel
{
    private static readonly string[] AttitudeFields = ["Pitch", "Roll"];
    private static readonly string[] CompassFields = ["Heading"];
    private static readonly string[] PfdFields = ["Pitch", "Roll", "Heading", "Airspeed", "Altitude", "VerticalSpeed"];
    private readonly IVariableHandler _variables;
    private readonly Dictionary<string, HmiValueSource> _sources;

    private FlightInstrumentModel(string kind, IVariableHandler variables, Dictionary<string, HmiValueSource> sources)
    {
        Kind = kind;
        _variables = variables;
        _sources = sources;
    }

    public string Kind { get; }
    public IReadOnlyCollection<string> Fields => _sources.Keys;
    public static bool Supports(string kind) => kind is "attitude-indicator" or "compass" or "pfd";

    public static FlightInstrumentModel Load(string kind, JsonElement data, IVariableHandler variables)
    {
        ArgumentNullException.ThrowIfNull(variables);
        var fields = kind switch { "attitude-indicator" => AttitudeFields, "compass" => CompassFields, "pfd" => PfdFields, _ => throw new ArgumentException("Unknown flight instrument kind.", nameof(kind)) };
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("Base", out var baseData) || baseData.ValueKind != JsonValueKind.Object ||
            !data.TryGetProperty("DirectValues", out var direct) || direct.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Invalid flight instrument settings.");
        if (baseData.TryGetProperty("PropertySources", out var propertySources) && propertySources.ValueKind is not (JsonValueKind.Object or JsonValueKind.Null))
            throw new InvalidDataException("Invalid flight instrument property sources.");
        var sources = new Dictionary<string, HmiValueSource>(StringComparer.Ordinal);
        foreach (var field in fields)
        {
            if (!direct.TryGetProperty(field, out var value) || value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out var number) || !double.IsFinite(number))
                throw new InvalidDataException($"Invalid direct flight value '{field}'.");
            string propertyName = "";
            if (propertySources.ValueKind == JsonValueKind.Object && propertySources.TryGetProperty(field, out var property))
            {
                if (property.ValueKind != JsonValueKind.String) throw new InvalidDataException($"Invalid flight source '{field}'.");
                propertyName = property.GetString()!.Trim();
            }
            sources.Add(field, new HmiValueSource(number.ToString("R", CultureInfo.InvariantCulture), propertyName));
        }
        return new FlightInstrumentModel(kind, variables, sources);
    }

    /// <summary>Resolves all inputs and reports invalid or unavailable variable bindings.</summary>
    public FlightInstrumentSnapshot Read()
    {
        var values = new Dictionary<string, double>(StringComparer.Ordinal);
        var errors = new List<string>();
        foreach (var (name, source) in _sources)
        {
            var value = source.ResolveNumber(_variables, -double.MaxValue, double.MaxValue);
            values.Add(name, value.Value);
            if (value.Status is not null) errors.Add($"{name}: {value.Status}");
        }
        return new FlightInstrumentSnapshot(Kind, values, errors);
    }
}

public sealed record FlightInstrumentSnapshot(string Kind, IReadOnlyDictionary<string, double> Values, IReadOnlyList<string> Status)
{
    public double Value(string name) => Values.TryGetValue(name, out var value) ? value : 0;
}
