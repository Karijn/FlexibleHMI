using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using Controls.UI;

internal static class BaseControlChecks
{
    private sealed class DerivedControl : BaseControl { }
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static Color ColorOf(Brush brush) => ((SolidColorBrush)brush).Color;

    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var model = new BaseControlViewModel();
        var control = new DerivedControl { DataContext = model, Content = new Button { Content = "Content" } };
        var changes = new List<string?>();
        model.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        foreach (PropertyDescriptor property in TypeDescriptor.GetProperties(model).Cast<PropertyDescriptor>().Where(p => p.ComponentType == typeof(BaseControlViewModel) && p.IsReadOnly == false))
        {
            var dependencyProperty = DependencyPropertyDescriptor.FromName(property.Name, typeof(BaseControl), typeof(BaseControl))
                ?? throw new Exception($"Missing bindable control property {property.Name}");
            BindingOperations.SetBinding(control, dependencyProperty.DependencyProperty, new Binding(property.Name));
        }
        var window = new Window { Content = control, Width = 300, Height = 200, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var border = (Border)control.Template.FindName("ControlBorder", control);
            var title = (TextBlock)control.Template.FindName("TitleText", control);
            var subtitle = (TextBlock)control.Template.FindName("SubTitleText", control);
            Check(title.Visibility == Visibility.Collapsed && subtitle.Visibility == Visibility.Collapsed, "empty captions are hidden");
            Check(control.Content is Button && ColorOf(border.Background) == Colors.Transparent && border.BorderThickness == new Thickness(1), "default content and border");
            Check(double.IsNaN(model.Width) && double.IsNaN(model.Height) && double.IsNaN(control.Width) && double.IsNaN(control.Height) && !control.KeepAspectRatio, "automatic size defaults");
            model.Width = 200; model.Height = 100; model.KeepAspectRatio = true; model.Width = 240; Pump();
            Check(model.Height == 120 && control.Width == 240 && control.Height == 120 && control.KeepAspectRatio, "width preserves aspect ratio");
            model.Height = 60; Pump();
            Check(model.Width == 120 && control.Width == 120 && control.Height == 60, "height preserves aspect ratio");
            model.KeepAspectRatio = false; model.Width = 180; Pump();
            Check(model.Height == 60 && control.Width == 180, "unlocked sizes are independent");
            model.KeepAspectRatio = true; model.Width = double.NaN; model.Height = 80; Pump();
            Check(double.IsNaN(control.Width) && control.Height == 80, "automatic dimension does not define a ratio");
            model.Width = 0; model.Height = 90; Pump();
            Check(control.Width == 0 && control.Height == 90, "zero dimension does not define a ratio");
            try { model.Width = double.PositiveInfinity; throw new Exception("invalid size accepted"); } catch (ArgumentOutOfRangeException) { }
            model.Width = double.NaN; model.Height = double.NaN; model.KeepAspectRatio = false;
            model.Title = "Title"; model.SubTitle = "Subtitle";
            model.TitleFont = new FontFamily("Consolas"); model.SubTitleFont = new FontFamily("Arial");
            model.TitleFontSize = 21; model.SubTitleFontSize = 13;
            model.TitleColor = Colors.Purple; model.SubTitleColor = Colors.Green;
            model.BackgroundColor = Colors.Beige; model.DisabledBackgroundColor = Colors.Gray;
            model.BorderColor = Colors.Navy; model.BorderWidth = 3; model.BorderCornerRadius = 4;
            model.SelectedBorderColor = Colors.Gold; model.SelectedBorderWidth = 5;
            model.ErrorBorderColor = Colors.OrangeRed; model.ErrorBorderWidth = 6;
            Pump();
            Check(title.Text == "Title" && subtitle.Text == "Subtitle" && title.Visibility == Visibility.Visible && subtitle.Visibility == Visibility.Visible, "caption text");
            Check(title.FontFamily.Source == "Consolas" && subtitle.FontFamily.Source == "Arial" && title.FontSize == 21 && subtitle.FontSize == 13 && ColorOf(title.Foreground) == Colors.Purple && ColorOf(subtitle.Foreground) == Colors.Green, "caption appearance");
            Check(ColorOf(border.Background) == Colors.Beige && ColorOf(border.BorderBrush) == Colors.Navy && border.BorderThickness == new Thickness(3) && border.CornerRadius == new CornerRadius(4), "normal appearance");
            foreach (var placement in Enum.GetValues<CaptionPlacement>())
            {
                model.TitlePlacement = placement; model.SubTitlePlacement = placement; Pump();
                int row = placement >= CaptionPlacement.BelowLeft ? 3 : 0;
                var alignment = placement switch { CaptionPlacement.AboveCenter or CaptionPlacement.BelowCenter => HorizontalAlignment.Center, CaptionPlacement.AboveRight or CaptionPlacement.BelowRight => HorizontalAlignment.Right, _ => HorizontalAlignment.Left };
                Check(Grid.GetRow(title) == row && Grid.GetRow(subtitle) == row + 1 && title.HorizontalAlignment == alignment && subtitle.HorizontalAlignment == alignment, $"placement {placement}");
            }
            model.TitlePlacement = CaptionPlacement.AboveRight; model.SubTitlePlacement = CaptionPlacement.BelowLeft; Pump();
            Check(Grid.GetRow(title) == 0 && Grid.GetRow(subtitle) == 4, "independent placements");
            model.IsSelected = true; Pump();
            Check(ColorOf(border.BorderBrush) == Colors.Gold && border.BorderThickness == new Thickness(5), "selected appearance");
            model.HasError = true; Pump();
            Check(ColorOf(border.BorderBrush) == Colors.OrangeRed && border.BorderThickness == new Thickness(6), "error takes precedence");
            model.IsEnabled = false; Pump();
            Check(!control.IsEnabled && ColorOf(border.Background) == Colors.Gray && ColorOf(border.BorderBrush) == Colors.OrangeRed, "disabled appearance preserves error");
            model.HasError = false; model.IsEnabled = true; Pump();
            Check(ColorOf(border.Background) == Colors.Beige && ColorOf(border.BorderBrush) == Colors.Gold, "selected appearance restored");
            model.IsSelected = false; Pump();
            Check(ColorOf(border.BorderBrush) == Colors.Navy && border.BorderThickness == new Thickness(3), "normal appearance restored");
            window.IsEnabled = false; Pump();
            Check(model.IsEnabled && !control.IsEnabled && ColorOf(border.Background) == Colors.Gray, "ancestor disabled state");
            window.IsEnabled = true; Pump();
            Check(control.IsEnabled && ColorOf(border.Background) == Colors.Beige, "ancestor enabled state restored");
            foreach (PropertyDescriptor property in TypeDescriptor.GetProperties(model).Cast<PropertyDescriptor>().Where(p => p.ComponentType == typeof(BaseControlViewModel) && p.IsReadOnly == false))
                Check(changes.Contains(property.Name), $"view model did not notify {property.Name}");
            changes.Clear(); model.Title = "Title"; Check(changes.Count == 0, "unchanged values do not notify");
            try { model.BorderWidth = double.NaN; throw new Exception("invalid width accepted"); } catch (ArgumentOutOfRangeException) { }
            try { control.TitleFontSize = 0; throw new Exception("invalid font size accepted"); } catch (ArgumentException) { }
        }
        finally { window.Close(); }
    }
}
