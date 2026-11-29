using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using FlexibleHMI.Interfaces;
using Inputs.UI.JoyStick;
using PropertyManager;

internal static class JoystickReturnChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void PumpFor(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    private static void BeginDrag(JoystickControl joystick)
    {
        joystick.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
        {
            RoutedEvent = Mouse.MouseDownEvent,
            Source = joystick
        });
        Check(joystick.IsMouseCaptured, "joystick captures mouse on drag");
    }

    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var variables = new VariableHandler();
        variables.Set("x", 0d);
        variables.Set("y", 0d);
        var type = typeof(JoystickControl).Assembly.GetType("Inputs.UI.JoyStick.JoystickViewModel", true)!;
        var model = (TreeItemNode)Activator.CreateInstance(type, variables)!;
        var lifecycle = (IDocumentItemDetached)model;
        lifecycle.OnDocumentItemReattached();
        void Set(string name, object value) => type.GetProperty(name)!.SetValue(model, value);
        object Get(string name) => type.GetProperty(name)!.GetValue(model)!;
        Set("PropertyName", "x");
        Set("YPropertyName", "y");
        var view = new JoystickView { DataContext = model };
        var details = new JoystickDetails { DataContext = model };
        var panel = new StackPanel();
        panel.Children.Add(view);
        panel.Children.Add(details);
        var window = new Window { Content = panel, Width = 600, Height = 800, ShowInTaskbar = false };
        window.Show();
        try
        {
            PumpFor(50);
            var joystick = Descendants(view).OfType<JoystickControl>().Single();
            Check(!joystick.ReturnToCenter && joystick.ReturnSpeed == 1, "legacy behavior and speed defaults");
            Set("ShowScale", true);
            Set("ScaleSteps", 3);
            Set("YScaleSteps", 5);
            PumpFor(50);
            var scaleLines = VisualTreeHelper.GetDrawing(joystick).Children.OfType<GeometryDrawing>().Count(item => item.Geometry is LineGeometry);
            Check(scaleLines == 2 + 4 + 6, "joystick renders independent exact tick counts");
            var guideSelector = Descendants(details).OfType<ComboBox>().Single(item => item.GetBindingExpression(ComboBox.SelectedValueProperty)?.ParentBinding.Path.Path == "GuideLineMode");
            Check(joystick.GuideLineMode == JoystickGuideLineMode.None, "guides default to never");
            int guideCount() => VisualTreeHelper.GetDrawing(joystick).Children.OfType<GeometryDrawing>()
                .Count(item => item.Geometry is LineGeometry && item.Pen?.DashStyle == DashStyles.Dash);
            var guideDirty = 0;
            ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => guideDirty++;
            guideSelector.SelectedValue = JoystickGuideLineMode.WhileDragging;
            PumpFor(50);
            Check(guideDirty > 0 && guideCount() == 0, "drag-only mode marks document dirty and is hidden at rest");
            BeginDrag(joystick);
            PumpFor(50);
            Check(guideCount() == 2, "drag-only guides appear on capture");
            joystick.SetCurrentValue(JoystickControl.XValueProperty, 0.5d);
            joystick.SetCurrentValue(JoystickControl.YValueProperty, -0.5d);
            PumpFor(50);
            var guides = VisualTreeHelper.GetDrawing(joystick).Children.OfType<GeometryDrawing>()
                .Where(item => item.Geometry is LineGeometry && item.Pen?.DashStyle == DashStyles.Dash)
                .Select(item => (LineGeometry)item.Geometry).ToArray();
            Check(guides.Length == 2 && Math.Abs(guides[0].StartPoint.X - 116) < 1e-8 && Math.Abs(guides[1].StartPoint.Y - 116) < 1e-8, "drag guides follow handle coordinates");
            joystick.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
            {
                RoutedEvent = Mouse.MouseUpEvent,
                Source = joystick
            });
            PumpFor(50);
            Check(!joystick.IsMouseCaptured && guideCount() == 0, "drag guides disappear on mouse release");
            BeginDrag(joystick);
            joystick.ReleaseMouseCapture();
            PumpFor(50);
            Check(guideCount() == 0, "drag guides disappear on capture loss");
            guideSelector.SelectedValue = JoystickGuideLineMode.Always;
            PumpFor(50);
            Check(guideCount() == 2 && joystick.GuideLineMode == JoystickGuideLineMode.Always, "always mode shows both guides at rest");
            var guideSaved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == guideSaved.GetRawText(), "guide mode survives copy");
            var invalidGuide = JsonNode.Parse(guideSaved.GetRawText())!.AsObject();
            invalidGuide["GuideLineMode"] = 42;
            using var invalidGuideDocument = JsonDocument.Parse(invalidGuide.ToJsonString());
            var rejectedGuide = false;
            try { ((ITreeItemDocumentData)model).LoadDocumentData(invalidGuideDocument.RootElement); }
            catch (System.IO.InvalidDataException) { rejectedGuide = true; }
            Check(rejectedGuide && ((ITreeItemDocumentData)model).SaveDocumentData().GetRawText() == guideSaved.GetRawText(), "invalid saved guide mode is rejected without changing settings");
            var rejectedGuideProperty = false;
            try { joystick.GuideLineMode = (JoystickGuideLineMode)42; }
            catch (ArgumentException) { rejectedGuideProperty = true; }
            Check(rejectedGuideProperty && joystick.GuideLineMode == JoystickGuideLineMode.Always, "invalid guide dependency property is rejected");
            var oldGuide = JsonNode.Parse(guideSaved.GetRawText())!.AsObject();
            oldGuide.Remove("GuideLineMode");
            using var oldGuideDocument = JsonDocument.Parse(oldGuide.ToJsonString());
            ((ITreeItemDocumentData)model).LoadDocumentData(oldGuideDocument.RootElement);
            PumpFor(50);
            Check(joystick.GuideLineMode == JoystickGuideLineMode.None && guideCount() == 0, "old documents default to no guides");
            ((ITreeItemDocumentData)model).LoadDocumentData(guideSaved);
            PumpFor(50);
            Check(joystick.GuideLineMode == JoystickGuideLineMode.Always && guideCount() == 2, "guide mode restored live");
            Set("ShowScale", false);
            PumpFor(50);
            Check(guideCount() == 0, "guides hidden when scale is disabled");
            Set("ShowScale", true);
            guideSelector.SelectedValue = JoystickGuideLineMode.None;
            PumpFor(50);
            Check(guideCount() == 0, "never mode hides guides");
            guideSelector.SelectedValue = JoystickGuideLineMode.WhileDragging;
            BeginDrag(joystick);
            variables.Set("y", double.NaN);
            PumpFor(50);
            Check(!joystick.IsEnabled && !joystick.IsMouseCaptured && guideCount() == 0, "disabling during drag hides guides");
            variables.Set("y", 0d);
            PumpFor(50);
            Check(joystick.IsEnabled && guideCount() == 0, "re-enabled joystick is not dragging");
            guideSelector.SelectedValue = JoystickGuideLineMode.None;
            variables.Set("showScale", true);
            variables.Set("xSteps", 2);
            variables.Set("ySteps", 4);
            Set("ShowScaleProperty", "showScale"); Set("ScaleStepsProperty", "xSteps"); Set("YScaleStepsProperty", "ySteps");
            PumpFor(50);
            Check(joystick.ShowScale && joystick.ScaleSteps == 2 && joystick.YScaleSteps == 4, "joystick scale parameters bind independently");
            Check(((IPropertyUsageProvider)model).GetPropertyReferences().Count(item => item.PropertyName is "showScale" or "xSteps" or "ySteps") == 3, "joystick scale parameters tracked");
            variables.Set("ySteps", 51);
            PumpFor(50);
            Check(!joystick.IsEnabled && ((string)Get("Status")).Contains("Y scale steps"), "invalid Y scale source disables control");
            variables.Set("ySteps", 4);
            guideSelector.SelectedValue = JoystickGuideLineMode.Always;
            PumpFor(50);
            Check(guideCount() == 2, "guides appear with live enabled scale");
            variables.Set("showScale", false);
            PumpFor(50);
            Check(joystick.IsEnabled && !joystick.ShowScale && guideCount() == 0, "live scale visibility also hides guides");
            variables.Set("showScale", true);
            PumpFor(50);
            Check(guideCount() == 2, "live scale visibility restores guides");
            guideSelector.SelectedValue = JoystickGuideLineMode.None;
            Set("ShowScaleProperty", ""); Set("ScaleStepsProperty", ""); Set("YScaleStepsProperty", ""); Set("ShowScale", false);
            BeginDrag(joystick);
            joystick.SetCurrentValue(JoystickControl.XValueProperty, 1d);
            joystick.SetCurrentValue(JoystickControl.YValueProperty, -1d);
            joystick.ReleaseMouseCapture();
            PumpFor(120);
            Check(variables.TryGet<double>("x", out var x) && x == 1 && variables.TryGet<double>("y", out var y) && y == -1, "disabled return holds drag position");

            var checkbox = Descendants(details).OfType<CheckBox>().Single(item => Equals(item.Content, "Return to center after dragging"));
            checkbox.IsChecked = true;
            var editor = Descendants(details).OfType<TextBox>().Single(item => item.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "ReturnSpeed");
            editor.Text = "0";
            editor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Validation.GetHasError(editor) && (double)Get("ReturnSpeed") == 1, "invalid speed is rejected");
            editor.Text = "2";
            editor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(!Validation.GetHasError(editor) && (double)Get("ReturnSpeed") == 2 && joystick.ReturnToCenter && joystick.ReturnSpeed == 2, "details configure return");
            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "copy preserves return settings");
            var legacy = JsonNode.Parse(saved.GetRawText())!.AsObject();
            legacy.Remove("ReturnToCenter");
            legacy.Remove("ReturnSpeed");
            using var legacyDocument = JsonDocument.Parse(legacy.ToJsonString());
            ((ITreeItemDocumentData)model).LoadDocumentData(legacyDocument.RootElement);
            Check(!(bool)Get("ReturnToCenter") && (double)Get("ReturnSpeed") == 1, "legacy documents use hold and default speed");
            ((ITreeItemDocumentData)model).LoadDocumentData(saved);
            Check(joystick.ReturnToCenter && joystick.ReturnSpeed == 2, "load restores live settings");

            BeginDrag(joystick);
            joystick.SetCurrentValue(JoystickControl.XValueProperty, 1d);
            joystick.SetCurrentValue(JoystickControl.YValueProperty, -1d);
            joystick.ReleaseMouseCapture();
            PumpFor(200);
            Check(variables.TryGet<double>("x", out x) && x > 0.3 && x < 0.9 && variables.TryGet<double>("y", out y) && y < -0.3 && y > -0.9, "return progresses at configured speed on both axes");
            PumpFor(550);
            Check(variables.TryGet<double>("x", out x) && x == 0 && variables.TryGet<double>("y", out y) && y == 0, "return reaches midpoint");

            Set("Center", 0.5d);
            Set("YCenter", -0.5d);
            PumpFor(50);
            Check(joystick.CenterX == 0.5 && joystick.CenterY == -0.5, "joystick centers bind independently");
            var lines = VisualTreeHelper.GetDrawing(joystick).Children.OfType<GeometryDrawing>().Select(item => item.Geometry).OfType<LineGeometry>().ToArray();
            Check(lines.Length == 2 && Math.Abs(lines[0].StartPoint.X - 116) < 1e-8 && Math.Abs(lines[1].StartPoint.Y - 116) < 1e-8, "joystick crosshair reflects configured centers");
            var centersSaved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == centersSaved.GetRawText(), "joystick centers survive copy");
            BeginDrag(joystick);
            joystick.SetCurrentValue(JoystickControl.XValueProperty, -1d);
            joystick.SetCurrentValue(JoystickControl.YValueProperty, 1d);
            joystick.ReleaseMouseCapture();
            PumpFor(900);
            Check(variables.TryGet<double>("x", out x) && x == 0.5 && variables.TryGet<double>("y", out y) && y == -0.5, "joystick returns to independent centers");
            variables.Set("neutralX", -0.25d);
            variables.Set("neutralY", 0.25d);
            Set("CenterProperty", "neutralX");
            Set("YCenterProperty", "neutralY");
            PumpFor(50);
            Check(joystick.CenterX == -0.25 && joystick.CenterY == 0.25 && ((IPropertyUsageProvider)model).GetPropertyReferences().Count(reference => reference.PropertyName.StartsWith("neutral")) == 2, "joystick center properties resolve and are tracked");
            variables.Set("neutralY", 2d);
            PumpFor(50);
            Check(!joystick.IsEnabled && ((string)Get("Status")).Contains("Y center"), "invalid Y center disables joystick");
            variables.Set("neutralY", -0.75d);
            PumpFor(50);
            Check(joystick.IsEnabled && joystick.CenterY == -0.75, "valid live center restores joystick");
            Set("CenterProperty", ""); Set("YCenterProperty", "");
            type.GetProperty("Center")!.SetValue(model, null);
            type.GetProperty("YCenter")!.SetValue(model, null);

            BeginDrag(joystick);
            joystick.SetCurrentValue(JoystickControl.XValueProperty, 1d);
            joystick.SetCurrentValue(JoystickControl.YValueProperty, -0.5d);
            joystick.ReleaseMouseCapture();
            PumpFor(160);
            Check(variables.TryGet<double>("x", out x) && variables.TryGet<double>("y", out y) &&
                  x > 0.3 && x < 0.9 && Math.Abs(y + x / 2) < 1e-10,
                  "off-axis return follows a straight line at the configured axis speed");
            Set("ReturnSpeed", 1d);
            PumpFor(160);
            Check(variables.TryGet<double>("x", out x) && variables.TryGet<double>("y", out y) &&
                  x > 0 && Math.Abs(y + x / 2) < 1e-10,
                  "changing speed preserves the straight path");
            PumpFor(1000);
            Check(variables.TryGet<double>("x", out x) && x == 0 && variables.TryGet<double>("y", out y) && y == 0,
                  "off-axis return reaches center on both axes");
            Set("ReturnSpeed", 2d);

            variables.Set("x", 1);
            variables.Set("y", -1);
            BeginDrag(joystick);
            joystick.SetCurrentValue(JoystickControl.XValueProperty, 1d);
            joystick.SetCurrentValue(JoystickControl.YValueProperty, -1d);
            joystick.ReleaseMouseCapture();
            PumpFor(750);
            Check(variables.TryGet<int>("x", out var ix) && ix == 0 && variables.TryGet<int>("y", out var iy) && iy == 0, "integer axes reach midpoint despite rounding");

            variables.Set("x", 1d);
            variables.Set("y", -1d);
            BeginDrag(joystick);
            joystick.SetCurrentValue(JoystickControl.XValueProperty, 1d);
            joystick.ReleaseMouseCapture();
            PumpFor(100);
            BeginDrag(joystick);
            joystick.SetCurrentValue(JoystickControl.XValueProperty, 0.8d);
            PumpFor(150);
            Check(joystick.XValue == 0.8, "a new drag interrupts return");
            joystick.ReleaseMouseCapture();
            PumpFor(100);
            Set("ReturnToCenter", false);
            var stopped = joystick.XValue;
            PumpFor(150);
            Check(joystick.XValue == stopped, "disabling return cancels motion");

            Set("Minimum", 0d);
            Set("Maximum", 4d);
            Set("ReturnSpeed", 10d);
            Set("ReturnToCenter", true);
            BeginDrag(joystick);
            joystick.SetCurrentValue(JoystickControl.XValueProperty, 4d);
            joystick.SetCurrentValue(JoystickControl.YValueProperty, 0d);
            joystick.ReleaseMouseCapture();
            PumpFor(400);
            Check(variables.TryGet<double>("x", out x) && x == 2 && variables.TryGet<double>("y", out y) && y == 2, "return targets the range midpoint, not zero");

            BeginDrag(joystick);
            joystick.SetCurrentValue(JoystickControl.XValueProperty, 4d);
            joystick.ReleaseMouseCapture();
            PumpFor(50);
            window.Content = null;
            PumpFor(50);
            stopped = joystick.XValue;
            PumpFor(150);
            Check(joystick.XValue == stopped, "unloading stops return");
            window.Content = panel;
            Set("ReturnToCenter", false);
            Set("ShowScale", true);
            guideSelector.SelectedValue = JoystickGuideLineMode.WhileDragging;
            PumpFor(50);
            BeginDrag(joystick);
            PumpFor(50);
            Check(guideCount() == 2, "guides visible before unloading during drag");
            window.Content = null;
            PumpFor(50);
            window.Content = panel;
            PumpFor(50);
            Check(!joystick.IsMouseCaptured && guideCount() == 0, "unloading during drag resets guides");
        }
        finally
        {
            lifecycle.OnDocumentItemDetached();
            window.Close();
        }
    }
}
