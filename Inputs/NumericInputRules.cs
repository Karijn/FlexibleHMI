using VariabeleManager.Interfaces;

namespace Inputs;

/// <summary>Platform-independent numeric input range and variable rules.</summary>
public static class NumericInputRules
{
    /// <summary>Checks that a range has finite, ordered endpoints and a finite span.</summary>
    public static bool IsValidRange(double minimum, double maximum) =>
        double.IsFinite(minimum) && double.IsFinite(maximum) && minimum < maximum && double.IsFinite(maximum - minimum);

    /// <summary>Reads a finite Double or Integer, including supported variable paths.</summary>
    public static bool TryReadNumber(IVariableHandler variables, string name, out double value)
    {
        ArgumentNullException.ThrowIfNull(variables);
        if (VariabeleBinding.TryGet<double>(variables, name, out value)) return double.IsFinite(value);
        if (VariabeleBinding.TryGet<int>(variables, name, out var integer)) { value = integer; return true; }
        value = 0;
        return false;
    }

    /// <summary>Checks that an Integer-backed input has a representable value in the configured range.</summary>
    public static bool HasIntegerInRange(IVariableHandler variables, string name, double minimum, double maximum)
    {
        ArgumentNullException.ThrowIfNull(variables);
        return !VariabeleBinding.TryGet<int>(variables, name, out _) ||
            Math.Max(Math.Ceiling(minimum), int.MinValue) <= Math.Min(Math.Floor(maximum), int.MaxValue);
    }
}
