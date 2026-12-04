using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using ColorPicker;
using Controls.UI;

internal static class BaseControlDetailsChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static T Editor<T>(BaseControlDetails details, string name) where T : class => (T)details.FindName(name);
    private static void Commit(TextBox editor, string value) { editor.Text = value; editor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource(); Pump(); }

    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var model = new BaseControlViewModel();
        var details = new BaseControlDetails();
        var control = new BaseControl { Content = new Button { Content = "Content" } };
        foreach (PropertyDescriptor property in TypeDescriptor.GetProperties(model).Cast<PropertyDescriptor>().Where(p => p.ComponentType == typeof(BaseControlViewModel) && p.IsReadOnly == false && p.Name != nameof(BaseControlViewModel.FitToGridCell)))
        {
            var dp = DependencyPropertyDescriptor.FromName(property.Name, typeof(BaseControl), typeof(BaseControl))!;
            BindingOperations.SetBinding(control, dp.DependencyProperty, new Binding(property.Name));
        }
        var host = new StackPanel { DataContext = model };
        host.Children.Add(details); host.Children.Add(control);
        var window = new Window { Content = new ScrollViewer { Content = host }, Width = 400, Height = 700, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            Check(ReferenceEquals(details.DataContext, model), "details inherits host data context");
            Commit(Editor<TextBox>(details, "WidthEditor"), "200");
            Commit(Editor<TextBox>(details, "HeightEditor"), "100");
            Editor<CheckBox>(details, "KeepAspectRatioEditor").IsChecked = true; Pump();
            Commit(Editor<TextBox>(details, "WidthEditor"), "300");
            Check(model.Width == 300 && model.Height == 150 && control.Width == 300 && control.Height == 150 && control.KeepAspectRatio, "size editor preserves aspect ratio in preview");
            Commit(Editor<TextBox>(details, "HeightEditor"), "-1");
            Check(Validation.GetHasError(Editor<TextBox>(details, "HeightEditor")) && model.Height == 150, "invalid height is rejected");
            Commit(Editor<TextBox>(details, "HeightEditor"), "NaN");
            Check(double.IsNaN(model.Height) && double.IsNaN(control.Height), "automatic height is accepted");
            Commit(Editor<TextBox>(details, "TitleEditor"), "Example");
            Commit(Editor<TextBox>(details, "SubTitleEditor"), "Subtitle");
            Commit(Editor<TextBox>(details, "TitleFontEditor"), "Consolas");
            Commit(Editor<TextBox>(details, "SubTitleFontEditor"), "Arial");
            Check(model.Title == "Example" && control.Title == "Example" && model.SubTitle == "Subtitle" && control.SubTitle == "Subtitle", "caption editors update model and control");
            Check(model.TitleFont.Source == "Consolas" && control.TitleFont.Source == "Consolas" && model.SubTitleFont.Source == "Arial", "font editors update model and control");
            Commit(Editor<TextBox>(details, "TitleEditor"), "");
            Commit(Editor<TextBox>(details, "SubTitleEditor"), "");
            Check(model.Title == "" && control.Title == "" && model.SubTitle == "" && control.SubTitle == "", "empty captions remain valid");
            var font = Editor<TextBox>(details, "TitleFontEditor");
            Commit(font, "");
            Check(Validation.GetHasError(font) && model.TitleFont.Source == "Consolas", "empty font is rejected");
            Commit(font, "Consolas");
            Check(!Validation.GetHasError(font), "font validation clears after correction");
            var title = Editor<TextBox>(details, "TitleEditor");
            model.Title = "External"; Pump(); Check(title.Text == "External", "external text change updates editor");
            foreach (var (name, value) in new[] { ("TitleFontSize", 21d), ("SubTitleFontSize", 13d), ("BorderWidth", 3d), ("BorderCornerRadius", 4d), ("SelectedBorderWidth", 5d), ("ErrorBorderWidth", 6d) })
            {
                var editor = Editor<TextBox>(details, name + "Editor");
                Commit(editor, value.ToString(System.Globalization.CultureInfo.CurrentCulture));
                Check((double)model.GetType().GetProperty(name)!.GetValue(model)! == value && (double)control.GetType().GetProperty(name)!.GetValue(control)! == value, name + " updates model and control");
                Commit(editor, "-1");
                Check(Validation.GetHasError(editor) && (double)model.GetType().GetProperty(name)!.GetValue(model)! == value, name + " rejects invalid value");
                var error = System.Windows.Media.VisualTreeHelper.GetParent(editor) as Panel;
                Check(error!.Children.OfType<TextBlock>().Any(item => item.Text.Length != 0 && item.Foreground is SolidColorBrush brush && brush.Color == Colors.Firebrick), name + " displays validation message");
                Commit(editor, "not a number");
                Check(Validation.GetHasError(editor) && (double)model.GetType().GetProperty(name)!.GetValue(model)! == value, name + " rejects invalid text");
                Commit(editor, value.ToString(System.Globalization.CultureInfo.CurrentCulture));
                Check(!Validation.GetHasError(editor), name + " clears validation error");
            }
            foreach (var (name, placement) in new[] { ("TitlePlacement", CaptionPlacement.BelowRight), ("SubTitlePlacement", CaptionPlacement.AboveCenter) })
            {
                var editor = Editor<ComboBox>(details, name + "Editor");
                Check(editor.Items.Count == 6, name + " offers all placements");
                editor.SelectedItem = placement; Pump();
                Check((CaptionPlacement)model.GetType().GetProperty(name)!.GetValue(model)! == placement && (CaptionPlacement)control.GetType().GetProperty(name)!.GetValue(control)! == placement, name + " updates model and control");
            }
            foreach (var name in new[] { "TitleColor", "SubTitleColor", "BackgroundColor", "DisabledBackgroundColor", "BorderColor", "SelectedBorderColor", "ErrorBorderColor" })
            {
                var editor = Editor<SingleColorPicker>(details, name + "Editor");
                editor.SetCurrentValue(PickerControlBase.SelectedColorProperty, Colors.Purple); Pump();
                Check((Color)model.GetType().GetProperty(name)!.GetValue(model)! == Colors.Purple && (Color)control.GetType().GetProperty(name)!.GetValue(control)! == Colors.Purple, name + " updates model and control");
                model.GetType().GetProperty(name)!.SetValue(model, Colors.Gold); Pump();
                Check(editor.SelectedColor == Colors.Gold, name + " receives external update");
            }
            foreach (var name in new[] { "IsEnabled", "IsSelected", "HasError" })
            {
                var editor = Editor<CheckBox>(details, name + "Editor");
                bool value = name != "IsEnabled";
                editor.IsChecked = value; Pump();
                Check((bool)model.GetType().GetProperty(name)!.GetValue(model)! == value && (bool)control.GetType().GetProperty(name)!.GetValue(control)! == value, name + " updates model and control");
            }
            var other = new BaseControlViewModel { Title = "Other" };
            host.DataContext = other; Pump();
            Check(title.Text == "Other" && control.Title == "Other", "host data context can be replaced");
            Commit(title, "Changed");
            Check(other.Title == "Changed" && model.Title == "External", "editor writes to current host model");
        }
        finally { window.Close(); }
    }
}
