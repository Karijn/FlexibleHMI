using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using AnalogVuMeterControl;
using Controls.UI;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using PropertyManager;
using PropertyManager.Interfaces;
using VuMeterControl;

internal static class AnalogVuMeterControlChecks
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
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var vars = new VariableHandler();
        var resources = new ResourceDictionary { ["DefaultDetailsTemplate"] = new DataTemplate() };
        var services = new ServiceCollection(); services.AddSingleton<IVariableHandler>(vars); services.AddSingleton(resources);
        var registrar = new AnalogVuMeterRegistrator(); registrar.RegisterAddIn(services);
        using var provider = services.BuildServiceProvider(); registrar.InitializeAddIn(provider, new DataTemplateManager(resources));
        var option = provider.GetRequiredKeyedService<TreeItemOption>("analog-vu-meter-control");
        var model = (AnalogVuMeterViewModel)option.Create();
        Check(model.Kind == "analog-vu-meter-control" && model.Width == 240 && model.Height == 240 && model.Channels.Count == 1, "tree registration and square default");
        Check(((DataTemplate)resources[new DataTemplateKey(typeof(AnalogVuMeterViewModel))]).LoadContent() is AnalogVuMeterDocumentView, "document view template");
        Check(provider.GetServices<ViewTemplateRegistration>().Single(t => t.ViewModelType == typeof(AnalogVuMeterViewModel) && t.View == ViewKind.DetailsView).Template.LoadContent() is AnalogVuMeterDetails, "details registration");
        model.AddChannelCommand.Execute(null); model.RemoveChannelCommand.Execute(null);
        Check(model.EffectiveChannelCount == 1 && model.Channels.Count == 2, "channel buttons retain hidden settings");
        model.Width = 320; Check(model.Height == 240, "independent dimensions");
        vars.Set("count", 2); vars.Set("signal", 8d); vars.Set("offset", 2d); vars.Set("amplitude", 20d);
        vars.Set("label", "Left"); vars.Set("color", System.Drawing.Color.Blue); vars.Set("peak", true); vars.Set("hold", 1d); vars.Set("speed", .5d);
        model.ChannelCount.PropertyName = "count"; var a = model.Channels[0]; var b = model.Channels[1];
        a.Signal.PropertyName = "signal"; a.Offset.PropertyName = "offset"; a.Amplitude.PropertyName = "amplitude"; a.Name.PropertyName = "label"; a.Color.PropertyName = "color";
        a.ShowPeak.PropertyName = "peak"; a.PeakHold.PropertyName = "hold"; a.PeakFallSpeed.PropertyName = "speed";
        b.Signal.Text = "1"; b.Name.Text = "Right";
        model.OnDocumentItemReattached();
        var view = new AnalogVuMeterDocumentView { DataContext = model }; var details = new AnalogVuMeterDetails { DataContext = model };
        var panel = new StackPanel(); panel.Children.Add(view); panel.Children.Add(details);
        var window = new Window { Content = panel, Width = 900, Height = 800, ShowInTaskbar = false }; window.Show(); Pump();
        try
        {
            Check(a.Level == .5 && b.Level == 1 && a.Name.Effective == "Left", "per-channel calibrated levels");
            Check(model.GetPropertyReferences().Count(x => new[] { "count", "signal", "offset", "amplitude", "label", "color", "peak", "hold", "speed" }.Contains(x.PropertyName)) == 9, "all channel sources reported");
            var selectors = Descendants(details).OfType<PropertyValueSelector>().ToArray();
            Check(new[] { "count", "signal", "offset", "amplitude", "label", "color", "peak", "hold", "speed" }.All(name => selectors.Any(s => s.PropertyName == name && ReferenceEquals(s.Variables, vars))), "all selectors use property manager");
            var meter = Descendants(view).OfType<AnalogVuMeter>().Single();
            var display = (FrameworkElement)meter.Content;
            GeometryDrawing[] Drawings() => Geometry(VisualTreeHelper.GetDrawing(display)).ToArray();
            GeometryDrawing[] Lines() => Drawings().Where(g => g.Geometry is LineGeometry).ToArray();
            var faces = Drawings().Where(g => g.Geometry is RectangleGeometry { RadiusX: > 0 } && g.Brush is LinearGradientBrush).ToArray();
            Check(faces.Length == 2 && ReferenceEquals(faces[0].Brush, faces[1].Brush) && faces[0].Brush.IsFrozen && faces.All(f => f.Pen != null), "channels have rounded shaded faces with shared frozen brushes");
            var blueHub = Drawings().Single(g => g.Geometry is EllipseGeometry && g.Brush is RadialGradientBrush hub && hub.GradientStops[1].Color == Colors.Blue);
            Check(blueHub.Brush.IsFrozen && ((RadialGradientBrush)blueHub.Brush).GradientStops[0].Color.R > 0, "needle hub uses a shaded channel color");
            var blue = Lines().Where(g => g.Pen?.Brush is SolidColorBrush brush && brush.Color == Colors.Blue).ToArray();
            Check(blue.Length == 13 && Lines().Length == 26, "each dial has scale ticks, needle and peak marker");
            var needle = (LineGeometry)blue.Last().Geometry; Check(Math.Abs(needle.StartPoint.X - needle.EndPoint.X) < .01, "half-scale needle points vertically");
            vars.Set("signal", 18d); Pump(); blue = Lines().Where(g => g.Pen?.Brush is SolidColorBrush brush && brush.Color == Colors.Blue).ToArray();
            needle = (LineGeometry)blue.Last().Geometry; Check(needle.EndPoint.X > needle.StartPoint.X && a.Level == 1, "live value moves needle");
            vars.Set("peak", false); Pump(); Check(Lines().Count(g => g.Pen?.Brush is SolidColorBrush brush && brush.Color == Colors.Blue) == 12, "peak marker can be hidden");
            vars.Set("color", System.Drawing.Color.FromArgb(128, 40, 100, 200)); Pump();
            var coloredHub = Drawings().Single(g => g.Geometry is EllipseGeometry && g.Brush is RadialGradientBrush hub && hub.GradientStops[1].Color == Color.FromArgb(128, 40, 100, 200));
            Check(((RadialGradientBrush)coloredHub.Brush).GradientStops.All(stop => stop.Color.A == 128), "live channel color and alpha update hub shading");
            vars.Set("color", System.Drawing.Color.Blue);
            model.Width = 120; model.Height = 100; Pump();
            faces = Drawings().Where(g => g.Geometry is RectangleGeometry { RadiusX: > 0 } && g.Brush is LinearGradientBrush).ToArray();
            Check(faces.Length == 2 && faces.All(f => ((RectangleGeometry)f.Geometry).Rect.Width > 0 && ((RectangleGeometry)f.Geometry).Rect.Height > 0) && Lines().Length == 25, $"small non-square channels retain their faces and needles (faces: {faces.Length}, lines: {Lines().Length}, display: {display.ActualWidth} x {display.ActualHeight})");
            model.Width = 320; model.Height = 240; Pump();
            vars.Set("amplitude", 0d); Pump(); Check(a.Amplitude.Status.Length > 0 && a.Level == 1, "invalid bound amplitude reports fallback");
            vars.Set("amplitude", 20d); vars.Set("count", 1); Pump(); Check(!b.IsActive && model.Channels.Count == 2, "inactive channel retained");
            vars.Set("count", 2); Pump(); Check(b.IsActive && b.Name.Effective == "Right", "inactive channel restored");
            var saved = model.SaveDocumentData(); var restored = new AnalogVuMeterViewModel(vars); restored.LoadDocumentData(saved);
            Check(saved.GetRawText() == restored.SaveDocumentData().GetRawText() && model.Copy() is AnalogVuMeterViewModel copy && saved.GetRawText() == copy.SaveDocumentData().GetRawText(), "document and copy preserve settings");
            model.OnDocumentItemDetached();
            var update = typeof(VuMeterChannel).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance)!;
            a.Signal.PropertyName = ""; a.Offset.PropertyName = ""; a.Amplitude.PropertyName = ""; a.ShowPeak.PropertyName = ""; a.PeakHold.PropertyName = ""; a.PeakFallSpeed.PropertyName = "";
            a.ShowPeak.Text = "True"; a.Signal.Text = "1"; a.Signal.Text = "0";
            update.Invoke(a, [0.5d]); Check(a.Peak == 1, "peak holds");
            update.Invoke(a, [1d]); Check(a.Peak == .75, "peak falls after hold");
            vars.Set("count", 1); Check(model.EffectiveChannelCount == 2, "detached updates are ignored");
            model.OnDocumentItemReattached(); Check(model.EffectiveChannelCount == 1, "reattach refreshes bindings");
        }
        finally { model.OnDocumentItemDetached(); window.Close(); }
        CheckInactiveChannelPersistence();
    }

    private static void CheckInactiveChannelPersistence()
    {
        var vars = new VariableHandler();
        var model = new AnalogVuMeterViewModel(vars);
        model.AddChannelCommand.Execute(null);
        model.Channels[0].Name.Text = "Active";
        model.Channels[1].Name.Text = "Hidden";
        model.Channels[1].Offset.Text = "7";
        model.RemoveChannelCommand.Execute(null);
        int dirty = 0;
        model.DocumentDataChanged += (_, _) => dirty++;
        var saved = model.SaveDocumentData();
        Check(saved.GetProperty("Channels").GetArrayLength() == 1, "direct count saves only active channels");
        Check(model.Channels.Count == 2 && model.Channels[1].Name.Effective == "Hidden" && dirty == 0, "save does not mutate live channels or mark document dirty");
        var copied = (AnalogVuMeterViewModel)model.Copy();
        copied.AddChannelCommand.Execute(null);
        Check(copied.Channels[1].Name.Effective == "Hidden" && copied.Channels[1].Offset.Effective == "7", "copy retains inactive channels");
        var restored = new AnalogVuMeterViewModel(vars); restored.LoadDocumentData(saved);
        Check(restored.Channels.Count == 1 && restored.Channels[0].Name.Effective == "Active", "active channel persists on load");
        restored.AddChannelCommand.Execute(null);
        Check(restored.Channels[1].Name.Effective == "Channel 2" && restored.Channels[1].Offset.Effective == "0", "discarded channel is recreated with defaults");
        model.AddChannelCommand.Execute(null);
        Check(model.Channels[1].Name.Effective == "Hidden", "save leaves inactive settings available during editing");
        vars.Set("analogCount", 1); model.ChannelCount.PropertyName = "analogCount";
        model.OnDocumentItemReattached();
        try
        {
            saved = model.SaveDocumentData();
            Check(saved.GetProperty("Channels").GetArrayLength() == 1 && saved.GetProperty("ChannelCount").GetProperty("PropertyName").GetString() == "analogCount", "property-backed count saves only active channels and its source");
            vars.Set("analogCount", 2);
            restored.LoadDocumentData(saved);
            Check(restored.EffectiveChannelCount == 2 && restored.Channels.Count == 2 && restored.Channels[1].Name.Effective == "Channel 2", "larger property count after load creates a default channel");
            var led = new VuMeterViewModel(vars); led.AddChannelCommand.Execute(null); led.RemoveChannelCommand.Execute(null);
            Check(led.SaveDocumentData().GetProperty("Channels").GetArrayLength() == 2, "LED VU meter still saves inactive channels");
        }
        finally { model.OnDocumentItemDetached(); }
    }
}
