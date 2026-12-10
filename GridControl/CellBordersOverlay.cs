using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GridControl;

/// <summary>Draws the visible cell outlines over the grid without intercepting input.</summary>
public sealed class CellBordersOverlay : FrameworkElement
{
    public static readonly DependencyProperty ItemsHostProperty = DependencyProperty.Register(
        nameof(ItemsHost), typeof(ItemsControl), typeof(CellBordersOverlay), new PropertyMetadata(null, OnItemsHostChanged));

    private GridControlViewModel? _model;
    private readonly HashSet<GridCellDefinition> _cells = [];
    private double[] _layout = [];

    public CellBordersOverlay()
    {
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        DataContextChanged += (_, _) => Subscribe();
    }

    public ItemsControl? ItemsHost { get => (ItemsControl?)GetValue(ItemsHostProperty); set => SetValue(ItemsHostProperty, value); }

    private static void OnItemsHostChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args) => ((CellBordersOverlay)sender).InvalidateVisual();
    private void OnLoaded(object sender, RoutedEventArgs args) { Subscribe(); LayoutUpdated += OnLayoutUpdated; }
    private void OnUnloaded(object sender, RoutedEventArgs args) { LayoutUpdated -= OnLayoutUpdated; Unsubscribe(); }

    private void Subscribe()
    {
        Unsubscribe();
        if (!IsLoaded || DataContext is not GridControlViewModel model) return;
        _model = model;
        model.PropertyChanged += ModelChanged;
        model.Cells.CollectionChanged += CellsChanged;
        UpdateCells();
        InvalidateVisual();
    }

    private void Unsubscribe()
    {
        if (_model is not null)
        {
            _model.PropertyChanged -= ModelChanged;
            _model.Cells.CollectionChanged -= CellsChanged;
        }
        foreach (var cell in _cells) cell.PropertyChanged -= CellChanged;
        _cells.Clear();
        _model = null;
        _layout = [];
        InvalidateVisual();
    }

    private void UpdateCells()
    {
        foreach (var cell in _cells) cell.PropertyChanged -= CellChanged;
        _cells.Clear();
        if (_model is null) return;
        foreach (var cell in _model.Cells)
            if (_cells.Add(cell)) cell.PropertyChanged += CellChanged;
    }

    private void CellsChanged(object? sender, NotifyCollectionChangedEventArgs args) { UpdateCells(); InvalidateVisual(); }
    private void CellChanged(object? sender, PropertyChangedEventArgs args) => InvalidateVisual();
    private void ModelChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(GridControlViewModel.EffectiveShowCellBorders)) InvalidateVisual();
    }

    private void OnLayoutUpdated(object? sender, EventArgs args)
    {
        var panel = FindPanel(ItemsHost);
        var layout = panel is null ? [] : panel.RowDefinitions.Select(row => row.ActualHeight)
            .Concat(panel.ColumnDefinitions.Select(column => column.ActualWidth))
            .Prepend(panel.TranslatePoint(new Point(), this).Y)
            .Prepend(panel.TranslatePoint(new Point(), this).X)
            .Prepend(panel.RowDefinitions.Count).ToArray();
        if (_layout.SequenceEqual(layout)) return;
        _layout = layout;
        InvalidateVisual();
    }

    private static CellGridPanel? FindPanel(DependencyObject? parent)
    {
        if (parent is null) return null;
        if (parent is CellGridPanel panel) return panel;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            if (FindPanel(VisualTreeHelper.GetChild(parent, i)) is { } result) return result;
        return null;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (_model is not { EffectiveShowCellBorders: true } model || FindPanel(ItemsHost) is not { } panel) return;
        var origin = panel.TranslatePoint(new Point(), this);
        var rows = Offsets(panel.RowDefinitions.Select(row => row.ActualHeight), origin.Y);
        var columns = Offsets(panel.ColumnDefinitions.Select(column => column.ActualWidth), origin.X);
        int rowCount = rows.Length - 1, columnCount = columns.Length - 1;
        var cells = model.Cells.Where(cell => cell.IsInsideGrid && cell.EffectiveRow < rowCount && cell.EffectiveColumn < columnCount)
            .OrderBy(cell => (long)cell.EffectiveRowSpan * cell.EffectiveColumnSpan).ToArray();
        var owners = new int[rowCount, columnCount];
        var next = new int[rowCount, columnCount + 1];
        for (int row = 0; row < rowCount; row++)
        {
            for (int column = 0; column < columnCount; column++) { owners[row, column] = -1; next[row, column] = column; }
            next[row, columnCount] = columnCount;
        }
        int FindNext(int row, int column)
        {
            while (next[row, column] != column)
            {
                next[row, column] = next[row, next[row, column]];
                column = next[row, column];
            }
            return column;
        }
        // Claim tracks from highest to lowest priority, skipping tracks already claimed by a larger span.
        for (int index = cells.Length - 1; index >= 0; index--)
        {
            var cell = cells[index];
            int endColumn = Math.Min(columnCount, cell.EffectiveColumn + cell.EffectiveColumnSpan);
            for (int row = cell.EffectiveRow; row < Math.Min(rowCount, cell.EffectiveRow + cell.EffectiveRowSpan); row++)
                for (int column = FindNext(row, cell.EffectiveColumn); column < endColumn; column = FindNext(row, column))
                {
                    owners[row, column] = index;
                    next[row, column] = FindNext(row, column + 1);
                }
        }
        var clips = new GeometryGroup[cells.Length];
        for (int row = 0; row < rowCount; row++)
            for (int column = 0; column < columnCount; column++)
            {
                int owner = owners[row, column];
                if (owner < 0 || rows[row + 1] <= rows[row] || columns[column + 1] <= columns[column]) continue;
                clips[owner] ??= new GeometryGroup();
                clips[owner].Children.Add(new RectangleGeometry(new Rect(new Point(columns[column], rows[row]), new Point(columns[column + 1], rows[row + 1]))));
            }
        for (int index = 0; index < cells.Length; index++)
        {
            if (clips[index] is not { } clip) continue;
            var cell = cells[index];
            double left = columns[cell.EffectiveColumn], top = rows[cell.EffectiveRow];
            double right = columns[Math.Min(columnCount, cell.EffectiveColumn + cell.EffectiveColumnSpan)];
            double bottom = rows[Math.Min(rowCount, cell.EffectiveRow + cell.EffectiveRowSpan)];
            double width = cell.EffectiveBorderThickness.Left;
            if (width <= 0 || right <= left || bottom <= top) continue;
            double inset = Math.Min(width / 2, Math.Min((right - left) / 2, (bottom - top) / 2));
            dc.PushClip(clip);
            dc.DrawRectangle(null, new Pen(cell.BorderBrush, width), new Rect(new Point(left + inset, top + inset), new Point(right - inset, bottom - inset)));
            dc.Pop();
        }
    }

    private static double[] Offsets(IEnumerable<double> sizes, double start)
    {
        var offsets = new List<double> { start };
        foreach (double size in sizes) offsets.Add(offsets[^1] + size);
        return offsets.ToArray();
    }
}
