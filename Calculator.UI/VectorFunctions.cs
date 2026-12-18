using System.Text.Json;

namespace Calculator.UI;

internal static class VectorFunctions
{
    public static ExpressionValue Evaluate(string name, IReadOnlyList<ExpressionValue> arguments) => name switch
    {
        "vec2" => Construct(arguments, 2),
        "vec3" => Construct(arguments, 3),
        "vadd" => Binary(arguments, name, (left, right) => left + right),
        "vsub" => Binary(arguments, name, (left, right) => left - right),
        "vscale" => Scale(arguments),
        "vdot" => Dot(arguments),
        "vcross" => Cross(arguments),
        "vmagnitude" => Magnitude(arguments),
        "vnormalize" => Normalize(arguments),
        "vdistance" => Distance(arguments),
        _ => throw new FormatException($"Unsupported vector function '{name}'.")
    };

    private static ExpressionValue Construct(IReadOnlyList<ExpressionValue> arguments, int dimensions)
    {
        if (arguments.Count != dimensions) throw new FormatException($"vec{dimensions} requires {dimensions} numeric components.");
        return ToJson(arguments.Select(Finite).ToArray());
    }

    private static ExpressionValue Binary(IReadOnlyList<ExpressionValue> arguments, string name, Func<double, double, double> operation)
    {
        if (arguments.Count != 2) throw new FormatException($"{name} requires two vectors.");
        var (left, right) = Matching(arguments[0], arguments[1]);
        return ToJson(left.Zip(right, operation).Select(Finite).ToArray());
    }

    private static ExpressionValue Scale(IReadOnlyList<ExpressionValue> arguments)
    {
        if (arguments.Count != 2) throw new FormatException("vscale requires a vector and a scale factor.");
        var vector = Read(arguments[0]);
        var scale = Finite(arguments[1]);
        return ToJson(vector.Select(value => Finite(value * scale)).ToArray());
    }

    private static ExpressionValue Dot(IReadOnlyList<ExpressionValue> arguments)
    {
        if (arguments.Count != 2) throw new FormatException("vdot requires two vectors.");
        var (left, right) = Matching(arguments[0], arguments[1]);
        return ExpressionValue.FromNumber(Finite(left.Zip(right, (x, y) => x * y).Sum()));
    }

    private static ExpressionValue Cross(IReadOnlyList<ExpressionValue> arguments)
    {
        if (arguments.Count != 2) throw new FormatException("vcross requires two vectors.");
        var (left, right) = Matching(arguments[0], arguments[1]);
        if (left.Length != 3) throw new FormatException("vcross requires two 3D vectors.");
        return ToJson([
            Finite(left[1] * right[2] - left[2] * right[1]),
            Finite(left[2] * right[0] - left[0] * right[2]),
            Finite(left[0] * right[1] - left[1] * right[0])
        ]);
    }

    private static ExpressionValue Magnitude(IReadOnlyList<ExpressionValue> arguments)
    {
        if (arguments.Count != 1) throw new FormatException("vmagnitude requires one vector.");
        var vector = Read(arguments[0]);
        return ExpressionValue.FromNumber(Finite(Math.Sqrt(vector.Sum(value => value * value))));
    }

    private static ExpressionValue Normalize(IReadOnlyList<ExpressionValue> arguments)
    {
        if (arguments.Count != 1) throw new FormatException("vnormalize requires one vector.");
        var vector = Read(arguments[0]);
        var magnitude = Finite(Math.Sqrt(vector.Sum(value => value * value)));
        if (magnitude == 0) throw new FormatException("A zero-length vector cannot be normalized.");
        return ToJson(vector.Select(value => Finite(value / magnitude)).ToArray());
    }

    private static ExpressionValue Distance(IReadOnlyList<ExpressionValue> arguments)
    {
        if (arguments.Count != 2) throw new FormatException("vdistance requires two vectors.");
        var (left, right) = Matching(arguments[0], arguments[1]);
        return ExpressionValue.FromNumber(Finite(Math.Sqrt(left.Zip(right, (x, y) => x - y).Sum(value => value * value))));
    }

    private static (double[] Left, double[] Right) Matching(ExpressionValue leftValue, ExpressionValue rightValue)
    {
        var left = Read(leftValue);
        var right = Read(rightValue);
        if (left.Length != right.Length) throw new FormatException("Vector operands must have the same dimensions.");
        return (left, right);
    }

    private static double[] Read(ExpressionValue value)
    {
        if (!value.IsJson) throw new FormatException("A vector must be a vec2, vec3, JSON array, or object with X/Y[/Z] fields.");
        var numbers = value.Json.ValueKind switch
        {
            JsonValueKind.Array => value.Json.EnumerateArray().Select(Number).ToArray(),
            JsonValueKind.Object => ReadObject(value.Json),
            _ => throw new FormatException("A vector must be a JSON array or object.")
        };
        if (numbers.Length is not 2 and not 3) throw new FormatException("Vectors must have exactly two or three components.");
        return numbers;
    }

    private static double[] ReadObject(JsonElement value)
    {
        var fields = value.EnumerateObject().ToArray();
        var xFields = fields.Where(field => field.Name.Equals("X", StringComparison.OrdinalIgnoreCase)).ToArray();
        var yFields = fields.Where(field => field.Name.Equals("Y", StringComparison.OrdinalIgnoreCase)).ToArray();
        var zFields = fields.Where(field => field.Name.Equals("Z", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (xFields.Length != 1 || yFields.Length != 1 || zFields.Length > 1 ||
            fields.Length != (zFields.Length == 1 ? 3 : 2))
            throw new FormatException("A vector object must contain only X/Y or X/Y/Z fields.");
        return zFields.Length == 1 ? [Number(xFields[0].Value), Number(yFields[0].Value), Number(zFields[0].Value)] :
            [Number(xFields[0].Value), Number(yFields[0].Value)];
    }

    private static double Number(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out var number)) throw new FormatException("Vector components must be numeric.");
        return Finite(number);
    }

    private static double Finite(ExpressionValue value)
    {
        var number = value.AsNumber();
        return double.IsFinite(number) ? number : throw new FormatException("Vector components and scale factors must be finite numbers.");
    }

    private static double Finite(double number) => double.IsFinite(number) ? number : throw new FormatException("The vector result must contain only finite numbers.");

    private static ExpressionValue ToJson(double[] vector)
    {
        var fields = new Dictionary<string, double>(StringComparer.Ordinal) { ["X"] = vector[0], ["Y"] = vector[1] };
        if (vector.Length == 3) fields["Z"] = vector[2];
        return ExpressionValue.FromJson(JsonSerializer.SerializeToElement(fields));
    }
}
