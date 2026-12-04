using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Controls.UI;
using FlexibleHMI.Interfaces;
using LedsControl;
using Microsoft.Extensions.DependencyInjection;
using PropertyManager;
using PropertyManager.Interfaces;

internal static class LedsControlChecks
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static bool HasLensColor(Ellipse led, Color color) => led.Fill is RadialGradientBrush brush && brush.GradientStops.Count == 3 && brush.GradientStops[1].Color == color;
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
        var variables = new VariableHandler();
        var resources = new ResourceDictionary { ["DefaultDetailsTemplate"] = new DataTemplate() };
        var services = new ServiceCollection(); services.AddSingleton<IVariableHandler>(variables); services.AddSingleton(resources);
        var registrator = new LedsRegistrator(); registrator.RegisterAddIn(services);
        using var provider = services.BuildServiceProvider(); registrator.InitializeAddIn(provider, new DataTemplateManager(resources));
        var model = (LedsViewModel)provider.GetRequiredKeyedService<TreeItemOption>("leds-control").Create();
        Check(model.Kind == "leds-control" && model.Width == 240 && model.Height == 240 && model.Channels.Count == 1, "tree registration and square defaults");
        Check(((DataTemplate)resources[new DataTemplateKey(typeof(LedsViewModel))]).LoadContent() is LedsDocumentView, "document template registration");
        Check(provider.GetServices<ViewTemplateRegistration>().Single(t => t.ViewModelType == typeof(LedsViewModel) && t.View == ViewKind.DetailsView).Template.LoadContent() is LedsDetails, "details registration");
        model.Width = 320; Check(model.Height == 240, "independent dimensions");
        model.AddChannelCommand.Execute(null); var a = model.Channels[0]; var b = model.Channels[1];
        model.RemoveChannelCommand.Execute(null); Check(!b.IsActive && model.Channels.Count == 2, "remove retains channel configuration");
        model.AddChannelCommand.Execute(null); Check(b.IsActive, "add restores channel");
        a.StateCount.Text = "3"; a.States[0].Color.Text = "Red"; a.States[1].Color.Text = "Blue"; a.States[2].Color.Text = "Green";
        b.Name.Text = "Second"; b.Color.Text = "Orange"; b.State.Text = "1";
        variables.Set("count", 2); variables.Set("states", 3); variables.Set("label", "First"); variables.Set("labelColor", System.Drawing.Color.Blue);
        variables.Set("device", new StructValue("Device", new Dictionary<string, object?> { ["state"] = 0, ["color"] = System.Drawing.Color.Purple }));
        model.ChannelCount.PropertyName = "count"; a.StateCount.PropertyName = "states"; a.State.PropertyName = "device.state";
        a.Name.PropertyName = "label"; a.Color.PropertyName = "labelColor"; a.States[1].Color.PropertyName = "device.color";
        model.OnDocumentItemReattached();
        var view = new LedsDocumentView { DataContext = model }; var details = new LedsDetails { DataContext = model };
        var panel = new StackPanel(); panel.Children.Add(view); panel.Children.Add(details);
        var window = new Window { Content = panel, Width = 900, Height = 800, ShowInTaskbar = false }; window.Show(); Pump();
        try
        {
            var leds = Descendants(view).OfType<Ellipse>().ToArray();
            var control = Descendants(view).OfType<Leds>().Single();
            var ledsPanel = Descendants(view).OfType<LedsPanel>().Single();
            Check(ledsPanel.Resources["Brush"] is Controls.Converters.ColorBrushConverter && ledsPanel.Resources["LensBrush"] is Controls.Converters.LedLensBrushConverter && typeof(Controls.Converters.LedLensBrushConverter).Assembly.GetName().Name == "Controls", "LED converters resolve from Controls assembly");
            Check(control.ActualWidth == 320 && control.ActualHeight == 240, "document honors non-square dimensions");
            Check(leds.Length == 2 && leds.All(x => x.IsVisible && x.ActualWidth > 0) && !Descendants(view).OfType<Button>().Any(), "two visible display-only indicators");
            Check(HasLensColor(leds[0], Colors.Red) && HasLensColor(leds[1], Colors.LimeGreen), "independent state colors in shaded lenses");
            var lens = (RadialGradientBrush)leds[0].Fill;
            Check(lens.GradientStops[0].Color.G > 0 && lens.GradientStops[2].Color.R < 255 && lens.IsFrozen, "lens has a light highlight and dark edge");
            a.States[0].Color.Text = "#804080C0"; Pump();
            lens = (RadialGradientBrush)leds[0].Fill;
            Check(lens.GradientStops.All(stop => stop.Color.A == 128) && lens.GradientStops[1].Color == Color.FromArgb(128, 64, 128, 192), "lens preserves configured alpha and color");
            a.States[0].Color.Text = "Black"; Pump();
            lens = (RadialGradientBrush)leds[0].Fill;
            Check(lens.GradientStops[2].Color.R > 0 && HasLensColor(leds[0], Colors.Black), "black lens has visible edge and retains state color");
            a.States[0].Color.Text = "Red"; Pump();
            var selectors = Descendants(details).OfType<PropertyValueSelector>().ToArray();
            Check(new[] { "count", "states", "label", "labelColor", "device.state", "device.color" }.All(name => selectors.Any(s => s.PropertyName == name && ReferenceEquals(s.Variables, variables))), "all selectors use property manager");
            Check(new[] { "count", "states", "label", "labelColor", "device.state", "device.color" }.All(name => model.GetPropertyReferences().Any(r => r.PropertyName == name)), "property references include each source");
            CheckLayout(model, variables, view, details, leds);
            CheckLedSize(model, variables, view, details, leds);
            int dirty = 0; model.DocumentDataChanged += (_, _) => dirty++;
            Check(PropertyBinding.TrySet(variables, "device.state", 1), "nested property update"); Pump();
            Check(a.EffectiveState == 1 && b.EffectiveState == 1 && HasLensColor(leds[0], Colors.Purple), "state property updates correct LED");
            Check(PropertyBinding.TrySet(variables, "device.color", System.Drawing.Color.Yellow), "nested color update");
            Task.Run(() => { variables.Set("label", "Updated"); variables.Set("labelColor", System.Drawing.Color.Green); }).GetAwaiter().GetResult(); Pump();
            Check(a.LedColor == "#FFFFFF00" && HasLensColor(leds[0], Colors.Yellow) && a.Name.Effective == "Updated" && a.Color.Effective == "#FF008000" && dirty == 0, "background property updates marshal without marking document dirty");
            variables.Set("device", new StructValue("Device", new Dictionary<string, object?> { ["state"] = 1.5d, ["color"] = System.Drawing.Color.Yellow })); Pump();
            Check(a.State.Status.Length > 0 && a.EffectiveState == 0, "invalid bound state warns and uses fallback");
            Check(PropertyBinding.TrySet(variables, "device.state", 5d), "out-of-range state update"); Pump();
            Check(a.StateRangeStatus.Length > 0 && a.EffectiveState == 2, "out-of-range state reports clamp");
            variables.Set("flag", false); Pump();
            var stateSelector = Descendants(details).OfType<PropertyValueSelector>().Single(s => s.PropertyName == "device.state");
            var source = (ComboBox)stateSelector.FindName("SourceSelector");
            var flagOption = source.Items.Cast<object>().Single(item => (string)item.GetType().GetProperty("DisplayName")!.GetValue(item)! == "Property: flag");
            source.SelectedItem = flagOption; Pump();
            Check(a.State.PropertyName == "flag" && stateSelector.IsValid && a.EffectiveState == 0 && HasLensColor(leds[0], Colors.Red), "Boolean property selectable and false shows state zero");
            variables.Set("flag", true); Pump(); Check(a.EffectiveState == 1 && HasLensColor(leds[0], Colors.Yellow), "true shows state one color");
            variables.Set("device", new StructValue("Device", new Dictionary<string, object?> { ["state"] = true, ["color"] = System.Drawing.Color.Yellow })); Pump();
            var nestedOption = source.Items.Cast<object>().Single(item => (string)item.GetType().GetProperty("DisplayName")!.GetValue(item)! == "Property: device.state");
            source.SelectedItem = nestedOption; Pump(); Check(a.EffectiveState == 1 && stateSelector.IsValid, "nested Boolean state selectable");
            var booleanSaved = model.SaveDocumentData(); var booleanRestored = new LedsViewModel(variables); booleanRestored.LoadDocumentData(booleanSaved);
            Check(booleanRestored.Channels[0].State.PropertyName == "device.state" && booleanRestored.Channels[0].EffectiveState == 1 && ((LedsViewModel)model.Copy()).Channels[0].State.PropertyName == "device.state", "Boolean LED binding persists and copies");
            variables.Set("states", 1); Pump(); Check(a.EffectiveState == 0 && a.StateRangeStatus.Length > 0, "true on single-state LED reports range warning");
            variables.Set("states", 0); variables.Set("count", 0); Pump();
            Check(a.StateCount.Status.Length > 0 && model.ChannelCount.Status.Length > 0 && a.States.Count == 3 && model.EffectiveChannelCount == 2, "invalid counts use retained direct fallbacks");
            variables.Set("states", 2); variables.Set("count", 1); Pump();
            Check(!b.IsActive && !a.States[2].IsActive && !leds[1].IsVisible, "inactive channels and states are hidden");
            var saved = model.SaveDocumentData(); var restored = new LedsViewModel(variables); restored.LoadDocumentData(saved);
            Check(restored.Channels.Count == 2 && restored.Channels[1].Name.Effective == "Second" && restored.Channels[0].States.Count == 3 && restored.Channels[0].States[2].Color.Effective == "Green", "inactive configuration persists");
            Check(((LedsViewModel)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "copy preserves settings");
            variables.Set("count", 2); variables.Set("states", 3); Pump(); Check(b.IsActive && a.States[2].IsActive, "inactive settings restored when counts increase");
            model.OnDocumentItemDetached(); variables.Set("count", 1); Check(model.EffectiveChannelCount == 2, "detached updates ignored");
            model.OnDocumentItemReattached(); Check(model.EffectiveChannelCount == 1, "reattach refreshes bindings");
        }
        finally { model.OnDocumentItemDetached(); window.Close(); }
    }

    private static void CheckLayout(LedsViewModel model, VariableHandler variables, LedsDocumentView view, LedsDetails details, Ellipse[] leds)
    {
        var label = Descendants(view).OfType<TextBlock>().Single(t => t.Text == "First");
        void Geometry(string orientation, string placement)
        {
            Pump();
            var led = leds[0].TransformToAncestor(view).TransformBounds(new Rect(0, 0, leds[0].ActualWidth, leds[0].ActualHeight));
            var next = leds[1].TransformToAncestor(view).TransformBounds(new Rect(0, 0, leds[1].ActualWidth, leds[1].ActualHeight));
            Check(orientation == "Horizontal" ? next.X > led.X && Math.Abs(next.Y - led.Y) < .1 : next.Y > led.Y && Math.Abs(next.X - led.X) < .1, $"{orientation} LED order");
            var ledGrid = (Grid)leds[0].Parent; var cell = new Rect(0, 0, ledGrid.ActualWidth, ledGrid.ActualHeight);
            var ledRect = leds[0].TransformToAncestor(ledGrid).TransformBounds(new Rect(0, 0, leds[0].ActualWidth, leds[0].ActualHeight));
            var textRect = label.TransformToAncestor(ledGrid).TransformBounds(new Rect(0, 0, label.ActualWidth, label.ActualHeight));
            bool At(Rect r, string position) =>
                (position.EndsWith("Left") ? r.Left < 2.1 : position.EndsWith("Right") ? cell.Right - r.Right < 2.1 : Math.Abs(r.X + r.Width / 2 - cell.Width / 2) < 2.1) &&
                (position.StartsWith("Top") ? r.Top < 2.1 : position.StartsWith("Bottom") ? cell.Bottom - r.Bottom < 2.1 : Math.Abs(r.Y + r.Height / 2 - cell.Height / 2) < 2.1);
            Check(At(ledRect, model.LedPosition.Effective) && At(textRect, placement), $"LED at {model.LedPosition.Effective} and text at {placement}");
        }
        Check(model.Orientation.Effective == "Horizontal" && model.LedPosition.Effective == "TopCenter" && model.TextPosition.Effective == "BottomCenter", "default layout");
        var orientationEditor = Descendants(details).OfType<ComboBox>().Single(c => ReferenceEquals(c.ItemsSource, model.OrientationChoices));
        var placementEditor = Descendants(details).OfType<ComboBox>().Single(c => ReferenceEquals(c.ItemsSource, LedsViewModel.PositionChoices) && ReferenceEquals(((FrameworkElement)c).DataContext, model) && c.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedItemProperty)!.ParentBinding.Path.Path == "TextPosition.Text");
        orientationEditor.SelectedItem = "Vertical"; placementEditor.SelectedItem = "MiddleRight"; Geometry("Vertical", "MiddleRight");
        Check(model.Orientation.Text == "Vertical" && model.TextPosition.Text == "MiddleRight", "direct layout dropdowns update model");
        foreach (var orientation in model.OrientationChoices)
        {
            model.Orientation.Text = orientation;
            foreach (var ledPosition in LedsViewModel.PositionChoices) { model.LedPosition.Text = ledPosition; foreach (var placement in LedsViewModel.PositionChoices) { model.TextPosition.Text = placement; Geometry(orientation, placement); } }
        }
        model.LedPosition.Text = "TopCenter"; model.Orientation.Text = "Vertical"; model.TextPosition.Text = "TopLeft";
        var directSaved = model.SaveDocumentData();
        var directCopy = (LedsViewModel)model.Copy();
        Check(directCopy.Orientation.Effective == "Vertical" && directCopy.TextPosition.Effective == "TopLeft", "direct choices copied");
        var legacy = JsonNode.Parse(directSaved.GetRawText())!.AsObject(); legacy.Remove("Orientation"); legacy.Remove("TextPosition"); legacy.Remove("LedPosition");
        var old = new LedsViewModel(variables); old.Orientation.Text = "Vertical"; old.TextPosition.Text = "TopLeft";
        old.LoadDocumentData(JsonSerializer.SerializeToElement(legacy));
        Check(old.Orientation.Effective == "Horizontal" && old.TextPosition.Effective == "BottomCenter" && old.LedPosition.Effective == "TopCenter", "old document resets layout to original defaults");
        variables.Set("layout", new StructValue("Layout", new Dictionary<string, object?> { ["orientation"] = " vertical ", ["placement"] = "MIDDLERIGHT" }));
        model.Orientation.PropertyName = "layout.orientation"; model.TextPosition.PropertyName = "layout.placement"; Geometry("Vertical", "MiddleRight");
        Check(new[] { "layout.orientation", "layout.placement" }.All(name => model.GetPropertyReferences().Any(r => r.PropertyName == name)), "layout references reported");
        Check(new[] { "layout.orientation", "layout.placement" }.All(name => Descendants(details).OfType<PropertyValueSelector>().Any(s => s.PropertyName == name && ReferenceEquals(s.Variables, variables))), "layout selectors use property manager");
        int dirty = 0; model.DocumentDataChanged += CountDirty;
        void CountDirty(object? sender, EventArgs e) => dirty++;
        Task.Run(() => { PropertyBinding.TrySet(variables, "layout.orientation", "horizontal"); PropertyBinding.TrySet(variables, "layout.placement", "bottomleft"); }).GetAwaiter().GetResult();
        Geometry("Horizontal", "BottomLeft"); Check(dirty == 0, "live layout changes do not mark document dirty");
        PropertyBinding.TrySet(variables, "layout.orientation", "diagonal"); PropertyBinding.TrySet(variables, "layout.placement", "center");
        Geometry("Vertical", "TopLeft"); Check(model.Orientation.Status.Length > 0 && model.TextPosition.Status.Length > 0, "invalid property values use direct fallback and report errors");
        var saved = model.SaveDocumentData(); var restored = new LedsViewModel(variables); restored.LoadDocumentData(saved);
        Check(restored.Orientation.PropertyName == "layout.orientation" && restored.Orientation.Text == "Vertical" && restored.TextPosition.PropertyName == "layout.placement" && restored.TextPosition.Text == "TopLeft", "property sources and fallback choices persist");
        Check(((LedsViewModel)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "property-backed layout copies");
        model.OnDocumentItemDetached(); PropertyBinding.TrySet(variables, "layout.orientation", "Horizontal"); PropertyBinding.TrySet(variables, "layout.placement", "BottomCenter");
        Check(model.Orientation.Effective == "Vertical" && model.TextPosition.Effective == "TopLeft", "detached layout properties do not update");
        model.OnDocumentItemReattached(); Geometry("Horizontal", "BottomCenter");
        Check(model.Orientation.Status.Length == 0 && model.TextPosition.Status.Length == 0, "reattach refreshes and clears errors");
        model.DocumentDataChanged -= CountDirty;
        model.Orientation.PropertyName = ""; model.TextPosition.PropertyName = ""; model.Orientation.Text = "Horizontal"; model.TextPosition.Text = "BottomCenter"; Pump();
        CheckFont(model, variables, label);
        CheckAlignment(model, variables, label);
        CheckHorizontalReference(model, variables, leds, label);
    }

    private static void CheckHorizontalReference(LedsViewModel model, VariableHandler variables, Ellipse[] leds, TextBlock label)
    {
        var cellGrid = (Grid)leds[0].Parent;
        Rect Bounds(FrameworkElement e) => e.TransformToAncestor(cellGrid).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight));
        model.LedPosition.Text = "MiddleLeft"; model.TextPosition.Text = "MiddleLeft"; Pump();
        Check(Bounds(leds[0]).Left < 1 && Bounds(label).Left < 4 && Bounds(label).Left < Bounds(leds[0]).Right, "control reference leaves LED and text independently at the left edge");
        model.TextReference.Text = "LED"; Pump();
        Check(Bounds(leds[0]).Left < 1 && Bounds(label).Left >= Bounds(leds[0]).Right - .1, "text follows a left LED");
        model.LedPosition.Text = "MiddleRight"; Pump();
        Check(Math.Abs(Bounds(leds[0]).Right - cellGrid.ActualWidth) < 1 && Bounds(label).Right <= Bounds(leds[0]).Left + .1, "text follows a right LED");
        model.TextReference.Text = "Control"; model.LedReference.Text = "Text"; model.TextPosition.Text = "MiddleRight"; model.LedPosition.Text = "MiddleLeft"; Pump();
        Check(Math.Abs(Bounds(label).Right - cellGrid.ActualWidth) < 3 && Bounds(leds[0]).Right <= Bounds(label).Left + .1, "LED follows a right text");
        model.TextPosition.Text = "MiddleLeft"; Pump();
        Check(Bounds(label).Left < 4 && Bounds(leds[0]).Left >= Bounds(label).Right - .1, "LED follows a left text");
        model.TextReference.Text = "LED"; Pump();
        Check(model.HorizontalReferenceStatus.Length > 0 && Bounds(leds[0]).Left < 1 && Bounds(label).Left < 4, "circular reference reports status and uses control width");
        model.LedReference.Text = "Control"; model.TextReference.Text = "Control"; model.LedPosition.Text = "MiddleCenter"; model.TextPosition.Text = "MiddleCenter"; Pump();
        double narrowLed = Bounds(leds[0]).Width;
        model.LedStretch.Text = "True"; model.TextStretch.Text = "True"; Pump();
        Check(Bounds(leds[0]).Width > narrowLed * 1.5 && Bounds(leds[0]).Width > cellGrid.ActualWidth - 2 && Bounds(label).Width > cellGrid.ActualWidth - 8, "stretch fills the control width");
        model.TextReference.Text = "LED"; model.LedPosition.Text = "MiddleLeft"; Pump();
        Check(Bounds(label).Left >= Bounds(leds[0]).Right - .1 && Bounds(label).Right <= cellGrid.ActualWidth + .1, "stretched text fills the space beside a stretched LED");
        variables.Set("lref", "text"); variables.Set("tref", "led"); variables.Set("lstr", false); variables.Set("tstr", false);
        model.LedReference.PropertyName = "lref"; model.TextReference.PropertyName = "tref"; model.LedStretch.PropertyName = "lstr"; model.TextStretch.PropertyName = "tstr"; Pump();
        Check(model.LedReference.Effective == "Text" && model.TextStretch.Effective == "False" && model.HorizontalReferenceStatus.Length > 0, "bound references and stretch apply");
        variables.Set("lref", "nowhere"); Pump(); Check(model.LedReference.Status.Length > 0, "invalid reference reports status");
        Check(new[] { "lref", "tref", "lstr", "tstr" }.All(n => model.GetPropertyReferences().Any(r => r.PropertyName == n)), "horizontal references reported");
        var saved = model.SaveDocumentData(); var restored = new LedsViewModel(variables); restored.LoadDocumentData(saved);
        Check(restored.LedReference.PropertyName == "lref" && restored.TextStretch.PropertyName == "tstr" && restored.LedStretch.Text == "True" && ((LedsViewModel)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "horizontal settings persist and copy");
        foreach (var s in new[] { model.LedReference, model.TextReference, model.LedStretch, model.TextStretch }) s.PropertyName = "";
        model.LedReference.Text = "Control"; model.TextReference.Text = "Control"; model.LedStretch.Text = "False"; model.TextStretch.Text = "False";
        model.LedPosition.Text = "TopCenter"; model.TextPosition.Text = "BottomCenter"; Pump();
    }

    private static void CheckAlignment(LedsViewModel model, VariableHandler variables, TextBlock label)
    {
        Check(label.TextAlignment == TextAlignment.Center && model.GroupAlignment.Effective == "MiddleCenter", "default alignments");
        model.TextAlignment.Text = "Right"; Pump(); Check(label.TextAlignment == TextAlignment.Right, "direct text alignment");
        variables.Set("talign", "left"); variables.Set("galign", "TopLeft");
        model.TextAlignment.PropertyName = "talign"; model.GroupAlignment.PropertyName = "galign"; Pump();
        var group = (Viewbox)((Grid)label.Parent).Parent;
        Check(label.TextAlignment == TextAlignment.Left && group.HorizontalAlignment == HorizontalAlignment.Left && group.VerticalAlignment == VerticalAlignment.Top, "bound alignments apply");
        variables.Set("talign", "justify"); Pump(); Check(model.TextAlignment.Status.Length > 0 && label.TextAlignment == TextAlignment.Right, "invalid alignment falls back");
        Check(new[] { "talign", "galign" }.All(n => model.GetPropertyReferences().Any(r => r.PropertyName == n)), "alignment references reported");
        var saved = model.SaveDocumentData(); var restored = new LedsViewModel(variables); restored.LoadDocumentData(saved);
        Check(restored.GroupAlignment.PropertyName == "galign" && restored.TextAlignment.Text == "Right" && ((LedsViewModel)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "alignment persists and copies");
        model.TextAlignment.PropertyName = ""; model.GroupAlignment.PropertyName = ""; model.TextAlignment.Text = "Center"; Pump();
    }

    private static void CheckFont(LedsViewModel model, VariableHandler variables, TextBlock label)
    {
        var channel = model.Channels[0];
        Check(channel.FontFamily.Effective == "Segoe UI" && channel.FontSize.Effective == "12" && label.FontSize == 12, "default font and size");
        variables.Set("font", "Consolas"); variables.Set("fsize", 20d);
        channel.FontFamily.PropertyName = "font"; channel.FontSize.PropertyName = "fsize"; Pump();
        Check(label.FontFamily.Source == "Consolas" && label.FontSize == 20, "bound font and size apply");
        variables.Set("fsize", 0d); Pump(); Check(channel.FontSize.Status.Length > 0 && label.FontSize == 12, "invalid font size falls back");
        Check(new[] { "font", "fsize" }.All(name => model.GetPropertyReferences().Any(r => r.PropertyName == name)), "font references reported");
        var saved = model.SaveDocumentData(); var restored = new LedsViewModel(variables); restored.LoadDocumentData(saved);
        Check(restored.Channels[0].FontFamily.PropertyName == "font" && ((LedsViewModel)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "font settings persist and copy");
        channel.FontFamily.PropertyName = ""; channel.FontSize.PropertyName = ""; Pump();
    }

    private static void CheckLedSize(LedsViewModel model, VariableHandler variables, LedsDocumentView view, LedsDetails details, Ellipse[] leds)
    {
        double Size(Ellipse led) => led.TransformToAncestor(view).TransformBounds(new Rect(0, 0, led.ActualWidth, led.ActualHeight)).Width;
        void CheckSize(double expected, string message)
        {
            Pump(); Check(leds.All(led => Math.Abs(Size(led) - expected) < .1), message);
        }
        CheckSize(48, "default rendered diameter for all LEDs");
        model.LedSize.Text = "24"; CheckSize(24, "direct diameter changes all LEDs");
        model.Orientation.Text = "Vertical"; CheckSize(24, "vertical arrangement uses shared diameter"); model.Orientation.Text = "Horizontal";
        model.LedSize.Text = "300"; Pump();
        Check(leds.All(led => Size(led) > 0 && Size(led) < 156), "oversized LEDs scale down to fit their cells");
        model.LedSize.Text = "0"; Check(model.LedSize.Status.Length > 0 && model.EffectiveLedSize == 300, "invalid direct diameter retains last valid value");
        model.LedSize.Text = "24";
        variables.Set("size", 36); Pump();
        var selector = Descendants(details).OfType<PropertyValueSelector>().Single(s => s.LiteralValue == model.LedSize.Text && s.Kind == PropertyValueKind.Number && ReferenceEquals(s.Variables, variables));
        var source = (ComboBox)selector.FindName("SourceSelector");
        source.SelectedItem = source.Items.Cast<object>().Single(item => (string)item.GetType().GetProperty("DisplayName")!.GetValue(item)! == "Property: size");
        CheckSize(36, "integer size selectable and applied");
        Check(model.GetPropertyReferences().Any(r => r.PropertyName == "size"), "size property reference reported");
        int dirty = 0; model.DocumentDataChanged += Changed;
        void Changed(object? sender, EventArgs e) => dirty++;
        Task.Run(() => variables.Set("size", 42.5)).GetAwaiter().GetResult();
        CheckSize(42.5, "live double size applies to all LEDs"); Check(dirty == 0, "live diameter changes do not dirty document");
        variables.Set("size", double.NaN); CheckSize(24, "invalid bound diameter uses direct fallback");
        Check(model.LedSize.Status.Length > 0, "invalid diameter reported");
        variables.Set("deviceSize", new StructValue("Size", new Dictionary<string, object?> { ["diameter"] = 30d }));
        model.LedSize.PropertyName = "deviceSize.diameter"; CheckSize(30, "struct field size supported");
        var saved = model.SaveDocumentData(); var restored = new LedsViewModel(variables); restored.LoadDocumentData(saved);
        Check(restored.LedSize.PropertyName == "deviceSize.diameter" && restored.EffectiveLedSize == 30 && restored.LedSize.Text == "24", "size source and fallback persist");
        Check(((LedsViewModel)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "size source copies");
        var legacy = JsonNode.Parse(saved.GetRawText())!.AsObject(); legacy.Remove("LedSize"); restored.LoadDocumentData(JsonSerializer.SerializeToElement(legacy));
        Check(restored.EffectiveLedSize == 48 && restored.LedSize.PropertyName == "", "old document uses default diameter");
        model.OnDocumentItemDetached(); PropertyBinding.TrySet(variables, "deviceSize.diameter", 40d);
        Check(model.EffectiveLedSize == 30, "detached diameter ignores changes"); model.OnDocumentItemReattached(); CheckSize(40, "reattach refreshes diameter");
        model.DocumentDataChanged -= Changed;
        model.LedSize.PropertyName = ""; model.LedSize.Text = "48"; Pump();
    }
}
