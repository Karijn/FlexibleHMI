using System.Text.Json;
using FlexibleHMI.DocumentModel;
using VariabeleManager;
using VariabeleManager.Interfaces;

internal static class DocumentVariablesPortableChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static void Run()
    {
        var variables = new VariableHandler();
        var registry = new StructTypeRegistry(variables);
        var records = JsonSerializer.SerializeToElement(new[]
        {
            new { Name = "count", Type = "Integer", Value = "42" },
            new { Name = "number", Type = "Double", Value = "-1.25" },
            new { Name = "flag", Type = "Boolean", Value = "On" },
            new { Name = "text", Type = "String", Value = "hello" },
            new { Name = "date", Type = "DateTime", Value = "2025-01-02T03:04:05.0000000Z" },
            new { Name = "duration", Type = "TimeSpan", Value = "01:02:03" },
            new { Name = "color", Type = "Color", Value = "#FF123456" },
            new { Name = "matrix", Type = "Matrix", Value = "{\"Rows\":1,\"Columns\":2,\"Values\":[2,3]}" },
            new { Name = "point", Type = "Struct:Vector3", Value = "{\"X\":1,\"Y\":2,\"Z\":3}" },
            new { Name = "array", Type = "Array:Double", Value = "[1,2.5]" },
            new { Name = "sample", Type = "Struct:Sample", Value = "{\"Reading\":5}" },
            new { Name = "Sample", Type = "StructDefinition", Value = "{\"Name\":\"Sample\",\"Fields\":[{\"Name\":\"Reading\",\"TypeName\":\"Double\"}]}" }
        });
        variables.Set("old", 9);
        DocumentVariables.Load(records, variables, registry);
        Check(!variables.TryGet<int>("old", out _) && variables.Get<int>("count") == 42, "load replaces old values");
        Check(variables.Get<double>("number") == -1.25 && variables.Get<bool>("flag") && variables.Get<string>("text") == "hello", "scalar values");
        Check(variables.Get<DateTime>("date").Kind == DateTimeKind.Utc && variables.Get<TimeSpan>("duration") == TimeSpan.FromSeconds(3723), "date and duration");
        Check(ColorValue.Format(variables.Get<System.Drawing.Color>("color")) == "#FF123456", "color");
        Check(variables.Get<MatrixValue>("matrix")[0, 1] == 3, "matrix");
        Check((double)variables.Get<StructValue>("point").Fields["Z"]! == 3 && variables.Get<ArrayValue>("array").Items.Count == 2, "struct and array");
        foreach (var name in variables.GetVariableNames())
        {
            var value = variables.Get<object>(name);
            var formatted = DocumentVariables.FormatValue(value, registry);
            var parsed = DocumentVariables.ParseValue(formatted.Type, formatted.Text, registry);
            Check(DocumentVariables.FormatValue(parsed, registry) == formatted, $"format and parse {name}");
        }
        var invalidSets = new[]
        {
            "[{\"Name\":\"x\",\"Type\":\"Double\",\"Value\":\"NaN\"}]",
            "[{\"Name\":\"x\",\"Type\":\"Brush\",\"Value\":\"red\"}]",
            "[{\"Name\":\"x\",\"Type\":\"Integer\",\"Value\":\"1\"},{\"Name\":\"x\",\"Type\":\"Integer\",\"Value\":\"2\"}]",
            "[{\"Name\":\"x\",\"Type\":\"Struct:Missing\",\"Value\":\"{}\"}]",
            "[{\"Name\":\"Vector3\",\"Type\":\"StructDefinition\",\"Value\":\"{\\\"Name\\\":\\\"Vector3\\\",\\\"Fields\\\":null}\"}]",
            "null"
        };
        foreach (var json in invalidSets)
        {
            try { DocumentVariables.Load(JsonDocument.Parse(json).RootElement, variables, registry); throw new Exception("invalid variables accepted: " + json); }
            catch (InvalidDataException) { }
            Check(variables.Get<int>("count") == 42 && variables.Get<StructValue>("point").TypeName == "Vector3", "failed load preserves store");
            Check(registry.GetDefinitions().Any(item => item.Name == "Sample") && variables.Get<StructValue>("sample").TypeName == "Sample", "failed load preserves custom definitions");
        }
        using var sampleStream = File.OpenRead("IMU3DPointViewer.hmi");
        var sample = HmiDocument.LoadAsync(sampleStream).GetAwaiter().GetResult();
        DocumentVariables.Load(sample.Properties, variables, registry);
        Check(Math.Abs(variables.Get<double>("CameraPitch") + 15.821453669771657) < 1e-10, "sample camera pitch loaded");
        Check(variables.Get<MatrixValue>("SensorPointCloud").Rows == 96 && variables.Get<StructValue>("IMU_Accelerometer").TypeName == "Vector3", "sample matrix and struct loaded");
        var pitch = new HmiValueSource("0", "CameraPitch");
        Check(Math.Abs(pitch.ResolveNumber(variables, -1000, 1000).Value - variables.Get<double>("CameraPitch")) < 1e-10, "binding resolves loaded value");
        variables.Set("CameraPitch", DocumentVariables.ParseValue("Double", "23.5", registry));
        Check(pitch.ResolveNumber(variables, -1000, 1000).Value == 23.5, "binding observes edited value");
    }
}
