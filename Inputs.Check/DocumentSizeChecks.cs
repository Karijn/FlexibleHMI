using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using FlexibleHMI.Interfaces;
using FlexibleHMI.Services;
using FlexibleHMI.ViewModels;
using VariabeleManager;

internal static class DocumentSizeChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static void Run()
    {
        var variables = new VariableHandler();
        var size = new DocumentSizeViewModel(variables);
        Check(size.Width == SystemParameters.PrimaryScreenWidth && size.Height == SystemParameters.PrimaryScreenHeight, "screen defaults");
        int changes = 0;
        size.Changed += (_, _) => changes++;
        size.Width = 800; size.Height = 600;
        variables.Set("screenWidth", 1024);
        size.WidthSource = "screenWidth";
        Check(size.EffectiveWidth == 1024 && size.EffectiveHeight == 600 && size.WidthStatus == "", "variable width");
        int notifications = 0;
        size.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(size.EffectiveWidth)) notifications++; };
        variables.Set("screenWidth", 1200d);
        Check(size.EffectiveWidth == 1200 && notifications > 0, "live variable change");
        variables.Set("screenWidth", -2);
        Check(size.EffectiveWidth == 800 && size.WidthStatus.Length > 0, "invalid variable falls back with status");
        try { size.Height = 0; throw new InvalidOperationException("invalid height accepted"); }
        catch (InvalidDataException) { }
        Check(size.Height == 600 && changes == 3, "invalid literal leaves size unchanged");
        variables.Set("screenHeight", 768d);
        size.HeightSource = "screenHeight";
        Check(size.EffectiveHeight == 768 && size.HeightStatus == "", "variable height");
        variables.Set("screenHeight", 0d);
        Check(size.EffectiveHeight == 600 && size.HeightStatus.Length > 0, "invalid height falls back with status");

        var service = new TreeDocumentService(new Dictionary<string, TreeItemOption>(), new EmptyTreeDocumentVariabeles());
        string path = Path.Combine(Path.GetTempPath(), $"hmi-size-{Guid.NewGuid():N}.json");
        try
        {
            Check(service.Save([], path, false, size.Save()) == path, "save destination");
            var saved = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            Check(saved["Width"]!.GetValue<double>() == 800 && saved["Height"]!.GetValue<double>() == 600 && saved["WidthSource"]!.GetValue<string>() == "screenWidth", "saved dimensions and source");
            var loaded = service.Load(path);
            var copy = new DocumentSizeViewModel(variables);
            copy.Load(loaded.Size);
            Check(copy.Width == 800 && copy.Height == 600 && copy.WidthSource == "screenWidth" && copy.HeightSource == "screenHeight", "load dimensions and sources");
            saved.Remove("Width"); saved.Remove("Height"); saved.Remove("WidthSource"); saved.Remove("HeightSource");
            File.WriteAllText(path, saved.ToJsonString());
            copy.Load(service.Load(path).Size);
            Check(copy.Width == SystemParameters.PrimaryScreenWidth && copy.Height == SystemParameters.PrimaryScreenHeight && copy.WidthSource == "", "legacy defaults");
            saved["Width"] = -1; saved["Height"] = 600;
            File.WriteAllText(path, saved.ToJsonString());
            try { service.Load(path); throw new InvalidOperationException("invalid document dimensions accepted"); }
            catch (InvalidDataException) { }
        }
        finally { File.Delete(path); }
    }
}
