using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using FlexibleHMI.Interfaces;

namespace GridControl;

public partial class GridDocumentView : UserControl
{
    public GridDocumentView()
    {
        InitializeComponent();
        LayoutUpdated += UpdateTrackGrippers;
    }

    private sealed class TrackDrag(bool row, int index)
    {
        public bool Row { get; } = row;
        public int Index { get; } = index;
        public GridControlViewModel? Model { get; set; }
        public GridTrackDefinition[] Tracks { get; set; } = [];
        public string[] OriginalSizes { get; set; } = [];
        public int VisibleCount { get; set; }
        public bool WasEqual { get; set; }
        public bool Changed { get; set; }
        public double InitialSize { get; set; }
        public double Change { get; set; }
    }

    private void UpdateTrackGrippers(object? sender, EventArgs e)
    {
        if (!TrackGrippers.IsVisible || DataContext is not GridControlViewModel model || FindPanel(CellItems) is not { } panel) return;
        int rows = panel.RowDefinitions.Count, columns = panel.ColumnDefinitions.Count;
        if (TrackGrippers.Children.Count != 2 * (rows + columns) ||
            TrackGrippers.Children.OfType<Thumb>().Count(thumb => ((TrackDrag)thumb.Tag).Row) != 2 * rows)
        {
            TrackGrippers.Children.Clear();
            for (int i = 0; i < rows; i++) { AddTrackGripper(true, i); AddTrackGripper(true, i); }
            for (int i = 0; i < columns; i++) { AddTrackGripper(false, i); AddTrackGripper(false, i); }
        }

        var origin = panel.TranslatePoint(new Point(), TrackGrippers);
        double offset = 0;
        for (int i = 0; i < rows; i++)
        {
            offset += panel.RowDefinitions[i].ActualHeight;
            var left = (Thumb)TrackGrippers.Children[2 * i];
            var right = (Thumb)TrackGrippers.Children[2 * i + 1];
            var top = Clamp(origin.Y + offset - left.Height / 2, TrackGrippers.ActualHeight - left.Height);
            Canvas.SetLeft(left, Clamp(origin.X, TrackGrippers.ActualWidth - left.Width));
            Canvas.SetLeft(right, Clamp(origin.X + panel.ActualWidth - right.Width, TrackGrippers.ActualWidth - right.Width));
            Canvas.SetTop(left, top); Canvas.SetTop(right, top);
            UpdateAvailability(left, model, panel); UpdateAvailability(right, model, panel);
        }
        offset = 0;
        for (int i = 0; i < columns; i++)
        {
            offset += panel.ColumnDefinitions[i].ActualWidth;
            var top = (Thumb)TrackGrippers.Children[2 * rows + 2 * i];
            var bottom = (Thumb)TrackGrippers.Children[2 * rows + 2 * i + 1];
            var left = Clamp(origin.X + offset - top.Width / 2, TrackGrippers.ActualWidth - top.Width);
            Canvas.SetLeft(top, left); Canvas.SetLeft(bottom, left);
            Canvas.SetTop(top, Clamp(origin.Y, TrackGrippers.ActualHeight - top.Height));
            Canvas.SetTop(bottom, Clamp(origin.Y + panel.ActualHeight - bottom.Height, TrackGrippers.ActualHeight - bottom.Height));
            UpdateAvailability(top, model, panel); UpdateAvailability(bottom, model, panel);
        }
    }

    private static double Clamp(double value, double maximum) => Math.Max(0, Math.Min(Math.Max(0, maximum), value));

    private void AddTrackGripper(bool row, int index)
    {
        var name = $"Resize {(row ? "row" : "column")} {index + 1}";
        var thumb = new Thumb { Width = row ? 18 : 10, Height = row ? 10 : 18,
            Cursor = row ? Cursors.SizeNS : Cursors.SizeWE, Tag = new TrackDrag(row, index) };
        AutomationProperties.SetName(thumb, name);
        ToolTipService.SetShowOnDisabled(thumb, true);
        thumb.DragStarted += TrackDragStarted;
        thumb.DragDelta += TrackDragDelta;
        thumb.DragCompleted += TrackDragCompleted;
        TrackGrippers.Children.Add(thumb);
    }

    private static string? ResizeRestriction(GridControlViewModel model, CellGridPanel panel, TrackDrag state)
    {
        var tracks = state.Row ? model.RowTracks : model.ColumnTracks;
        int count = state.Row ? panel.RowDefinitions.Count : panel.ColumnDefinitions.Count;
        if (state.Index >= count) return "This track is no longer visible.";
        if (state.Index >= tracks.Count) return "This track is controlled by the bound track count; increase the direct count to resize it.";
        if (tracks[state.Index].Binding.PropertyName.Length > 0) return "This track is bound to a variable; select Direct value to resize it.";
        bool equal = state.Row ? model.EffectiveEqualRowHeights : model.EffectiveEqualColumnWidths;
        if (!equal) return null;
        var equalBinding = model.Bindings[state.Row ? nameof(model.EqualRowHeights) : nameof(model.EqualColumnWidths)];
        if (equalBinding.PropertyName.Length > 0) return "Equal sizing is controlled by a variable; select Direct value to resize tracks.";
        if (tracks.Count < count || tracks.Take(count).Any(track => track.Binding.PropertyName.Length > 0))
            return "Equal sizing includes variable-controlled tracks; select Direct value for all tracks before resizing.";
        return null;
    }

    private static void UpdateAvailability(Thumb thumb, GridControlViewModel model, CellGridPanel panel)
    {
        var state = (TrackDrag)thumb.Tag;
        var restriction = ResizeRestriction(model, panel, state);
        thumb.IsEnabled = restriction is null;
        thumb.ToolTip = restriction ?? $"Resize {(state.Row ? "row" : "column")} {state.Index + 1}";
    }

