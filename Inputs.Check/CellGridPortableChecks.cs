using System.Text.Json;
using FlexibleHMI.DocumentModel;
using VariabeleManager;

internal static class CellGridPortableChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static void Run()
    {
        var variables = new VariableHandler();
        var child = new HmiItem("unknown", "Child", JsonSerializer.SerializeToElement(new { }), Array.Empty<HmiItem>());
        var settings = new
        {
            Base = new { PropertySources = new { RowCount = "rows", ShowCellBorders = "borders" } },
            RowCount = 2, ColumnCount = 2, EqualRowHeights = false, EqualColumnWidths = true, ShowGrid = true,
            Rows = new[] { new { Size = "2*", Source = (string?)null }, new { Size = "40", Source = (string?)"track" } },
            Columns = new[] { new { Size = "Auto", Source = (string?)null } },
            Cells = new[] { new { Row = 0, Column = 1, RowSpan = 2, ColumnSpan = 1, Orientation = "Vertical", Panel = "Wrap", Padding = 4, Margin = 2, BorderWidth = 1,
                BorderColor = "#FF112233", OuterColor = "#00000000", BackgroundColor = "#FFFFFFFF", Sources = new { Column = "column", Padding = "padding" } } },
            ChildCells = new[] { 0 }
        };
        var item = new HmiItem("grid-control", "Grid", JsonSerializer.SerializeToElement(new { Data = settings }), new[] { child });
        variables.Set("rows", 3.0);
        variables.Set("borders", false);
        variables.Set("track", 55.0);
        variables.Set("column", 0.0);
        variables.Set("padding", 8.0);
        var model = CellGridModel.Load(item, variables);
        var snapshot = model.Read();
        Check(snapshot.Rows == 3 && snapshot.Columns == 2 && snapshot.ShowGrid && !snapshot.ShowCellBorders, "grid flags and bound counts");
        Check(snapshot.RowTracks[0] == new CellGridTrack(CellGridTrackKind.Star, 2) && snapshot.RowTracks[1] == new CellGridTrack(CellGridTrackKind.Pixel, 55) && snapshot.RowTracks[2].Kind == CellGridTrackKind.Auto, "track sizes and extra track");
        Check(snapshot.ColumnTracks.All(track => track == new CellGridTrack(CellGridTrackKind.Star, 1)), "equal sizing overrides track settings");
        var cell = snapshot.Cells.Single();
        Check(cell.Column == 0 && cell.RowSpan == 2 && cell.Panel == "Wrap" && cell.Padding == 8 && cell.Children.Single() == child, "bound cell fields and child assignment");
        Check(cell.HorizontalAlignment == "Stretch" && cell.VerticalAlignment == "Stretch", "older alignment defaults");
        variables.Set("track", -1d);
        variables.Set("rows", 500d);
        variables.Set("column", "bad");
        snapshot = model.Read();
        Check(snapshot.Rows == 2 && snapshot.RowTracks[1] == new CellGridTrack(CellGridTrackKind.Pixel, 40) && snapshot.Cells[0].Column == 1 && snapshot.Status.Count == 3, "invalid bindings use direct values and report errors");
        using var sampleStream = File.OpenRead("IMU3DPointViewer.hmi");
        var document = HmiDocument.LoadAsync(sampleStream).GetAwaiter().GetResult();
        var gridItem = document.Items.Single(item => item.Kind == "grid-control");
        var sample = CellGridModel.Load(gridItem, variables).Read();
        Check(sample.Rows == 3 && sample.Columns == 2 && sample.Cells.Count == 6, "sample grid dimensions");
        Check(sample.Cells.Sum(cell => cell.Children.Count) == gridItem.Children.Count, "sample grid child assignments");
        var invalid = JsonSerializer.SerializeToElement(new { Data = new { Base = new { }, RowCount = 1, ColumnCount = 1, Rows = new[] { new { Size = "bad" } }, Columns = Array.Empty<object>(), Cells = Array.Empty<object>(), ChildCells = Array.Empty<int>() } });
        try { CellGridModel.Load(new HmiItem("grid-control", "Bad", invalid, Array.Empty<HmiItem>()), variables); throw new Exception("invalid track accepted"); }
        catch (InvalidDataException) { }
    }
}
