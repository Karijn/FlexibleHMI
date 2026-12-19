using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Media;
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
        Check(!size.ShowSizeBoundaries, "boundaries hidden by default");
        var beforeBoundaryChange = changes;
        size.ShowSizeBoundaries = true;
        Check(changes == beforeBoundaryChange + 1, "boundary toggle notifies document");
        var appearance = size.Appearance;
        Check(appearance.Margin == 0 && appearance.Padding == 0 && appearance.BorderWidth == 0 && appearance.CornerRadius == 0 && appearance.InnerColor == Colors.Transparent && appearance.OuterColor == Colors.Transparent, "appearance defaults preserve layout");
        var beforeAppearanceChange = changes;
        appearance.Margin = 10; appearance.Padding = 8; appearance.BorderWidth = 2; appearance.CornerRadius = 12;
        appearance.BorderColor = Colors.Red; appearance.InnerColor = Colors.AliceBlue; appearance.OuterColor = Colors.Blue;
        Check(changes == beforeAppearanceChange + 7, "appearance changes notify document");
        try { appearance.Margin = -1; throw new InvalidOperationException("invalid margin accepted"); }
        catch (ArgumentOutOfRangeException) { }
        try { appearance.Padding = double.NaN; throw new InvalidOperationException("invalid padding accepted"); }
        catch (ArgumentOutOfRangeException) { }
        Check(appearance.Margin == 10 && appearance.Padding == 8, "invalid appearance leaves values unchanged");
        variables.Set("boundary", false); size.BoundaryBinding.PropertyName = "boundary";
        foreach (var name in new[] { nameof(appearance.Margin), nameof(appearance.Padding), nameof(appearance.BorderWidth), nameof(appearance.CornerRadius) })
        {
            variables.Set("var" + name, 5d);
            appearance.Bindings[name].PropertyName = "var" + name;
        }
        foreach (var name in new[] { nameof(appearance.BorderColor), nameof(appearance.InnerColor), nameof(appearance.OuterColor) })
        {
            variables.Set("var" + name, System.Drawing.Color.Magenta);
            appearance.Bindings[name].PropertyName = "var" + name;
        }
        Check(!size.EffectiveShowSizeBoundaries && appearance.MarginThickness == new Thickness(5) && appearance.PaddingThickness == new Thickness(5) && appearance.BorderThickness == new Thickness(5) && appearance.BorderCornerRadius == new CornerRadius(5), "all numeric and Boolean sources resolve");
        Check(((SolidColorBrush)appearance.BorderBrush).Color == Colors.Magenta && ((SolidColorBrush)appearance.InnerBrush).Color == Colors.Magenta && ((SolidColorBrush)appearance.OuterBrush).Color == Colors.Magenta, "all color sources resolve");
        var beforeVariableChange = changes;
        variables.Set("varMargin", -1d); variables.Set("boundary", true);
        Check(appearance.MarginThickness == new Thickness(10) && appearance.Bindings[nameof(appearance.Margin)].Status.Length > 0 && size.EffectiveShowSizeBoundaries && changes == beforeVariableChange, "invalid variable falls back and live updates do not dirty");
        variables.Remove("varPadding");
        Check(appearance.PaddingThickness == new Thickness(8) && appearance.Bindings[nameof(appearance.Padding)].Status.Length > 0, "missing source reports fallback");
        Check(size.GetPropertyReferences().Any(item => item.PropertyName == "varBorderColor") && size.GetPropertyReferences().Any(item => item.PropertyName == "boundary"), "all sources participate in usage search");

        var service = new TreeDocumentService(new Dictionary<string, TreeItemOption>(), new EmptyTreeDocumentVariabeles());
        string path = Path.Combine(Path.GetTempPath(), $"hmi-size-{Guid.NewGuid():N}.json");
        try
        {
            Check(service.Save([], path, false, size.Save()) == path, "save destination");
            var saved = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            Check(saved["Width"]!.GetValue<double>() == 800 && saved["Height"]!.GetValue<double>() == 600 && saved["WidthSource"]!.GetValue<string>() == "screenWidth" && saved["ShowSizeBoundaries"]!.GetValue<bool>(), "saved dimensions, source and boundary visibility");
            var loaded = service.Load(path);
            var copy = new DocumentSizeViewModel(variables);
            copy.Load(loaded.Size);
            Check(copy.Width == 800 && copy.Height == 600 && copy.WidthSource == "screenWidth" && copy.HeightSource == "screenHeight" && copy.ShowSizeBoundaries, "load dimensions, sources and boundary visibility");
            Check(copy.Appearance.Save() == appearance.Save() && copy.BoundaryBinding.PropertyName == "boundary", "all sources round trip through the document");
            var cloned = (DocumentSizeViewModel)size.Copy();
            Check(cloned.ShowSizeBoundaries && cloned.Appearance.Save() == appearance.Save() && cloned.BoundaryBinding.PropertyName == "boundary", "copy retains boundary and appearance sources");
            copy.Reset();
            Check(!copy.ShowSizeBoundaries && copy.BoundaryBinding.PropertyName == "" && copy.Appearance.Save() == new DocumentAppearanceViewModel().Save(), "new document reset restores appearance and hides boundaries");
            saved["Appearance"]!["BorderWidth"] = -1; File.WriteAllText(path, saved.ToJsonString());
            try { service.Load(path); throw new InvalidOperationException("invalid border width accepted"); }
            catch (InvalidDataException) { }
            saved["Appearance"]!["BorderWidth"] = 2; saved["Appearance"]!["InnerColor"] = "not-a-color"; File.WriteAllText(path, saved.ToJsonString());
            try { service.Load(path); throw new InvalidOperationException("invalid color accepted"); }
            catch (InvalidDataException) { }
            saved.Remove("Appearance"); saved.Remove("ShowSizeBoundaries"); saved.Remove("ShowSizeBoundariesSource"); File.WriteAllText(path, saved.ToJsonString());
            copy.Load(service.Load(path).Size);
            Check(!copy.ShowSizeBoundaries && copy.Appearance.Save() == new DocumentAppearanceViewModel().Save(), "older sized documents use default appearance and hide boundaries");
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
