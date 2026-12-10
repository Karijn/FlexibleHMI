using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using FlexibleHMI.Interfaces;
using FlexibleHMI.Services;
using FlexibleHMI.ViewModels;
using GridControl;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager;

internal static class GridCellDropChecks
{
    public class Fake<T> : DispatchProxy where T : class
    {
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method!.Name == "get_RecentFiles") return Array.Empty<string>();
            if (method.Name == "Confirm") return true;
            if (method.ReturnType == typeof(void)) return null;
            return method.ReturnType.IsValueType ? Activator.CreateInstance(method.ReturnType) : null;
        }
    }

    private sealed class Node(string kind) : TreeItemNode
    {
        public override string Kind => kind;
        public override int MaxChildren => -1;
        public override string ChildRule => "Children";
        public override TreeItemNode Copy() => Copy(new Node(kind));
    }

    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    public static void Run()
    {
        var variables = new VariableHandler();
        var services = new ServiceCollection();
        var kinds = new[] { "propertymanager", "calculation", "functiongenerator", "communicationManager" };
        foreach (var kind in kinds) services.AddKeyedTransient<TreeItemNode>(kind, (_, key) => new Node((string)key!));
        using var provider = services.BuildServiceProvider();
        var creators = kinds.ToDictionary(kind => kind, kind => new TreeItemOption(kind, kind, "Managers", kind, TreeItemOption.CreateDiamondImage(Colors.Red), provider));
        var vm = new MainWindowViewModel(DispatchProxy.Create<IConfirmationService, Fake<IConfirmationService>>(),
            DispatchProxy.Create<IThemeService, Fake<IThemeService>>(), DispatchProxy.Create<ITreeDocumentService, Fake<ITreeDocumentService>>(),
            new EmptyTreeDocumentVariabeles(), DispatchProxy.Create<IUserSettingsService, Fake<IUserSettingsService>>(), creators, variables: variables);
        var grid = new GridControlViewModel(variables) { Width = 400, Height = 300, RowCount = 2, ColumnCount = 2, BorderWidth = 0 };
        grid.Bindings[nameof(grid.BorderWidth)].PropertyName = "";
        grid.EqualRowHeights = false; grid.EqualColumnWidths = false;
        grid.RowTracks[0].Size = "50"; grid.RowTracks[1].Size = "*";
        grid.ColumnTracks[0].Size = "80"; grid.ColumnTracks[1].Size = "*";
        foreach (var cell in grid.Cells.ToArray()) grid.RemoveCell(cell);
        vm.RootItems.Add(grid);
        var child = new Node("test") { Name = "test" }; vm.RootItems.Add(child);
        var view = new GridDocumentView { DataContext = grid };
        var window = new Window { Content = view, Width = 600, Height = 500, ShowInTaskbar = false };
        window.AddHandler(GridDropRequest.Event, new EventHandler<GridDropRequest>((_, request) =>
        {
            request.Succeeded = request.Cell is null
                ? vm.DropOnCellPosition(request.Data, request.Target, request.Row, request.Column, request.Copy)
                : vm.DropOnCell(request.Data, request.Target, request.Cell, request.Copy);
            request.Handled = true;
        }));
        window.Show();
        try
        {
            Pump();
            var panel = Descendants(view).OfType<CellGridPanel>().Single();
            Check(panel.Background is not null && panel.AllowDrop && ReferenceEquals(panel.InputHitTest(new Point(81, 51)), panel), "uncovered panel accepts hit testing and drops");
            Check(panel.TryGetCellAt(new Point(81, 51), out int row, out int column) && row == 1 && column == 1, "unequal tracks locate the correct position");
            Check(!panel.TryGetCellAt(new Point(-1, 0), out _, out _) && !panel.TryGetCellAt(new Point(panel.ActualWidth + 1, 0), out _, out _), "outside positions are rejected");
            var constructor = typeof(DragEventArgs).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic).Single();
            DragDropEffects Drop(TreeDragData data, Point point, DragDropKeyStates keys)
            {
                var drag = new DataObject(); drag.SetData(typeof(TreeDragData), data);
                var args = (DragEventArgs)constructor.Invoke([drag, keys, DragDropEffects.Move | DragDropEffects.Copy, panel, point]);
                args.RoutedEvent = DragDrop.DropEvent; panel.RaiseEvent(args); Pump(); return args.Effects;
            }
            Check(Drop(new TreeDragData(child, null), new Point(81, 51), DragDropKeyStates.LeftMouseButton) == DragDropEffects.Move, "drop on uncovered position moves control");
            Check(grid.Cells.Count == 1 && grid.Cells[0].Row == 1 && grid.Cells[0].Column == 1 && grid.Cells[0].Children.Single() == child, "drop creates and assigns the requested cell");
            Check(Drop(new TreeDragData(child, null), new Point(10, 10), DragDropKeyStates.LeftMouseButton) == DragDropEffects.Move, "same-grid move creates another cell");
            Check(grid.Cells.Count == 2 && grid.Cells[0].Row == 0 && grid.Cells[0].Children.Single() == child, "created cells are sorted and child moves");
            Check(Drop(new TreeDragData(child, null), new Point(81, 51), DragDropKeyStates.LeftMouseButton | DragDropKeyStates.ControlKey) == DragDropEffects.Copy, "copy into existing cell");
            Check(grid.Cells.Count == 2 && grid.Cells[1].Children.Count == 1 && grid.Children.Count == 2, "copy reuses existing cell");
            var cellBorder = Descendants(panel).OfType<Border>().Single(border => ReferenceEquals(border.DataContext, grid.Cells[1]) && border.GetBindingExpression(Border.BackgroundProperty)?.ParentBinding.Path.Path == "OuterBrush");
            var cellPayload = new DataObject(); cellPayload.SetData(typeof(TreeDragData), new TreeDragData(child, null));
            var cellDrop = (DragEventArgs)constructor.Invoke([cellPayload, DragDropKeyStates.LeftMouseButton, DragDropEffects.Move, cellBorder, new Point(1, 1)]);
            cellDrop.RoutedEvent = DragDrop.DropEvent; cellBorder.RaiseEvent(cellDrop); Pump();
            Check(cellDrop.Effects == DragDropEffects.Move && grid.Cells.Count == 2 && grid.Cells[1].Children.Contains(child), "direct existing-cell drop still works");
            var spanning = grid.Cells[0]; spanning.ColumnSpan = 2; Pump();
            Check(Drop(new TreeDragData(child, null), new Point(81, 10), DragDropKeyStates.LeftMouseButton) == DragDropEffects.Move && grid.Cells.Count == 2 && spanning.Children.Contains(child), "spanned cell is reused");
            int count = grid.Cells.Count;
            Check(Drop(new TreeDragData(grid, null), new Point(10, 51), DragDropKeyStates.LeftMouseButton) == DragDropEffects.None && grid.Cells.Count == count, "invalid drop does not create a cell");
            var saved = grid.SaveDocumentData();
            var restored = new GridControlViewModel(variables); restored.LoadDocumentData(saved);
            foreach (var node in grid.Children) restored.Children.Add(new Node(node.Kind));
            Check(restored.Cells.Count == 2 && restored.Cells[0].ColumnSpan == 2 && restored.Cells[0].Children.Count == 1 && restored.Cells[1].Children.Count == 1, "created cells and assignments persist");
        }
        finally { window.Close(); }
    }
}
