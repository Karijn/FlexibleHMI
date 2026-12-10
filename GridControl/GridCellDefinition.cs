using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Controls.UI;
using FlexibleHMI.Interfaces;

namespace GridControl;

public enum CellPanelKind { Stack, Wrap }

public enum CellOrientation { Horizontal, Vertical }

/// <summary>A cell of the grid: its placement, its stack or wrap panel, its appearance, and the controls it holds.</summary>
public sealed class GridCellDefinition : ObservableObject
{
    private readonly GridControlViewModel _owner;
    private readonly Dictionary<string, BaseControlVariabeleBinding> _bindings = new(StringComparer.Ordinal);
    private int _row, _column, _rowSpan = 1, _columnSpan = 1;
    private CellOrientation _orientation = CellOrientation.Vertical;
    private CellPanelKind _panel = CellPanelKind.Stack;
    private HorizontalAlignment _horizontalAlignment = HorizontalAlignment.Stretch;
    private VerticalAlignment _verticalAlignment = VerticalAlignment.Stretch;
    private double _padding = 4, _margin, _borderWidth = 1;
    private Color _borderColor = Colors.Gray, _outerColor = Colors.Transparent, _backgroundColor = Colors.Transparent;

    internal GridCellDefinition(GridControlViewModel owner, int row, int column)
    {
        _owner = owner;
        _row = row;
        _column = column;
        Fields =
        [
            IntField("Row", "Row (0-based)", GridControlViewModel.MaxTracks - 1, () => _row, value => Row = value),
            IntField("Column", "Column (0-based)", GridControlViewModel.MaxTracks - 1, () => _column, value => Column = value),
            IntField("RowSpan", "Row span", GridControlViewModel.MaxTracks, () => _rowSpan, value => RowSpan = value, 1),
            IntField("ColumnSpan", "Column span", GridControlViewModel.MaxTracks, () => _columnSpan, value => ColumnSpan = value, 1),
            ChoiceField("Panel", "Panel (Stack or Wrap)", () => _panel, value => Panel = value),
            ChoiceField("Orientation", "Orientation", () => _orientation, value => Orientation = value),
            ChoiceField("HorizontalAlignment", "Horizontal alignment (Left, Center, Right, Stretch)", () => _horizontalAlignment, value => HorizontalAlignment = value),
            ChoiceField("VerticalAlignment", "Vertical alignment (Top, Center, Bottom, Stretch)", () => _verticalAlignment, value => VerticalAlignment = value),
            NumberField("Padding", "Padding", () => _padding, value => Padding = value),
            NumberField("Margin", "Margin", () => _margin, value => Margin = value),
            NumberField("BorderWidth", "Border width", () => _borderWidth, value => BorderWidth = value),
            ColorField("BorderColor", "Border color", () => _borderColor, value => BorderColor = value),
            ColorField("OuterColor", "Outer color", () => _outerColor, value => OuterColor = value),
            ColorField("BackgroundColor", "Background color", () => _backgroundColor, value => BackgroundColor = value),
        ];
    }

    /// <summary>Every setting of this cell, in editing order.</summary>
    public IReadOnlyList<GridField> Fields { get; }

    /// <summary>The controls shown in this cell, in tree order.</summary>
    public ObservableCollection<TreeItemNode> Children { get; } = [];

    /// <summary>The cell assignments for these controls, in tree order.</summary>
    public ObservableCollection<GridChildAssignment> ControlAssignments { get; } = [];

    internal IEnumerable<BaseControlVariabeleBinding> Bindings => _bindings.Values;
    public string Label => $"Row {_row}, column {_column} ({_rowSpan} x {_columnSpan})";

