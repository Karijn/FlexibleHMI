using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using AnalogVuMeterControl;
using Controls.UI;
using FormattedTextControl;
using JoystickControl;
using LedBarControl;
using LedsControl;
using OscilloscopeControl;
using SevenSegmentControl;
using VariabeleManager;
using VuMeterControl;

internal static class DisplayControlBrushChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pump(int milliseconds = 60)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start(); Dispatcher.PushFrame(frame);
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
    private static IEnumerable<Drawing> Drawings(Drawing drawing)
    {
        yield return drawing;
        if (drawing is DrawingGroup group)
            foreach (var child in group.Children)
                foreach (var nested in Drawings(child)) yield return nested;
    }
    private static IEnumerable<Drawing> Rendered(DependencyObject visual) =>
        Descendants(visual).OfType<Visual>().SelectMany(v => Drawings(VisualTreeHelper.GetDrawing(v)));
    private static bool UsesBrush(Drawing d, Brush brush) => d switch
    {
        GeometryDrawing g => ReferenceEquals(g.Brush, brush) || ReferenceEquals(g.Pen?.Brush, brush),
        GlyphRunDrawing text => ReferenceEquals(text.ForegroundBrush, brush),
        _ => false
    };

    public static void Run()
    {
        var vars = new VariableHandler();
        var gradient = new LinearGradientBrush(Colors.Red, Colors.Blue, 0) { Opacity = 0.6 }; gradient.Freeze();
        var radial = new RadialGradientBrush(Colors.Green, Colors.Yellow); radial.Freeze();
        vars.Set("Paint", gradient); vars.Set("OtherPaint", radial);
        var analog = new AnalogVuMeterViewModel(vars);
        var bar = new LedBarViewModel(vars);
        var vu = new VuMeterViewModel(vars);
        var leds = new LedsViewModel(vars);
        var text = new FormattedTextViewModel(vars);
        var segments = new SevenSegmentViewModel(vars);
        var joystick = new JoystickViewModel(vars) { ShowScale = true };
        var scope = new ScopeViewModel(vars);
        var xy = new XYScopeViewModel(vars);
        var scopeChannel = scope.AddChannel(); var xyChannel = xy.AddChannel();
        var models = new BaseControlViewModel[] { analog, bar, vu, leds, text, segments, joystick, scope, xy };
        foreach (var model in models) model.OnDocumentItemReattached();
        analog.Channels[0].Color.PropertyName = "Paint"; bar.Channels[0].Color.PropertyName = "Paint";
        vu.Channels[0].Color.PropertyName = "Paint"; vu.Channels[0].Signal.Text = "0.5"; vu.Channels[0].ShowPeak.Text = "False";
        bar.Channels[0].Signal.Text = "0.5";
        leds.Channels[0].Color.PropertyName = "Paint"; leds.Channels[0].States[0].Color.PropertyName = "OtherPaint";
        text.Channels[0].Color.PropertyName = "Paint"; segments.Channels[0].Color.PropertyName = "Paint";
        joystick.Bindings[nameof(joystick.KnobColor)].PropertyName = "Paint";
        joystick.Bindings[nameof(joystick.ScaleColor)].PropertyName = "OtherPaint";
        scopeChannel.ColorProperty = "Paint"; xyChannel.ColorProperty = "Paint"; xyChannel.ShowTrail = true;
        var analogView = new AnalogVuMeter { Model = analog, Width = 200, Height = 200 };
        var barView = new LedBar { Model = bar, Width = 200, Height = 200 };
        var vuView = new VuMeter { Model = vu, Width = 200, Height = 200 };
        var ledsView = new LedsPanel { DataContext = leds, Width = 200, Height = 150 };
        var textView = new FormattedTextPanel { DataContext = text, Width = 200, Height = 80 };
        var segmentView = new SevenSegmentPanel { DataContext = segments, Width = 200, Height = 80 };
        var joystickView = new JoystickDocumentView { DataContext = joystick };
        var scopeView = new ScopeDocumentView { DataContext = scope };
        var xyView = new XYScope { Model = xy, Width = 200, Height = 200 };
        var root = new StackPanel();
        foreach (var view in new FrameworkElement[] { analogView, barView, vuView, ledsView, textView, segmentView, joystickView, scopeView, xyView }) root.Children.Add(view);
        var window = new Window { Content = new ScrollViewer { Content = root }, Width = 1000, Height = 2200, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump(120);
            var analogDrawing = Drawings(VisualTreeHelper.GetDrawing((Visual)analogView.Content)).ToArray();
            Check(analogDrawing.OfType<GeometryDrawing>().Any(d => ReferenceEquals(d.Pen?.Brush, gradient)) && analogDrawing.OfType<GeometryDrawing>().Any(d => ReferenceEquals(d.Brush, gradient) && d.Geometry is EllipseGeometry), "analog meter renders scale, needle and hub brush");
            foreach (var view in new FrameworkElement[] { barView, vuView })
            {
                var drawings = Rendered(view).ToArray();
                Check(drawings.Any(d => UsesBrush(d, gradient)), "meter renders gradient");
                Check(drawings.OfType<DrawingGroup>().Any(g => Math.Abs(g.Opacity - 0.2) < 0.001 && Drawings(g).Any(d => UsesBrush(d, gradient))), "unlit segments dim the supplied brush");
            }
            var led = Descendants(ledsView).OfType<Ellipse>().Single();
            Check(ReferenceEquals(led.Fill, radial), "LED state renders radial brush");
            leds.Channels[0].State.Text = "1"; Pump();
            Check(led.Fill is RadialGradientBrush && !ReferenceEquals(led.Fill, radial), "direct LED state retains its shaded lens");
            leds.Channels[0].State.Text = "0"; Pump();
            Check(ReferenceEquals(led.Fill, radial), "LED state switches back to brush");
            Check(ReferenceEquals(Descendants(ledsView).OfType<TextBlock>().Single().Foreground, gradient), "LED label renders gradient");
            Check(ReferenceEquals(Descendants(textView).OfType<TextBlock>().Single().Foreground, gradient), "formatted text renders gradient");
            var digits = Descendants(segmentView).OfType<SevenSegmentDisplay>().Single();
            Check(ReferenceEquals(digits.Color, gradient) && Drawings(VisualTreeHelper.GetDrawing(digits)).OfType<GeometryDrawing>().Any(d => ReferenceEquals(d.Brush, gradient)), "seven-segment draws gradient digits");
            Check(Drawings(VisualTreeHelper.GetDrawing(digits)).OfType<DrawingGroup>().Any(g => Math.Abs(g.Opacity - 0.09) < 0.001 && Drawings(g).Any(d => UsesBrush(d, gradient))), "unlit digits retain gradient at reduced opacity");
            var pad = Descendants(joystickView).OfType<Joystick>().Single();
            Check(ReferenceEquals(pad.KnobBrush, gradient) && ReferenceEquals(pad.ScaleBrush, radial), "joystick binds both brushes");
            Check(Rendered(pad).Any(d => UsesBrush(d, gradient)) && Rendered(pad).Any(d => UsesBrush(d, radial)), "joystick draws knob and scale brushes");
            Check(ReferenceEquals(scope.Traces[0].Brush, gradient) && Rendered(scopeView).OfType<GeometryDrawing>().Any(d => ReferenceEquals(d.Pen?.Brush, gradient)), "scope renders trace with brush");
            Check(Rendered(scopeView).OfType<GlyphRunDrawing>().Any(d => ReferenceEquals(d.ForegroundBrush, gradient)), "scope renders legend with brush");
            Check(ReferenceEquals(xyChannel.EffectiveBrush, gradient) && Rendered(xyView).OfType<GeometryDrawing>().Any(d => ReferenceEquals(d.Brush, gradient) && d.Geometry is EllipseGeometry), "XY scope renders point brush");
            Check(Rendered(xyView).OfType<DrawingGroup>().Any(g => g.Opacity < 1 && Drawings(g).Any(d => UsesBrush(d, gradient))), "XY trail fades without replacing brush opacity");
            vu.Channels[0].UseGradient.Text = "True"; Pump();
            var vuDrawing = Drawings(VisualTreeHelper.GetDrawing((Visual)vuView.Content)).ToArray();
            var vuSegments = vuDrawing.OfType<GeometryDrawing>().Where(g => g.Geometry is RectangleGeometry).ToArray();
            Check(vuSegments.Length == vu.EffectiveSegments && vuSegments.All(g => g.Brush is SolidColorBrush), "configured VU gradient overrides channel brush for every segment");
            Check(vuDrawing.OfType<GlyphRunDrawing>().Any(d => ReferenceEquals(d.ForegroundBrush, gradient)), "VU label retains channel brush with LED gradient enabled");
            Task.Run(() => vars.Set("Paint", radial)).GetAwaiter().GetResult(); Pump(120);
            Check(ReferenceEquals(analog.Channels[0].Color.EffectivePaint, radial) && ReferenceEquals(bar.Channels[0].Color.EffectivePaint, radial) && ReferenceEquals(vu.Channels[0].Color.EffectivePaint, radial) && ReferenceEquals(leds.Channels[0].Color.EffectivePaint, radial) && ReferenceEquals(text.Channels[0].Color.EffectivePaint, radial) && ReferenceEquals(segments.Channels[0].Color.EffectivePaint, radial) && ReferenceEquals(pad.KnobBrush, radial) && ReferenceEquals(scope.Traces[0].Brush, radial) && ReferenceEquals(xyChannel.EffectiveBrush, radial), "worker updates repaint all controls");
            vars.Set("Paint", System.Drawing.Color.Coral); Pump(120);
            Check(analog.Channels[0].Color.EffectivePaint is string && bar.Channels[0].Color.EffectivePaint is string && pad.KnobBrush is null && pad.KnobColor == Colors.Coral && scope.Traces[0].Brush is null && scope.Traces[0].Color == Colors.Coral && xyChannel.EffectiveBrush is null && xyChannel.EffectiveColor == Colors.Coral, "color variables retain legacy behavior");
            vars.Remove("Paint"); Pump(120);
            Check(analog.Channels[0].Color.Status.Length > 0 && bar.Channels[0].Color.Status.Length > 0 && vu.Channels[0].Color.Status.Length > 0 && leds.Channels[0].Color.Status.Length > 0 && text.Channels[0].Color.Status.Length > 0 && segments.Channels[0].Color.Status.Length > 0 && joystick.Bindings[nameof(joystick.KnobColor)].Status.Length > 0 && scopeChannel.Status.Length > 0 && xyChannel.Status.Length > 0, "missing sources report fallback");
            var foreign = Task.Run(() => new LinearGradientBrush(Colors.Black, Colors.White, 0)).GetAwaiter().GetResult();
            vars.Set("Paint", foreign); Pump(120);
            Check(analog.Channels[0].Color.Status.Length > 0 && bar.Channels[0].Color.Status.Length > 0 && joystick.Bindings[nameof(joystick.KnobColor)].Status.Length > 0 && scopeChannel.Status.Length > 0 && xyChannel.Status.Length > 0, "foreign mutable brushes fall back safely");
            var mutable = new SolidColorBrush(Colors.Black) { Opacity = 0.4 };
            vars.Set("Paint", mutable); Pump(120);
            Check(analog.Channels[0].Color.EffectivePaint is SolidColorBrush snapshot && snapshot.IsFrozen && !ReferenceEquals(snapshot, mutable) && snapshot.Opacity == 0.4 && xyChannel.EffectiveBrush?.IsFrozen == true, "mutable brushes are frozen snapshots");
            vars.Set("Paint", gradient); Pump(120);
            var details = new (UserControl View, int Count)[]
            {
                (new AnalogVuMeterDetails { DataContext = analog }, 1), (new LedBarDetails { DataContext = bar }, 1),
                (new VuMeterDetails { DataContext = vu }, 1), (new LedsDetails { DataContext = leds }, 2),
                (new FormattedTextDetails { DataContext = text }, 1), (new SevenSegmentDetails { DataContext = segments }, 1),
                (new JoystickDetails { DataContext = joystick }, 2), (new ScopeDetails { DataContext = scope }, 1),
                (new XYScopeDetails { DataContext = xy }, 1)
            };
            var detailsWindow = new Window { Width = 600, Height = 800, ShowInTaskbar = false };
            detailsWindow.Show();
            try
            {
                foreach (var (view, count) in details)
                {
                    detailsWindow.Content = view; Pump();
                    var selectors = Descendants(view).OfType<PropertyValueSelector>().Where(s => s.Kind == VariabeleValueKind.ColorOrBrush && (s.PropertyName == "Paint" || s.PropertyName == "OtherPaint")).ToArray();
                    Check(selectors.Length == count && selectors.All(s => s.IsValid && ((ComboBox)s.FindName("SourceSelector")).Items.Cast<object>().Any(o => o.ToString()!.Contains(s.PropertyName!))), $"{view.GetType().Name} lists brush sources");
                }
            }
            finally { detailsWindow.Close(); }
            var restored = new BaseControlViewModel[] { new AnalogVuMeterViewModel(vars), new LedBarViewModel(vars), new VuMeterViewModel(vars), new LedsViewModel(vars), new FormattedTextViewModel(vars), new SevenSegmentViewModel(vars), new JoystickViewModel(vars), new ScopeViewModel(vars), new XYScopeViewModel(vars) };
            for (int i = 0; i < models.Length; i++)
            {
                var saved = models[i].SaveDocumentData(); restored[i].LoadDocumentData(saved);
                Check(restored[i].SaveDocumentData().GetRawText() == saved.GetRawText(), $"{models[i].Kind} brush binding survives save/load");
                Check(((BaseControlViewModel)models[i].Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), $"{models[i].Kind} brush binding survives copy");
            }
        }
        finally { foreach (var model in models) model.OnDocumentItemDetached(); window.Close(); }
    }
}
