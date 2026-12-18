using System.Globalization;
using System.Text.Json;
using VariabeleManager.Interfaces;

namespace PointViewers;

/// <summary>A finite point; Z is zero for 2D data.</summary>
public readonly record struct PointSample(double X, double Y, double Z);

/// <summary>Parses and formats point collections for the 2D and 3D viewers.</summary>
public static class PointData
{
    /// <summary>Maximum points accepted from a Variable Manager source.</summary>
    public const int MaxSourcePoints = MatrixValue.MaxElements;
    /// <summary>Maximum points accepted from direct JSON.</summary>
    public const int MaxDirectPoints = 100_000;
    private const int MaxDirectJsonLength = 16 * 1024 * 1024;

    public static string VectorTypeName(int dimensions) => dimensions == 2 ? "Vector2" : "Vector3";
    private static string[] Fields(int dimensions) => dimensions == 2 ? ["X", "Y"] : ["X", "Y", "Z"];

    /// <summary>Tests whether a value is an ArrayValue of the exact vector type or a MatrixValue with exactly 2 (or 3) columns.</summary>
    public static bool IsCompatible(object? value, int dimensions) => value switch
    {
        ArrayValue array => string.Equals(array.ElementTypeName, VectorTypeName(dimensions), StringComparison.Ordinal),
        MatrixValue matrix => matrix.Columns == dimensions,
        _ => false
    };

    /// <summary>Converts a Variable Manager value into points.</summary>
    public static bool TryFromValue(object? value, int dimensions, out PointSample[] points, out string error)
    {
        points = [];
        error = "";
        switch (value)
        {
            case ArrayValue array:
                return TryFromArray(array, dimensions, out points, out error);
            case MatrixValue matrix:
                if (matrix.Columns != dimensions) { error = $"Matrix has {matrix.Columns} columns; {dimensions} are required."; return false; }
                if (matrix.Rows > MaxSourcePoints) { error = "Too many points."; return false; }
                var result = new PointSample[matrix.Rows];
                var values = matrix.Values;
                for (int i = 0; i < result.Length; i++)
                    result[i] = dimensions == 2 ? new(values[i * 2], values[i * 2 + 1], 0) : new(values[i * 3], values[i * 3 + 1], values[i * 3 + 2]);
                points = result;
                return true;
            case null:
                error = "The value is empty.";
                return false;
            default:
                error = $"The value is a {value.GetType().Name}; an array of {VectorTypeName(dimensions)} or a matrix is required.";
                return false;
        }
    }

    private static bool TryFromArray(ArrayValue array, int dimensions, out PointSample[] points, out string error)
    {
        points = [];
        error = "";
        var typeName = VectorTypeName(dimensions);
        if (!string.Equals(array.ElementTypeName, typeName, StringComparison.Ordinal))
        { error = $"The array element type is '{array.ElementTypeName}'; '{typeName}' is required."; return false; }
        if (array.Items.Count > MaxSourcePoints) { error = "Too many points."; return false; }
        var fields = Fields(dimensions);
        var result = new PointSample[array.Items.Count];
        Span<double> numbers = stackalloc double[3];
        for (int i = 0; i < result.Length; i++)
        {
            if (array.Items[i] is not StructValue item || !string.Equals(item.TypeName, typeName, StringComparison.Ordinal))
            { error = $"Item {i} is not a {typeName}."; return false; }
            for (int f = 0; f < fields.Length; f++)
            {
                if (!item.Fields.TryGetValue(fields[f], out var field) || !TryNumber(field, out numbers[f]))
                { error = $"Item {i} field '{fields[f]}' is missing or not a finite number."; return false; }
            }
            result[i] = new(numbers[0], numbers[1], dimensions == 3 ? numbers[2] : 0);
        }
        points = result;
        return true;
    }

    private static bool TryNumber(object? value, out double number)
    {
        number = value switch { double d => d, int i => i, long l => l, float f => f, _ => double.NaN };
        return double.IsFinite(number);
    }

    /// <summary>Parses direct JSON: an array of {"X":..,"Y":..[,"Z":..]} objects or of numeric arrays. Blank text is an empty set.</summary>
    public static bool TryParseJson(string? json, int dimensions, out PointSample[] points, out string error)
    {
        points = [];
        error = "";
        if (string.IsNullOrWhiteSpace(json)) return true;
        if (json.Length > MaxDirectJsonLength) { error = "The JSON text is too large."; return false; }
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 8 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Array) { error = "Direct points must be a JSON array."; return false; }
            int count = root.GetArrayLength();
            if (count > MaxDirectPoints) { error = $"At most {MaxDirectPoints} direct points are supported."; return false; }
            var fields = Fields(dimensions);
            var result = new PointSample[count];
            var numbers = new double[3];
            int index = 0;
            foreach (var element in root.EnumerateArray())
            {
                if (element.ValueKind == JsonValueKind.Object)
                {
                    int seen = 0;
                    foreach (var property in element.EnumerateObject())
                    {
                        int slot = Array.IndexOf(fields, property.Name);
                        if (slot < 0 || (seen & (1 << slot)) != 0) { error = $"Point {index}: unexpected or duplicate field '{property.Name}'."; return false; }
                        if (!TryJsonNumber(property.Value, out numbers[slot])) { error = $"Point {index}: '{property.Name}' must be a finite number."; return false; }
                        seen |= 1 << slot;
                    }
                    if (seen != (1 << dimensions) - 1) { error = $"Point {index}: fields {string.Join(", ", fields)} are required."; return false; }
                }
                else if (element.ValueKind == JsonValueKind.Array && element.GetArrayLength() == dimensions)
                {
                    int slot = 0;
                    foreach (var item in element.EnumerateArray())
                        if (!TryJsonNumber(item, out numbers[slot++])) { error = $"Point {index}: values must be finite numbers."; return false; }
                }
                else { error = $"Point {index} must be an object with {string.Join(", ", fields)} or an array of {dimensions} numbers."; return false; }
                result[index++] = new(numbers[0], numbers[1], dimensions == 3 ? numbers[2] : 0);
            }
            points = result;
            return true;
        }
        catch (JsonException ex) { error = "Invalid JSON: " + ex.Message; return false; }
    }

    private static bool TryJsonNumber(JsonElement element, out double number)
    {
        number = 0;
        return element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out number) && double.IsFinite(number);
    }

    /// <summary>Formats points as canonical JSON: an array of objects with X, Y (and Z for 3D), one per line.</summary>
    public static string ToCanonicalJson(IReadOnlyList<PointSample> points, int dimensions)
    {
        if (points.Count == 0) return "[]";
        var lines = points.Select(p => dimensions == 2
            ? string.Create(CultureInfo.InvariantCulture, $"  {{\"X\":{p.X:R},\"Y\":{p.Y:R}}}")
            : string.Create(CultureInfo.InvariantCulture, $"  {{\"X\":{p.X:R},\"Y\":{p.Y:R},\"Z\":{p.Z:R}}}"));
        return "[" + Environment.NewLine + string.Join("," + Environment.NewLine, lines) + Environment.NewLine + "]";
    }

    /// <summary>Returns the canonical default sample for a viewer.</summary>
    public static string SampleJson(int dimensions) => ToCanonicalJson(dimensions == 2
        ? [new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0), new(0, 0, 0)]
        : [new(-1, -1, -1), new(1, -1, -1), new(1, 1, -1), new(-1, 1, -1), new(-1, -1, 1), new(1, -1, 1), new(1, 1, 1), new(-1, 1, 1), new(0, 0, 0)], dimensions);
}
