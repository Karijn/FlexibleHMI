using System.Text.Json;
using Calculator.UI;
using FlexibleHMI.Interfaces;
using VariabeleManager;
using VariabeleManager.Interfaces;
using VariabeleManager.UI;

internal static class VectorChecks
{
    public static void Run()
    {
        var variables = new VariableHandler();
        var registry = new StructTypeRegistry(variables);
        var definitions = registry.GetDefinitions();
        var vector2 = definitions.Single(type => type.Name == "Vector2");
        var vector3 = definitions.Single(type => type.Name == "Vector3");
        Check(vector2.Fields.SequenceEqual([new("X", "Double"), new("Y", "Double")]), "Vector2 built-in fields");
        Check(vector3.Fields.SequenceEqual([new("X", "Double"), new("Y", "Double"), new("Z", "Double")]), "Vector3 built-in fields");
        var variableManager = new VariabeleManagerViewModel(variables, registry) { SelectedStructTypeDefinition = vector2 };
        Check(!variableManager.CanEditStructType && !variableManager.CanDeleteStructType, "built-in vector definitions are read-only in the editor");
        variableManager.OnDocumentItemDetached();
        Check(registry.CreateDefaultValue("Vector2").Fields["X"] is 0d && registry.CreateDefaultValue("Vector3").Fields["Z"] is 0d, "vector defaults are Double zero values");
        try { registry.RemoveDefinition("Vector2"); throw new InvalidOperationException("built-in removed"); } catch (InvalidOperationException) { }
        try { registry.SaveDefinition(new StructTypeDefinition("Vector2", [new("A", "Double")])); throw new InvalidOperationException("built-in edited"); } catch (InvalidOperationException) { }
        registry.SaveDefinition(new StructTypeDefinition("Motion", [new("Position", "Vector3"), new("Velocity", "Vector2") ]));
        Check(registry.GetDefinitions().Any(type => type.Name == "Motion"), "user struct can reference built-in vectors");
        variables.Set("Position2", registry.ParseValue("Vector2", "{\"X\":3,\"Y\":4}"));
        variables.Set("Direction3", registry.ParseValue("Vector3", "{\"X\":1,\"Y\":2,\"Z\":3}"));
        var documentProperties = new VariableHandlerDocumentProperties(variables, registry);
        var snapshot = documentProperties.GetVariabeles();
        Check(snapshot.Count(item => item.Type == "StructDefinition" && item.Name == "Vector2") == 1, "built-in vector definition is serialized once");
        var restored = new VariableHandler();
        var restoredRegistry = new StructTypeRegistry(restored);
        new VariableHandlerDocumentProperties(restored, restoredRegistry).LoadVariabeles(snapshot);
        Check(restoredRegistry.GetDefinitions().Any(type => type.Name == "Vector3") && restored.Get<StructValue>("Position2").Fields["X"] is 3d, "vectors round trip through documents");
        var oldWithoutDefinitions = snapshot.Where(item => item.Type != "StructDefinition" || item.Name is not ("Vector2" or "Vector3")).ToArray();
        var oldStore = new VariableHandler();
        var oldRegistry = new StructTypeRegistry(oldStore);
        new VariableHandlerDocumentProperties(oldStore, oldRegistry).LoadVariabeles(oldWithoutDefinitions);
        Check(oldRegistry.GetDefinitions().Count(type => type.Name is "Vector2" or "Vector3") == 2, "old documents retain vector built-ins");
        var conflict = snapshot.ToList();
        var definition = conflict.Single(item => item.Type == "StructDefinition" && item.Name == "Vector2");
        conflict[conflict.IndexOf(definition)] = new TreeDocumentVariabele("Vector2", "StructDefinition", JsonSerializer.Serialize(new StructTypeDefinition("Vector2", [new("A", "Double")] )));
        try { documentProperties.LoadVariabeles(conflict); throw new InvalidOperationException("conflicting built-in accepted"); } catch (System.IO.InvalidDataException) { }

        var model = new CalculatorViewModel(variables, registry);
        try
        {
            variables.Set("Result2", registry.CreateDefaultValue("Vector2"));
            variables.Set("Result3", registry.CreateDefaultValue("Vector3"));
            variables.Set("ArrayVector", new ArrayValue("Double", [1d, 2d]));
            var calculation = model.Calculations[0];
            calculation.OutputType = "Struct";
            calculation.OutputPropertyName = "Result2";
            CheckExpression(calculation, "vec2(3,4)", variables, "Result2", 3, 4);
            CheckExpression(calculation, "vadd(Position2,vec2(2,1))", variables, "Result2", 5, 5);
            CheckExpression(calculation, "vsub(jsonarray(5,6),Position2)", variables, "Result2", 2, 2);
            CheckExpression(calculation, "vscale(Position2,2)", variables, "Result2", 6, 8);
            CheckNumber(calculation, "vdot(Position2,vec2(2,1))", variables, 10);
            CheckNumber(calculation, "vmagnitude(Position2)", variables, 5);
            CheckNumber(calculation, "vdistance(Position2,vec2(0,0))", variables, 5);
            CheckExpression(calculation, "vnormalize(Position2)", variables, "Result2", 0.6, 0.8, 1e-12);
            CheckExpression(calculation, "vadd(jsonparse('[1,2]'),vec2(4,5))", variables, "Result2", 5, 7);
            calculation.OutputPropertyName = "Result3";
            CheckExpression(calculation, "vec3(1,2,3)", variables, "Result3", 1, 2, 3);
            CheckExpression(calculation, "vcross(vec3(1,0,0),vec3(0,1,0))", variables, "Result3", 0, 0, 1);
            var valid = calculation.Result;
            foreach (var invalid in new[] { "vec2(1)", "vadd(vec2(1,2),vec3(1,2,3))", "vcross(vec2(1,2),vec2(3,4))", "vnormalize(vec2(0,0))", "vmagnitude(jsonarray(1,2,3,4))", "vec2(1/0,2)" })
            {
                calculation.Expression = invalid;
                Check(calculation.Result == "-" && calculation.Status.Length > 0 && variables.Get<StructValue>("Result3") is not null, "invalid vector expression rejected: " + invalid);
            }
            calculation.Expression = "vadd(Direction3,vec3(1,1,1))";
            Check(calculation.Result != valid && variables.Get<StructValue>("Result3").Fields["Z"] is 4d, "live calculator writes typed 3D result");
            variables.Set("Direction3", registry.ParseValue("Vector3", "{\"X\":5,\"Y\":6,\"Z\":7}"));
            Check(variables.Get<StructValue>("Result3").Fields["X"] is 6d && variables.Get<StructValue>("Result3").Fields["Z"] is 8d, "vector calculations recalculate from live struct variables");
            var saved = model.SaveDocumentData();
            var loaded = new CalculatorViewModel(variables, registry);
            try { loaded.LoadDocumentData(saved); Check(loaded.Calculations[0].Expression == calculation.Expression && loaded.Calculations[0].OutputType == "Struct", "vector calculation persists"); }
            finally { loaded.OnDocumentItemDetached(); }
        }
        finally { model.OnDocumentItemDetached(); }
    }

