using System.Collections;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ColorPicker;
using Controls.UI;
using FlexibleHMI.Interfaces;
using PropertyManager;
using PropertyManager.Interfaces;
using VUMeter.UI;

internal static class OscilloscopeScaleChecks
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static object Get(object item, string name) => item.GetType().GetProperty(name)!.GetValue(item)!;
    private static void Set(object item, string name, object value) => item.GetType().GetProperty(name)!.SetValue(item, value);
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static IEnumerable<GeometryDrawing> Drawings(Drawing drawing)
    {
        if (drawing is GeometryDrawing geometry) yield return geometry;
        if (drawing is DrawingGroup group)
            foreach (var child in group.Children)
                foreach (var result in Drawings(child)) yield return result;
    }
    private static void Select(PropertyValueSelector selector, string name)
    {
        var source = (ComboBox)selector.FindName("SourceSelector");
        source.SelectedItem = source.Items.Cast<object>().Single(item => (string)Get(item, "DisplayName") == name);
        Pump();
    }
    private static void Edit(PropertyValueSelector selector, string value)
    {
        var editor = (TextBox)selector.FindName("LiteralEditor");
        editor.Text = value;
        editor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        Pump();
    }
    public static void Run()
    {
        var variables = new VariableHandler();
        variables.Set("scale", new StructValue("Scale", new Dictionary<string, object?> { ["show"] = true, ["color"] = System.Drawing.Color.Blue, ["horizontal"] = 4, ["vertical"] = 5d }));
        var type = typeof(OscilloscopeView).Assembly.GetType("VUMeter.UI.OscilloscopeViewModel", true)!;
        var model = (TreeItemNode)Activator.CreateInstance(type, variables)!;
        var life = (IDocumentItemDetached)model;
        life.OnDocumentItemReattached();
        var details = new OscilloscopeDetails { DataContext = model, Width = 350 };
        var plot = new OscilloscopePlot { Model = model, Width = 500, Height = 320 };
        var panel = new StackPanel(); panel.Children.Add(plot); panel.Children.Add(details);
        var window = new Window { Content = panel, Width = 900, Height = 800, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            GeometryDrawing[] Grid() => Drawings(VisualTreeHelper.GetDrawing(plot)).Where(d => d.Pen?.Thickness == 1).ToArray();
            GeometryDrawing[] Traces() => Drawings(VisualTreeHelper.GetDrawing(plot)).Where(d => d.Pen?.Thickness == 1.5).ToArray();
            PropertyValueSelector Selector(string name) => (PropertyValueSelector)details.FindName(name);
            var group = (Expander)details.FindName("ScaleGroup");
            var color = Selector("ScaleColorSelector"); var show = Selector("ShowScaleSelector");
            var horizontal = Selector("HorizontalDivisionsSelector"); var vertical = Selector("VerticalDivisionsSelector");
            Check(group.IsExpanded && color.Kind == PropertyValueKind.Color && show.Kind == PropertyValueKind.Boolean && horizontal.Kind == PropertyValueKind.Number && vertical.Kind == PropertyValueKind.Number, "scale group contains typed selectors");
            group.IsExpanded = false; Pump(); Check(!color.IsVisible, "scale group collapses");
            group.IsExpanded = true; Pump(); Check(color.IsVisible, "scale group reopens");
            var grid = Grid();
            Check(grid.Length == 16 && grid.All(d => ((SolidColorBrush)d.Pen!.Brush).Color == Colors.Silver), "legacy grid has 10 by 8 silver divisions");
            var lines = grid.Select(d => (LineGeometry)d.Geometry).ToArray();
            Check(lines.Count(l => l.StartPoint.X == l.EndPoint.X) == 9 && lines.Count(l => l.StartPoint.Y == l.EndPoint.Y) == 7 && lines.Any(l => Math.Abs(l.StartPoint.X - 50) < 0.01 && l.EndPoint.Y == 320) && lines.Any(l => Math.Abs(l.StartPoint.Y - 40) < 0.01 && l.EndPoint.X == 500), "grid lines use correct positions");
            Edit(horizontal, "0"); Check((int)Get(model, "HorizontalDivisions") == 10 && ((string)Get(model, "HorizontalDivisionsStatus")).Length > 0, "invalid direct count is reported without replacing value");
            Edit(horizontal, "4"); Edit(vertical, "5");
            ((SingleColorPicker)color.FindName("ColorEditor")).SetCurrentValue(PickerControlBase.SelectedColorProperty, Colors.Gold); Pump();
            Check(Grid().Length == 7 && Grid().All(d => ((SolidColorBrush)d.Pen!.Brush).Color == Colors.Gold), "direct counts and color redraw grid");
            Select(color, "Property: scale.color"); Select(show, "Property: scale.show"); Select(horizontal, "Property: scale.horizontal"); Select(vertical, "Property: scale.vertical");
            Check(Grid().Length == 7 && Grid().All(d => ((SolidColorBrush)d.Pen!.Brush).Color == Colors.Blue), "bound scale renders");
            Check(((IPropertyUsageProvider)model).GetPropertyReferences().Count(r => r.RootPropertyName == "scale") == 4, "scale bindings report struct roots");
            var dirty = 0; ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
            Task.Run(() => variables.TrySetStructField("scale", "horizontal", 1)).GetAwaiter().GetResult();
            variables.TrySetStructField("scale", "vertical", 50d);
            variables.TrySetStructField("scale", "color", System.Drawing.Color.Green); Pump();
            Check(Grid().Length == 49 && Grid().All(d => ((SolidColorBrush)d.Pen!.Brush).Color == Colors.Green) && dirty == 0, "bound limits and worker-thread updates redraw without dirtying");
            variables.Set("scale", new StructValue("Scale", new Dictionary<string, object?> { ["show"] = "invalid", ["color"] = 42, ["horizontal"] = 1.5d, ["vertical"] = 51d })); Pump();
            Check(!(bool)Get(model, "EffectiveShowScale") && Grid().Length == 0 && (int)Get(model, "EffectiveHorizontalDivisions") == 4 && (int)Get(model, "EffectiveVerticalDivisions") == 5 && ((string)Get(model, "HorizontalDivisionsStatus")).Length > 0 && ((string)Get(model, "VerticalDivisionsStatus")).Length > 0 && ((string)Get(model, "ShowScaleStatus")).Length > 0 && ((string)Get(Get(model, "ScaleColor"), "Status")).Length > 0, "invalid sources report errors and use appropriate fallbacks");
            variables.Remove("scale"); Pump();
            Check(!show.IsValid && !horizontal.IsValid && !color.IsValid && !(bool)Get(model, "EffectiveShowScale"), "missing properties remain selected and hide grid");
            variables.Set("scale", new StructValue("Scale", new Dictionary<string, object?> { ["show"] = true, ["color"] = System.Drawing.Color.Blue, ["horizontal"] = 4, ["vertical"] = 5d })); Pump();
            Check(Grid().Length == 7 && dirty == 0, "scale sources recover");
            life.OnDocumentItemDetached();
            variables.TrySetStructField("scale", "color", System.Drawing.Color.Purple);
            variables.TrySetStructField("scale", "horizontal", 6); Pump();
            Check(Grid().Length == 7 && Grid().All(d => ((SolidColorBrush)d.Pen!.Brush).Color == Colors.Blue), "detached scale does not redraw");
            life.OnDocumentItemReattached(); Pump();
            Check(Grid().Length == 9 && Grid().All(d => ((SolidColorBrush)d.Pen!.Brush).Color == Colors.Purple) && dirty == 0, "reattachment refreshes scale");
            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "scale survives copy");
            var restored = (TreeItemNode)Activator.CreateInstance(type, variables)!;
            ((ITreeItemDocumentData)restored).LoadDocumentData(saved);
            Check(((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText(), "scale survives save and load");
            foreach (var field in new[] { "HorizontalDivisions", "VerticalDivisions", "ShowScaleProperty", "ScaleColor" })
            {
                var invalid = JsonNode.Parse(saved.GetRawText())!.AsObject();
                if (field == "HorizontalDivisions" || field == "VerticalDivisions") invalid[field] = 0;
                else if (field == "ShowScaleProperty") invalid[field] = null;
                else invalid[field]!["Value"] = "invalid color";
                using var bad = JsonDocument.Parse(invalid.ToJsonString());
                var rejected = false; try { ((ITreeItemDocumentData)restored).LoadDocumentData(bad.RootElement); } catch (System.IO.InvalidDataException) { rejected = true; }
                Check(rejected && ((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText(), "invalid scale settings rejected atomically: " + field);
            }
            var legacy = JsonNode.Parse(saved.GetRawText())!.AsObject();
            foreach (var field in new[] { "ScaleColor", "ShowScale", "ShowScaleProperty", "HorizontalDivisions", "HorizontalDivisionsProperty", "VerticalDivisions", "VerticalDivisionsProperty" }) legacy.Remove(field);
            using (var old = JsonDocument.Parse(legacy.ToJsonString())) ((ITreeItemDocumentData)restored).LoadDocumentData(old.RootElement);
            Check((bool)Get(restored, "EffectiveShowScale") && (int)Get(restored, "EffectiveHorizontalDivisions") == 10 && (int)Get(restored, "EffectiveVerticalDivisions") == 8 && (string)Get(Get(restored, "ScaleColor"), "Effective") == "Silver", "legacy scale defaults restore");
            foreach (var selector in new[] { color, show, horizontal, vertical }) Select(selector, "Direct value");
            Check((int)Get(model, "EffectiveHorizontalDivisions") == 4 && (int)Get(model, "EffectiveVerticalDivisions") == 5 && Grid().All(d => ((SolidColorBrush)d.Pen!.Brush).Color == Colors.Gold), "direct values survive source switching");
            life.OnDocumentItemDetached();
            var sample = type.GetMethod("Sample", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var channel = ((IList)Get(model, "Channels"))[0]!;
            Set(channel, "DirectInput", 1d);
            sample.Invoke(model, [100d]); sample.Invoke(model, [100.1d]); Pump();
            Check(Math.Abs((double)Get(model, "DisplayDuration") - 0.8) < 0.0001 && Traces().Length > 0 && Math.Abs(((LineGeometry)Traces()[0].Geometry).StartPoint.Y - 96) < 0.01, "division counts determine duration and trace units per division");
            ((CheckBox)show.FindName("BooleanEditor")).IsChecked = false; Pump();
            Check(Grid().Length == 0 && Traces().Length > 0, "hiding scale preserves traces");
            variables.Set("trigger", -1d); Set(model, "TriggerSource", "trigger"); Set(model, "TriggerEnabled", true);
            sample.Invoke(model, [101d]); variables.Set("trigger", 1d); sample.Invoke(model, [101.1d]);
            Check((string)Get(model, "Status") == "Triggered sweep" && ((IList)Get(channel, "Samples")).Count > 0, "trigger capture starts");
            Set(model, "HorizontalDivisions", 6);
            Check(((IList)Get(channel, "Samples")).Count == 0, "horizontal scale change immediately resets capture");
            sample.Invoke(model, [101.2d]);
            Check((string)Get(model, "Status") == "Waiting for trigger" && Math.Abs((double)Get(model, "DisplayDuration") - 1.2) < 0.0001, "new horizontal count resets trigger and duration");
        }
        finally { life.OnDocumentItemDetached(); window.Close(); }
    }
}
