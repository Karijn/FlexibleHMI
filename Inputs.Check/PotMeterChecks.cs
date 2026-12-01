using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Controls.UI;
using PotmeterControl;

internal static class PotMeterChecks
{
    private sealed class ValueSource : DependencyObject
    {
        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double), typeof(ValueSource), new PropertyMetadata(40d));
        public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    }
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static void Key(PotMeter meter, Key key)
    {
        var source = PresentationSource.FromVisual(meter) ?? throw new Exception("Meter is not connected to a presentation source.");
        meter.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
        Pump();
    }
    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var source = new ValueSource();
        var meter = new PotMeter { Width = 160, Height = 180, Title = "Dial", ShowScale = true, Step = 5, BackgroundColor = Colors.LightBlue };
        BindingOperations.SetBinding(meter, PotMeter.ValueProperty, new Binding(nameof(ValueSource.Value)) { Source = source });
        var window = new Window { Content = meter, Width = 300, Height = 300, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            Check(meter is BaseControl && meter.Template is not null && meter.Content is FrameworkElement, "base template and dial are present");
            var template = meter.Template ?? throw new Exception("Base template is missing.");
            var title = (TextBlock)template.FindName("TitleText", meter);
            var border = (Border)template.FindName("ControlBorder", meter);
            Check(title.Text == "Dial" && ((SolidColorBrush)border.Background).Color == Colors.LightBlue, "base caption and background render");
            var dial = (FrameworkElement)meter.Content;
            Check(dial.ActualWidth > 0 && dial.ActualHeight > 0 && VisualTreeHelper.GetDrawing(dial).Children.Count > 10, "dial and scale render");
            Check(meter.Value == 40, "initial binding updates the control");
            var update = typeof(PotMeter).GetMethod("UpdateFromPoint", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            var center = new Point(dial.ActualWidth / 2, dial.ActualHeight / 2);
            update.Invoke(meter, [new Point(center.X, center.Y - 20)]);
            Pump();
            Check(Math.Abs(meter.Value - 50) < 0.0001 && source.Value == meter.Value, "top of dial maps to midpoint and updates binding");
            update.Invoke(meter, [new Point(center.X - 20, center.Y + 20)]);
            Pump();
            Check(meter.Value == 0 && source.Value == 0, "lower-left maps to minimum");
            update.Invoke(meter, [new Point(center.X + 20, center.Y + 20)]);
            Pump();
            Check(meter.Value == 100 && source.Value == 100, "lower-right maps to maximum");
            update.Invoke(meter, [center]);
            Check(meter.Value == 100, "center does not change the value");
            source.Value = 40;
            Pump();
            Key(meter, System.Windows.Input.Key.Right);
            Check(meter.Value == 45 && source.Value == 45 && BindingOperations.IsDataBound(meter, PotMeter.ValueProperty), "keyboard update preserves the two-way binding");
            Key(meter, System.Windows.Input.Key.End);
            Check(meter.Value == 100 && source.Value == 100, "end selects maximum");
            Key(meter, System.Windows.Input.Key.Home);
            Check(meter.Value == 0 && source.Value == 0, "home selects minimum");
            source.Value = 80;
            Pump();
            Check(meter.Value == 80, "source updates the control");
            meter.Maximum = 50;
            Check(meter.Value == 50, "value is coerced when range contracts");
            meter.Minimum = 60;
            Check(meter.Maximum == 60 && meter.Value == 60, "maximum and value respect a raised minimum");
            meter.Minimum = 0;
            Check(meter.Maximum == 50 && meter.Value == 50, "coerced maximum restores its requested value");
            meter.IsEnabled = false;
            Pump();
            Check(((SolidColorBrush)border.Background).Color == meter.DisabledBackgroundColor, "disabled base background renders");
            Key(meter, System.Windows.Input.Key.Down);
            Check(meter.Value == 50, "disabled meter ignores keyboard input");
            bool rejected = false;
            try { meter.Step = 0; } catch (ArgumentException) { rejected = true; }
            Check(rejected, "nonpositive step is rejected");
        }
        finally { window.Close(); }
    }
}
