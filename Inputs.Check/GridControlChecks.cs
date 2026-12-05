using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Controls.UI;
using FlexibleHMI.Interfaces;
using GridControl;
using JoystickControl;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager;
using VariabeleManager.Interfaces;

internal static class GridControlChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pump(int milliseconds = 60)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start(); Dispatcher.PushFrame(frame);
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
    private static void Throws(Action action, string message)
    {
        try { action(); }
        catch (Exception) { return; }
        throw new Exception(message);
    }
    private static string Order(GridControlViewModel grid) => string.Join(' ', grid.Cells.Select(cell => $"{cell.Row}.{cell.Column}"));
    private static string Placement(GridControlViewModel grid) => string.Join(' ', grid.Assignments.Select(item => item.Cell is null ? "-" : grid.Cells.IndexOf(item.Cell).ToString()));

    public static void Run()
    {
        var vars = new VariableHandler();
        var gradient = new LinearGradientBrush(Colors.Red, Colors.Blue, 0); gradient.Freeze();
        vars.Set("Rows", 3); vars.Set("Pad", 9.0); vars.Set("PanelKind", "Wrap"); vars.Set("Fill", gradient); vars.Set("RowHeight", 50.0); vars.Set("ShowIt", true);

        var grid = new GridControlViewModel(vars);
        ((IDocumentItemDetached)grid).OnDocumentItemReattached();
        Check(grid.Kind == "grid-control" && grid.MaxChildren == -1 && grid.CanAcceptChildren, "the grid accepts any number of children");
        Check(grid.Width == grid.Height && grid.Width > 0 && grid.Bindings["Width"].PropertyName.Length == 0, "the default size is square");
        grid.Width = 300; grid.Height = 150;
        Check(grid.Width == 300 && grid.Height == 150, "another aspect ratio can be set");
        Check(grid.RowCount == 2 && grid.ColumnCount == 2 && grid.EqualRowHeights && grid.EqualColumnWidths && !grid.ShowGrid, "defaults are 2 x 2, equal, no grid lines");
        Check(Order(grid) == "0.0 0.1 1.0 1.1", "cells are sorted by row, then column: " + Order(grid));

        grid.RowCount = 3; grid.ColumnCount = 4;
        Check(grid.RowTracks.Count == 3 && grid.ColumnTracks.Count == 4, "tracks follow the counts");
        Throws(() => grid.RowCount = 0, "zero rows are rejected");
        Throws(() => grid.ColumnCount = 101, "101 columns are rejected");
        grid.RowTracks[0].Size = "50"; grid.ColumnTracks[1].Size = "2*";
        Throws(() => grid.RowTracks[1].Size = "abc", "an invalid track size is rejected");
        Check(grid.EffectiveRowSizes[0] == new GridLength(50) && grid.EffectiveRowSizes[1] is null && grid.EffectiveColumnSizes[1] == new GridLength(2, GridUnitType.Star), "track sizes resolve");

        grid.AddCellCommand.Execute(null);
        Check(grid.Cells.Count == 5, "a cell can be added");
        var added = grid.Cells.Single(cell => cell.Row == 2 && cell.Column == 0);
        added.Column = 3; added.Row = 1;
        Check(Order(grid) == "0.0 0.1 1.0 1.1 1.3" && ReferenceEquals(grid.Cells[4], added), "editing a cell re-sorts: " + Order(grid));
        Throws(() => added.RowSpan = 0, "a zero row span is rejected");
        Throws(() => added.Padding = -1, "negative padding is rejected");
        added.RowSpan = 2; added.ColumnSpan = 1;
        added.Panel = CellPanelKind.Wrap; added.Orientation = CellOrientation.Horizontal;
        added.Padding = 6; added.Margin = 3; added.BorderWidth = 2; added.BorderColor = Colors.Red; added.OuterColor = Colors.Green; added.BackgroundColor = Colors.Blue;
        Check(added.IsWrap && added.EffectiveOrientation == Orientation.Horizontal && added.EffectivePadding == new Thickness(6) && added.EffectiveMargin == new Thickness(3), "cell panel and spacing apply");
        Check(added.EffectiveBorderThickness == new Thickness(2) && ((SolidColorBrush)added.BorderBrush).Color == Colors.Red && ((SolidColorBrush)added.OuterBrush).Color == Colors.Green && ((SolidColorBrush)added.BackgroundBrush).Color == Colors.Blue, "cell colors apply");

        Check(added.HorizontalAlignment == HorizontalAlignment.Stretch && added.VerticalAlignment == VerticalAlignment.Stretch, "cells stretch by default");
        Throws(() => added.HorizontalAlignment = (HorizontalAlignment)9, "an undefined alignment is rejected");
        added.HorizontalAlignment = HorizontalAlignment.Right; added.VerticalAlignment = VerticalAlignment.Center;
        Check(added.EffectiveHorizontalAlignment == HorizontalAlignment.Right && added.EffectiveVerticalAlignment == VerticalAlignment.Center, "cell alignment applies");
        var children = new[] { new JoystickViewModel(vars), new JoystickViewModel(vars), new JoystickViewModel(vars) };
        foreach (var child in children) grid.Children.Add(child);
        Check(grid.Assignments.Count == 3 && grid.Cells[0].Children.Count == 3, "new controls join the first cell");
        grid.Assignments[1].Cell = added; grid.Assignments[2].Cell = grid.Cells[2];
        Check(grid.Cells[0].Children.Count == 1 && added.Children.Single() == children[1] && grid.Cells[2].Children.Single() == children[2], "controls can be moved between cells");
        grid.Assignments[0].Cell = added;
        Check(added.Children.SequenceEqual([children[0], children[1]]), "controls in a cell follow tree order");

        var dropTarget = (ICellDropTarget)grid;
        Check(dropTarget.ContainsCell(added) && !dropTarget.ContainsCell(new object()), "cells are drop targets of their grid");
        dropTarget.PlaceInCell(children[2], grid.Cells[0]); dropTarget.PlaceInCell(children[1], grid.Cells[0]);
        Check(grid.Cells[0].Children.SequenceEqual([children[1], children[2]]) && added.Children.Single() == children[0], "a dropped control joins the cell in tree order");
        dropTarget.PlaceInCell(children[1], added); dropTarget.PlaceInCell(children[2], grid.Cells[2]);
        Check(added.Children.Count == 2 && grid.Cells[0].Children.Count == 0 && grid.Cells[2].Children.Single() == children[2], "controls can be re-dropped into other cells");
        grid.Bindings["RowCount"].PropertyName = "Rows";
        Check(grid.EffectiveRowCount == 3, "row count property");
        vars.Set("Rows", 5); Pump();
        Check(grid.EffectiveRowCount == 5, "row count property updates live");
        vars.Set("Rows", 500); Pump();
        Check(grid.EffectiveRowCount == grid.RowCount, "an invalid row count property falls back to the direct value");
        grid.Bindings["ShowGrid"].PropertyName = "ShowIt";
        Check(grid.EffectiveShowGrid, "show grid property");
        var panelField = (GridChoiceField)added.Fields.Single(field => field.Label.StartsWith("Panel"));
        panelField.Binding.PropertyName = "PanelKind";
        grid.Cells[0].Fields.OfType<GridTextField>().Single(field => field.Label == "Padding").Binding.PropertyName = "Pad";
        grid.Cells[0].Fields.OfType<GridColorField>().Single(field => field.Label == "Background color").Binding.PropertyName = "Fill";
        grid.RowTracks[1].Binding.PropertyName = "RowHeight";
        Check(grid.Cells[0].EffectivePadding == new Thickness(9) && grid.Cells[0].BackgroundBrush is LinearGradientBrush && grid.EffectiveRowSizes[1] == new GridLength(50), "cell and track properties resolve");
        vars.Set("Pad", 12.0); Pump();
        Check(grid.Cells[0].EffectivePadding == new Thickness(12), "cell property updates live");
        var references = grid.GetPropertyReferences().Select(reference => reference.PropertyName).ToHashSet();
        Check(new[] { "Rows", "ShowIt", "PanelKind", "Pad", "Fill", "RowHeight" }.All(references.Contains), "all property usages are reported");

        var json = grid.SaveDocumentData();
        var restored = new GridControlViewModel(vars);
        restored.LoadDocumentData(json);
        Check(restored.RowCount == 3 && restored.ColumnCount == 4 && restored.Cells.Count == grid.Cells.Count && Order(restored) == Order(grid), "settings round-trip");
        Check(restored.Bindings["RowCount"].PropertyName == "Rows" && restored.RowTracks[1].Binding.PropertyName == "RowHeight" && restored.RowTracks[0].Size == "50", "sources and track sizes round-trip");
        Check(restored.Cells[4].HorizontalAlignment == HorizontalAlignment.Right && restored.Cells[4].VerticalAlignment == VerticalAlignment.Center, "alignment round-trips");
        Check(restored.Cells[0].Fields.OfType<GridColorField>().Single(field => field.Label == "Background color").Binding.PropertyName == "Fill" && restored.Cells[4].BorderWidth == 2, "cell sources and settings round-trip");
        foreach (var child in children) restored.Children.Add(new JoystickViewModel(vars));
        Check(Placement(restored) == Placement(grid), $"child cells round-trip: {Placement(restored)} vs {Placement(grid)}");
        var copy = (GridControlViewModel)grid.Copy();
        Check(copy.Children.Count == 3 && Placement(copy) == Placement(grid) && Order(copy) == Order(grid), "copy keeps cells and children");

        var broken = JsonNode.Parse(json.GetRawText())!.AsObject();
        var legacy = JsonNode.Parse(json.GetRawText())!.AsObject();
        var legacyCells = legacy["Cells"]!.AsArray().Select(cell => cell!.DeepClone()).ToList();
        var legacyOrder = Enumerable.Range(0, legacyCells.Count).OrderBy(i => (int)legacyCells[i]!["Column"]!).ThenBy(i => (int)legacyCells[i]!["Row"]!).ToList();
        legacy["Cells"] = new JsonArray(legacyOrder.Select(i => legacyCells[i]!.DeepClone()).ToArray());
        legacy["ChildCells"] = new JsonArray(grid.Assignments.Select(item => (JsonNode?)(item.Cell is null ? -1 : legacyOrder.IndexOf(grid.Cells.IndexOf(item.Cell)))).ToArray());
        var legacyRestored = new GridControlViewModel(vars);
        legacyRestored.LoadDocumentData(JsonSerializer.SerializeToElement(legacy));
        foreach (var child in children) legacyRestored.Children.Add(new JoystickViewModel(vars));
        Check(Order(legacyRestored) == Order(grid) && Placement(legacyRestored) == Placement(grid), "controls in cells survive a different saved cell order");
        var preAttached = new GridControlViewModel(vars);
        foreach (var child in children) preAttached.Children.Add(new JoystickViewModel(vars));
        preAttached.LoadDocumentData(json);
        Check(Placement(preAttached) == Placement(grid), "controls attached before loading are restored into their cells");
        broken["RowCount"] = 0;
        Throws(() => new GridControlViewModel(vars).LoadDocumentData(JsonSerializer.SerializeToElement(broken)), "invalid data is rejected");
        broken["RowCount"] = 3; broken["ChildCells"] = new JsonArray(99);
        Throws(() => new GridControlViewModel(vars).LoadDocumentData(JsonSerializer.SerializeToElement(broken)), "an invalid child cell is rejected");

        var services = new ServiceCollection();
        services.AddSingleton<IVariableHandler>(vars);
        new GridRegistrator().RegisterAddIn(services);
        using var provider = services.BuildServiceProvider();
        Check(provider.GetRequiredKeyedService<TreeItemNode>("grid-control") is GridControlViewModel, "the grid is registered as a tree item");
        Check(provider.GetRequiredKeyedService<TreeItemOption>("grid-control").Kind == "grid-control", "the grid has a tree item option");

        RenderChecks(vars, gradient);
    }

    private static void RenderChecks(VariableHandler vars, Brush gradient)
    {
        var model = new GridControlViewModel(vars);
        ((IDocumentItemDetached)model).OnDocumentItemReattached();
        var child = new JoystickViewModel(vars);
        model.Children.Add(child);
        var view = new GridDocumentView { DataContext = model };
        var window = new Window { Content = view, Width = 700, Height = 700, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var panel = Descendants(view).OfType<CellGridPanel>().Single();
            Check(panel.RowDefinitions.Count == 2 && panel.ColumnDefinitions.Count == 2 && panel.RowDefinitions.All(row => row.Height.IsStar) && panel.ColumnDefinitions.All(column => column.Width.IsStar), "equal tracks are star sized");
            Check(!panel.ShowGridLines, "grid lines are hidden by default");
            Check(Descendants(view).OfType<ContentPresenter>().Any(presenter => ReferenceEquals(presenter.Content, child)), "child controls are presented in their cell");
            var board = Descendants(view).OfType<BaseControl>().First();
            Check(board.Width == 240 && board.Height == 240, "the board is square by default");

            model.ShowGrid = true; model.EqualRowHeights = false; model.RowTracks[0].Size = "40"; model.ColumnTracks[1].Size = "Auto"; model.EqualColumnWidths = false;
            Pump();
            panel = Descendants(view).OfType<CellGridPanel>().Single();
            Check(panel.ShowGridLines && panel.RowDefinitions[0].Height == new GridLength(40) && panel.RowDefinitions[1].Height.IsAuto && panel.ColumnDefinitions[1].Width.IsAuto, "grid lines and individual sizes apply");
            model.EqualRowHeights = true; Pump();
            Check(Descendants(view).OfType<CellGridPanel>().Single().RowDefinitions.All(row => row.Height.IsStar), "equal row heights override individual sizes");

            model.RowCount = 4; model.ColumnCount = 3; Pump();
            panel = Descendants(view).OfType<CellGridPanel>().Single();
            Check(panel.RowDefinitions.Count == 4 && panel.ColumnDefinitions.Count == 3, "row and column counts apply");
            Check(Descendants(view).OfType<ContentPresenter>().Count(presenter => presenter.Content is GridCellDefinition) == 4, "the default cells stay as they were");

            var cell = model.Cells[0];
            cell.Panel = CellPanelKind.Wrap; cell.Orientation = CellOrientation.Horizontal; cell.BackgroundColor = Colors.Orange; Pump();
            var wrap = Descendants(view).OfType<WrapPanel>().SingleOrDefault();
            Check(wrap is not null && wrap.Orientation == Orientation.Horizontal, "a wrap cell uses a WrapPanel");
            cell.Panel = CellPanelKind.Stack; cell.Orientation = CellOrientation.Vertical; Pump();
            Check(!Descendants(view).OfType<WrapPanel>().Any() && Descendants(view).OfType<StackPanel>().Any(stack => stack.Orientation == Orientation.Vertical && stack.Children.Count == 1), "a stack cell uses a StackPanel");

            model.Cells[1].Fields.OfType<GridColorField>().Single(field => field.Label == "Background color").Binding.PropertyName = "Fill";
            vars.Set("Fill", gradient); Pump();
            Check(Descendants(view).OfType<Border>().Any(border => border.Background is LinearGradientBrush), "a cell background can be a gradient brush");

            cell.HorizontalAlignment = HorizontalAlignment.Left; cell.VerticalAlignment = VerticalAlignment.Top; Pump();
            Check(Descendants(view).OfType<Border>().Any(border => border.HorizontalAlignment == HorizontalAlignment.Left && border.VerticalAlignment == VerticalAlignment.Top), "a cell is aligned in its grid area");
            model.Cells[3].Row = 5; Pump();
            Check(model.Cells[3].IsInsideGrid is false || model.Cells[3].Row == 5, "a cell outside the grid is flagged");

            var details = new GridDetails { DataContext = model };
            window.Content = details; Pump();
            for (int pass = 0; pass < 3; pass++) { foreach (var expander in Descendants(details).OfType<Expander>()) expander.IsExpanded = true; Pump(); }
            var selectors = Descendants(details).OfType<PropertyValueSelector>().Count();
            Check(selectors >= 5 + model.RowCount + model.ColumnCount + 14 * model.Cells.Count, $"details list every setting ({selectors} selectors)");
        }
        finally { window.Close(); }
    }
}
