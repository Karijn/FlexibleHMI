using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using FlexibleHMI.Interfaces;
using Inputs.UI;
using Inputs.UI.Potmeter;
using Inputs.UI.Slider;
using PropertyManager;

internal static class NumericReturnChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Pump(int milliseconds)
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

    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        foreach (var dial in new[] { true, false }) CheckControl(dial);
    }

    private static void CheckControl(bool isDial)
    {
        var variables = new VariableHandler();
        variables.Set("value", 0d);
        var typeName = isDial ? "Inputs.UI.Potmeter.PotentiometerViewModel" : "Inputs.UI.Slider.SliderViewModel";
        var type = typeof(PotentiometerControl).Assembly.GetType(typeName, true)!;
        var model = (TreeItemNode)Activator.CreateInstance(type, variables)!;
        var lifecycle = (IDocumentItemDetached)model;
        lifecycle.OnDocumentItemReattached();
        void Set(string name, object value) => type.GetProperty(name)!.SetValue(model, value);
        object Get(string name) => type.GetProperty(name)!.GetValue(model)!;
        Set("PropertyName", "value");
        Set("Maximum", 4d);
        FrameworkElement view = isDial ? new PotentiometerView() : new SliderView();
        FrameworkElement details = isDial ? new PotentiometerDetails() : new SliderDetails();
        view.DataContext = model;
        details.DataContext = model;
        var panel = new StackPanel();
        panel.Children.Add(view);
        panel.Children.Add(details);
        var window = new Window { Content = panel, Width = 600, Height = 800, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump(50);
            var control = isDial ? (FrameworkElement)Descendants(view).OfType<PotentiometerControl>().Single() : Descendants(view).OfType<System.Windows.Controls.Slider>().Single();
            Check(!(bool)Get("ShowScale") && !(bool)Get("EffectiveShowScale"), "scale is hidden by default");
            var scaleCheckbox = Descendants(details).OfType<CheckBox>().Single(item => Equals(item.Content, "Show scale"));
            var stepsEditor = Descendants(details).OfType<TextBox>().Single(item => item.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "ScaleSteps");
            stepsEditor.Text = "51";
            stepsEditor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Validation.GetHasError(stepsEditor) && (int)Get("ScaleSteps") == 10, "invalid step count rejected");
            stepsEditor.Text = "4";
            stepsEditor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            scaleCheckbox.IsChecked = true;
            Pump(50);
            FrameworkElement scaleVisual = isDial ? control : Descendants(view).OfType<SliderScale>().Single();
            var lineCount = VisualTreeHelper.GetDrawing(scaleVisual).Children.OfType<GeometryDrawing>().Count(item => item.Geometry is LineGeometry);
            Check(lineCount == (isDial ? 6 : 5), "scale draws exactly steps plus one ticks");
            Set("ScaleSteps", 50);
            Pump(50);
            lineCount = VisualTreeHelper.GetDrawing(scaleVisual).Children.OfType<GeometryDrawing>().Count(item => item.Geometry is LineGeometry);
            Check(lineCount == (isDial ? 52 : 51), "maximum step count draws 51 ticks");
            Set("ScaleSteps", 4);
            var savedScale = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == savedScale.GetRawText(), "scale settings survive copy");
            variables.Set("showTicks", true);
            variables.Set("tickCount", 7);
            Set("ShowScaleProperty", "showTicks");
            Set("ScaleStepsProperty", "tickCount");
            Pump(50);
            Check((bool)Get("EffectiveShowScale") && (int)Get("EffectiveScaleSteps") == 7, "scale parameters update live");
            Check(((IPropertyUsageProvider)model).GetPropertyReferences().Count(item => item.PropertyName is "showTicks" or "tickCount") == 2, "scale property usage tracked");
            var boundScale = ((ITreeItemDocumentData)model).SaveDocumentData();
            Set("ShowScaleProperty", ""); Set("ScaleStepsProperty", "");
            ((ITreeItemDocumentData)model).LoadDocumentData(boundScale);
            Check((string)Get("ShowScaleProperty") == "showTicks" && (string)Get("ScaleStepsProperty") == "tickCount" && (int)Get("EffectiveScaleSteps") == 7, "bound scale sources restore");
            variables.Set("showTicks", false);
            variables.Set("tickCount", 2.5d);
            Pump(50);
            Check(!(bool)Get("EffectiveShowScale") && !control.IsEnabled && ((string)Get("Status")).Contains("Scale steps"), "invalid live step parameter reported");
            variables.Set("tickCount", 3d);
            Pump(50);
            Check(control.IsEnabled && (int)Get("EffectiveScaleSteps") == 3, "corrected scale source restores control");
            variables.Remove("showTicks");
            Pump(50);
            Check(!control.IsEnabled && ((string)Get("Status")).Contains("visibility"), "missing visibility source reports error");
            variables.Set("showTicks", true);
            Pump(50);
            Check(control.IsEnabled && (bool)Get("EffectiveShowScale"), "restored Boolean source restores scale");
            if (!isDial)
            {
                Set("IsVertical", true);
                Pump(50);
                Check(((SliderScale)scaleVisual).Orientation == Orientation.Vertical && VisualTreeHelper.GetDrawing(scaleVisual).Children.OfType<GeometryDrawing>().Count(item => item.Geometry is LineGeometry) == 4, "vertical slider renders bound scale steps");
                Set("IsVertical", false);
            }
            ((ITreeItemDocumentData)model).LoadDocumentData(savedScale);
            Pump(50);
            Check((bool)Get("EffectiveShowScale") && (int)Get("EffectiveScaleSteps") == 4, "saved fixed scale settings restore");
            var oldScale = JsonNode.Parse(savedScale.GetRawText())!.AsObject();
            foreach (var name in new[] { "ShowScale", "ScaleSteps", "YScaleSteps", "ShowScaleProperty", "ScaleStepsProperty", "YScaleStepsProperty" }) oldScale.Remove(name);
            using var oldScaleDocument = JsonDocument.Parse(oldScale.ToJsonString());
            ((ITreeItemDocumentData)model).LoadDocumentData(oldScaleDocument.RootElement);
            Pump(50);
            Check(!(bool)Get("EffectiveShowScale") && (int)Get("EffectiveScaleSteps") == 10, "old documents default to hidden scale");
            if (isDial)
            {
                var dial = (PotentiometerControl)control;
                Check(dial.MinimumAngle == -135 && dial.MaximumAngle == 135, "default dial angles preserved");
                var minEditor = Descendants(details).OfType<TextBox>().Single(item => item.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "MinimumAngle");
                var maxEditor = Descendants(details).OfType<TextBox>().Single(item => item.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "MaximumAngle");
                int dirty = 0;
                ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
                minEditor.Text = "-45";
                minEditor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
                maxEditor.Text = "90";
                maxEditor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
                Pump(50);
                Check(dial.MinimumAngle == -45 && dial.MaximumAngle == 90 && dirty == 2, "angle editors update dial and document");
                maxEditor.Text = "-45";
                maxEditor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
                Check(Validation.GetHasError(maxEditor) && dial.MaximumAngle == 90, "equal angles rejected");
                maxEditor.Text = "181";
                maxEditor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
                Check(Validation.GetHasError(maxEditor) && dial.MaximumAngle == 90, "out of range angle rejected");
                maxEditor.Text = "90";
                maxEditor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
                var update = typeof(PotentiometerControl).GetMethod("Update", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
                void PointAt(double angle)
                {
                    var radians = angle * Math.PI / 180;
                    update.Invoke(dial, new object[] { new Point(dial.ActualWidth / 2 + 40 * Math.Sin(radians), dial.ActualHeight / 2 - 40 * Math.Cos(radians)) });
                }
                PointAt(-45);
                Check(variables.TryGet<double>("value", out var angleValue) && Math.Abs(angleValue) < 1e-10, "minimum angle maps to minimum value");
                PointAt(22.5);
                Check(variables.TryGet<double>("value", out angleValue) && Math.Abs(angleValue - 2) < 1e-10, "angle midpoint maps to value midpoint");
                PointAt(90);
                Check(variables.TryGet<double>("value", out angleValue) && Math.Abs(angleValue - 4) < 1e-10, "maximum angle maps to maximum value");
                Pump(50);
                var line = VisualTreeHelper.GetDrawing(dial).Children.OfType<GeometryDrawing>().Select(item => item.Geometry).OfType<LineGeometry>().Single();
                Check(Math.Abs(line.EndPoint.Y - dial.ActualHeight / 2) < 1e-8 && line.EndPoint.X > dial.ActualWidth / 2, "maximum angle renders rightward");
                PointAt(-170);
                Check(variables.TryGet<double>("value", out angleValue) && angleValue == 4, "outside arc clamps to nearest endpoint across bottom seam");
                var anglesSaved = ((ITreeItemDocumentData)model).SaveDocumentData();
                Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == anglesSaved.GetRawText(), "angles survive copy");
                var legacyAngles = JsonNode.Parse(anglesSaved.GetRawText())!.AsObject();
                legacyAngles.Remove("MinimumAngle"); legacyAngles.Remove("MaximumAngle");
                using var legacyAnglesDocument = JsonDocument.Parse(legacyAngles.ToJsonString());
                ((ITreeItemDocumentData)model).LoadDocumentData(legacyAnglesDocument.RootElement);
                Check(dial.MinimumAngle == -135 && dial.MaximumAngle == 135, "old documents restore default angles");
                ((ITreeItemDocumentData)model).LoadDocumentData(anglesSaved);
                Check(dial.MinimumAngle == -45 && dial.MaximumAngle == 90, "saved angles restore live");
            }
            if (!isDial)
            {
                var slider = (System.Windows.Controls.Slider)control;
                var vertical = Descendants(details).OfType<CheckBox>().Single(item => Equals(item.Content, "Vertical slider"));
                Check(slider.Orientation == Orientation.Horizontal && slider.ActualWidth == 240 && !(bool)Get("IsVertical"), "slider defaults to horizontal");
                int dirty = 0;
                ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
                vertical.IsChecked = true;
                Pump(50);
                Check(slider.Orientation == Orientation.Vertical && slider.ActualHeight == 240 && slider.ActualWidth < slider.ActualHeight && dirty == 1, "vertical setting updates layout and marks document dirty");
                var verticalSaved = ((ITreeItemDocumentData)model).SaveDocumentData();
                Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == verticalSaved.GetRawText(), "vertical orientation survives copying");
                var legacy = JsonNode.Parse(verticalSaved.GetRawText())!.AsObject();
                legacy.Remove("SliderVertical");
                using var legacyDocument = JsonDocument.Parse(legacy.ToJsonString());
                ((ITreeItemDocumentData)model).LoadDocumentData(legacyDocument.RootElement);
                Pump(50);
                Check(!(bool)Get("IsVertical") && slider.Orientation == Orientation.Horizontal && slider.ActualWidth == 240, "old documents restore horizontal layout");
                ((ITreeItemDocumentData)model).LoadDocumentData(verticalSaved);
                Pump(50);
                Check(slider.Orientation == Orientation.Vertical && slider.ActualHeight == 240 && vertical.IsChecked == true, "loading restores vertical layout");
            }
            var thumb = isDial ? null : Descendants(control).OfType<Thumb>().Single();
            var valueProperty = isDial ? PotentiometerControl.ValueProperty : RangeBase.ValueProperty;
            void StartDrag()
            {
                if (isDial) Check(control.CaptureMouse(), "dial captures mouse");
                else thumb!.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            }
            void EndDrag()
            {
                if (isDial) control.ReleaseMouseCapture();
                else thumb!.RaiseEvent(new DragCompletedEventArgs(0, 0, false) { RoutedEvent = Thumb.DragCompletedEvent });
            }
            Check(!(bool)Get("ReturnToCenter") && (double)Get("ReturnSpeed") == 1, "default is hold");
            StartDrag();
            control.SetCurrentValue(valueProperty, 4d);
            EndDrag();
            Pump(100);
            Check(variables.TryGet<double>("value", out var current) && current == 4, "disabled return holds value");
            var checkbox = Descendants(details).OfType<CheckBox>().Single(item => Equals(item.Content, "Return to center after dragging"));
            checkbox.IsChecked = true;
            var editor = Descendants(details).OfType<TextBox>().Single(item => item.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "ReturnSpeed");
            editor.Text = "0";
            editor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Validation.GetHasError(editor) && (double)Get("ReturnSpeed") == 1, "invalid speed rejected");
            editor.Text = "4";
            editor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(!Validation.GetHasError(editor) && ReturnToCenterBehavior.GetIsEnabled(control) && ReturnToCenterBehavior.GetSpeed(control) == 4, "settings bind to control");
            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "settings copy");
            var old = JsonNode.Parse(saved.GetRawText())!.AsObject();
            old.Remove("ReturnToCenter"); old.Remove("ReturnSpeed");
            using var oldDocument = JsonDocument.Parse(old.ToJsonString());
            ((ITreeItemDocumentData)model).LoadDocumentData(oldDocument.RootElement);
            Check(!(bool)Get("ReturnToCenter") && (double)Get("ReturnSpeed") == 1, "old settings load with defaults");
            ((ITreeItemDocumentData)model).LoadDocumentData(saved);
            Check(ReturnToCenterBehavior.GetIsEnabled(control) && ReturnToCenterBehavior.GetSpeed(control) == 4, "settings restored live");
            StartDrag();
            control.SetCurrentValue(valueProperty, 4d);
            EndDrag();
            Pump(200);
            Check(variables.TryGet<double>("value", out current) && current > 2.5 && current < 3.8, "return progresses at configured speed");
            Pump(500);
            Check(variables.TryGet<double>("value", out current) && current == 2, "return reaches midpoint");
            var centerEditor = Descendants(details).OfType<TextBox>().Single(item => item.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "Center");
            centerEditor.Text = "not a number";
            centerEditor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Validation.GetHasError(centerEditor) && Get("Center") == null, "invalid center text is reported");
            centerEditor.Text = "1";
            centerEditor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Pump(50);
            Check((double)Get("EffectiveCenter") == 1 && ReturnToCenterBehavior.GetCenter(control) == 1, "fixed center editor updates target");
            if (!isDial) Check(((System.Windows.Controls.Slider)control).Ticks.Contains(1), "slider neutral tick follows center");
            var fixedSaved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == fixedSaved.GetRawText(), "fixed center survives copy");
            StartDrag();
            control.SetCurrentValue(valueProperty, 4d);
            EndDrag();
            Pump(850);
            Check(variables.TryGet<double>("value", out current) && current == 1, "return reaches configured fixed center");
            variables.Set("neutral", 3d);
            Set("CenterProperty", "neutral");
            Pump(50);
            Check((double)Get("EffectiveCenter") == 3 && ((IPropertyUsageProvider)model).GetPropertyReferences().Any(reference => reference.PropertyName == "neutral"), "bound center and property usage tracked");
            var boundSaved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Set("CenterProperty", "");
            ((ITreeItemDocumentData)model).LoadDocumentData(boundSaved);
            Check((string)Get("CenterProperty") == "neutral" && (double)Get("EffectiveCenter") == 3, "bound center source persists and restores");
            var oldCenter = JsonNode.Parse(boundSaved.GetRawText())!.AsObject();
            oldCenter.Remove("Center"); oldCenter.Remove("YCenter"); oldCenter.Remove("CenterProperty"); oldCenter.Remove("YCenterProperty");
            using var oldCenterDocument = JsonDocument.Parse(oldCenter.ToJsonString());
            ((ITreeItemDocumentData)model).LoadDocumentData(oldCenterDocument.RootElement);
            Check(Get("Center") == null && (string)Get("CenterProperty") == "" && (double)Get("EffectiveCenter") == 2, "legacy documents default to midpoint");
            ((ITreeItemDocumentData)model).LoadDocumentData(boundSaved);
            variables.Set("neutral", 1.5d);
            Pump(50);
            Check(ReturnToCenterBehavior.GetCenter(control) == 1.5, "center property updates live");
            StartDrag(); control.SetCurrentValue(valueProperty, 4d); EndDrag();
            Pump(200);
            variables.Set("neutral", 1d);
            Pump(800);
            Check(variables.TryGet<double>("value", out current) && current == 1, "return follows a center property changed during motion");
            variables.Set("neutral", 9d);
            Pump(50);
            Check(!control.IsEnabled && ((string)Get("Status")).Contains("Center"), "out-of-range center disables control and reports error");
            variables.Remove("neutral");
            Pump(50);
            Check(!control.IsEnabled && ((string)Get("Status")).Contains("property"), "missing center property reports error");
            variables.Set("neutral", 2d);
            Pump(50);
            Check(control.IsEnabled, "valid center property re-enables control");
            Set("CenterProperty", "");
            centerEditor.Text = "";
            centerEditor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Pump(50);
            Check(Get("Center") == null && (double)Get("EffectiveCenter") == 2, "blank center restores dynamic midpoint");
            variables.Set("value", 4);
            StartDrag();
            control.SetCurrentValue(valueProperty, 4d);
            EndDrag();
            Pump(650);
            Check(variables.TryGet<int>("value", out var integer) && integer == 2, "integer binding reaches midpoint");
            variables.Set("value", 4d);
            StartDrag();
            control.SetCurrentValue(valueProperty, 4d);
            EndDrag();
            Pump(100);
            control.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(control)!, Environment.TickCount, Key.Left)
            {
                RoutedEvent = Keyboard.PreviewKeyDownEvent
            });
            var keyboardStopped = (double)control.GetValue(valueProperty);
            Pump(100);
            Check((double)control.GetValue(valueProperty) == keyboardStopped, "keyboard interrupts return without starting another");
            StartDrag();
            control.SetCurrentValue(valueProperty, 4d);
            EndDrag();
            Pump(100);
            Set("ReturnToCenter", false);
            var stopped = (double)control.GetValue(valueProperty);
            Pump(100);
            Check((double)control.GetValue(valueProperty) == stopped, "disabling cancels return");
            Set("ReturnToCenter", true);
            StartDrag();
            control.SetCurrentValue(valueProperty, 4d);
            EndDrag();
            Pump(80);
            window.Content = null;
            Pump(50);
            stopped = (double)control.GetValue(valueProperty);
            Pump(120);
            Check((double)control.GetValue(valueProperty) == stopped, "unloading stops return");
        }
        finally
        {
            lifecycle.OnDocumentItemDetached();
            window.Close();
        }
    }
}
