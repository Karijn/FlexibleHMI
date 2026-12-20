using VariabeleManager.Interfaces;

namespace FlexibleHMI.DocumentProperties;

/// <summary>Resolves primitive document property values without UI-framework dependencies.</summary>
public static class DocumentPropertyResolver
{
    /// <summary>Resolves a finite numeric property, requiring a positive value unless zero is allowed.</summary>
    public static bool TryGetNumber(IVariableHandler? variables, string? name, bool allowZero, out double value)
    {
        value = default;
        if (variables is null || string.IsNullOrEmpty(name)) return false;
        if (VariabeleBinding.TryGet<double>(variables, name, out var number)) value = number;
        else if (VariabeleBinding.TryGet<int>(variables, name, out var integer)) value = integer;
        else return false;
        return double.IsFinite(value) && (allowZero ? value >= 0 : value > 0);
    }

    /// <summary>Resolves a Boolean property, including compatible structure fields.</summary>
    public static bool TryGetBoolean(IVariableHandler? variables, string? name, out bool value)
    {
        value = default;
        return variables is not null && !string.IsNullOrEmpty(name) && VariabeleBinding.TryGet(variables, name, out value);
    }
}
