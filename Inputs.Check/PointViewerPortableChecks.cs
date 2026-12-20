using System.Text.Json;
using FlexibleHMI.DocumentModel;
using PointViewers;
using VariabeleManager;
using VariabeleManager.Interfaces;

internal static class PointViewerPortableChecks
{
    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    public static void Run()
    {
        var variables = new VariableHandler();
        var data = JsonSerializer.SerializeToElement(new
        {
            Base = new { PropertySources = new { Zoom = "zoom", ShowAxes = "axes" } },
            Sets = new[] { new PointSetSettings("direct", "", "[[1,2],[3,4]]", PointConnectionMode.Lines, "#FFFF0000", 6, 2),
                new PointSetSettings("live", "matrix", "[]", PointConnectionMode.Plane, "Blue", 4, 1) },
            Zoom = 1.0, ShowAxes = true
        });
        variables.Set("zoom", 2d); variables.Set("axes", false); variables.Set("matrix", new MatrixValue(2, 2, [2, 3, 4, 5]));
        var model = PointViewerModel.Load("points-2d", data, variables);
        var snapshot = model.Read();
        Check(snapshot.Dimensions == 2 && snapshot.Camera.Zoom == 2 && !snapshot.Camera.ShowAxes, "bound camera settings");
        Check(snapshot.Sets[0].Connection == PointConnectionMode.Lines && snapshot.Sets[0].Points[1] == new PointSample(3, 4, 0), "direct points and connection");
        Check(snapshot.Sets[1].Connection == PointConnectionMode.Plane && snapshot.Sets[1].Points[0] == new PointSample(2, 3, 0), "matrix source");
        variables.Set("matrix", new MatrixValue(1, 2, [7, 8]));
        Check(model.Read().Sets[1].Points.Single() == new PointSample(7, 8, 0), "live source updates");
        variables.Set("matrix", "bad"); variables.Set("zoom", -1d);
        snapshot = model.Read();
        Check(snapshot.Sets[1].Points.Count == 0 && snapshot.Camera.Zoom == 1 && snapshot.Status.Count == 2, "invalid sources reported and camera falls back");
        var legacy = JsonSerializer.SerializeToElement(new { Base = new { }, SourceProperty = "", DirectJson = "[[1,2,3]]", PointSize = 4, PointColor = "Red" });
        Check(PointViewerModel.Load("points-3d", legacy, variables).Read().Sets.Single().Points.Single() == new PointSample(1, 2, 3), "legacy 3D settings");
        var vector = new StructValue("Vector3", new Dictionary<string, object?> { ["X"] = 1d, ["Y"] = 2d, ["Z"] = 3d });
        variables.Set("points", new ArrayValue("Vector3", [vector]));
        var vectorData = JsonSerializer.SerializeToElement(new { Base = new { }, Sets = new[] { new PointSetSettings("vector", "points", "[]", PointConnectionMode.Points, "Red", 5, 1) } });
        Check(PointViewerModel.Load("points-3d", vectorData, variables).Read().Sets[0].Points.Single() == new PointSample(1, 2, 3), "vector array source");
        foreach (var file in new[] { "IMU3DPointViewer.hmi", "Penguin3DPointViewer.hmi" })
        {
            using var stream = File.OpenRead(file);
            var document = HmiDocument.LoadAsync(stream).GetAwaiter().GetResult();
            DocumentVariables.Load(document.Properties, variables, new StructTypeRegistry(variables));
            var item = document.Items.SelectMany(item => item.Children).Single(item => item.Kind == "points-3d");
            var result = PointViewerModel.Load(item.Kind, item.Raw.GetProperty("Data"), variables).Read();
            Check(result.Sets.Sum(set => set.Points.Count) > 0 && result.Status.Count == 0, $"{file} point data and camera bindings");
        }
        var invalid = JsonSerializer.SerializeToElement(new { Base = new { }, Sets = new[] { new PointSetSettings("bad", "", "bad", PointConnectionMode.Points, "Red", 5, 1) } });
        try { PointViewerModel.Load("points-2d", invalid, variables); throw new Exception("invalid direct points accepted"); }
        catch (InvalidDataException) { }
    }
}
