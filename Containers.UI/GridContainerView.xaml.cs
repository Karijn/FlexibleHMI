using FlexibleHMI.Interfaces;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Containers.UI;

/// <summary>Displays the controls of a grid container.</summary>
public partial class GridContainerView : UserControl
{
    private Point _dragStart;
    private TreeItemNode? _draggedNode;

    /// <summary>Creates the grid container view.</summary>
    public GridContainerView()
    {
        InitializeComponent();
        LayoutUpdated += UpdateTrackGrippers;
    }

    private sealed class TrackDrag(bool row, int index)
    {
        public bool Row { get; } = row;
        public int Index { get; } = index;
        public double InitialSize { get; set; }
        public double Change { get; set; }
        public GridContainerViewModel? Model { get; set; }
    }

    private void UpdateTrackGrippers(object? sender, EventArgs e)
    {
        if (!TrackGrippers.IsVisible || DataContext is not GridContainerViewModel || FindPanel(Cells) is not { } panel)
            return;

        var rows = panel.RowDefinitions.Count;
        var columns = panel.ColumnDefinitions.Count;
        if (TrackGrippers.Children.Count != 2 * (rows + columns) ||
            TrackGrippers.Children.OfType<Thumb>().Count(thumb => ((TrackDrag)thumb.Tag).Row) != 2 * rows)
        {
            TrackGrippers.Children.Clear();
            for (var i = 0; i < rows; i++) { AddTrackGripper(true, i); AddTrackGripper(true, i); }
            for (var i = 0; i < columns; i++) { AddTrackGripper(false, i); AddTrackGripper(false, i); }
        }

        var origin = panel.TranslatePoint(new Point(), TrackGrippers);
        var offset = 0d;
        for (var i = 0; i < rows; i++)
        {
            offset += panel.RowDefinitions[i].ActualHeight;
            var left = (Thumb)TrackGrippers.Children[2 * i];
            var right = (Thumb)TrackGrippers.Children[2 * i + 1];
            var top = Math.Max(0, Math.Min(TrackGrippers.ActualHeight - left.Height, origin.Y + offset - left.Height / 2));
            Canvas.SetLeft(left, Math.Max(0, Math.Min(TrackGrippers.ActualWidth - left.Width, origin.X)));
            Canvas.SetLeft(right, Math.Max(0, Math.Min(TrackGrippers.ActualWidth - right.Width, origin.X + panel.ActualWidth - right.Width)));
            Canvas.SetTop(left, top);
            Canvas.SetTop(right, top);
        }
        offset = 0;
        for (var i = 0; i < columns; i++)
        {
            offset += panel.ColumnDefinitions[i].ActualWidth;
            var top = (Thumb)TrackGrippers.Children[2 * rows + 2 * i];
            var bottom = (Thumb)TrackGrippers.Children[2 * rows + 2 * i + 1];
            var left = Math.Max(0, Math.Min(TrackGrippers.ActualWidth - top.Width, origin.X + offset - top.Width / 2));
            Canvas.SetLeft(top, left);
            Canvas.SetLeft(bottom, left);
            Canvas.SetTop(top, Math.Max(0, Math.Min(TrackGrippers.ActualHeight - top.Height, origin.Y)));
            Canvas.SetTop(bottom, Math.Max(0, Math.Min(TrackGrippers.ActualHeight - bottom.Height, origin.Y + panel.ActualHeight - bottom.Height)));
        }
    }

    private void AddTrackGripper(bool row, int index)
    {
        var thumb = new Thumb
        {
            Width = row ? 18 : 10,
            Height = row ? 10 : 18,
            Cursor = row ? Cursors.SizeNS : Cursors.SizeWE,
            Tag = new TrackDrag(row, index),
            ToolTip = $"Resize {(row ? "row" : "column")} {index}"
        };
        AutomationProperties.SetName(thumb, (string)thumb.ToolTip);
        thumb.DragStarted += TrackDragStarted;
        thumb.DragDelta += TrackDragDelta;
        thumb.DragCompleted += TrackDragCompleted;
        TrackGrippers.Children.Add(thumb);
    }

    private void TrackDragStarted(object sender, DragStartedEventArgs e)
    {
        var state = (TrackDrag)((Thumb)sender).Tag;
        state.Model = null;
        if (!TrackGrippers.IsVisible || DataContext is not GridContainerViewModel model || FindPanel(Cells) is not { } panel)
            return;
        state.Model = model;
        state.InitialSize = state.Row ? panel.RowDefinitions[state.Index].ActualHeight : panel.ColumnDefinitions[state.Index].ActualWidth;
        state.Change = 0;
    }

    private void TrackDragDelta(object sender, DragDeltaEventArgs e)
    {
        var state = (TrackDrag)((Thumb)sender).Tag;
        if (!TrackGrippers.IsVisible || state.Model is not { } model || !ReferenceEquals(model, DataContext)) return;
        state.Change += state.Row ? e.VerticalChange : e.HorizontalChange;
        var size = Math.Max(1, state.InitialSize + state.Change);
        if (!double.IsFinite(size)) return;
        var tracks = state.Row ? model.RowTracks : model.ColumnTracks;
        if (state.Index >= tracks.Count) return;
        tracks[state.Index].Size = size.ToString("R", CultureInfo.InvariantCulture);
    }

    private void TrackDragCompleted(object sender, DragCompletedEventArgs e) => ((TrackDrag)((Thumb)sender).Tag).Model = null;

    private void Handle_MouseDown(object sender, MouseButtonEventArgs e)
    {
        _dragStart = e.GetPosition(this);
        _draggedNode = (sender as FrameworkElement)?.DataContext is GridCellViewModel cell ? cell.Node : null;
    }

    private void Handle_MouseMove(object sender, MouseEventArgs e)
    {
        if (_draggedNode is null || e.LeftButton != MouseButtonState.Pressed) return;
        var point = e.GetPosition(this);
        if (Math.Abs(point.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(point.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        var data = new DataObject();
        data.SetData(typeof(TreeDragData), new TreeDragData(_draggedNode, null));
        _draggedNode = null;
        DragDrop.DoDragDrop((DependencyObject)sender, data, DragDropEffects.Move | DragDropEffects.Copy);
    }

    private void Grid_DragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(typeof(TreeDragData))) return;
        var data = (TreeDragData)e.Data.GetData(typeof(TreeDragData))!;
        e.Effects = data.Option is not null || e.KeyStates.HasFlag(DragDropKeyStates.ControlKey)
            ? DragDropEffects.Copy : DragDropEffects.Move;
        e.Handled = true;
    }

    private void Grid_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(typeof(TreeDragData)) || DataContext is not GridContainerViewModel model) return;
        var panel = FindPanel(Cells);
        if (panel is null || !panel.TryGetCellAt(e.GetPosition(panel), out var row, out var column) || !model.ContainsCell(row, column))
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }
        var data = (TreeDragData)e.Data.GetData(typeof(TreeDragData))!;
        var copy = data.Option is not null || e.KeyStates.HasFlag(DragDropKeyStates.ControlKey);
        var request = new GridDropRequest(data, model, row, column, copy);
        RaiseEvent(request);
        e.Effects = request.Succeeded ? (copy ? DragDropEffects.Copy : DragDropEffects.Move) : DragDropEffects.None;
        e.Handled = true;
    }

    private static GridContainerPanel? FindPanel(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is GridContainerPanel panel) return panel;
            if (FindPanel(child) is { } result) return result;
        }
        return null;
    }
}
