using System.Windows;
using System.Windows.Controls;

namespace GridControl;

/// <summary>A grid with configurable row and column counts, per-track sizes, and equal-size options.</summary>
public sealed class CellGridPanel : Grid
{
    public static readonly DependencyProperty RowCountProperty = DependencyProperty.Register(nameof(RowCount), typeof(int), typeof(CellGridPanel), new PropertyMetadata(1, OnLayoutChanged));
    public static readonly DependencyProperty ColumnCountProperty = DependencyProperty.Register(nameof(ColumnCount), typeof(int), typeof(CellGridPanel), new PropertyMetadata(1, OnLayoutChanged));
    public static readonly DependencyProperty EqualRowHeightsProperty = DependencyProperty.Register(nameof(EqualRowHeights), typeof(bool), typeof(CellGridPanel), new PropertyMetadata(true, OnLayoutChanged));
    public static readonly DependencyProperty EqualColumnWidthsProperty = DependencyProperty.Register(nameof(EqualColumnWidths), typeof(bool), typeof(CellGridPanel), new PropertyMetadata(true, OnLayoutChanged));
    public static readonly DependencyProperty RowSizesProperty = DependencyProperty.Register(nameof(RowSizes), typeof(IReadOnlyList<GridLength?>), typeof(CellGridPanel), new PropertyMetadata(null, OnLayoutChanged));
    public static readonly DependencyProperty ColumnSizesProperty = DependencyProperty.Register(nameof(ColumnSizes), typeof(IReadOnlyList<GridLength?>), typeof(CellGridPanel), new PropertyMetadata(null, OnLayoutChanged));

    public CellGridPanel() => Rebuild();

    public int RowCount { get => (int)GetValue(RowCountProperty); set => SetValue(RowCountProperty, value); }
    public int ColumnCount { get => (int)GetValue(ColumnCountProperty); set => SetValue(ColumnCountProperty, value); }
    public bool EqualRowHeights { get => (bool)GetValue(EqualRowHeightsProperty); set => SetValue(EqualRowHeightsProperty, value); }
    public bool EqualColumnWidths { get => (bool)GetValue(EqualColumnWidthsProperty); set => SetValue(EqualColumnWidthsProperty, value); }
    public IReadOnlyList<GridLength?>? RowSizes { get => (IReadOnlyList<GridLength?>?)GetValue(RowSizesProperty); set => SetValue(RowSizesProperty, value); }
    public IReadOnlyList<GridLength?>? ColumnSizes { get => (IReadOnlyList<GridLength?>?)GetValue(ColumnSizesProperty); set => SetValue(ColumnSizesProperty, value); }

    private static void OnLayoutChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((CellGridPanel)d).Rebuild();

    /// <summary>Finds the visible row and column at a point in the panel.</summary>
    public bool TryGetCellAt(Point position, out int row, out int column)
    {
        row = FindTrack(position.Y, RowDefinitions.Select(definition => definition.ActualHeight));
        column = FindTrack(position.X, ColumnDefinitions.Select(definition => definition.ActualWidth));
        return row >= 0 && column >= 0;
    }

    private static int FindTrack(double position, IEnumerable<double> sizes)
    {
        if (!double.IsFinite(position) || position < 0) return -1;
        double end = 0;
        int index = 0, lastVisible = -1;
        foreach (var size in sizes)
        {
            end += size;
            if (size > 0)
            {
                lastVisible = index;
                if (position < end) return index;
            }
            index++;
        }
        return position == end ? lastVisible : -1;
    }

    /// <summary>Equal sizing wins over individual sizes; otherwise a blank size means content sizing.</summary>
    internal static GridLength TrackLength(bool equal, IReadOnlyList<GridLength?>? sizes, int index) =>
        equal ? new GridLength(1, GridUnitType.Star) : sizes is not null && index < sizes.Count && sizes[index] is { } length ? length : GridLength.Auto;

    private void Rebuild()
    {
        RowDefinitions.Clear();
        ColumnDefinitions.Clear();
        for (var i = 0; i < Math.Max(1, RowCount); i++) RowDefinitions.Add(new RowDefinition { Height = TrackLength(EqualRowHeights, RowSizes, i) });
        for (var i = 0; i < Math.Max(1, ColumnCount); i++) ColumnDefinitions.Add(new ColumnDefinition { Width = TrackLength(EqualColumnWidths, ColumnSizes, i) });
    }
}
