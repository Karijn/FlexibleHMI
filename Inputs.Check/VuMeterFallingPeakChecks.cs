using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Controls.UI;
using PropertyManager;
using VuMeterControl;

internal static class VuMeterFallingPeakChecks
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i); yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }
    private static IEnumerable<GeometryDrawing> Geometry(Drawing drawing)
    {
        if (drawing is GeometryDrawing geometry) yield return geometry;
        if (drawing is DrawingGroup group) foreach (var child in group.Children) foreach (var item in Geometry(child)) yield return item;
    }

    public static void Run()
    {
        var vars = new VariableHandler();
        vars.Set("signal", 0d);
        var model = new VuMeterViewModel(vars);
        model.Segments.Text = "10";
        var channel = model.Channels[0];
        channel.Name.Text = ""; channel.Signal.PropertyName = "signal";
        channel.PeakHold.Text = "1"; channel.PeakFallSpeed.Text = "1"; channel.PeakFallSpeedIncrement.Text = "0"; channel.PeakLedSpeedIncrement.Text = "0";
        channel.PeakCount.Text = "2"; channel.PeakThickness.Text = "2"; channel.PeakFallRows.Text = "2";
        var update = typeof(VuMeterChannel).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var rows = typeof(VuMeterChannel).GetMethod("PeakRows", BindingFlags.Instance | BindingFlags.NonPublic)!;
        void Sample(double signal, double elapsed = 0) { vars.Set("signal", signal); update.Invoke(channel, [elapsed]); }
        int[] Rows() => ((IEnumerable<int>)rows.Invoke(channel, [10])!).ToArray();
        var view = new VuMeterDocumentView { DataContext = model };
        var details = new VuMeterDetails { DataContext = model };
        var panel = new StackPanel(); panel.Children.Add(view); panel.Children.Add(details);
        var window = new Window { Content = panel, Width = 900, Height = 800, ShowInTaskbar = false }; window.Show(); Pump();
        try
        {
            var display = (FrameworkElement)Descendants(view).OfType<VuMeter>().Single().Content;
            int[] LitRows()
            {
                display.InvalidateVisual(); Pump();
                return Geometry(VisualTreeHelper.GetDrawing(display)).Where(g => g.Geometry is RectangleGeometry && g.Brush is SolidColorBrush brush && brush.Color == Colors.LimeGreen)
                    .OrderByDescending(g => g.Geometry.Bounds.Top).Select(g => (int)Math.Round((display.ActualHeight - g.Geometry.Bounds.Top) / (display.ActualHeight / 10))).ToArray();
            }
            Sample(1); Sample(0.1); Sample(0.6); Sample(0.1);
            Check(Rows().SequenceEqual(new[] { 10, 6 }), "two independent peaks retained");
            Check(LitRows().SequenceEqual(new[] { 1, 5, 6, 9, 10 }), "two-LED indicators rendered at distinct heights");
            Sample(0.1, 1.1); Check(Rows().SequenceEqual(new[] { 10, 6 }), "fall remains within two-row step");
            Sample(0.1, 0.1); Check(Rows().SequenceEqual(new[] { 8, 4 }), "both peaks fall two rows together");
            Check(LitRows().SequenceEqual(new[] { 1, 3, 4, 7, 8 }), "stepped indicators render at new rows");
            channel.ShowPeak.Text = "False"; channel.PeakCount.Text = "3"; channel.ShowPeak.Text = "True";
            Sample(1); Sample(0.1); Sample(0.8); Sample(0.1); Sample(0.5); Sample(0.1);
            Check(Rows().SequenceEqual(new[] { 10, 8, 5 }), "three independent local peaks are retained");
            Sample(0.4); Sample(0.1);
            Check(Rows().SequenceEqual(new[] { 10, 5, 4 }), "new peak replaces oldest extra at limit");
            Sample(0.1, 1.5); Check(Rows().Length == 1, "extra peaks disappear on reaching the signal");
            Sample(0.4); Sample(0.1); Check(Rows().Length == 2, "new peaks can be captured after expiry");
            channel.PeakCount.Text = "1"; Check(Rows().Length == 1, "lowering count removes extra peaks");
            channel.ShowPeak.Text = "False"; Check(Rows().Length == 0, "disabling peaks clears indicators");
            channel.ShowPeak.Text = "True"; Check(Rows().Length <= 1, "old extra peaks do not reappear");
            model.OnDocumentItemReattached();
            vars.Set("peakCount", 3); vars.Set("thickness", 3); vars.Set("fallRows", 4);
            channel.PeakCount.PropertyName = "peakCount"; channel.PeakThickness.PropertyName = "thickness"; channel.PeakFallRows.PropertyName = "fallRows"; Pump();
            Check(channel.PeakCount.Effective == "3" && channel.PeakThickness.Effective == "3" && channel.PeakFallRows.Effective == "4", "property sources resolve");
            Check(model.GetPropertyReferences().Count(r => new[] { "peakCount", "thickness", "fallRows" }.Contains(r.PropertyName)) == 3, "new property usages reported");
            var selectors = Descendants(details).OfType<PropertyValueSelector>().ToArray();
            Check(new[] { "peakCount", "thickness", "fallRows" }.All(name => selectors.Any(selector => selector.PropertyName == name && ReferenceEquals(selector.Variables, vars))), "new property selectors are bound");
            vars.Set("peakCount", 17); vars.Set("thickness", 0); vars.Set("fallRows", 1.5); Pump();
            Check(channel.PeakCount.Status.Length > 0 && channel.PeakThickness.Status.Length > 0 && channel.PeakFallRows.Status.Length > 0 && channel.PeakCount.Effective == "1" && channel.PeakThickness.Effective == "2" && channel.PeakFallRows.Effective == "2", "invalid property values report fallback");
            vars.Set("peakCount", 3); vars.Set("thickness", 3); vars.Set("fallRows", 4); Pump();
            var saved = model.SaveDocumentData(); var restored = new VuMeterViewModel(vars); restored.LoadDocumentData(saved);
            Check(restored.SaveDocumentData().GetRawText() == saved.GetRawText() && ((VuMeterViewModel)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "settings persist through load and copy");
            var invalid = JsonNode.Parse(saved.GetRawText())!.AsObject(); invalid["Channels"]![0]!["PeakCount"]!["Text"] = "0";
            try { restored.LoadDocumentData(JsonSerializer.SerializeToElement(invalid)); throw new Exception("invalid peak count accepted"); } catch (System.IO.InvalidDataException) { }
            Check(restored.SaveDocumentData().GetRawText() == saved.GetRawText(), "invalid peak settings do not mutate model");
            var legacy = JsonNode.Parse(saved.GetRawText())!.AsObject(); var old = legacy["Channels"]![0]!.AsObject();
            old.Remove("PeakCount"); old.Remove("PeakThickness"); old.Remove("PeakFallRows"); old.Remove("PeakFallSpeedIncrement");
            restored.LoadDocumentData(JsonSerializer.SerializeToElement(legacy));
            Check(restored.Channels[0].PeakCount.Effective == "1" && restored.Channels[0].PeakThickness.Effective == "1" && restored.Channels[0].PeakFallRows.Effective == "1" && restored.Channels[0].PeakFallSpeedIncrement.Effective == "0", "legacy defaults");
        }
        finally { model.OnDocumentItemDetached(); window.Close(); }
        CheckIndependentSpeeds();
        CheckPeakLedSeparation();
    }

    private static void CheckIndependentSpeeds()
    {
        var vars = new VariableHandler(); vars.Set("signal", 0d);
        var model = new VuMeterViewModel(vars); var channel = model.Channels[0];
        Check(channel.PeakFallSpeedIncrement.Effective == "0.1", "new channels default to different speeds");
        model.Segments.Text = "10"; channel.Name.Text = ""; channel.Signal.PropertyName = "signal";
        channel.PeakCount.Text = "3"; channel.PeakHold.Text = "0"; channel.PeakFallSpeed.Text = "0.2"; channel.PeakFallSpeedIncrement.Text = "0.2";
        var update = typeof(VuMeterChannel).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var rows = typeof(VuMeterChannel).GetMethod("PeakRows", BindingFlags.Instance | BindingFlags.NonPublic)!;
        void Sample(double signal, double elapsed = 0) { vars.Set("signal", signal); update.Invoke(channel, [elapsed]); }
        int[] Rows() => ((IEnumerable<int>)rows.Invoke(channel, [10])!).ToArray();
        Sample(1); Sample(0); Sample(0.8); Sample(0); Sample(0.6); Sample(0);
        Check(Rows().SequenceEqual(new[] { 10, 8, 6 }), "three peaks captured");
        Sample(0, 0.5);
        Check(Rows().SequenceEqual(new[] { 9, 6, 3 }), "main and two extra peaks fall at 0.2, 0.4 and 0.6 full scales per second");
        var view = new VuMeterDocumentView { DataContext = model }; var details = new VuMeterDetails { DataContext = model };
        var host = new StackPanel(); host.Children.Add(view); host.Children.Add(details);
        var window = new Window { Content = host, Width = 900, Height = 800, ShowInTaskbar = false }; window.Show(); Pump();
        try
        {
            var display = (FrameworkElement)Descendants(view).OfType<VuMeter>().Single().Content;
            var lit = Geometry(VisualTreeHelper.GetDrawing(display)).Where(g => g.Geometry is RectangleGeometry && g.Brush is SolidColorBrush brush && brush.Color == Colors.LimeGreen)
                .OrderByDescending(g => g.Geometry.Bounds.Top).Select(g => (int)Math.Round((display.ActualHeight - g.Geometry.Bounds.Top) / (display.ActualHeight / 10))).ToArray();
            Check(lit.SequenceEqual(new[] { 3, 6, 9 }), "different speeds render visibly separated peaks");
            model.OnDocumentItemReattached(); vars.Set("increment", 0.4); channel.PeakFallSpeedIncrement.PropertyName = "increment"; Pump();
            Check(channel.PeakFallSpeedIncrement.Effective == "0.4" && model.GetPropertyReferences().Any(r => r.PropertyName == "increment"), "increment resolves and is reported as a property usage");
            Check(Descendants(details).OfType<PropertyValueSelector>().Any(selector => selector.PropertyName == "increment" && ReferenceEquals(selector.Variables, vars)), "increment selector uses property manager");
            vars.Set("increment", -1d); Pump(); Check(channel.PeakFallSpeedIncrement.Status.Length > 0 && channel.PeakFallSpeedIncrement.Effective == "0.2", "invalid increment uses direct fallback and reports status");
            vars.Set("increment", 0.3); Pump(); Check(channel.PeakFallSpeedIncrement.Effective == "0.3" && channel.PeakFallSpeedIncrement.Status.Length == 0, "increment updates live");
            var saved = model.SaveDocumentData(); var restored = new VuMeterViewModel(vars); restored.LoadDocumentData(saved);
            Check(restored.SaveDocumentData().GetRawText() == saved.GetRawText() && ((VuMeterViewModel)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "increment and source survive load and copy");
            var invalid = JsonNode.Parse(saved.GetRawText())!.AsObject(); invalid["Channels"]![0]!["PeakFallSpeedIncrement"]!["Text"] = "-1";
            try { restored.LoadDocumentData(JsonSerializer.SerializeToElement(invalid)); throw new Exception("invalid speed increment accepted"); } catch (System.IO.InvalidDataException) { }
            Check(restored.SaveDocumentData().GetRawText() == saved.GetRawText(), "invalid increment load is atomic");
        }
        finally { model.OnDocumentItemDetached(); window.Close(); }
    }

    private static void CheckPeakLedSeparation()
    {
        var vars = new VariableHandler(); vars.Set("signal", 0d);
        var model = new VuMeterViewModel(vars); var channel = model.Channels[0];
        model.Segments.Text = "10"; channel.Name.Text = ""; channel.Signal.PropertyName = "signal";
        channel.PeakCount.Text = "2"; channel.PeakThickness.Text = "3"; channel.PeakHold.Text = "1";
        channel.PeakFallSpeed.Text = "0.2"; channel.PeakFallSpeedIncrement.Text = "0"; channel.PeakLedSpeedIncrement.Text = "0.2";
        var update = typeof(VuMeterChannel).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var rows = typeof(VuMeterChannel).GetMethod("PeakLedRows", BindingFlags.Instance | BindingFlags.NonPublic)!;
        void Sample(double signal, double elapsed = 0) { vars.Set("signal", signal); update.Invoke(channel, [elapsed]); }
        int[] Rows() => ((IEnumerable<int>)rows.Invoke(channel, [10])!).ToArray();
        Sample(1); Sample(0); Sample(0.7); Sample(0);
        Check(Rows().SequenceEqual(new[] { 10, 9, 8, 7, 6, 5 }), "peaks initially remain contiguous");
        Sample(0, 0.5); Check(Rows().SequenceEqual(new[] { 10, 9, 8, 7, 6, 5 }), "LEDs remain together during hold");
        Sample(0, 1); Check(Rows().SequenceEqual(new[] { 9, 7, 5, 6, 4, 2 }), "each peak splits into independently falling LEDs");
        var view = new VuMeterDocumentView { DataContext = model }; var details = new VuMeterDetails { DataContext = model };
        var host = new StackPanel(); host.Children.Add(view); host.Children.Add(details);
        var window = new Window { Content = host, Width = 900, Height = 800, ShowInTaskbar = false }; window.Show(); Pump();
        try
        {
            var display = (FrameworkElement)Descendants(view).OfType<VuMeter>().Single().Content;
            var lit = Geometry(VisualTreeHelper.GetDrawing(display)).Where(g => g.Geometry is RectangleGeometry && g.Brush is SolidColorBrush brush && brush.Color == Colors.LimeGreen)
                .OrderByDescending(g => g.Geometry.Bounds.Top).Select(g => (int)Math.Round((display.ActualHeight - g.Geometry.Bounds.Top) / (display.ActualHeight / 10))).ToArray();
            Check(lit.SequenceEqual(new[] { 2, 4, 5, 6, 7, 9 }), "separated LEDs are rendered with gaps");
            Sample(0, 0.5); Check(Rows().SequenceEqual(new[] { 8, 5, 2, 5, 2 }), "LEDs fall off the bottom without reappearing");
            Sample(1); Check(Rows().SequenceEqual(new[] { 10, 9, 8 }), "new high peak resets separation");
            channel.PeakLedSpeedIncrement.Text = "0"; Sample(0, 1.5);
            Check(Rows().SequenceEqual(new[] { 9, 8, 7 }), "zero separation keeps LEDs together");
            channel.ShowPeak.Text = "False"; channel.PeakLedSpeedIncrement.Text = "0.2"; channel.PeakFallRows.Text = "2"; channel.ShowPeak.Text = "True";
            Sample(1); Sample(0, 2);
            Check(Rows().SequenceEqual(new[] { 8, 5, 2 }), "separated LEDs obey grouped fall steps");
            channel.PeakThickness.Text = "1"; Check(Rows().SequenceEqual(new[] { 8 }), "one-row peak is unaffected by separation");
            channel.ShowPeak.Text = "False"; Check(Rows().Length == 0, "disabling peak clears separated LEDs");
            model.OnDocumentItemReattached(); vars.Set("separation", 0.3); channel.PeakLedSpeedIncrement.PropertyName = "separation"; Pump();
            Check(channel.PeakLedSpeedIncrement.Effective == "0.3" && model.GetPropertyReferences().Any(r => r.PropertyName == "separation"), "separation source resolves and is reported");
            Check(Descendants(details).OfType<PropertyValueSelector>().Any(selector => selector.PropertyName == "separation" && ReferenceEquals(selector.Variables, vars)), "separation selector is property managed");
            vars.Set("separation", -1d); Pump(); Check(channel.PeakLedSpeedIncrement.Status.Length > 0 && channel.PeakLedSpeedIncrement.Effective == "0.2", "invalid separation source uses fallback");
            vars.Set("separation", 0.4); Pump(); Check(channel.PeakLedSpeedIncrement.Effective == "0.4" && channel.PeakLedSpeedIncrement.Status.Length == 0, "separation source updates live");
            var saved = model.SaveDocumentData(); var restored = new VuMeterViewModel(vars); restored.LoadDocumentData(saved);
            Check(restored.SaveDocumentData().GetRawText() == saved.GetRawText() && ((VuMeterViewModel)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "separation value and source persist");
            var legacy = JsonNode.Parse(saved.GetRawText())!.AsObject(); legacy["Channels"]![0]!.AsObject().Remove("PeakLedSpeedIncrement");
            restored.LoadDocumentData(JsonSerializer.SerializeToElement(legacy));
            Check(restored.Channels[0].PeakLedSpeedIncrement.Effective == "0.1", "older channels gain separation by default");
            var invalid = JsonNode.Parse(saved.GetRawText())!.AsObject(); invalid["Channels"]![0]!["PeakLedSpeedIncrement"]!["Text"] = "-1";
            var before = restored.SaveDocumentData();
            try { restored.LoadDocumentData(JsonSerializer.SerializeToElement(invalid)); throw new Exception("invalid separation accepted"); } catch (System.IO.InvalidDataException) { }
            Check(restored.SaveDocumentData().GetRawText() == before.GetRawText(), "invalid separation load is atomic");
        }
        finally { model.OnDocumentItemDetached(); window.Close(); }
    }
}
