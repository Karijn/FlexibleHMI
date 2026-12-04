using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using ButtonsControl;
using Controls.UI;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using PropertyManager;
using PropertyManager.Interfaces;

internal static class ButtonsControlChecks
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static void Click(Button button) { ((IInvokeProvider)new ButtonAutomationPeer(button)).Invoke(); Pump(); }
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
        var registrator = new ButtonsRegistrator(); registrator.RegisterAddIn(services);
        using var provider = services.BuildServiceProvider(); registrator.InitializeAddIn(provider, new DataTemplateManager(resources));
        var model = (ButtonsViewModel)provider.GetRequiredKeyedService<TreeItemOption>("buttons-control").Create();
        Check(model.Width == 240 && model.Height == 240 && model.Channels.Count == 1, "tree registration and square defaults");
        Check(((DataTemplate)resources[new DataTemplateKey(typeof(ButtonsViewModel))]).LoadContent() is ButtonsDocumentView, "document template registration");
        Check(provider.GetServices<ViewTemplateRegistration>().Single(t => t.ViewModelType == typeof(ButtonsViewModel) && t.View == ViewKind.DetailsView).Template.LoadContent() is ButtonsDetails, "details registration");
        model.Width = 320; Check(model.Height == 240, "independent dimensions");
        model.AddChannelCommand.Execute(null); var a = model.Channels[0]; var b = model.Channels[1];
        a.StateCount.Text = "3"; a.States[0].Color.Text = "Red"; a.States[1].Color.Text = "Blue"; a.States[2].Color.Text = "Green";
        b.Name.Text = "Second"; b.Color.Text = "Orange";
        variables.Set("state", 0); variables.Set("label", "First"); variables.Set("led", System.Drawing.Color.Purple); variables.Set("show", true);
        a.State.PropertyName = "state"; a.Name.PropertyName = "label"; a.States[1].Color.PropertyName = "led"; a.ShowLed.PropertyName = "show";
        model.OnDocumentItemReattached();
        var view = new ButtonsDocumentView { DataContext = model }; var details = new ButtonsDetails { DataContext = model };
        var panel = new StackPanel(); panel.Children.Add(view); panel.Children.Add(details);
        var window = new Window { Content = panel, Width = 900, Height = 800, ShowInTaskbar = false }; window.Show(); Pump();
        try
        {
            var buttons = Descendants(view).OfType<Button>().ToArray();
            var buttonsPanel = Descendants(view).OfType<ButtonsPanel>().Single();
            Check(buttonsPanel.Resources["Brush"] is Controls.Converters.ColorBrushConverter && buttonsPanel.Resources["LensBrush"] is Controls.Converters.LedLensBrushConverter && typeof(Controls.Converters.ColorBrushConverter).Assembly.GetName().Name == "Controls", "button converters resolve from Controls assembly");
            Check(buttons.Length == 2 && buttons[0].IsVisible && buttons[1].IsVisible, "two visible channel buttons");
            var face = (Border)buttons[1].Template.FindName("Face", buttons[1]);
            Check(face.Background is SolidColorBrush initialFace && initialFace.Color == Colors.Orange && buttons[1].Foreground == Brushes.Black, "configured light color and readable text are rendered");
            b.Color.Text = "#FF101010"; Pump();
            Check(face.Background is SolidColorBrush darkFace && darkFace.Color == Color.FromRgb(16, 16, 16) && buttons[1].Foreground == Brushes.White, "dark button color updates face and contrast");
            b.Color.Text = "Orange"; Pump();
            buttons[1].IsEnabled = false; Pump();
            Check(buttons[1].Opacity < 1 && face.Opacity < 1, "disabled button has a distinct appearance");
            buttons[1].IsEnabled = true; Pump();
            Check(buttons[1].Opacity == 1 && face.Opacity == 1, "button appearance recovers when enabled");
            CheckLedSize(model, variables, view, details, buttons);
            CheckPositionsAndFont(model, a, variables, buttons);
            Check(Descendants(details).OfType<PropertyValueSelector>().Any(s => s.PropertyName == "led" && ReferenceEquals(s.Variables, variables)), "state color selector uses property manager");
            Click(buttons[0]);
            Check(variables.TryGet<int>("state", out var state) && state == 1 && a.EffectiveState == 1 && b.EffectiveState == 0, "click writes channel state only");
            var led = Descendants(buttons[0]).OfType<Ellipse>().Single();
            Check(led.Fill is RadialGradientBrush brush && brush.GradientStops[1].Color == Colors.Purple && brush.GradientStops[0].Color.R > Colors.Purple.R && brush.IsFrozen, "state color renders shaded lens");
            variables.Set("led", System.Drawing.Color.FromArgb(128, 40, 100, 200)); Pump();
            Check(led.Fill is RadialGradientBrush alpha && alpha.GradientStops.All(stop => stop.Color.A == 128) && alpha.GradientStops[1].Color == Color.FromArgb(128, 40, 100, 200), "lens preserves live state color and alpha");
            variables.Set("led", System.Drawing.Color.Yellow); variables.Set("label", "Updated"); variables.Set("show", false); Pump();
            Check(a.Name.Effective == "Updated" && a.LedColor == "#FFFFFF00" && !a.LedVisible && led.Visibility == Visibility.Collapsed, "live properties update display");
            variables.Set("state", 2d); Click(buttons[0]);
            Check(variables.TryGet<double>("state", out var doubleState) && doubleState == 0d, "double state writes retain type and wrap");
            variables.Set("state", 1.5d); Click(buttons[0]);
            Check(a.WriteStatus.Length > 0 && variables.TryGet<double>("state", out doubleState) && doubleState == 1.5d, "invalid bound state refuses writes");
            variables.Set("state", 5); Pump(); Check(a.StateRangeStatus.Length > 0, "out-of-range state reported");
            variables.Set("device", new StructValue("Device", new Dictionary<string, object?> { ["state"] = 0, ["other"] = 42 }));
            a.State.PropertyName = "device.state"; Click(buttons[0]);
            Check(PropertyBinding.TryGet<int>(variables, "device.state", out var nested) && nested == 1 && PropertyBinding.TryGet<int>(variables, "device.other", out var other) && other == 42, "click writes nested struct state without changing siblings");
            Check(model.GetPropertyReferences().Any(reference => reference.PropertyName == "device.state"), "nested state reference is reported");
            a.State.PropertyName = "missing"; Click(buttons[0]); Check(a.WriteStatus.Length > 0 && !variables.GetVariableNames().Contains("missing"), "missing source is not created");
            variables.Set("flag", false); Pump();
            var stateSelector = Descendants(details).OfType<PropertyValueSelector>().Single(s => s.PropertyName == "missing");
            var source = (ComboBox)stateSelector.FindName("SourceSelector");
            string[] options = source.Items.Cast<object>().Select(item => (string)item.GetType().GetProperty("DisplayName")!.GetValue(item)!).ToArray();
            Check(options.Contains("Property: state") && options.Contains("Property: device.state") && options.Contains("Property: flag") && !options.Contains("Property: label"), "state selector offers numeric and Boolean properties only");
            var flagOption = source.Items.Cast<object>().Single(item => (string)item.GetType().GetProperty("DisplayName")!.GetValue(item)! == "Property: flag");
            source.SelectedItem = flagOption; Pump();
            Check(a.State.PropertyName == "flag" && stateSelector.IsValid && a.EffectiveState == 0, "Boolean property selectable as button state");
            Click(buttons[0]); Check(variables.TryGet<bool>("flag", out var flag) && flag && a.EffectiveState == 1, "button toggles Boolean false to true");
            Click(buttons[0]); Check(variables.TryGet<bool>("flag", out flag) && !flag && a.EffectiveState == 0, "three-state Boolean button toggles back without writing state two");
            variables.Set("device", new StructValue("Device", new Dictionary<string, object?> { ["state"] = true, ["other"] = 42 }));
            a.State.PropertyName = "device.state"; Pump(); Check(a.EffectiveState == 1, "nested Boolean drives button state");
            Click(buttons[0]); Check(PropertyBinding.TryGet<bool>(variables, "device.state", out var nestedBool) && !nestedBool && PropertyBinding.TryGet<int>(variables, "device.other", out other) && other == 42, "button toggles nested Boolean without changing sibling");
            var booleanSaved = model.SaveDocumentData(); var booleanRestored = new ButtonsViewModel(variables); booleanRestored.LoadDocumentData(booleanSaved);
            Check(booleanRestored.Channels[0].State.PropertyName == "device.state" && booleanRestored.Channels[0].EffectiveState == 0 && ((ButtonsViewModel)model.Copy()).Channels[0].State.PropertyName == "device.state", "Boolean state binding persists and copies");
            a.StateCount.Text = "1"; Click(buttons[0]); Check(a.WriteStatus.Length > 0 && PropertyBinding.TryGet<bool>(variables, "device.state", out nestedBool) && !nestedBool, "one-state Boolean button refuses toggle");
            a.StateCount.Text = "3"; a.State.PropertyName = ""; a.State.Text = "0"; a.PressCommand.Execute(null); Check(a.EffectiveState == 1, "direct state cycles");
            a.StateCount.Text = "2"; model.RemoveChannelCommand.Execute(null);
            var saved = model.SaveDocumentData(); var restored = new ButtonsViewModel(variables); restored.LoadDocumentData(saved);
            Check(restored.Channels.Count == 2 && restored.Channels[1].Name.Effective == "Second" && restored.Channels[0].States.Count == 3 && restored.Channels[0].States[2].Color.Effective == "Green", "inactive channels and states survive save");
            Check(((ButtonsViewModel)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "copy preserves settings");
            variables.Set("count", 1); model.ChannelCount.PropertyName = "count"; variables.Set("count", 2); Pump(); Check(b.IsActive, "property count updates channels");
            model.OnDocumentItemDetached(); variables.Set("count", 1); Check(model.EffectiveChannelCount == 2, "detached updates ignored");
            model.OnDocumentItemReattached(); Check(model.EffectiveChannelCount == 1, "reattach refreshes bindings");
        }
        finally { model.OnDocumentItemDetached(); window.Close(); }
    }

    private static void CheckPositionsAndFont(ButtonsViewModel model, ButtonChannel channel, VariableHandler variables, Button[] buttons)
    {
        var led = Descendants(buttons[0]).OfType<System.Windows.Shapes.Ellipse>().Single(); var viewbox = (Viewbox)led.Parent;
        var label = Descendants(buttons[0]).OfType<TextBlock>().First(t => t.Text.Length > 0);
        Check(viewbox.HorizontalAlignment == HorizontalAlignment.Right && viewbox.VerticalAlignment == VerticalAlignment.Center && label.HorizontalAlignment == HorizontalAlignment.Left, "default LED middle right and text middle left");
        foreach (var (name, h, v) in new[] { ("TopLeft", HorizontalAlignment.Left, VerticalAlignment.Top), ("TopCenter", HorizontalAlignment.Center, VerticalAlignment.Top), ("TopRight", HorizontalAlignment.Right, VerticalAlignment.Top), ("MiddleLeft", HorizontalAlignment.Left, VerticalAlignment.Center), ("MiddleCenter", HorizontalAlignment.Center, VerticalAlignment.Center), ("MiddleRight", HorizontalAlignment.Right, VerticalAlignment.Center), ("BottomLeft", HorizontalAlignment.Left, VerticalAlignment.Bottom), ("BottomCenter", HorizontalAlignment.Center, VerticalAlignment.Bottom), ("BottomRight", HorizontalAlignment.Right, VerticalAlignment.Bottom) })
        {
            model.LedPosition.Text = name; channel.TextPosition.Text = name; Pump();
            Check(viewbox.HorizontalAlignment == h && viewbox.VerticalAlignment == v && label.HorizontalAlignment == h && label.VerticalAlignment == v, $"LED and text position {name}");
        }
        variables.Set("ledpos", "TopLeft"); variables.Set("textpos", "bottomright"); variables.Set("font", "Consolas"); variables.Set("fsize", 20d);
        model.LedPosition.PropertyName = "ledpos"; channel.TextPosition.PropertyName = "textpos"; channel.FontFamily.PropertyName = "font"; channel.FontSize.PropertyName = "fsize"; Pump();
        Check(viewbox.HorizontalAlignment == HorizontalAlignment.Left && label.VerticalAlignment == VerticalAlignment.Bottom && label.FontFamily.Source == "Consolas" && label.FontSize == 20, "bound positions, font and size apply");
        variables.Set("fsize", 24d); Pump(); Check(label.FontSize == 24, "live font size");
        variables.Set("ledpos", "Nowhere"); Pump(); Check(model.LedPosition.Status.Length > 0, "invalid position reports status");
        var refs = model.GetPropertyReferences().Select(r => r.PropertyName).ToList();
        Check(new[] { "ledpos", "textpos", "font", "fsize" }.All(refs.Contains), "new property references reported");
        var saved = model.SaveDocumentData(); var restored = new ButtonsViewModel(variables); restored.LoadDocumentData(saved);
        Check(restored.LedPosition.PropertyName == "ledpos" && restored.Channels[0].FontSize.PropertyName == "fsize" && ((ButtonsViewModel)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "new settings persist and copy");
        model.LedPosition.PropertyName = ""; channel.TextPosition.PropertyName = ""; channel.FontFamily.PropertyName = ""; channel.FontSize.PropertyName = "";
        model.LedPosition.Text = "MiddleRight"; channel.TextPosition.Text = "MiddleLeft"; Pump();
        Check(label.TextAlignment == TextAlignment.Left, "default text alignment");
        model.TextAlignment.Text = "Center"; Pump(); Check(label.TextAlignment == TextAlignment.Center, "direct text alignment");
        variables.Set("talign", "right"); model.TextAlignment.PropertyName = "talign"; Pump(); Check(label.TextAlignment == TextAlignment.Right, "bound text alignment");
        Check(model.GetPropertyReferences().Any(r => r.PropertyName == "talign"), "alignment reference reported");
        var alignSaved = model.SaveDocumentData(); var alignRestored = new ButtonsViewModel(variables); alignRestored.LoadDocumentData(alignSaved);
        Check(alignRestored.TextAlignment.PropertyName == "talign" && ((ButtonsViewModel)model.Copy()).SaveDocumentData().GetRawText() == alignSaved.GetRawText(), "alignment persists and copies");
        model.TextAlignment.PropertyName = ""; model.TextAlignment.Text = "Left"; Pump();
        CheckHorizontalReference(model, channel, variables, label, viewbox);
    }

    private static void CheckHorizontalReference(ButtonsViewModel model, ButtonChannel channel, VariableHandler variables, TextBlock label, Viewbox ledBox)
    {
        var cell = (Grid)label.Parent;
        Rect Bounds(FrameworkElement e) => e.TransformToAncestor(cell).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight));
        model.LedPosition.Text = "MiddleLeft"; channel.TextPosition.Text = "MiddleLeft"; Pump();
        Check(Bounds(ledBox).Left < 4.5 && Bounds(label).Left < 4.5, "control reference puts LED and text at the left edge");
        model.TextReference.Text = "LED"; Pump();
        Check(Bounds(ledBox).Left < 4.5 && Bounds(label).Left >= Bounds(ledBox).Right - .1, "text follows a left LED");
        model.LedPosition.Text = "MiddleRight"; Pump();
        Check(Math.Abs(Bounds(ledBox).Right - cell.ActualWidth) < 4.5 && Bounds(label).Right <= Bounds(ledBox).Left + .1, "text follows a right LED");
        model.TextReference.Text = "Control"; model.LedReference.Text = "Text"; channel.TextPosition.Text = "MiddleRight"; model.LedPosition.Text = "MiddleLeft"; Pump();
        Check(Math.Abs(Bounds(label).Right - cell.ActualWidth) < 4.5 && Bounds(ledBox).Right <= Bounds(label).Left + .1, "LED follows a right text");
        channel.TextPosition.Text = "MiddleLeft"; Pump();
        Check(Bounds(label).Left < 4.5 && Bounds(ledBox).Left >= Bounds(label).Right - .1, "LED follows a left text");
        model.TextReference.Text = "LED"; Pump();
        Check(model.HorizontalReferenceStatus.Length > 0 && Bounds(ledBox).Left < 4.5 && Bounds(label).Left < 4.5, "circular reference reports status and uses control width");
        model.LedReference.Text = "Control"; model.TextReference.Text = "Control"; model.LedPosition.Text = "MiddleCenter"; channel.TextPosition.Text = "MiddleCenter"; Pump();
        double narrow = Bounds(ledBox).Width;
        model.LedStretch.Text = "True"; model.TextStretch.Text = "True"; Pump();
        Check(Bounds(ledBox).Width > narrow * 1.5 && Bounds(ledBox).Width > cell.ActualWidth - 9 && Bounds(label).Width > cell.ActualWidth - 9, "stretch fills the control width");
        model.TextReference.Text = "LED"; model.LedPosition.Text = "MiddleLeft"; Pump();
        Check(Bounds(label).Left >= Bounds(ledBox).Right - .1 && Bounds(label).Right <= cell.ActualWidth + .1, "stretched text fills the space beside the LED");
        variables.Set("lref", "text"); variables.Set("tref", "led"); variables.Set("lstr", false); variables.Set("tstr", false);
        model.LedReference.PropertyName = "lref"; model.TextReference.PropertyName = "tref"; model.LedStretch.PropertyName = "lstr"; model.TextStretch.PropertyName = "tstr"; Pump();
        Check(model.LedReference.Effective == "Text" && model.TextStretch.Effective == "False" && model.HorizontalReferenceStatus.Length > 0, "bound references and stretch apply");
        variables.Set("lref", "nowhere"); Pump(); Check(model.LedReference.Status.Length > 0, "invalid reference reports status");
        Check(new[] { "lref", "tref", "lstr", "tstr" }.All(n => model.GetPropertyReferences().Any(r => r.PropertyName == n)), "horizontal references reported");
        var saved = model.SaveDocumentData(); var restored = new ButtonsViewModel(variables); restored.LoadDocumentData(saved);
        Check(restored.LedReference.PropertyName == "lref" && restored.TextStretch.PropertyName == "tstr" && ((ButtonsViewModel)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "horizontal settings persist and copy");
        foreach (var s in new[] { model.LedReference, model.TextReference, model.LedStretch, model.TextStretch }) s.PropertyName = "";
        model.LedReference.Text = "Control"; model.TextReference.Text = "Control"; model.LedStretch.Text = "False"; model.TextStretch.Text = "False";
        model.LedPosition.Text = "MiddleRight"; channel.TextPosition.Text = "MiddleLeft"; Pump();
    }

    private static void CheckLedSize(ButtonsViewModel model, VariableHandler variables, ButtonsDocumentView view, ButtonsDetails details, Button[] buttons)
    {
        var leds = buttons.Select(button => Descendants(button).OfType<Ellipse>().Single()).ToArray();
        double Size(Ellipse led) => led.TransformToAncestor(view).TransformBounds(new Rect(0, 0, led.ActualWidth, led.ActualHeight)).Width;
        void CheckSize(double size, string message) { Pump(); Check(leds.All(led => Math.Abs(Size(led) - size) < .1), message); }
        CheckSize(14, "default LED diameter on every channel");
        model.LedSize.Text = "24"; CheckSize(24, "direct diameter affects all LEDs");
        model.LedSize.Text = "500"; Pump();
        Check(leds.All(led => Size(led) > 0 && Size(led) < 120), "oversized LEDs fit button height");
        Check(buttons.All(button => Descendants(button).OfType<TextBlock>().Any(label => (label.Text == "First" || label.Text == "Second") && label.ActualWidth > 0)), "oversized LEDs leave room for labels");
        model.LedSize.Text = "0"; Check(model.LedSize.Status.Length > 0 && model.EffectiveLedSize == 500, "invalid direct size retains last valid value");
        model.LedSize.Text = "24"; CheckSize(24, "valid size clears direct error");
        var savedDirect = model.SaveDocumentData(); var old = JsonNode.Parse(savedDirect.GetRawText())!.AsObject(); old.Remove("LedSize");
        var restored = new ButtonsViewModel(variables); restored.LedSize.Text = "30"; restored.LoadDocumentData(JsonSerializer.SerializeToElement(old));
        Check(restored.EffectiveLedSize == 14 && restored.LedSize.PropertyName == "", "old document restores default LED size");
        variables.Set("size", 32); Pump();
        var selector = Descendants(details).OfType<PropertyValueSelector>().Single(s => s.LiteralValue == model.LedSize.Text && s.Kind == PropertyValueKind.Number && ReferenceEquals(s.Variables, variables));
        var source = (ComboBox)selector.FindName("SourceSelector");
        source.SelectedItem = source.Items.Cast<object>().Single(item => (string)item.GetType().GetProperty("DisplayName")!.GetValue(item)! == "Property: size");
        CheckSize(32, "integer size property selected");
        Check(model.GetPropertyReferences().Any(reference => reference.PropertyName == "size"), "size property reference reported");
        int dirty = 0; model.DocumentDataChanged += Changed;
        void Changed(object? sender, EventArgs e) => dirty++;
        Task.Run(() => variables.Set("size", 40.5)).GetAwaiter().GetResult();
        CheckSize(40.5, "live double size applies to all LEDs"); Check(dirty == 0, "live size changes do not mark document dirty");
        variables.Set("size", double.NaN); CheckSize(24, "invalid property uses fallback"); Check(model.LedSize.Status.Length > 0, "invalid size reports status");
        variables.Set("dimensions", new StructValue("Dimensions", new Dictionary<string, object?> { ["diameter"] = 28d }));
        model.LedSize.PropertyName = "dimensions.diameter"; CheckSize(28, "nested size property");
        var saved = model.SaveDocumentData(); restored.LoadDocumentData(saved);
        Check(restored.LedSize.PropertyName == "dimensions.diameter" && restored.EffectiveLedSize == 28 && restored.LedSize.Text == "24" && ((ButtonsViewModel)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "size and property binding persist and copy");
        model.OnDocumentItemDetached(); PropertyBinding.TrySet(variables, "dimensions.diameter", 30d);
        Check(model.EffectiveLedSize == 28, "detached size ignores property changes"); model.OnDocumentItemReattached(); CheckSize(30, "reattach refreshes size");
        model.DocumentDataChanged -= Changed;
        model.LedSize.PropertyName = ""; model.LedSize.Text = "14"; Pump();
    }
}