    private void TrackDragStarted(object sender, DragStartedEventArgs e)
    {
        var state = (TrackDrag)((Thumb)sender).Tag;
        state.Model = null;
        if (!TrackGrippers.IsVisible || DataContext is not GridControlViewModel model || FindPanel(CellItems) is not { } panel ||
            ResizeRestriction(model, panel, state) is not null) return;
        state.Model = model;
        state.Tracks = (state.Row ? model.RowTracks : model.ColumnTracks).ToArray();
        state.OriginalSizes = state.Tracks.Select(track => track.Size).ToArray();
        state.VisibleCount = state.Row ? panel.RowDefinitions.Count : panel.ColumnDefinitions.Count;
        state.WasEqual = state.Row ? model.EffectiveEqualRowHeights : model.EffectiveEqualColumnWidths;
        state.InitialSize = state.Row ? panel.RowDefinitions[state.Index].ActualHeight : panel.ColumnDefinitions[state.Index].ActualWidth;
        state.Change = 0;
        state.Changed = false;
    }

    private void TrackDragDelta(object sender, DragDeltaEventArgs e)
    {
        var state = (TrackDrag)((Thumb)sender).Tag;
        if (!TrackGrippers.IsVisible || state.Model is not { } model || !ReferenceEquals(model, DataContext) ||
            FindPanel(CellItems) is not { } panel || ResizeRestriction(model, panel, state) is not null) return;
        var tracks = state.Row ? model.RowTracks : model.ColumnTracks;
        if (!tracks.SequenceEqual(state.Tracks) || (state.Row ? panel.RowDefinitions.Count : panel.ColumnDefinitions.Count) != state.VisibleCount) return;
        state.Change += state.Row ? e.VerticalChange : e.HorizontalChange;
        var size = Math.Max(1, state.InitialSize + state.Change);
        if (!double.IsFinite(size) || (!state.Changed && state.Change == 0)) return;
        if (!state.Changed && state.WasEqual)
        {
            foreach (var track in tracks.Take(state.VisibleCount)) track.Size = "*";
            if (state.Row) model.EqualRowHeights = false; else model.EqualColumnWidths = false;
        }
        state.Changed = true;
        tracks[state.Index].Size = size.ToString("R", CultureInfo.InvariantCulture);
    }

    private void TrackDragCompleted(object sender, DragCompletedEventArgs e)
    {
        var state = (TrackDrag)((Thumb)sender).Tag;
        if (e.Canceled && state.Changed && state.Model is { } model && ReferenceEquals(model, DataContext))
        {
            var tracks = state.Row ? model.RowTracks : model.ColumnTracks;
            var modified = state.WasEqual ? tracks.Take(state.VisibleCount) : tracks.Skip(state.Index).Take(1);
            var equalBinding = model.Bindings[state.Row ? nameof(model.EqualRowHeights) : nameof(model.EqualColumnWidths)];
            if (tracks.SequenceEqual(state.Tracks) && modified.All(track => track.Binding.PropertyName.Length == 0) &&
                (!state.WasEqual || equalBinding.PropertyName.Length == 0))
            {
                foreach (var track in modified) track.Size = state.OriginalSizes[tracks.IndexOf(track)];
                if (state.WasEqual)
                {
                    if (state.Row) model.EqualRowHeights = true; else model.EqualColumnWidths = true;
                }
            }
        }
        state.Model = null;
    }

    private static CellGridPanel? FindPanel(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is CellGridPanel panel) return panel;
            if (FindPanel(child) is { } nested) return nested;
        }
        return null;
    }

    private void Cell_DragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(typeof(TreeDragData))) return;
        var data = (TreeDragData)e.Data.GetData(typeof(TreeDragData))!;
        e.Effects = data.Option is not null || e.KeyStates.HasFlag(DragDropKeyStates.ControlKey) ? DragDropEffects.Copy : DragDropEffects.Move;
        e.Handled = true;
    }

    private void Grid_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(typeof(TreeDragData))) return;
        e.Handled = true;
        if (DataContext is not GridControlViewModel model || sender is not CellGridPanel panel ||
            !panel.TryGetCellAt(e.GetPosition(panel), out var row, out var column))
        {
            e.Effects = DragDropEffects.None;
            return;
        }
        var data = (TreeDragData)e.Data.GetData(typeof(TreeDragData))!;
        var copy = data.Option is not null || e.KeyStates.HasFlag(DragDropKeyStates.ControlKey);
        var request = new GridDropRequest(data, model, row, column, copy);
        RaiseEvent(request);
        e.Effects = request.Succeeded ? (copy ? DragDropEffects.Copy : DragDropEffects.Move) : DragDropEffects.None;
    }

    private void Cell_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(typeof(TreeDragData))) return;
        e.Handled = true;
        if (DataContext is not GridControlViewModel model || (sender as FrameworkElement)?.DataContext is not GridCellDefinition cell)
        {
            e.Effects = DragDropEffects.None;
            return;
        }
        var data = (TreeDragData)e.Data.GetData(typeof(TreeDragData))!;
        var copy = data.Option is not null || e.KeyStates.HasFlag(DragDropKeyStates.ControlKey);
        var request = new GridDropRequest(data, model, cell.EffectiveRow, cell.EffectiveColumn, copy) { Cell = cell };
        RaiseEvent(request);
        e.Effects = request.Succeeded ? (copy ? DragDropEffects.Copy : DragDropEffects.Move) : DragDropEffects.None;
    }
}
