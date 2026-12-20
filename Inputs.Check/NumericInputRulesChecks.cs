using Inputs;
using VariabeleManager;
using VariabeleManager.Interfaces;

internal static class NumericInputRulesChecks
{
    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    public static void Run()
    {
        Check(NumericInputRules.IsValidRange(-2, 3) && !NumericInputRules.IsValidRange(2, 2) &&
            !NumericInputRules.IsValidRange(double.NaN, 1) && !NumericInputRules.IsValidRange(-double.MaxValue, double.MaxValue), "range validation");
        var variables = new VariableHandler();
        variables.Set("integer", 3); variables.Set("double", 2.5d); variables.Set("nan", double.NaN); variables.Set("wrong", "3");
        variables.Set("struct", new StructValue("T", new Dictionary<string, object?> { ["number"] = 8, ["real"] = 1.5d }));
        Check(NumericInputRules.TryReadNumber(variables, "integer", out var number) && number == 3 &&
            NumericInputRules.TryReadNumber(variables, "double", out number) && number == 2.5, "numeric types resolve");
        Check(!NumericInputRules.TryReadNumber(variables, "nan", out _) && !NumericInputRules.TryReadNumber(variables, "wrong", out _) &&
            !NumericInputRules.TryReadNumber(variables, "missing", out _), "invalid numeric sources fail");
        Check(NumericInputRules.TryReadNumber(variables, "struct.real", out number) && number == 1.5 &&
            NumericInputRules.TryReadNumber(variables, "struct.number", out number) && number == 8, "numeric structure fields resolve");
        Check(!NumericInputRules.HasIntegerInRange(variables, "integer", 0.1, 0.9) &&
            NumericInputRules.HasIntegerInRange(variables, "integer", 0.1, 1.1) &&
            !NumericInputRules.HasIntegerInRange(variables, "struct.number", (double)int.MaxValue + 1, (double)int.MaxValue + 2) &&
            NumericInputRules.HasIntegerInRange(variables, "double", 0.1, 0.9), "integer ranges respect representable values");
    }
}
