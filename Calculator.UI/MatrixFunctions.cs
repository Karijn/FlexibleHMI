using System.Text.Json;
using VariabeleManager.Interfaces;

namespace Calculator.UI;

internal static class MatrixFunctions
{
    public static ExpressionValue Evaluate(string name, IReadOnlyList<ExpressionValue> args) => name switch
    {
        "matrix" => Construct(args),
        "matrixfromjson" => FromJson(args),
        "midentity" => Identity(args),
        "madd" or "msub" => Binary(args, name),
        "mscale" => Scale(args),
        "mmul" => Multiply(args),
        "mtranspose" => Transpose(args),
        "mdeterminant" or "mdet" => Determinant(args),
        "minverse" => Inverse(args),
        "mtransform" => Transform(args),
        "mrows" or "mcols" => Dimension(args, name),
        _ => throw new FormatException($"Unsupported matrix function '{name}'.")
    };

    internal static ExpressionValue ToExpression(MatrixValue matrix)
    {
        using var document = JsonDocument.Parse(MatrixValue.Serialize(matrix));
        return ExpressionValue.FromJson(document.RootElement);
    }

    private static MatrixValue Read(ExpressionValue value)
    {
        if (!value.IsJson) throw new FormatException("A matrix must be a matrix value or JSON object.");
        return MatrixValue.Parse(value.Json.GetRawText());
    }

    private static ExpressionValue Create(int rows, int columns, double[] values)
    {
        foreach (var value in values) Finite(value);
        var json = JsonSerializer.Serialize(new { Rows = rows, Columns = columns, Values = values });
        return ToExpression(MatrixValue.Parse(json));
    }

    private static int PositiveInteger(ExpressionValue value)
    {
        var number = Finite(value.AsNumber());
        if (number < 1 || number > int.MaxValue || number != Math.Truncate(number))
            throw new FormatException("Matrix dimensions must be positive integers.");
        return (int)number;
    }

    private static int Size(int rows, int columns)
    {
        var size = (long)rows * columns;
        if (size > MatrixValue.MaxElements) throw new FormatException($"Matrix dimensions exceed the limit of {MatrixValue.MaxElements} elements.");
        return (int)size;
    }

    private static double Finite(double value) => double.IsFinite(value) ? value : throw new FormatException("Matrix values and results must be finite numbers.");
    private static void Count(IReadOnlyList<ExpressionValue> args, int count, string name)
    {
        if (args.Count != count) throw new FormatException($"{name} requires {count} argument(s).");
    }

    private static ExpressionValue Construct(IReadOnlyList<ExpressionValue> args)
    {
        if (args.Count < 2) throw new FormatException("matrix requires rows, columns, and row-major values.");
        var rows = PositiveInteger(args[0]);
        var columns = PositiveInteger(args[1]);
        var size = Size(rows, columns);
        double[] values;
        if (args.Count == 3 && args[2].IsJson && args[2].Json.ValueKind == JsonValueKind.Array)
            values = args[2].Json.EnumerateArray().Select(Number).ToArray();
        else
            values = args.Skip(2).Select(value => Finite(value.AsNumber())).ToArray();
        if (values.Length != size) throw new FormatException("The matrix value count must equal rows times columns.");
        return Create(rows, columns, values);
    }

    private static ExpressionValue FromJson(IReadOnlyList<ExpressionValue> args)
    {
        Count(args, 1, "matrixfromjson");
        if (!args[0].IsString && !args[0].IsJson) throw new FormatException("matrixfromjson requires JSON text or an object.");
        return ToExpression(MatrixValue.Parse(args[0].IsString ? args[0].Text : args[0].Json.GetRawText()));
    }

    private static ExpressionValue Identity(IReadOnlyList<ExpressionValue> args)
    {
        Count(args, 1, "midentity");
        var n = PositiveInteger(args[0]);
        var values = new double[Size(n, n)];
        for (var i = 0; i < n; i++) values[i * n + i] = 1;
        return Create(n, n, values);
    }

