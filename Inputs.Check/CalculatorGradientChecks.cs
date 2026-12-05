using System.Windows;
using System.Windows.Media;
using Calculator.UI;
using VariabeleManager;
using VariabeleManager.UI;

internal static class CalculatorGradientChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public static void Run()
    {
        var variables = new VariableHandler();
        var registry = new StructTypeRegistry(variables);
        var model = new CalculatorViewModel(variables, registry);
        try
        {
            var calculation = model.Calculations[0];
            calculation.OutputPropertyName = "Gradient";
            calculation.OutputType = "Brush";
            variables.Set("EndX", 100d);
            calculation.Expression = "lineargradient('relative',0,50,EndX,50,'Red',0,rgb(0,255,0),0.5,'#800000FF',1)";
            var linear = (LinearGradientBrush)variables.Get<Brush>("Gradient");
            Check(linear.IsFrozen && linear.MappingMode == BrushMappingMode.RelativeToBoundingBox && linear.StartPoint == new Point(0, 0.5) && linear.EndPoint == new Point(1, 0.5), "relative linear geometry");
            Check(linear.GradientStops.Count == 3 && linear.GradientStops[1].Color == Colors.Lime && linear.GradientStops[1].Offset == 0.5 && linear.GradientStops[2].Color == Color.FromArgb(128, 0, 0, 255), "linear stops and colors");
            calculation.Recalculate();
            Check(ReferenceEquals(linear, variables.Get<Brush>("Gradient")), "equivalent brush is not rewritten");
            variables.Set("EndX", 25d);
            Check(((LinearGradientBrush)variables.Get<Brush>("Gradient")).EndPoint.X == 0.25, "live input updates gradient");

            calculation.Expression = "lineargradientangle('relative',90,50,50,100,'Red',0,'Blue',1)";
            var angled = (LinearGradientBrush)variables.Get<Brush>("Gradient");
            Check(Math.Abs(angled.StartPoint.X - 0.5) < 1e-12 && Math.Abs(angled.StartPoint.Y) < 1e-12 && Math.Abs(angled.EndPoint.Y - 1) < 1e-12, "angle direction");
            calculation.Expression = "lineargradientangle('absolute',360,10,20,20,'Red',0,'Blue',1)";
            angled = (LinearGradientBrush)variables.Get<Brush>("Gradient");
            Check(angled.MappingMode == BrushMappingMode.Absolute && angled.StartPoint == new Point(0, 20) && angled.EndPoint == new Point(20, 20), "absolute angle boundary");
            calculation.Expression = "lineargradientangle('absolute',0,10,20,20,'Red',0,'Blue',1)";
            Check(ReferenceEquals(angled, variables.Get<Brush>("Gradient")), "zero and 360 degrees produce the same direction");

            calculation.Expression = "radialgradient('absolute',10,20,5,7,30,40,'Red',0,'Blue',1)";
            var radial = (RadialGradientBrush)variables.Get<Brush>("Gradient");
            Check(radial.IsFrozen && radial.MappingMode == BrushMappingMode.Absolute && radial.Center == new Point(10, 20) && radial.GradientOrigin == new Point(5, 7) && radial.RadiusX == 30 && radial.RadiusY == 40, "absolute radial geometry");
            calculation.Expression = "radialgradient('relative',25,75,10,20,50,100,'Red',0,'Blue',1)";
            radial = (RadialGradientBrush)variables.Get<Brush>("Gradient");
            Check(radial.Center == new Point(0.25, 0.75) && radial.GradientOrigin == new Point(0.1, 0.2) && radial.RadiusX == 0.5 && radial.RadiusY == 1, "relative radial geometry");
            var document = model.SaveDocumentData();
            var snapshot = new VariableHandlerDocumentProperties(variables, registry).GetVariabeles();
            var restored = new VariableHandler();
            var restoredRegistry = new StructTypeRegistry(restored);
            new VariableHandlerDocumentProperties(restored, restoredRegistry).LoadVariabeles(snapshot);
            Check(restored.Get<Brush>("Gradient") is RadialGradientBrush saved && saved.IsFrozen && saved.Center == radial.Center && saved.RadiusY == radial.RadiusY, "gradient document persistence");
            var loaded = new CalculatorViewModel(restored, restoredRegistry);
            try
            {
                loaded.LoadDocumentData(document);
                Check(loaded.Calculations[0].OutputType == "Brush" && loaded.Calculations[0].Expression == calculation.Expression, "calculator document persistence");
            }
            finally { loaded.OnDocumentItemDetached(); }

            foreach (var invalid in new[] {
                "lineargradient('bad',0,0,100,100,'Red',0,'Blue',1)",
                "lineargradient('relative',0,0,100,100,'Red',0)",
                "lineargradient('relative',0,0,100,100,'bad-color',0,'Blue',1)",
                "lineargradient('relative',0,0,100,100,'Red',1/0,'Blue',1)",
                "lineargradientangle('relative',361,50,50,100,'Red',0,'Blue',1)",
                "lineargradientangle('relative',-1,50,50,100,'Red',0,'Blue',1)",
                "radialgradient('absolute',0,0,0,0,-1,1,'Red',0,'Blue',1)" })
            {
                calculation.Expression = invalid;
                Check(calculation.Result == "-" && ReferenceEquals(radial, variables.Get<Brush>("Gradient")), "invalid gradient preserves prior result: " + invalid);
            }
            calculation.Expression = "solidbrush('Purple')";
            Check(variables.Get<Brush>("Gradient") is SolidColorBrush solid && solid.IsFrozen && solid.Color == Colors.Purple, "solid brush");
            var source = new LinearGradientBrush(Colors.Red, Colors.Blue, 0) { Opacity = 0.4, Transform = new TranslateTransform(3, 5) };
            variables.Set("SourceBrush", source);
            calculation.Expression = "SourceBrush";
            var copied = (LinearGradientBrush)variables.Get<Brush>("Gradient");
            Check(copied.IsFrozen && !ReferenceEquals(source, copied) && copied.Opacity == 0.4 && copied.Transform.Value == source.Transform.Value, "brush references are frozen snapshots");
            calculation.Recalculate();
            Check(ReferenceEquals(copied, variables.Get<Brush>("Gradient")), "copied brush does not repeatedly notify");
            var changed = source.CloneCurrentValue();
            changed.Opacity = 0.8;
            changed.Transform = new TranslateTransform(9, 2);
            variables.Set("SourceBrush", changed);
            var updated = (LinearGradientBrush)variables.Get<Brush>("Gradient");
            Check(updated.IsFrozen && updated.Opacity == 0.8 && updated.Transform.Value == changed.Transform.Value, "changed brush attributes update live");
            calculation.Expression = "SourceBrush == SourceBrush";
            Check(calculation.Result == "-" && calculation.Status.Contains("compared"), "brush comparison rejected");
            calculation.Expression = "json(SourceBrush)";
            Check(calculation.Result == "-" && calculation.Status.Contains("JSON"), "brush JSON conversion rejected");
            calculation.Expression = "SourceBrush";
            calculation.OutputType = "Boolean";
            Check(calculation.Result == "-" && calculation.Status.Contains("Boolean"), "brush Boolean output rejected");
            calculation.OutputType = "Double";
            calculation.Expression = "2 + 3";
            Check(variables.Get<double>("Gradient") == 5, "numeric calculations remain compatible");
        }
        finally { model.OnDocumentItemDetached(); }
    }
}
