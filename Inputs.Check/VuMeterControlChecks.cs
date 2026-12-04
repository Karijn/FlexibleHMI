using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using PropertyManager;
using PropertyManager.Interfaces;
using VuMeterControl;

internal static class VuMeterControlChecks
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static IEnumerable<GeometryDrawing> Geometry(Drawing drawing)
    {
        if (drawing is GeometryDrawing geometry) yield return geometry;
        if (drawing is DrawingGroup group) foreach (var child in group.Children) foreach (var nested in Geometry(child)) yield return nested;
    }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i); yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }
    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var vars = new VariableHandler();
        var resources = new ResourceDictionary { ["DefaultDetailsTemplate"] = new DataTemplate() };
        var services = new ServiceCollection(); services.AddSingleton<IVariableHandler>(vars); services.AddSingleton(resources);
        var registrar = new VuMeterRegistrator(); registrar.RegisterAddIn(services);
        using var provider = services.BuildServiceProvider();
        registrar.InitializeAddIn(provider, new DataTemplateManager(resources));
        var model = (VuMeterViewModel)provider.GetRequiredKeyedService<TreeItemOption>("vu-meter-control").Create();
        Check(model.Width == 240 && model.Height == 240 && model.Channels.Count == 1, "defaults");
        Check(((DataTemplate)resources[new DataTemplateKey(typeof(VuMeterViewModel))]).LoadContent() is VuMeterDocumentView, "template registration");
        Check(!model.RemoveChannelCommand.CanExecute(null) && model.AddChannelCommand.CanExecute(null), "channel buttons at minimum");
        model.AddChannelCommand.Execute(null); Check(model.EffectiveChannelCount == 2, "add channel button");
        model.RemoveChannelCommand.Execute(null); Check(model.EffectiveChannelCount == 1 && model.Channels.Count == 2, "remove retains channel settings");
        model.Width = 320; Check(model.Height == 240, "independent dimensions");
        vars.Set("count", 2); vars.Set("signal", 8d); vars.Set("offset", 2); vars.Set("amp", 20d);
        vars.Set("name", "Left"); vars.Set("color", System.Drawing.Color.Blue); vars.Set("peak", true); vars.Set("hold", 1d); vars.Set("speed", .5d);
        model.ChannelCount.PropertyName = "count"; var a = model.Channels[0]; var b = model.Channels[1];
        Check(!model.AddChannelCommand.CanExecute(null) && !model.RemoveChannelCommand.CanExecute(null), "property-driven count disables buttons");
        a.Signal.PropertyName = "signal"; a.Offset.PropertyName = "offset"; a.Amplitude.PropertyName = "amp"; a.Name.PropertyName = "name"; a.Color.PropertyName = "color";
        a.ShowPeak.PropertyName = "peak"; a.PeakHold.PropertyName = "hold"; a.PeakFallSpeed.PropertyName = "speed";
        b.Signal.Text = "1"; b.Name.Text = "Right";
        model.OnDocumentItemReattached();
        Check(a.Level == .5 && b.Level == 1 && a.Name.Effective == "Left", "independent bound levels");
        Check(model.GetPropertyReferences().Count(x => new[] { "count", "signal", "offset", "amp", "name", "color", "peak", "hold", "speed" }.Contains(x.PropertyName)) == 9, "property references");
        var view = new VuMeterDocumentView { DataContext = model }; var details = new VuMeterDetails { DataContext = model };
        var panel = new StackPanel(); panel.Children.Add(view); panel.Children.Add(details);
        var window = new Window { Content = panel, Width = 900, Height = 800, ShowInTaskbar = false }; window.Show(); Pump();
        try
        {
            var meter = Descendants(view).OfType<VuMeter>().Single();
            var rectangles = Geometry(VisualTreeHelper.GetDrawing((Visual)meter.Content)).Where(g => g.Geometry is RectangleGeometry).ToArray();
            var blue = rectangles.Where(g => g.Brush is SolidColorBrush brush && brush.Color == Colors.Blue).Select(g => ((RectangleGeometry)g.Geometry).Rect).ToArray();
            Check(blue.Length == 10 || blue.Length == 11, "half-level blue LEDs rendered (10 lit, peak LED may coincide)");
            Check(model.EffectiveSegments == 20, "default 20 LED segments");
            Check(Descendants(details).OfType<Controls.UI.PropertyValueSelector>().Count() >= 17, "all selectors rendered");
            vars.Set("count", 1); Pump(); Check(model.EffectiveChannelCount == 1 && model.Channels.Count == 2 && !b.IsActive, "hidden channel retained");
            vars.Set("count", 2); vars.Set("signal", 18d); Pump(); Check(a.Level == 1 && b.Name.Effective == "Right" && b.IsActive, "live count and signal updates");
            vars.Set("amp", 0d); Pump(); Check(a.Amplitude.Status.Length > 0 && a.Level == 1, "invalid property reports fallback");
            vars.Set("amp", 20d); vars.Set("peak", false); vars.Set("name", "Updated"); Pump();
            Check(a.Amplitude.Status.Length == 0 && !a.PeakVisible && a.Name.Effective == "Updated", "live property-backed peak and name updates");
            vars.Set("peak", true); Pump();
            var saved = model.SaveDocumentData(); var restored = new VuMeterViewModel(vars); restored.LoadDocumentData(saved);
            Check(restored.SaveDocumentData().GetRawText() == saved.GetRawText(), "save and load");
            Check(((VuMeterViewModel)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "copy");
            model.OnDocumentItemDetached();
            var update = typeof(VuMeterChannel).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance)!;
            a.Signal.PropertyName = ""; a.Offset.PropertyName = ""; a.Amplitude.PropertyName = ""; a.ShowPeak.PropertyName = ""; a.PeakHold.PropertyName = ""; a.PeakFallSpeed.PropertyName = "";
            a.Signal.Text = "1"; a.Signal.Text = "0";
            update.Invoke(a, [0.5d]); Check(a.Peak == 1, "peak holds");
            update.Invoke(a, [1d]); Check(a.Peak == .75, "peak falls after hold");
            a.ShowPeak.Text = "False"; Check(!a.PeakVisible && a.Peak == 0, "peak disable");
            vars.Set("count", 1); Check(model.EffectiveChannelCount == 2, "detached");
            model.OnDocumentItemReattached(); Check(model.EffectiveChannelCount == 1, "reattached");
        }
        finally { model.OnDocumentItemDetached(); window.Close(); }
        CheckGradients();
        VuMeterFallingPeakChecks.Run();
    }

    private static void CheckGradients()
    {
        var vars = new VariableHandler();
        var model = new VuMeterViewModel(vars);
        var channel = model.Channels[0];
        model.Segments.Text = "5";
        channel.Name.Text = ""; channel.Signal.Text = "1";
        model.OnDocumentItemReattached();
        var view = new VuMeterDocumentView { DataContext = model };
        var details = new VuMeterDetails { DataContext = model };
        var host = new StackPanel(); host.Children.Add(view); host.Children.Add(details);
        var window = new Window { Content = host, Width = 900, Height = 900, ShowInTaskbar = false };
        window.Show(); Pump();
        try
        {
            var meter = Descendants(view).OfType<VuMeter>().Single();
            Color[] LedColors() => Geometry(VisualTreeHelper.GetDrawing((Visual)meter.Content))
                .Where(g => g.Geometry is RectangleGeometry && g.Brush is SolidColorBrush)
                .OrderByDescending(g => g.Geometry.Bounds.Top).Select(g => ((SolidColorBrush)g.Brush).Color).ToArray();
            Check(LedColors().SequenceEqual(Enumerable.Repeat(Colors.LimeGreen, 5)), "gradient disabled retains solid channel color");
            channel.UseGradient.Text = "True"; Pump();
            var colors = LedColors();
            Check(colors.Length == 5 && colors[0] == Colors.LimeGreen && colors[2] == Colors.Yellow && colors[4] == Colors.Red, "gradient stop colors at bottom, middle and top");
            Check(colors[1] == Color.FromRgb(152, 230, 25) && colors[3] == Color.FromRgb(255, 128, 0), "intermediate LEDs interpolate colors");
            channel.Signal.Text = "0.4"; Pump(); colors = LedColors();
            Check(colors[2] == Color.FromRgb(51, 51, 0) && colors[4] == Colors.Red, "unlit LED is dimmed and held peak uses top gradient color");
            vars.Set("gradientEnabled", true); vars.Set("stopPosition", 0.25d); vars.Set("stopColor", System.Drawing.Color.Blue);
            channel.UseGradient.PropertyName = "gradientEnabled";
            channel.GradientStops[1].Level.PropertyName = "stopPosition"; channel.GradientStops[1].Color.PropertyName = "stopColor";
            Pump(); colors = LedColors();
            Check(colors[1] == Colors.Blue && channel.GradientStops[1].Level.Effective == "0.25", "property-backed stop affects the rendered LED");
            Check(model.GetPropertyReferences().Count(reference => new[] { "gradientEnabled", "stopPosition", "stopColor" }.Contains(reference.PropertyName)) == 3, "gradient property references");
            vars.Set("stopPosition", 2d); Pump();
            Check(channel.GradientStops[1].Level.Status.Length > 0 && channel.GradientStops[1].Level.Effective == "0.5", "invalid property reports status and uses fallback");
            vars.Set("stopPosition", 0.25d); vars.Set("gradientEnabled", false); Pump();
            Check(LedColors()[0] == Colors.LimeGreen && LedColors()[1] == Colors.LimeGreen, "live enable source disables gradient");
            vars.Set("gradientEnabled", true); Pump();
            var expander = Descendants(details).OfType<Expander>().Single(item => Equals(item.Header, "Gradient levels"));
            expander.IsExpanded = true; Pump();
            var add = Descendants(expander).OfType<Button>().Single(button => Equals(button.Content, "Add gradient level"));
            Check(add.Command.CanExecute(add.CommandParameter), "add level enabled"); add.Command.Execute(add.CommandParameter); Pump();
            Check(channel.GradientStops.Count == 4, "add level button");
            var remove = Descendants(expander).OfType<Button>().First(button => Equals(button.Content, "Remove level"));
            var removeCommand = remove.Command ?? throw new Exception("remove level button has no command");
            Check(removeCommand.CanExecute(remove.CommandParameter), "remove level button bound to channel");
            removeCommand.Execute(remove.CommandParameter); Pump();
            Check(channel.GradientStops.Count == 3, "remove level button");
            var saved = model.SaveDocumentData();
            var restored = new VuMeterViewModel(vars); restored.LoadDocumentData(saved);
            Check(restored.SaveDocumentData().GetRawText() == saved.GetRawText() && ((VuMeterViewModel)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "gradient settings and bindings survive load and copy");
            var invalid = JsonNode.Parse(saved.GetRawText())!.AsObject();
            invalid["Channels"]![0]!["GradientStops"]![0]!["Level"]!["Text"] = "2";
            try { restored.LoadDocumentData(JsonSerializer.SerializeToElement(invalid)); throw new Exception("invalid gradient accepted"); }
            catch (System.IO.InvalidDataException) { }
            Check(restored.SaveDocumentData().GetRawText() == saved.GetRawText(), "invalid gradient load leaves model unchanged");
            var legacy = JsonNode.Parse(saved.GetRawText())!.AsObject();
            var oldChannel = legacy["Channels"]![0]!.AsObject(); oldChannel.Remove("UseGradient"); oldChannel.Remove("GradientStops");
            restored.LoadDocumentData(JsonSerializer.SerializeToElement(legacy));
            Check(restored.Channels[0].UseGradient.Effective == "False" && restored.Channels[0].GradientStops.Count == 3, "old documents retain solid color");
            channel.GradientStops[0].Level.PropertyName = ""; channel.GradientStops[0].Level.Text = "0.5";
            channel.GradientStops[0].Color.PropertyName = ""; channel.GradientStops[0].Color.Text = "Blue";
            channel.GradientStops[1].Level.Text = "0.5"; channel.GradientStops[1].Color.Text = "Red";
            channel.GradientStops[1].Level.PropertyName = ""; channel.GradientStops[1].Color.PropertyName = "";
            channel.GradientStops[2].Level.Text = "1";
            channel.Signal.Text = "1"; Pump();
            Check(LedColors()[2] == Colors.Red, "later coincident stop wins at its level");
            model.Segments.Text = "1"; Pump(); Check(LedColors().Single() == Colors.Blue, "single segment uses bottom gradient color");
            while (channel.GradientStops.Count > 2) channel.RemoveGradientStopCommand.Execute(channel.GradientStops[0]);
            Check(!channel.RemoveGradientStopCommand.CanExecute(channel.GradientStops[0]), "at least two gradient levels are required");
            while (channel.AddGradientStopCommand.CanExecute(null)) channel.AddGradientStopCommand.Execute(null);
            Check(channel.GradientStops.Count == 16 && !channel.AddGradientStopCommand.CanExecute(null), "gradient levels are bounded");
        }
        finally { model.OnDocumentItemDetached(); window.Close(); }
    }
}
