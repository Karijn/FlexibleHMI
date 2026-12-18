using System.Globalization;
using System.IO;
using FlexibleHMI.Interfaces;
using VariabeleManager;
using VariabeleManager.Interfaces;
using VariabeleManager.UI;

internal static class MatrixVariableChecks
{
    public static void Run()
    {
        double[] input = [1.25, -2, 3, 4, 5, 6];
        var matrix = new MatrixValue(2, 3, input);
        input[0] = 100;
        Check(matrix[0, 0] == 1.25 && matrix[1, 2] == 6, "copy and row-major indexing");
        Throws<NotSupportedException>(() => ((IList<double>)matrix.Values)[0] = 7);
        Throws<ArgumentOutOfRangeException>(() => _ = matrix[-1, 0]);
        Throws<ArgumentOutOfRangeException>(() => _ = matrix[0, 3]);
        Throws<ArgumentOutOfRangeException>(() => new MatrixValue(0, 1, []));
        Throws<ArgumentOutOfRangeException>(() => new MatrixValue(int.MaxValue, int.MaxValue, []));
        Throws<ArgumentException>(() => new MatrixValue(2, 2, [1]));
        Throws<ArgumentException>(() => new MatrixValue(1, 1, [double.NaN]));
        Throws<ArgumentException>(() => new MatrixValue(1, 1, [double.PositiveInfinity]));
        Check(new MatrixValue(1, MatrixValue.MaxElements, new double[MatrixValue.MaxElements]).Values.Count == MatrixValue.MaxElements, "maximum size accepted");
        const string json = "{\"Rows\":2,\"Columns\":3,\"Values\":[1.25,-2,3,4,5,6]}";
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nl-NL");
            Check(matrix.ToJson() == json && MatrixValue.Parse(json)[1, 2] == 6, "canonical culture-independent JSON");
        }
        finally { CultureInfo.CurrentCulture = culture; }
        foreach (var invalid in new[] { "null", "{}", "{", "{\"Rows\":0,\"Columns\":1,\"Values\":[]}", "{\"Rows\":1000001,\"Columns\":1,\"Values\":[]}", "{\"Rows\":1,\"Columns\":1,\"Values\":[1e999]}", "{\"Rows\":1,\"Columns\":1,\"Values\":[[1]]}", "{\"Rows\":1,\"Rows\":1,\"Columns\":1,\"Values\":[1]}", "{\"Rows\":1,\"Columns\":1,\"Values\":[1],\"Extra\":0}" })
            Throws<FormatException>(() => MatrixValue.Parse(invalid));

        var variables = new VariableHandler();
        var registry = new StructTypeRegistry(variables);
        Throws<InvalidDataException>(() => registry.SaveDefinition(new StructTypeDefinition("Matrix", [new("X", "Double")])));
        Throws<InvalidDataException>(() => registry.SaveDefinition(new StructTypeDefinition("Test", [new("X", "Matrix")])));
        var model = new VariabeleManagerViewModel(variables, registry);
        try
        {
            Check(model.PropertyTypes.Contains("Matrix") && !model.StructFieldTypes.Contains("Matrix") && !model.ArrayElementTypes.Contains("Matrix"), "matrix only offered as a property type");
            model.SelectedType = "Matrix";
            Check(model.ValueInput == "{\"Rows\":2,\"Columns\":2,\"Values\":[0,0,0,0]}", "default matrix editor value");
            model.PropertyName = "M";
            model.ValueInput = "bad";
            model.SavePropertyCommand.Execute(null);
            Check(!variables.GetVariableNames().Contains("M") && model.ErrorMessage.Length > 0, "invalid editor input rejected");
            model.ValueInput = json;
            model.SavePropertyCommand.Execute(null);
            Check(variables.Get<MatrixValue>("M")[1, 0] == 4, "matrix created");
            var row = model.Properties.Single(item => item.Name == "M");
            Check(row.Type == "Matrix" && row.DisplayValue?.ToString() == "2 x 3: [1.25, -2, 3] [4, 5, 6]", "matrix property displays dimensions and rows");
            model.SelectedProperty = row;
            Check(model.SelectedType == "Matrix" && model.ValueInput == json, "matrix selected for canonical JSON editing");
            model.ValueInput = "{\"Rows\":1,\"Columns\":1,\"Values\":[42]}";
            model.SavePropertyCommand.Execute(null);
            Check(variables.Get<MatrixValue>("M")[0, 0] == 42, "edited matrix saved");
            variables.Set("V2", registry.CreateDefaultValue("Vector2"));
            variables.Set("V3", registry.ParseValue("Vector3", "{\"X\":1.5,\"Y\":-2,\"Z\":3}"));
            Check(model.Properties.Single(item => item.Name == "V2").DisplayValue?.ToString() == "X=0, Y=0" && model.Properties.Single(item => item.Name == "V3").DisplayValue?.ToString() == "X=1.5, Y=-2, Z=3", "vector coordinates are visible in the property list");
            model.SelectedProperty = model.Properties.Single(item => item.Name == "V3");
            Check(model.SelectedType == "Struct" && model.ValueInput == "{\"X\":1.5,\"Y\":-2,\"Z\":3}", "vector remains editable as schema JSON");
            var document = new VariableHandlerDocumentProperties(variables, registry);
            var snapshot = document.GetVariabeles();
            Check(snapshot.Single(item => item.Name == "M").Type == "Matrix", "matrix document type");
            var restored = new VariableHandler();
            var restoredRegistry = new StructTypeRegistry(restored);
            var adapter = new VariableHandlerDocumentProperties(restored, restoredRegistry);
            adapter.LoadVariabeles(snapshot);
            Check(restored.Get<MatrixValue>("M")[0, 0] == 42, "matrix persistence round-trip");
            var invalidSnapshot = snapshot.Append(new TreeDocumentVariabele("Bad", "Matrix", "{}" )).ToArray();
            Throws<InvalidDataException>(() => adapter.LoadVariabeles(invalidSnapshot));
            Check(restored.Get<MatrixValue>("M")[0, 0] == 42, "invalid load leaves existing store intact");
            var loadedModel = new VariabeleManagerViewModel(restored, restoredRegistry);
            try { Check(loadedModel.Properties.Single(item => item.Name == "M").Type == "Matrix", "loaded matrix listed"); }
            finally { loadedModel.OnDocumentItemDetached(); }
            variables.Set("Live", matrix);
            Check(model.Properties.Single(item => item.Name == "Live").Type == "Matrix", "live matrix changes listed");
        }
        finally { model.OnDocumentItemDetached(); }
    }

    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}.");
    }
}
