using CommunityToolkit.Mvvm.ComponentModel;
using System.Globalization;
using VariabeleManager.Interfaces;

namespace VariabeleManager.UI;

/// <summary>Represents a property row displayed by the Variable Manager.</summary>
public partial class NameValue : ObservableObject
{
    /// <summary>Gets or sets the property name.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GroupName))]
    [NotifyPropertyChangedFor(nameof(DisplayName))]
    private string _name = string.Empty;

    /// <summary>Gets the group prefix, or an empty string for ungrouped names.</summary>
    public string GroupName => VariableNameGrouping.GetGroup(Name);

    /// <summary>Gets the name displayed within the group.</summary>
    public string DisplayName => VariableNameGrouping.GetDisplayName(Name);

    /// <summary>Gets or sets the displayed property type.</summary>
    [ObservableProperty]
    private string _type = string.Empty;

    /// <summary>Gets or sets the property value.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayValue))]
    private object? _value;

    /// <summary>Gets the display value, formatting colors, vectors and matrices as readable text.</summary>
    public object? DisplayValue => Value switch
    {
        System.Drawing.Color color => ColorValue.Format(color),
        StructValue { TypeName: "Vector2" } vector => FormatVector(vector, 2),
        StructValue { TypeName: "Vector3" } vector => FormatVector(vector, 3),
        MatrixValue matrix => FormatMatrix(matrix),
        _ => Value
    };

    private static string FormatNumber(object? value) => value switch
    {
        double number => number.ToString("G15", CultureInfo.CurrentCulture),
        int integer => integer.ToString(CultureInfo.CurrentCulture),
        _ => "?"
    };

    private static string FormatVector(StructValue value, int dimensions)
    {
        var names = dimensions == 2 ? new[] { "X", "Y" } : new[] { "X", "Y", "Z" };
        return string.Join(", ", names.Select(name => $"{name}={FormatNumber(value.Fields.TryGetValue(name, out var field) ? field : null)}"));
    }

    private static string FormatMatrix(MatrixValue matrix)
    {
        const int maximumRows = 4;
        const int maximumColumns = 8;
        var rows = Math.Min(matrix.Rows, maximumRows);
        var columns = Math.Min(matrix.Columns, maximumColumns);
        var lines = new List<string>(rows);
        for (var row = 0; row < rows; row++)
        {
            var values = Enumerable.Range(0, columns)
                .Select(column => matrix[row, column].ToString("G8", CultureInfo.CurrentCulture));
            lines.Add("[" + string.Join(", ", values) + (columns < matrix.Columns ? ", ...]" : "]"));
        }
        if (rows < matrix.Rows) lines.Add("...");
        return $"{matrix.Rows} x {matrix.Columns}: " + string.Join(" ", lines);
    }
}
