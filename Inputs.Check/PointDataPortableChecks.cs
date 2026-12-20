using System.Text.Json;
using PointViewers;
using VariabeleManager.Interfaces;

internal static class PointDataPortableChecks
{
    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }

    public static void Run()
    {
        Check(PointData.TryParseJson("[[1,2],{\"X\":3,\"Y\":4}]", 2, out var points, out var error) &&
            points.SequenceEqual([new PointSample(1, 2, 0), new PointSample(3, 4, 0)]) && error == "", "parse 2D array and object points");
        Check(PointData.TryParseJson(PointData.ToCanonicalJson(points, 2), 2, out var roundTrip, out _) && points.SequenceEqual(roundTrip), "canonical points round trip");
        Check(PointData.TryParseJson("[[1,2,3]]", 3, out var points3, out _) && points3.Single() == new PointSample(1, 2, 3), "parse 3D coordinates");
        Check(!PointData.TryParseJson("[{\"X\":1}]", 2, out _, out error) && error.Contains("required"), "reject incomplete points");
        Check(!PointData.TryParseJson("[[1,2,3]]", 2, out _, out _), "reject incorrect point dimensions");
        Check(PointData.TryFromValue(new MatrixValue(2, 2, [1, 2, 3, 4]), 2, out var matrix, out _) && matrix.SequenceEqual(points), "convert matrix points");
        var vector = new StructValue("Vector3", new Dictionary<string, object?> { ["X"] = 1d, ["Y"] = 2d, ["Z"] = 3d });
        Check(PointData.TryFromValue(new ArrayValue("Vector3", [vector]), 3, out var array, out _) && array.SequenceEqual(points3), "convert struct array points");
        Check(!PointData.TryFromValue(new ArrayValue("Vector3", [vector]), 2, out _, out error) && error.Contains("Vector2"), "reject incompatible array type");
        var settings = new PointSetSettings("set", "", "[[1,2]]", PointConnectionMode.Lines, "Red", 6, 2);
        Check(JsonSerializer.Deserialize<PointSetSettings>(JsonSerializer.Serialize(settings)) == settings, "portable set settings serialize and deserialize");
    }
}