    private static ExpressionValue Binary(IReadOnlyList<ExpressionValue> args, string name)
    {
        Count(args, 2, name);
        var a = Read(args[0]); var b = Read(args[1]);
        if (a.Rows != b.Rows || a.Columns != b.Columns) throw new FormatException("Matrix dimensions must match.");
        var values = new double[Size(a.Rows, a.Columns)];
        for (var row = 0; row < a.Rows; row++)
            for (var col = 0; col < a.Columns; col++)
                values[row * a.Columns + col] = Finite(name == "madd" ? a[row, col] + b[row, col] : a[row, col] - b[row, col]);
        return Create(a.Rows, a.Columns, values);
    }

    private static ExpressionValue Scale(IReadOnlyList<ExpressionValue> args)
    {
        Count(args, 2, "mscale");
        var a = Read(args[0]); var factor = Finite(args[1].AsNumber());
        var values = new double[Size(a.Rows, a.Columns)];
        for (var row = 0; row < a.Rows; row++)
            for (var col = 0; col < a.Columns; col++) values[row * a.Columns + col] = Finite(a[row, col] * factor);
        return Create(a.Rows, a.Columns, values);
    }

    private static ExpressionValue Multiply(IReadOnlyList<ExpressionValue> args)
    {
        Count(args, 2, "mmul");
        var a = Read(args[0]); var b = Read(args[1]);
        if (a.Columns != b.Rows) throw new FormatException("Matrix multiplication dimensions do not match.");
        var values = new double[Size(a.Rows, b.Columns)];
        for (var row = 0; row < a.Rows; row++)
            for (var col = 0; col < b.Columns; col++)
                for (var k = 0; k < a.Columns; k++)
                    values[row * b.Columns + col] = Finite(values[row * b.Columns + col] + Finite(a[row, k] * b[k, col]));
        return Create(a.Rows, b.Columns, values);
    }

    private static ExpressionValue Transpose(IReadOnlyList<ExpressionValue> args)
    {
        Count(args, 1, "mtranspose"); var a = Read(args[0]);
        var values = new double[Size(a.Rows, a.Columns)];
        for (var row = 0; row < a.Rows; row++)
            for (var col = 0; col < a.Columns; col++) values[col * a.Rows + row] = a[row, col];
        return Create(a.Columns, a.Rows, values);
    }

    private static double[,] Square(MatrixValue matrix)
    {
        if (matrix.Rows != matrix.Columns) throw new FormatException("The matrix must be square.");
        Size(matrix.Rows, matrix.Columns);
        var result = new double[matrix.Rows, matrix.Columns];
        for (var row = 0; row < matrix.Rows; row++)
            for (var col = 0; col < matrix.Columns; col++) result[row, col] = matrix[row, col];
        return result;
    }

    private static int Pivot(double[,] a, int column, int n)
    {
        var pivot = column;
        for (var row = column + 1; row < n; row++)
            if (Math.Abs(a[row, column]) > Math.Abs(a[pivot, column])) pivot = row;
        return pivot;
    }

    private static ExpressionValue Determinant(IReadOnlyList<ExpressionValue> args)
    {
        Count(args, 1, "mdeterminant"); var matrix = Read(args[0]); var a = Square(matrix); var n = matrix.Rows;
        double determinant = 1;
        for (var col = 0; col < n; col++)
        {
            var pivot = Pivot(a, col, n);
            if (a[pivot, col] == 0) return ExpressionValue.FromNumber(0);
            if (pivot != col)
            {
                for (var j = 0; j < n; j++) (a[col, j], a[pivot, j]) = (a[pivot, j], a[col, j]);
                determinant = -determinant;
            }
            var divisor = a[col, col];
            determinant = Finite(determinant * divisor);
            for (var row = col + 1; row < n; row++)
            {
                var factor = Finite(a[row, col] / divisor);
                for (var j = col + 1; j < n; j++) a[row, j] = Finite(a[row, j] - Finite(factor * a[col, j]));
            }
        }
        return ExpressionValue.FromNumber(determinant);
    }

