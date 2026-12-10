using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Controls.UI;
using OscilloscopeControl;
using VariabeleManager;
using VariabeleManager.Interfaces;

internal static class XYScopeStrokeWidthChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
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
        variables.Set("width", 4);
        variables.Set("device", new StructValue("Device", new Dictionary<string, object?> { ["width"] = 6d }));
        var model = new XYScopeViewModel(variables) { HorizontalLines = 0, VerticalLines = 0 };
        var first = model.AddChannel();
        var second = model.AddChannel();
        Check(first.StrokeWidth == 1.5 && second.EffectiveStrokeWidth == 1.5, "default width preserves previous rendering");
        first.StrokeWidth = 2;
        second.StrokeWidth = 8;
        first.Name = second.Name = "";
        first.Color = Colors.Lime; second.Color = Colors.Red;
        first.Y = 0.25; second.Y = -0.25;
        first.ShowTrail = second.ShowTrail = true;
        first.TrailSeconds = second.TrailSeconds = 100;
        model.OnDocumentItemReattached();
        try
        {
            int changes = 0;
            model.DocumentDataChanged += (_, _) => changes++;
            first.StrokeWidthProperty = "width";
            Check(first.EffectiveStrokeWidth == 4 && second.EffectiveStrokeWidth == 8, "integer binding changes only the selected channel");
            int configuredChanges = changes;
            variables.Set("width", 5.5d);
            Check(first.EffectiveStrokeWidth == 5.5 && changes == configuredChanges, "live Double changes update width without dirtying the document");
            Task.Run(() => variables.Set("width", 6d)).GetAwaiter().GetResult(); Pump();
            Check(first.EffectiveStrokeWidth == 6 && changes == configuredChanges, "background variable changes refresh the width");
            variables.Set("width", 0d);
            Check(first.EffectiveStrokeWidth == 2 && first.Status.Contains("Stroke width") && first.EffectiveShowTrail, "out-of-range width reports an error and uses the direct width");
            variables.Set("width", double.NaN);
            Check(first.EffectiveStrokeWidth == 2 && first.Status.Contains("Stroke width"), "non-finite width is rejected");
            variables.Remove("width");
            Check(first.EffectiveStrokeWidth == 2 && first.Status.Contains("Stroke width"), "missing width is reported");
            variables.Set("width", "wrong");
            Check(first.EffectiveStrokeWidth == 2 && first.Status.Contains("Stroke width"), "wrong type is reported");
            variables.Set("width", 0.1d);
            Check(first.EffectiveStrokeWidth == 0.1 && first.Status.Length == 0, "minimum width is accepted");
            variables.Set("width", 100d);
            Check(first.EffectiveStrokeWidth == 100 && first.Status.Length == 0, "maximum width is accepted");
            first.StrokeWidthProperty = "device.width";
            Check(first.EffectiveStrokeWidth == 6 && model.GetPropertyReferences().Any(r => r.PropertyName == "device.width" && r.Location.Contains("stroke width")), "struct width and property usage are supported");
            Check(VariabeleBinding.TrySet(variables, "device.width", 3d) && first.EffectiveStrokeWidth == 3, "struct field updates are live");
            var saved = model.SaveDocumentData();
            var copy = (XYScopeViewModel)model.Copy();
            Check(copy.Channels[0].StrokeWidth == 2 && copy.Channels[0].StrokeWidthProperty == "device.width" && copy.Channels[1].StrokeWidth == 8, "copy retains independent widths and binding");
            var restored = new XYScopeViewModel(variables); restored.LoadDocumentData(saved);
            Check(restored.Channels[0].StrokeWidth == 2 && restored.Channels[0].StrokeWidthProperty == "device.width" && restored.Channels[0].EffectiveStrokeWidth == 3, "save and load retain width and source");
            var legacy = JsonNode.Parse(saved.GetRawText())!.AsObject();
            foreach (var item in legacy["Channels"]!.AsArray()) { item!.AsObject().Remove("StrokeWidth"); item.AsObject().Remove("StrokeWidthProperty"); }
            restored.LoadDocumentData(JsonSerializer.SerializeToElement(legacy));
            Check(restored.Channels.All(c => c.StrokeWidth == 1.5 && c.StrokeWidthProperty == ""), "older documents retain the original width");
            var invalid = JsonNode.Parse(saved.GetRawText())!.AsObject();
            invalid["Channels"]![0]!["StrokeWidth"] = 0;
            try { restored.LoadDocumentData(JsonSerializer.SerializeToElement(invalid)); throw new Exception("invalid width accepted"); }
            catch (InvalidDataException) { }
            Check(restored.Channels.All(c => c.StrokeWidth == 1.5), "invalid settings do not mutate the existing model");

            var details = new XYScopeDetails { DataContext = model };
            var detailsWindow = new Window { Content = details, Width = 600, Height = 800, ShowInTaskbar = false };
            detailsWindow.Show();
            try
            {
                Pump();
                var selector = Descendants(details).OfType<PropertyValueSelector>().Single(s => ReferenceEquals(s.DataContext, first) && s.GetBindingExpression(PropertyValueSelector.PropertyNameProperty)?.ParentBinding.Path.Path == "StrokeWidthProperty");
                Check(selector.Kind == VariabeleValueKind.Number && ReferenceEquals(selector.Variables, variables) && selector.IsValid, "width editor uses the shared numeric selector");
                selector.SetCurrentValue(PropertyValueSelector.PropertyNameProperty, "");
                selector.SetCurrentValue(PropertyValueSelector.LiteralValueProperty, 7d.ToString(System.Globalization.CultureInfo.CurrentCulture));
                Check(first.StrokeWidth == 7 && first.EffectiveStrokeWidth == 7, "editor changes the direct width");
                selector.SetCurrentValue(PropertyValueSelector.LiteralValueProperty, "0");
                Check(first.StrokeWidth == 7 && first.StrokeWidthEditor.Status.Length > 0, "invalid direct width is retained as an editor error");
                selector.SetCurrentValue(PropertyValueSelector.PropertyNameProperty, "device.width");
                Check(first.StrokeWidthEditor.Status.Length == 0 && first.EffectiveStrokeWidth == 3, "bound source hides the inactive direct editor error");
            }
            finally { detailsWindow.Close(); }

            first.StrokeWidthProperty = ""; first.StrokeWidth = 2;
            var update = typeof(XYScopeChannel).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic)!;
            first.X = second.X = -0.4;
            var now = model.Time;
            update.Invoke(first, [now, true]); update.Invoke(second, [now, true]);
            first.X = second.X = 0.4;
            update.Invoke(first, [now, true]); update.Invoke(second, [now, true]);
            var scope = new XYScope { Model = model };
            var plot = (FrameworkElement)scope.Content;
            plot.Measure(new Size(200, 200)); plot.Arrange(new Rect(0, 0, 200, 200)); plot.UpdateLayout();
            var bitmap = new RenderTargetBitmap(200, 200, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(plot);
            var pixels = new byte[200 * 200 * 4]; bitmap.CopyPixels(pixels, 800, 0);
            byte Green(int x, int y) => pixels[(y * 200 + x) * 4 + 1];
            byte Red(int x, int y) => pixels[(y * 200 + x) * 4 + 2];
            Check(Green(100, 50) > 100 && Green(100, 53) == 0, "first channel renders the narrow stroke");
            Check(Red(100, 150) > 100 && Red(100, 153) > 100 && Red(100, 155) == 0, "second channel renders the wider stroke");
            first.StrokeWidthProperty = "device.width";
            Check(VariabeleBinding.TrySet(variables, "device.width", 8d), "change the bound stroke width");
            plot.UpdateLayout();
            var updatedBitmap = new RenderTargetBitmap(200, 200, 96, 96, PixelFormats.Pbgra32);
            updatedBitmap.Render(plot); updatedBitmap.CopyPixels(pixels, 800, 0);
            Check(Green(100, 53) > 100 && Green(100, 55) == 0 && Red(100, 153) > 100, "live width changes redraw only the bound channel");
        }
        finally { model.OnDocumentItemDetached(); }
    }
}