    public int Row { get => _row; set => Set(ref _row, Range(value, 0, GridControlViewModel.MaxTracks - 1, "Row"), true); }
    public int Column { get => _column; set => Set(ref _column, Range(value, 0, GridControlViewModel.MaxTracks - 1, "Column"), true); }
    public int RowSpan { get => _rowSpan; set => Set(ref _rowSpan, Range(value, 1, GridControlViewModel.MaxTracks, "Row span")); }
    public int ColumnSpan { get => _columnSpan; set => Set(ref _columnSpan, Range(value, 1, GridControlViewModel.MaxTracks, "Column span")); }
    public CellOrientation Orientation { get => _orientation; set => Set(ref _orientation, Defined(value)); }
    public CellPanelKind Panel { get => _panel; set => Set(ref _panel, Defined(value)); }
    public HorizontalAlignment HorizontalAlignment { get => _horizontalAlignment; set => Set(ref _horizontalAlignment, Defined(value)); }
    public VerticalAlignment VerticalAlignment { get => _verticalAlignment; set => Set(ref _verticalAlignment, Defined(value)); }
    public double Padding { get => _padding; set => Set(ref _padding, NonNegative(value, "Padding")); }
    public double Margin { get => _margin; set => Set(ref _margin, NonNegative(value, "Margin")); }
    public double BorderWidth { get => _borderWidth; set => Set(ref _borderWidth, NonNegative(value, "Border width")); }
    public Color BorderColor { get => _borderColor; set => Set(ref _borderColor, value); }
    public Color OuterColor { get => _outerColor; set => Set(ref _outerColor, value); }
    public Color BackgroundColor { get => _backgroundColor; set => Set(ref _backgroundColor, value); }

    public int EffectiveRow => Integer("Row", _row, 0, GridControlViewModel.MaxTracks - 1);
    public int EffectiveColumn => Integer("Column", _column, 0, GridControlViewModel.MaxTracks - 1);
    public int EffectiveRowSpan => Integer("RowSpan", _rowSpan, 1, GridControlViewModel.MaxTracks);
    public int EffectiveColumnSpan => Integer("ColumnSpan", _columnSpan, 1, GridControlViewModel.MaxTracks);
    public CellPanelKind EffectivePanel => Choice("Panel", _panel);
    public CellOrientation EffectiveOrientationKind => Choice("Orientation", _orientation);
    public System.Windows.Controls.Orientation EffectiveOrientation => EffectiveOrientationKind == CellOrientation.Horizontal ? System.Windows.Controls.Orientation.Horizontal : System.Windows.Controls.Orientation.Vertical;
    public bool IsWrap => EffectivePanel == CellPanelKind.Wrap;
    public HorizontalAlignment EffectiveHorizontalAlignment => Choice("HorizontalAlignment", _horizontalAlignment);
    public VerticalAlignment EffectiveVerticalAlignment => Choice("VerticalAlignment", _verticalAlignment);
    public Thickness EffectivePadding => new(Number("Padding", _padding));
    public Thickness EffectiveMargin => new(Number("Margin", _margin));
    public Thickness EffectiveBorderThickness => new(Number("BorderWidth", _borderWidth));
    public Brush BorderBrush => Paint("BorderColor", _borderColor);
    public Brush OuterBrush => Paint("OuterColor", _outerColor);
    public Brush BackgroundBrush => Paint("BackgroundColor", _backgroundColor);

    /// <summary>False when the grid has too few rows or columns to reach this cell.</summary>
    public bool IsInsideGrid => EffectiveRow < _owner.EffectiveRowCount && EffectiveColumn < _owner.EffectiveColumnCount;

    internal void RaiseGridSizeChanged() => OnPropertyChanged(nameof(IsInsideGrid));

    internal void RaiseEffective()
    {
        foreach (var name in new[]
        {
            nameof(EffectiveRow), nameof(EffectiveColumn), nameof(EffectiveRowSpan), nameof(EffectiveColumnSpan), nameof(EffectivePanel), nameof(EffectiveOrientationKind),
            nameof(EffectiveOrientation), nameof(IsWrap), nameof(EffectiveHorizontalAlignment), nameof(EffectiveVerticalAlignment), nameof(EffectivePadding), nameof(EffectiveMargin), nameof(EffectiveBorderThickness),
            nameof(BorderBrush), nameof(OuterBrush), nameof(BackgroundBrush), nameof(IsInsideGrid)
        })
            OnPropertyChanged(name);
    }