    private static ExpressionValue Inverse(IReadOnlyList<ExpressionValue> args)
    {
        Count(args, 1, "minverse"); var matrix = Read(args[0]); var a = Square(matrix); var n = matrix.Rows;
        var inverse = new double[n, n];
        for (var i = 0; i < n; i++) inverse[i, i] = 1;
        for (var col = 0; col < n; col++)
        {
            var pivot = Pivot(a, col, n);
            if (a[pivot, col] == 0) throw new FormatException("A singular matrix cannot be inverted.");
            if (pivot != col)
                for (var j = 0; j < n; j++)
                {
                    (a[col, j], a[pivot, j]) = (a[pivot, j], a[col, j]);
                    (inverse[col, j], inverse[pivot, j]) = (inverse[pivot, j], inverse[col, j]);
                }
            var divisor = a[col, col];
            for (var j = 0; j < n; j++) { a[col, j] = Finite(a[col, j] / divisor); inverse[col, j] = Finite(inverse[col, j] / divisor); }
            for (var row = 0; row < n; row++)
            {
                if (row == col) continue;
                var factor = a[row, col];
                for (var j = 0; j < n; j++)
                {
                    a[row, j] = Finite(a[row, j] - Finite(factor * a[col, j]));
                    inverse[row, j] = Finite(inverse[row, j] - Finite(factor * inverse[col, j]));
                }
            }
        }
        var values = new double[Size(n, n)];
        for (var row = 0; row < n; row++) for (var col = 0; col < n; col++) values[row * n + col] = inverse[row, col];
        return Create(n, n, values);
    }

    private static ExpressionValue Transform(IReadOnlyList<ExpressionValue> args)
    {
        Count(args, 2, "mtransform"); var matrix = Read(args[0]); var value = args[1];
        if (!value.IsJson) throw new FormatException("The vector must be a JSON array or X/Y[/Z] object.");
        double[] vector;
        if (value.Json.ValueKind == JsonValueKind.Array) vector = value.Json.EnumerateArray().Select(Number).ToArray();
        else if (value.Json.ValueKind == JsonValueKind.Object)
        {
            var fields = value.Json.EnumerateObject().ToArray();
            var names = fields.Length == 2 ? new[] { "X", "Y" } : fields.Length == 3 ? new[] { "X", "Y", "Z" } : [];
            if (names.Length == 0 || names.Any(name => fields.Count(field => field.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) != 1))
                throw new FormatException("The vector object must contain only X/Y or X/Y/Z.");
            vector = names.Select(name => Number(fields.Single(field => field.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Value)).ToArray();
        }
        else throw new FormatException("The vector must be a JSON array or X/Y[/Z] object.");
        if (vector.Length != matrix.Columns) throw new FormatException("The vector dimension must match the matrix column count.");
        var result = new double[matrix.Rows];
        for (var row = 0; row < matrix.Rows; row++)
            for (var col = 0; col < matrix.Columns; col++) result[row] = Finite(result[row] + Finite(matrix[row, col] * vector[col]));
        if (result.Length == 2) return ExpressionValue.FromJson(JsonSerializer.SerializeToElement(new { X = result[0], Y = result[1] }));
        if (result.Length == 3) return ExpressionValue.FromJson(JsonSerializer.SerializeToElement(new { X = result[0], Y = result[1], Z = result[2] }));
        return ExpressionValue.FromJson(JsonSerializer.SerializeToElement(result));
    }

    private static double Number(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Number || !element.TryGetDouble(out var number)) throw new FormatException("Matrix and vector components must be numeric.");
        return Finite(number);
    }

    private static ExpressionValue Dimension(IReadOnlyList<ExpressionValue> args, string name)
    {
        Count(args, 1, name); var matrix = Read(args[0]);
        return ExpressionValue.FromNumber(name == "mrows" ? matrix.Rows : matrix.Columns);
    }
}
