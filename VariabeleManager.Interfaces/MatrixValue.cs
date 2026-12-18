using System.Collections.ObjectModel;
using System.Text.Json;

namespace VariabeleManager.Interfaces;

/// <summary>An immutable, row-major matrix of finite double-precision values.</summary>
public sealed class MatrixValue
{
    /// <summary>The maximum number of elements in a matrix.</summary>
    public const int MaxElements = 1_000_000;

    private readonly ReadOnlyCollection<double> _values;

    /// <summary>Creates a matrix, copying its row-major values.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is not positive or the matrix is too large.</exception>
    /// <exception cref="ArgumentException">The value count is incorrect or a value is not finite.</exception>
    public MatrixValue(int rows, int columns, IReadOnlyList<double> values)
    {
        ValidateDimensions(rows, columns);
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count != rows * columns)
            throw new ArgumentException("The number of values must equal Rows multiplied by Columns.", nameof(values));

        var copy = new double[values.Count];
        for (var index = 0; index < copy.Length; index++)
        {
            var value = values[index];
            if (!double.IsFinite(value))
                throw new ArgumentException($"Matrix value at index {index} must be finite.", nameof(values));
            copy[index] = value;
        }
        Rows = rows;
        Columns = columns;
        _values = Array.AsReadOnly(copy);
    }

    /// <summary>Gets the number of rows.</summary>
    public int Rows { get; }
    /// <summary>Gets the number of columns.</summary>
    public int Columns { get; }
    /// <summary>Gets the immutable row-major values.</summary>
    public IReadOnlyList<double> Values => _values;

    /// <summary>Gets the value at a zero-based row and column.</summary>
    public double this[int row, int column]
    {
        get
        {
            if ((uint)row >= (uint)Rows) throw new ArgumentOutOfRangeException(nameof(row));
            if ((uint)column >= (uint)Columns) throw new ArgumentOutOfRangeException(nameof(column));
            return _values[row * Columns + column];
        }
    }

    /// <summary>Parses a JSON object with Rows, Columns and a flat row-major Values array.</summary>
    /// <exception cref="FormatException">The JSON or matrix is invalid.</exception>
    public static MatrixValue Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new FormatException("A matrix must be a JSON object with Rows, Columns and Values.");
            JsonElement rows = default, columns = default, values = default;
            var seen = 0;
            foreach (var property in root.EnumerateObject())
            {
                var flag = property.Name switch { "Rows" => 1, "Columns" => 2, "Values" => 4, _ => 0 };
                if (flag == 0 || (seen & flag) != 0)
                    throw new FormatException($"Unexpected or duplicate matrix property '{property.Name}'.");
                seen |= flag;
                if (flag == 1) rows = property.Value;
                else if (flag == 2) columns = property.Value;
                else values = property.Value;
            }
            if (seen != 7 || rows.ValueKind != JsonValueKind.Number || !rows.TryGetInt32(out var rowCount) ||
                columns.ValueKind != JsonValueKind.Number || !columns.TryGetInt32(out var columnCount))
                throw new FormatException("Matrix Rows and Columns must be integers and Values must be present.");
            ValidateDimensions(rowCount, columnCount);
            if (values.ValueKind != JsonValueKind.Array || values.GetArrayLength() != rowCount * columnCount)
                throw new FormatException("Matrix Values must be a flat array with Rows multiplied by Columns elements.");
            var result = new double[values.GetArrayLength()];
            var index = 0;
            foreach (var element in values.EnumerateArray())
            {
                if (element.ValueKind != JsonValueKind.Number || !element.TryGetDouble(out var number) || !double.IsFinite(number))
                    throw new FormatException($"Matrix value at index {index} must be a finite number.");
                result[index++] = number;
            }
            return new MatrixValue(rowCount, columnCount, result);
        }
        catch (JsonException exception) { throw new FormatException("Invalid matrix JSON.", exception); }
        catch (ArgumentException exception) { throw new FormatException($"Invalid matrix: {exception.Message}", exception); }
    }

    /// <summary>Serializes to canonical JSON using Rows, Columns and row-major Values.</summary>
    public string ToJson() => JsonSerializer.Serialize(new { Rows, Columns, Values });

    /// <summary>Serializes a matrix to canonical JSON.</summary>
    public static string Serialize(MatrixValue value) => (value ?? throw new ArgumentNullException(nameof(value))).ToJson();

    /// <inheritdoc />
    public override string ToString() => ToJson();

    private static void ValidateDimensions(int rows, int columns)
    {
        if (rows <= 0) throw new ArgumentOutOfRangeException(nameof(rows), "Rows must be positive.");
        if (columns <= 0) throw new ArgumentOutOfRangeException(nameof(columns), "Columns must be positive.");
        if ((long)rows * columns > MaxElements)
            throw new ArgumentOutOfRangeException(nameof(rows), $"A matrix cannot exceed {MaxElements} elements.");
    }
}
