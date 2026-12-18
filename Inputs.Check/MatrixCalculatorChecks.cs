using System.Text.Json;
using Calculator.UI;
using VariabeleManager;
using VariabeleManager.Interfaces;

internal static class MatrixCalculatorChecks
{
    public static void Run()
    {
        var variables = new VariableHandler();
        var registry = new StructTypeRegistry(variables);
        var model = new CalculatorViewModel(variables, registry);
        try
        {
            var calculation = model.Calculations[0];
            calculation.Enabled = false;
            calculation.OutputPropertyName = "Result";
            calculation.OutputType = "Matrix";
            calculation.Expression = "matrix(2,2,1,2,3,4)";
            calculation.Enabled = true;
            Matrix(calculation, variables, "matrix(2,2,1,2,3,4)", 2, 2, 1, 2, 3, 4);
            Matrix(calculation, variables, "matrix(2,2,jsonarray(1,2,3,4))", 2, 2, 1, 2, 3, 4);
            Matrix(calculation, variables, "midentity(2)", 2, 2, 1, 0, 0, 1);
            Matrix(calculation, variables, "madd(matrix(2,2,1,2,3,4),midentity(2))", 2, 2, 2, 2, 3, 5);
            Matrix(calculation, variables, "msub(matrix(2,2,1,2,3,4),midentity(2))", 2, 2, 0, 2, 3, 3);
            Matrix(calculation, variables, "mscale(matrix(1,2,2,3),-2)", 1, 2, -4, -6);
            Matrix(calculation, variables, "mmul(matrix(2,3,1,2,3,4,5,6),matrix(3,2,7,8,9,10,11,12))", 2, 2, 58, 64, 139, 154);
            Matrix(calculation, variables, "mtranspose(matrix(2,3,1,2,3,4,5,6))", 3, 2, 1, 4, 2, 5, 3, 6);
            Matrix(calculation, variables, "minverse(matrix(2,2,0,1,2,3))", 2, 2, -1.5, 0.5, 1, 0);
            Matrix(calculation, variables, "matrixfromjson('{\"Rows\":1,\"Columns\":2,\"Values\":[8,9]}')", 1, 2, 8, 9);
            variables.Set("Source Matrix", new MatrixValue(2, 2, [1d, 2d, 3d, 4d]));
            Matrix(calculation, variables, "madd({Source Matrix},midentity(2))", 2, 2, 2, 2, 3, 5);
            variables.Set("Source Matrix", new MatrixValue(2, 2, [5d, 6d, 7d, 8d]));
            AssertMatrix(variables.Get<MatrixValue>("Result"), 2, 2, [6, 6, 7, 9], "live variable update");
            Number(calculation, variables, "mdet(matrix(2,2,0,1,2,3))", -2);
            Number(calculation, variables, "mdeterminant(matrix(2,2,1,2,2,4))", 0);
            Number(calculation, variables, "mrows(matrix(2,3,1,2,3,4,5,6))", 2);
            Number(calculation, variables, "mcols(matrix(2,3,1,2,3,4,5,6))", 3);
            Json(calculation, variables, "mtransform(matrix(2,2,1,2,3,4),vec2(2,3))", "{\"X\":8,\"Y\":18}");
            Json(calculation, variables, "mtransform(midentity(3),jsonarray(2,3,4))", "{\"X\":2,\"Y\":3,\"Z\":4}");
            Json(calculation, variables, "mtransform(matrix(1,2,2,3),jsonarray(4,5))", "[23]");
            calculation.Enabled = false;
            calculation.OutputType = "Matrix";
            calculation.OutputPropertyName = "Result";
            calculation.Expression = "midentity(2)";
            calculation.Enabled = true;
            Check(calculation.OutputTypes.Contains("Matrix"), "calculator offers Matrix output type");
            var savedCalculation = model.SaveDocumentData();
            var loaded = new CalculatorViewModel(variables, registry);
            try
            {
                loaded.LoadDocumentData(savedCalculation);
                Check(loaded.Calculations[0].OutputType == "Matrix" && loaded.Calculations[0].Expression == "midentity(2)", "Matrix output calculation persists");
            }
            finally { loaded.OnDocumentItemDetached(); }
            var previousMatrix = variables.Get<MatrixValue>("Result");
            var previous = MatrixValue.Serialize(previousMatrix);
            calculation.Recalculate();
            Check(ReferenceEquals(previousMatrix, variables.Get<MatrixValue>("Result")) && MatrixValue.Serialize(variables.Get<MatrixValue>("Result")) == previous, "equivalent matrix output is reused");
            foreach (var expression in new[] {
                "matrix(0,2)", "matrix(1.5,1,1)", "matrix(2,2,1)", "matrix(1,1,1/0)",
                "midentity(100000)", "madd(midentity(2),midentity(3))", "mmul(matrix(1,2,1,2),midentity(3))",
                "minverse(matrix(2,2,1,2,2,4))", "mdet(matrix(1,2,1,2))", "mscale(midentity(2),1/0)",
                "mtransform(midentity(2),jsonarray(1,2,3))", "matrixfromjson('invalid')",
                "matrixfromjson('{\"Rows\":2,\"Columns\":2,\"Values\":[1]}')", "mscale(matrix(1,1,1e308),1e308)" })
            {
                calculation.Expression = expression;
                Check(calculation.Result == "-" && calculation.Status.Length > 0, "invalid expression must fail: " + expression);
                Check(MatrixValue.Serialize(variables.Get<MatrixValue>("Result")) == previous, "invalid expression changed output: " + expression);
            }
        }
        finally { model.OnDocumentItemDetached(); }
    }

    private static void Matrix(CalculatorCalculationViewModel calculation, VariableHandler variables, string expression, int rows, int columns, params double[] values)
    {
        calculation.Expression = expression;
        Check(calculation.Result != "-", expression + ": " + calculation.Status);
        AssertMatrix(variables.Get<MatrixValue>("Result"), rows, columns, values, expression);
    }

    private static void AssertMatrix(MatrixValue matrix, int rows, int columns, double[] values, string expression)
    {
        Check(matrix.Rows == rows && matrix.Columns == columns, expression + " dimensions");
        for (var i = 0; i < values.Length; i++) Check(Math.Abs(matrix[i / columns, i % columns] - values[i]) < 1e-10, expression + " value " + i);
    }

    private static void Number(CalculatorCalculationViewModel calculation, VariableHandler variables, string expression, double expected)
    {
        calculation.Enabled = false; calculation.OutputType = "Double"; calculation.OutputPropertyName = "Scalar"; calculation.Expression = expression; calculation.Enabled = true;
        Check(calculation.Result != "-" && Math.Abs(variables.Get<double>("Scalar") - expected) < 1e-10, expression + ": " + calculation.Status);
    }

    private static void Json(CalculatorCalculationViewModel calculation, VariableHandler variables, string expression, string expected)
    {
        calculation.Enabled = false; calculation.OutputType = "String"; calculation.OutputPropertyName = "Json"; calculation.Expression = expression; calculation.Enabled = true;
        using var actualJson = JsonDocument.Parse(variables.Get<string>("Json"));
        using var expectedJson = JsonDocument.Parse(expected);
        Check(JsonElement.DeepEquals(actualJson.RootElement, expectedJson.RootElement), expression + ": " + calculation.Status);
    }

    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