    private void Set<T>(ref T field, T value, bool resort = false)
    {
        if (!SetProperty(ref field, value)) return;
        OnPropertyChanged(nameof(Label));
        RaiseEffective();
        foreach (var item in Fields) item.Refresh();
        _owner.CellChanged(this, resort);
    }

    private static int Range(int value, int minimum, int maximum, string name) =>
        value < minimum || value > maximum ? throw new ArgumentOutOfRangeException(name, $"{name} must be between {minimum} and {maximum}.") : value;

    private static double NonNegative(double value, string name) =>
        !double.IsFinite(value) || value < 0 ? throw new ArgumentOutOfRangeException(name, $"{name} must be a finite number of zero or more.") : value;

    private static T Defined<T>(T value) where T : struct, Enum =>
        Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(value));

    private BaseControlVariabeleBinding Bind(string key, BaseControlVariabeleKind kind, Func<object> literal)
    {
        var binding = _owner.NewBinding("Cell." + key, kind, literal);
        binding.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(BaseControlVariabeleBinding.Effective)) return;
            RaiseEffective();
            if (key is "Row" or "Column" or "RowSpan" or "ColumnSpan") OnPropertyChanged(nameof(Label));
        };
        _bindings.Add(key, binding);
        return binding;
    }

    private GridTextField IntField(string key, string label, int maximum, Func<int> get, Action<int> set, int minimum = 0) =>
        new(label, Bind(key, BaseControlVariabeleKind.Number, () => get()), () => get().ToString(CultureInfo.InvariantCulture), text =>
        {
            if (!int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
                throw new FormatException($"Enter a whole number from {minimum} to {maximum}.");
            set(value);
        });

    private GridTextField NumberField(string key, string label, Func<double> get, Action<double> set) =>
        new(label, Bind(key, BaseControlVariabeleKind.Number, () => get()), () => get().ToString(CultureInfo.InvariantCulture), text =>
        {
            if (!double.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
                throw new FormatException("Enter a number of zero or more. Use a period for decimals.");
            set(value);
        });

    private GridChoiceField ChoiceField<T>(string key, string label, Func<T> get, Action<T> set) where T : struct, Enum =>
        new(label, Bind(key, BaseControlVariabeleKind.String, () => get().ToString()), Enum.GetNames<T>(), () => get().ToString(), text => set(Enum.Parse<T>(text)));

    private GridColorField ColorField(string key, string label, Func<Color> get, Action<Color> set) =>
        new(label, Bind(key, BaseControlVariabeleKind.ColorOrBrush, () => get()), get, set);

    private int Integer(string key, int literal, int minimum, int maximum) =>
        _bindings[key].PropertyName.Length > 0 && _bindings[key].Effective is double number && double.IsFinite(number) && Math.Round(number) >= minimum && Math.Round(number) <= maximum
            ? (int)Math.Round(number) : literal;

    private double Number(string key, double literal) =>
        _bindings[key].PropertyName.Length > 0 && _bindings[key].Effective is double number && double.IsFinite(number) && number >= 0 ? number : literal;

    private T Choice<T>(string key, T literal) where T : struct, Enum =>
        _bindings[key].PropertyName.Length > 0 && _bindings[key].Effective is string text && Enum.TryParse<T>(text.Trim(), true, out var value) && Enum.IsDefined(value) ? value : literal;

    private Brush Paint(string key, Color literal)
    {
        var binding = _bindings[key];
        if (binding.EffectiveBrush is { } brush) return brush;
        var solid = new SolidColorBrush(binding.Effective is Color color ? color : literal);
        solid.Freeze();
        return solid;
    }

    internal GridCellSettings Save() => new(_row, _column, _rowSpan, _columnSpan, _orientation.ToString(), _panel.ToString(), _padding, _margin, _borderWidth,
        _borderColor.ToString(), _outerColor.ToString(), _backgroundColor.ToString(),
        _bindings.Where(pair => pair.Value.PropertyName.Length > 0).ToDictionary(pair => pair.Key, pair => pair.Value.PropertyName),
        _horizontalAlignment.ToString(), _verticalAlignment.ToString());

    /// <summary>Replaces every setting without raising document changes. Throws <see cref="InvalidDataException"/> for invalid data.</summary>
    internal void Load(GridCellSettings settings)
    {
        try
        {
            var orientation = Enum.Parse<CellOrientation>(settings.Orientation ?? "", true);
            var panel = Enum.Parse<CellPanelKind>(settings.Panel ?? "", true);
            var borderColor = Parse(settings.BorderColor);
            var outerColor = Parse(settings.OuterColor);
            var backgroundColor = Parse(settings.BackgroundColor);
            var horizontal = settings.HorizontalAlignment is null ? HorizontalAlignment.Stretch : Enum.Parse<HorizontalAlignment>(settings.HorizontalAlignment, true);
            var vertical = settings.VerticalAlignment is null ? VerticalAlignment.Stretch : Enum.Parse<VerticalAlignment>(settings.VerticalAlignment, true);
            if (!Enum.IsDefined(horizontal) || !Enum.IsDefined(vertical)) throw new InvalidDataException("Invalid grid cell alignment.");
            if (!Enum.IsDefined(orientation) || !Enum.IsDefined(panel)) throw new InvalidDataException("Invalid grid cell panel.");
            Range(settings.Row, 0, GridControlViewModel.MaxTracks - 1, "Row");
            Range(settings.Column, 0, GridControlViewModel.MaxTracks - 1, "Column");
            Range(settings.RowSpan, 1, GridControlViewModel.MaxTracks, "Row span");
            Range(settings.ColumnSpan, 1, GridControlViewModel.MaxTracks, "Column span");
            NonNegative(settings.Padding, "Padding");
            NonNegative(settings.Margin, "Margin");
            NonNegative(settings.BorderWidth, "Border width");
            if (settings.Sources is not null && settings.Sources.Any(source => !_bindings.ContainsKey(source.Key) || string.IsNullOrWhiteSpace(source.Value)))
                throw new InvalidDataException("Invalid grid cell property source.");

            (_row, _column, _rowSpan, _columnSpan) = (settings.Row, settings.Column, settings.RowSpan, settings.ColumnSpan);
            (_orientation, _panel) = (orientation, panel);
            (_horizontalAlignment, _verticalAlignment) = (horizontal, vertical);
            (_padding, _margin, _borderWidth) = (settings.Padding, settings.Margin, settings.BorderWidth);
            (_borderColor, _outerColor, _backgroundColor) = (borderColor, outerColor, backgroundColor);
            foreach (var pair in _bindings) pair.Value.PropertyName = settings.Sources?.GetValueOrDefault(pair.Key) ?? "";
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException or OverflowException or NotSupportedException)
        {
            throw new InvalidDataException("Invalid grid cell settings.", exception);
        }
        OnPropertyChanged(nameof(Label));
        foreach (var field in Fields) field.Refresh();
        RaiseEffective();
    }

    private static Color Parse(string? text) =>
        string.IsNullOrWhiteSpace(text) || ColorConverter.ConvertFromString(text) is not Color color ? throw new FormatException("Invalid color.") : color;
}

internal sealed record GridCellSettings(
    int Row, int Column, int RowSpan, int ColumnSpan, string Orientation, string Panel, double Padding, double Margin, double BorderWidth,
    string BorderColor, string OuterColor, string BackgroundColor, Dictionary<string, string>? Sources,
    string? HorizontalAlignment = null, string? VerticalAlignment = null);
