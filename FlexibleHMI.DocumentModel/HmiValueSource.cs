using System.Globalization;
using System.Text.Json;
using VariabeleManager.Interfaces;

namespace FlexibleHMI.DocumentModel;

/// <summary>Direct fallback and optional variable path in the saved control source format.</summary>
public sealed record HmiValueSource(string Text, string PropertyName)
{
    public static HmiValueSource Read(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object ||
            !element.TryGetProperty("Text", out var text) || text.ValueKind != JsonValueKind.String ||
            !element.TryGetProperty("PropertyName", out var property) || property.ValueKind != JsonValueKind.String)
            throw new InvalidDataException("Invalid control value source.");
        return new HmiValueSource(text.GetString()!, property.GetString()!.Trim());
    }

    /// <summary>Resolves an invariant numeric fallback or a compatible live number/Boolean variable.</summary>
    public HmiSourceResult<double> ResolveNumber(IVariableHandler variables, double minimum, double maximum, bool whole = false, bool allowBoolean = false)
    {
        ArgumentNullException.ThrowIfNull(variables);
        bool Valid(double n) => double.IsFinite(n) && n >= minimum && n <= maximum && (!whole || n == Math.Truncate(n));
        if (!double.TryParse(Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var direct) || !Valid(direct))
            throw new InvalidDataException("Invalid direct numeric control value.");
        if (PropertyName.Length == 0) return new(direct, null);
        if ((VariabeleBinding.TryGet<double>(variables, PropertyName, out var value) && Valid(value)) ||
            (VariabeleBinding.TryGet<int>(variables, PropertyName, out var integer) && Valid(value = integer)) ||
            (allowBoolean && VariabeleBinding.TryGet<bool>(variables, PropertyName, out var boolean) && Valid(value = boolean ? 1 : 0)))
            return new(value, null);
        return new(direct, $"Property '{PropertyName}' has an invalid value; using the direct value.");
    }

    /// <summary>Resolves a direct string or a live string variable.</summary>
    public HmiSourceResult<string> ResolveString(IVariableHandler variables)
    {
        ArgumentNullException.ThrowIfNull(variables);
        if (PropertyName.Length == 0) return new(Text, null);
        if (VariabeleBinding.TryGet<string>(variables, PropertyName, out var value) && value is not null) return new(value, null);
        return new(Text, $"Property '{PropertyName}' must be a string; using the direct value.");
    }

    /// <summary>Resolves a saved color or a System.Drawing.Color variable; unsupported brush variables use the direct color.</summary>
    public HmiSourceResult<System.Drawing.Color> ResolveColor(IVariableHandler variables)
    {
        ArgumentNullException.ThrowIfNull(variables);
        if (!ColorValue.TryParse(Text, out var direct)) throw new InvalidDataException("Invalid direct control color.");
        if (PropertyName.Length == 0) return new(direct, null);
        if (VariabeleBinding.TryGet<System.Drawing.Color>(variables, PropertyName, out var value)) return new(value, null);
        return new(direct, $"Property '{PropertyName}' must be a color; brushes are not supported in this preview; using the direct color.");
    }

    /// <summary>Resolves a Boolean value with the saved direct fallback.</summary>
    public HmiSourceResult<bool> ResolveBoolean(IVariableHandler variables)
    {
        ArgumentNullException.ThrowIfNull(variables);
        if (!bool.TryParse(Text, out var direct)) throw new InvalidDataException("Invalid direct Boolean control value.");
        if (PropertyName.Length == 0) return new(direct, null);
        if (VariabeleBinding.TryGet<bool>(variables, PropertyName, out var value)) return new(value, null);
        return new(direct, $"Property '{PropertyName}' must be a Boolean; using the direct value.");
    }

    /// <summary>Resolves a case-insensitive variable choice or its validated direct fallback.</summary>
    public HmiSourceResult<string> ResolveChoice(IVariableHandler variables, IReadOnlyList<string> choices)
    {
        ArgumentNullException.ThrowIfNull(variables);
        ArgumentNullException.ThrowIfNull(choices);
        if (!choices.Contains(Text, StringComparer.Ordinal)) throw new InvalidDataException("Invalid direct control choice.");
        if (PropertyName.Length == 0) return new(Text, null);
        if (VariabeleBinding.TryGet<string>(variables, PropertyName, out var value) && value is not null)
        {
            var match = choices.FirstOrDefault(choice => string.Equals(choice, value.Trim(), StringComparison.OrdinalIgnoreCase));
            if (match is not null) return new(match, null);
        }
        return new(Text, $"Property '{PropertyName}' must be {string.Join(" or ", choices)}; using the direct value.");
    }
}

public readonly record struct HmiSourceResult<T>(T Value, string? Status);
