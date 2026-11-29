using Inputs.UI.Potmeter;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace Inputs.UI;

public static class ReturnToCenterBehavior
{
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(ReturnToCenterBehavior), new PropertyMetadata(false, OnIsEnabledChanged));
    public static readonly DependencyProperty SpeedProperty = DependencyProperty.RegisterAttached(
        "Speed", typeof(double), typeof(ReturnToCenterBehavior), new PropertyMetadata(1d),
        value => value is double speed && double.IsFinite(speed) && speed > 0);
    public static readonly DependencyProperty CenterProperty = DependencyProperty.RegisterAttached(
        "Center", typeof(double?), typeof(ReturnToCenterBehavior), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    private static readonly DependencyProperty ControllerProperty = DependencyProperty.RegisterAttached(
        "Controller", typeof(Controller), typeof(ReturnToCenterBehavior));

    public static double? GetCenter(DependencyObject element) => (double?)element.GetValue(CenterProperty);
    public static void SetCenter(DependencyObject element, double? value) => element.SetValue(CenterProperty, value);
    public static bool GetIsEnabled(DependencyObject element) => (bool)element.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(DependencyObject element, bool value) => element.SetValue(IsEnabledProperty, value);
    public static double GetSpeed(DependencyObject element) => (double)element.GetValue(SpeedProperty);
    public static void SetSpeed(DependencyObject element, double value) => element.SetValue(SpeedProperty, value);

    private static void OnIsEnabledChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not PotentiometerControl && element is not System.Windows.Controls.Slider)
            throw new InvalidOperationException("Return to center is supported only on a potentiometer or slider.");
        if ((bool)e.NewValue)
            element.SetValue(ControllerProperty, new Controller((FrameworkElement)element));
        else if (element.GetValue(ControllerProperty) is Controller controller)
        {
            controller.Dispose();
            element.ClearValue(ControllerProperty);
        }
    }

    private sealed class Controller
    {
        private readonly FrameworkElement _control;
        private readonly DispatcherTimer _timer;
        private readonly MouseButtonEventHandler _mouseDown;
        private readonly KeyEventHandler _keyDown;
        private readonly MouseEventHandler _gotCapture;
        private readonly MouseEventHandler _lostCapture;
        private readonly DragStartedEventHandler _dragStarted;
        private readonly DragCompletedEventHandler _dragCompleted;
        private bool _dragging;
        private double _value;
        private long _lastTick;

        public Controller(FrameworkElement control)
        {
            _control = control;
            _timer = new DispatcherTimer(DispatcherPriority.Input, control.Dispatcher) { Interval = TimeSpan.FromMilliseconds(20) };
            _timer.Tick += Tick;
            _mouseDown = (_, _) => Stop();
            _keyDown = (_, e) => { if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End or Key.PageUp or Key.PageDown) Stop(); };
            _gotCapture = (_, e) => { if (ReferenceEquals(e.OriginalSource, _control)) _dragging = true; };
            _lostCapture = (_, e) => { if (ReferenceEquals(e.OriginalSource, _control) && _dragging) { _dragging = false; Start(); } };
            _dragStarted = (_, _) => { Stop(); _dragging = true; };
            _dragCompleted = (_, _) => { if (_dragging) { _dragging = false; Start(); } };
            control.AddHandler(UIElement.PreviewMouseDownEvent, _mouseDown, true);
            control.AddHandler(UIElement.PreviewKeyDownEvent, _keyDown, true);
            if (control is PotentiometerControl)
            {
                control.AddHandler(UIElement.GotMouseCaptureEvent, _gotCapture, true);
                control.AddHandler(UIElement.LostMouseCaptureEvent, _lostCapture, true);
            }
            else
            {
                control.AddHandler(Thumb.DragStartedEvent, _dragStarted, true);
                control.AddHandler(Thumb.DragCompletedEvent, _dragCompleted, true);
            }
            control.Unloaded += OnUnloaded;
            control.IsEnabledChanged += OnControlEnabledChanged;
        }

        private void OnUnloaded(object sender, RoutedEventArgs e) { _dragging = false; Stop(); }
        private void OnControlEnabledChanged(object sender, DependencyPropertyChangedEventArgs e) { if (!_control.IsEnabled) { _dragging = false; Stop(); } }
        private void Stop() => _timer.Stop();

        private void Start()
        {
            if (!_control.IsEnabled || !_control.IsLoaded || !ValidRange()) return;
            _value = Value;
            _lastTick = Stopwatch.GetTimestamp();
            _timer.Start();
        }

        private double Minimum => _control is PotentiometerControl dial ? dial.Minimum : ((System.Windows.Controls.Slider)_control).Minimum;
        private double Maximum => _control is PotentiometerControl dial ? dial.Maximum : ((System.Windows.Controls.Slider)_control).Maximum;
        private double Value => _control is PotentiometerControl dial ? dial.Value : ((System.Windows.Controls.Slider)_control).Value;
        private bool ValidRange() => double.IsFinite(Minimum) && double.IsFinite(Maximum) && Maximum > Minimum && double.IsFinite(Maximum - Minimum);

        private void Tick(object? sender, EventArgs e)
        {
            if (!_control.IsEnabled || !ValidRange()) { Stop(); return; }
            var now = Stopwatch.GetTimestamp();
            var distance = GetSpeed(_control) * ((now - _lastTick) / (double)Stopwatch.Frequency);
            _lastTick = now;
            var center = GetCenter(_control) ?? (Minimum + (Maximum - Minimum) / 2);
            if (!double.IsFinite(center) || center < Minimum || center > Maximum) { Stop(); return; }
            _value = _value < center ? Math.Min(_value + distance, center) : Math.Max(_value - distance, center);
            var property = _control is PotentiometerControl ? PotentiometerControl.ValueProperty : RangeBase.ValueProperty;
            _control.SetCurrentValue(property, _value);
            if (_value == center) Stop();
        }

        public void Dispose()
        {
            Stop();
            _control.RemoveHandler(UIElement.PreviewMouseDownEvent, _mouseDown);
            _control.RemoveHandler(UIElement.PreviewKeyDownEvent, _keyDown);
            _control.RemoveHandler(UIElement.GotMouseCaptureEvent, _gotCapture);
            _control.RemoveHandler(UIElement.LostMouseCaptureEvent, _lostCapture);
            _control.RemoveHandler(Thumb.DragStartedEvent, _dragStarted);
            _control.RemoveHandler(Thumb.DragCompletedEvent, _dragCompleted);
            _control.Unloaded -= OnUnloaded;
            _control.IsEnabledChanged -= OnControlEnabledChanged;
        }
    }
}