    private static void CheckExpression(CalculatorCalculationViewModel calculation, string expression, VariableHandler variables, string output, params double[] expected)
    {
        calculation.Expression = expression;
        var value = variables.Get<StructValue>(output);
        var names = new[] { "X", "Y", "Z" };
        var tolerance = 1e-10;
        for (var index = 0; index < expected.Length; index++)
            Check(value.Fields[names[index]] is double actual && Math.Abs(actual - expected[index]) <= tolerance, $"{expression} component {names[index]}");
    }

    private static void CheckExpression(CalculatorCalculationViewModel calculation, string expression, VariableHandler variables, string output, double x, double y, double tolerance)
        => CheckExpressionCore(calculation, expression, variables, output, [x, y], tolerance);

    private static void CheckExpressionCore(CalculatorCalculationViewModel calculation, string expression, VariableHandler variables, string output, double[] expected, double tolerance)
    {
        calculation.Expression = expression;
        var value = variables.Get<StructValue>(output);
        var names = new[] { "X", "Y", "Z" };
        for (var index = 0; index < expected.Length; index++)
            Check(value.Fields[names[index]] is double actual && Math.Abs(actual - expected[index]) <= tolerance, $"{expression} component {names[index]}");
    }

    private static void CheckNumber(CalculatorCalculationViewModel calculation, string expression, VariableHandler variables, double expected)
    {
        var originalType = calculation.OutputType;
        var originalOutput = calculation.OutputPropertyName;
        var originalExpression = calculation.Expression;
        calculation.Enabled = false;
        calculation.OutputType = "Double";
        calculation.OutputPropertyName = "ScalarResult";
        calculation.Expression = expression;
        calculation.Enabled = true;
        Check(variables.TryGet<double>("ScalarResult", out var result) && Math.Abs(result - expected) < 1e-10, expression);
        calculation.Enabled = false;
        calculation.OutputType = originalType;
        calculation.OutputPropertyName = originalOutput;
        calculation.Expression = originalExpression;
        calculation.Enabled = true;
    }

    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
