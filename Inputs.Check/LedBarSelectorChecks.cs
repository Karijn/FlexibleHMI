using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Controls.UI;
using FlexibleHMI.Interfaces;
using PropertyManager;
using PropertyManager.Interfaces;
using VUMeter.UI;

internal static class LedBarSelectorChecks
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static object Get(object item, string name) => item.GetType().GetProperty(name)!.GetValue(item)!;
    private static void Set(object item, string name, object value) => item.GetType().GetProperty(name)!.SetValue(item, value);
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index); yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }
    private static void Select(PropertyValueSelector selector, string value)
    {
        var combo = (ComboBox)selector.FindName("SourceSelector");
        combo.SelectedItem = combo.Items.Cast<object>().Single(item => (string)Get(item, "DisplayName") == value); Pump();
    }
    private static void Edit(PropertyValueSelector selector, string value)
    {
        var editor = (TextBox)selector.FindName("LiteralEditor"); editor.Text = value;
        editor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource(); Pump();
    }
    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var vars = new VariableHandler(); vars.Set("level", 50d);
        var type = typeof(LedBarView).Assembly.GetType("VUMeter.UI.LedBarViewModel", true)!;
        var model = (TreeItemNode)Activator.CreateInstance(type, vars)!;
        var life = (IDocumentItemDetached)model; life.OnDocumentItemReattached();
        Set(model, "PropertyName", "level"); Set(model, "FadeMilliseconds", 0d);
        var view = new LedBarView { DataContext = model }; var details = new LedBarDetails { DataContext = model, Width = 350 };
        var panel = new StackPanel(); panel.Children.Add(view); panel.Children.Add(details);
        var window = new Window { Content = panel, Width = 900, Height = 1100, ShowInTaskbar = false, DataContext = new { IsEditMode = true } }; window.Show();
        try
        {
            Pump();
            PropertyValueSelector Selector(string name) => (PropertyValueSelector)details.FindName(name);
            var width = Selector("WidthSelector"); var height = Selector("HeightSelector"); var aspect = Selector("AspectSelector");
            var segments = Selector("SegmentSelector"); var rows = Selector("RowsSelector"); var fade = Selector("FadeSelector"); var min = Selector("MinimumSelector"); var max = Selector("MaximumSelector");
            var sources = new[] { "WidthSource", "HeightSource", "SegmentSource", "RowsSource", "FadeSource", "MinimumSource", "MaximumSource" };
            Edit(segments, "3.5"); Check(((string)Get(Get(model, "SegmentSource"), "Status")).Length > 0 && (int)Get(model, "SegmentCount") == 10, "fractional bars rejected");
            Edit(rows, "-1"); Check(((string)Get(Get(model, "RowsSource"), "Status")).Length > 0 && (int)Get(model, "VisibleRows") == 0, "negative rows rejected");
            Edit(fade, "-1"); Check(((string)Get(Get(model, "FadeSource"), "Status")).Length > 0 && (double)Get(model, "FadeMilliseconds") == 0, "negative fade rejected");
            Edit(width, "0"); Check(((string)Get(Get(model, "WidthSource"), "Status")).Length > 0 && (double)Get(model, "PlotWidth") == 180, "invalid direct width rejected");
            Edit(segments, "10"); Edit(rows, "0"); Edit(fade, "0"); Edit(width, "180");
            vars.Set("settings", new StructValue("Settings", new Dictionary<string, object?> { ["width"] = 240d, ["height"] = 160d, ["aspect"] = false, ["bars"] = 8, ["rows"] = 3d, ["fade"] = 0d, ["min"] = 0d, ["max"] = 200d })); Pump();
            Select(width, "Property: settings.width"); Select(height, "Property: settings.height"); Select(aspect, "Property: settings.aspect"); Select(segments, "Property: settings.bars"); Select(rows, "Property: settings.rows"); Select(fade, "Property: settings.fade"); Select(min, "Property: settings.min"); Select(max, "Property: settings.max");
            var display = Descendants(view).OfType<LedBarDisplay>().Single(); var layout = (OscilloscopeLayout)view.FindName("MeterLayout"); var grip = (Thumb)view.FindName("ResizeGrip");
            Check(layout.PreferredWidth == 240 && layout.PreferredHeight == 160 && !layout.KeepAspectRatio && !grip.IsVisible && display.SegmentCount == 8 && display.VisibleRows == 3 && display.FadeMilliseconds == 0 && (int)Get(model, "LitSegments") == 2, "bound settings drive layout and display");
            Check(((IPropertyUsageProvider)model).GetPropertyReferences().Count(item => item.RootPropertyName == "settings") == 8, "all source references include struct roots");
            ((System.Windows.Input.ICommand)Get(model, "AddColorStopCommand")).Execute(null);
            var stop = ((System.Collections.IList)Get(model, "ColorStops"))[0]!;
            Set(model, "HeightUnit", Enum.Parse(Get(model, "HeightUnit").GetType(), "Segment")); Set(stop, "Height", 6d); Pump();
            Check(((GradientStopCollection)Get(model, "DisplayColorStops"))[1].Offset == 0.75, "stop uses effective bar count");
            var dirty = 0; ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
            Check(Task.Run(() => vars.TrySetStructField("settings", "width", 260d)).GetAwaiter().GetResult(), "worker update succeeds");
            vars.TrySetStructField("settings", "bars", 12); vars.TrySetStructField("settings", "rows", 4d); vars.TrySetStructField("settings", "max", 100d); Pump();
            Check(layout.PreferredWidth == 260 && display.SegmentCount == 12 && display.VisibleRows == 4 && (int)Get(model, "LitSegments") == 6 && ((GradientStopCollection)Get(model, "DisplayColorStops"))[1].Offset == 0.5 && dirty == 0, "live bindings recompute levels and stops without dirtying");
            life.OnDocumentItemDetached(); vars.TrySetStructField("settings", "width", 300d); Pump(); Check(layout.PreferredWidth == 260, "detached changes ignored");
            life.OnDocumentItemReattached(); Pump(); Check(layout.PreferredWidth == 300 && dirty == 0, "reattachment refreshes");
            vars.Set("settings", new StructValue("Settings", new Dictionary<string, object?> { ["width"] = 0d, ["height"] = double.NaN, ["aspect"] = "bad", ["bars"] = 1.5d, ["rows"] = -1, ["fade"] = -1d, ["min"] = double.NaN, ["max"] = double.PositiveInfinity })); Pump();
            Check(sources.All(name => ((string)Get(Get(model, name), "Status")).Length > 0) && ((string)Get(model, "AspectStatus")).Length > 0 && layout.PreferredWidth == 180 && layout.PreferredHeight == 300 && !layout.KeepAspectRatio && display.SegmentCount == 10 && display.VisibleRows == 0 && display.FadeMilliseconds == 0, "invalid bound sources report and fall back");
            vars.Set("settings", new StructValue("Settings", new Dictionary<string, object?> { ["width"] = 240d, ["height"] = 160d, ["aspect"] = true, ["bars"] = 8d, ["rows"] = 3, ["fade"] = 10d, ["min"] = 100d, ["max"] = 100d })); Pump();
            Check(((string)Get(model, "RangeStatus")).Length > 0 && (int)Get(model, "LitSegments") == 0 && display.SegmentCount == 8 && display.FadeMilliseconds == 10, "invalid effective range is reported and lights no bars");
            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "copy retains all bindings");
            var restored = (TreeItemNode)Activator.CreateInstance(type, vars)!; ((ITreeItemDocumentData)restored).LoadDocumentData(saved);
            Check(((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText(), "save and load retain all bindings");
            var invalid = JsonNode.Parse(saved.GetRawText())!.AsObject(); invalid["MaximumProperty"] = null;
            using (var bad = JsonDocument.Parse(invalid.ToJsonString())) { var rejected = false; try { ((ITreeItemDocumentData)restored).LoadDocumentData(bad.RootElement); } catch (System.IO.InvalidDataException) { rejected = true; } Check(rejected && ((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText(), "invalid source settings rejected atomically"); }
            var legacy = JsonNode.Parse(saved.GetRawText())!.AsObject(); foreach (var name in new[] { "WidthProperty", "HeightProperty", "AspectProperty", "SegmentProperty", "RowsProperty", "FadeProperty", "MinimumProperty", "MaximumProperty" }) legacy.Remove(name);
            using (var old = JsonDocument.Parse(legacy.ToJsonString())) ((ITreeItemDocumentData)restored).LoadDocumentData(old.RootElement);
            Check(sources.All(name => (string)Get(Get(restored, name), "PropertyName") == "") && (string)Get(restored, "AspectProperty") == "", "old settings use direct values");
            vars.Remove("settings"); Pump(); Check(!width.IsValid && !segments.IsValid && layout.PreferredWidth == 180, "missing sources remain selected and use direct values");
            foreach (var selector in new[] { width, height, aspect, segments, rows, fade, min, max }) Select(selector, "Direct value");
            Check(layout.PreferredWidth == 180 && layout.PreferredHeight == 300 && layout.KeepAspectRatio && display.SegmentCount == 10 && display.VisibleRows == 0 && (int)Get(model, "LitSegments") == 5 && grip.IsVisible, "direct settings and resize grip restored");
            vars.Set("width", 240d); Pump(); Select(width, "Property: width");
            Edit(height, "200"); Check((double)Get(model, "PlotWidth") == 180 && (double)Get(model, "PlotHeight") == 200 && layout.PreferredWidth == 240 && !grip.IsVisible, "partially bound dimensions edit independently and hide resize");
            var pending = (TextBox)segments.FindName("LiteralEditor"); pending.Text = "7";
            vars.Set("width", 250d); Pump();
            Check(pending.Text == "7" && (int)Get(model, "SegmentCount") == 10, "live updates preserve pending direct edits");
            pending.GetBindingExpression(TextBox.TextProperty)!.UpdateSource(); Pump(); Check((int)Get(model, "SegmentCount") == 7, "pending direct edit commits normally");
        }
        finally { life.OnDocumentItemDetached(); window.Close(); }
    }
}
