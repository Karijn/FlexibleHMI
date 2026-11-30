using Controls.UI;
using PropertyManager;
using PropertyManager.Interfaces;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using ColorPicker;

internal static class PropertyValueSelectorChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    public static void Run()
    {
        var variables = new VariableHandler();
        variables.Set("integer", 4);
        variables.Set("number", 2.5);
        variables.Set("flag", true);
        variables.Set("Direct value", 1);
        variables.Set("point", new StructValue("Point", new Dictionary<string, object?> { ["X"] = 1d, ["Visible"] = true }));
        var model = new Model { Property = "number", Literal = "12" };
        var selector = new PropertyValueSelector { Variables = variables, DataContext = model };
        selector.SetBinding(PropertyValueSelector.PropertyNameProperty, new Binding(nameof(Model.Property)) { Mode = BindingMode.TwoWay });
        selector.SetBinding(PropertyValueSelector.LiteralValueProperty, new Binding(nameof(Model.Literal)) { Mode = BindingMode.TwoWay });
        var window = new Window { Content = selector, ShowInTaskbar = false, Width = 300, Height = 200 };
        window.Show();
        Pump();
        var combo = (ComboBox)selector.FindName("SourceSelector");
        var editor = (TextBox)selector.FindName("LiteralEditor");
        var boolean = (CheckBox)selector.FindName("BooleanEditor");
        var picker = (SingleColorPicker)selector.FindName("ColorEditor");
        string[] Options() => combo.Items.Cast<object>().Select(item => (string)item.GetType().GetProperty("DisplayName")!.GetValue(item)!).ToArray();
        void Select(string text) => combo.SelectedItem = combo.Items.Cast<object>().Single(item => (string)item.GetType().GetProperty("DisplayName")!.GetValue(item)! == text);
        void CheckRight(FrameworkElement element, string name)
        {
            Pump();
            var sourceBounds = combo.TransformToAncestor(selector).TransformBounds(new Rect(combo.RenderSize));
            var editorBounds = element.TransformToAncestor(selector).TransformBounds(new Rect(element.RenderSize));
            Check(editorBounds.Left >= sourceBounds.Right && editorBounds.Top < sourceBounds.Bottom && editorBounds.Bottom > sourceBounds.Top && editorBounds.Width > 0, name + " appears to the right of the source selector");
        }

        Check(selector.IsValid && editor.Visibility == Visibility.Collapsed, "initial property selection");
        Check(Math.Abs(combo.ActualWidth - selector.ActualWidth) < 1, "property source uses full selector width");
        Check(Options().SequenceEqual(new[] { "Direct value", "Property: Direct value", "Property: integer", "Property: number", "Property: point.X" }), "numeric property and struct field filtering");
        Select("Property: integer");
        Check(model.Property == "integer" && model.Literal == "12", "selection updates binding without losing literal");
        combo.SelectedIndex = 0;
        Check(model.Property == "" && editor.Visibility == Visibility.Visible && selector.IsValid, "direct mode and retained value");
        CheckRight(editor, "text editor");
        window.Width = 220;
        CheckRight(editor, "text editor at narrow width");
        window.Width = 300;
        selector.HideDirectEditor = true;
        Pump();
        Check(editor.Visibility == Visibility.Collapsed && Math.Abs(combo.ActualWidth - selector.ActualWidth) < 1, "external editor mode uses full source width");
        selector.HideDirectEditor = false;
        CheckRight(editor, "restored text editor");
        editor.Text = "invalid";
        Pump();
        var status = ((StackPanel)selector.Content).Children.OfType<TextBlock>().Single();
        Check(model.Literal == "invalid" && !selector.IsValid && selector.Status.Length != 0 && status.IsVisible && status.ActualHeight > 0, "invalid literal is visible and reported");
        editor.Text = 3.5.ToString(CultureInfo.CurrentCulture);
        Pump();
        Check(selector.IsValid && status.Visibility == Visibility.Collapsed && status.ActualHeight == 0, "valid selector collapses its empty status line");
        model.Property = "point.X";
        Check(selector.IsValid && editor.Visibility == Visibility.Collapsed, "source binding updates selection");
        Pump();
        Check(Math.Abs(combo.ActualWidth - selector.ActualWidth) < 1, "switching to property restores full source width");
        variables.Set("point", new StructValue("Point", new Dictionary<string, object?> { ["X"] = false }));
        Pump();
        Check(!selector.IsValid && model.Property == "point.X" && Options().Contains("Unavailable property: point.X"), "changed field retains unavailable selection");
        variables.Set("point", new StructValue("Point", new Dictionary<string, object?> { ["X"] = 3d }));
        Pump();
        Check(selector.IsValid && Options().Contains("Property: point.X"), "restored field becomes available");
        selector.Kind = PropertyValueKind.Boolean;
        Check(!selector.IsValid && Options().Contains("Property: flag") && !Options().Contains("Property: number"), "kind changes filter and validate selection");
        Select("Property: flag");
        variables.Remove("flag");
        Pump();
        Check(!selector.IsValid && model.Property == "flag", "removed property remains selected");
        Task.Run(() => variables.Set("flag", true)).GetAwaiter().GetResult();
        Pump();
        Check(selector.IsValid, "background notifications refresh on dispatcher");
        combo.SelectedIndex = 0;
        model.Literal = "Yes";
        Check(selector.IsValid && boolean.IsChecked == true && boolean.Visibility == Visibility.Visible && editor.Visibility == Visibility.Collapsed && picker.Visibility == Visibility.Collapsed, "Boolean alias populates checkbox");
        CheckRight(boolean, "Boolean editor");
        var toggle = (IToggleProvider)new CheckBoxAutomationPeer(boolean);
        toggle.Toggle();
        Check(model.Literal == "False" && selector.IsValid, "checkbox writes false through two-way binding");
        toggle.Toggle();
        Check(model.Literal == "True" && boolean.IsChecked == true, "checkbox toggles directly between valid states");
        model.Literal = "maybe";
        Check(!selector.IsValid && boolean.IsChecked is null && model.Literal == "maybe", "invalid Boolean remains invalid and is indeterminate");
        boolean.SetCurrentValue(CheckBox.IsCheckedProperty, true);
        Check(model.Literal == "True" && selector.IsValid, "checkbox repairs invalid Boolean");
        Select("Property: flag");
        Check(boolean.Visibility == Visibility.Collapsed && model.Literal == "True", "property mode hides Boolean editor without changing literal");
        combo.SelectedIndex = 0;
        selector.Kind = PropertyValueKind.Color;
        model.Literal = "#80FF0000";
        Check(selector.IsValid && picker.Visibility == Visibility.Visible && boolean.Visibility == Visibility.Collapsed && picker.SelectedColor == Color.FromArgb(0x80, 0xFF, 0, 0), "ARGB literal populates picker");
        CheckRight(picker, "color editor");
        picker.SetCurrentValue(PickerControlBase.SelectedColorProperty, Color.FromArgb(0x45, 1, 2, 3));
        Check(model.Literal == "#45010203" && selector.IsValid, "picker writes ARGB through two-way binding");
        model.Literal = "not a color";
        Check(!selector.IsValid && model.Literal == "not a color", "invalid incoming color remains invalid");
        picker.SetCurrentValue(PickerControlBase.SelectedColorProperty, Colors.Red);
        Check(selector.IsValid && model.Literal == "#FFFF0000", "picker repairs an invalid incoming color");
        model.Literal = "Blue";
        Check(selector.IsValid && picker.SelectedColor == Colors.Blue, "named color updates picker");
        variables.Set("color", System.Drawing.Color.Green);
        Pump();
        Select("Property: color");
        Check(picker.Visibility == Visibility.Collapsed && model.Literal == "Blue", "property mode hides picker without changing direct color");
        combo.SelectedIndex = 0;
        Check(picker.Visibility == Visibility.Visible && picker.SelectedColor == Colors.Blue, "direct mode restores picker color");
        selector.Kind = PropertyValueKind.Integer;
        editor.Text = "1.5";
        Check(!selector.IsValid, "non-integer rejected");
        selector.Kind = PropertyValueKind.String;
        editor.Text = "";
        Check(selector.IsValid, "empty string accepted");
        selector.Kind = PropertyValueKind.Double;
        editor.Text = "NaN";
        Check(!selector.IsValid, "non-finite literal rejected");
        selector.Kind = PropertyValueKind.DateTime;
        editor.Text = "not a date";
        Check(!selector.IsValid, "invalid date rejected");
        selector.Kind = PropertyValueKind.TimeSpan;
        editor.Text = "01:30:00";
        Check(selector.IsValid, "time span accepted");
        var replacement = new VariableHandler();
        replacement.Set("replacement", 1);
        selector.Kind = PropertyValueKind.Integer;
        selector.Variables = replacement;
        Check(Options().Contains("Property: replacement") && !Options().Contains("Property: integer"), "switching stores refreshes names");
        window.Content = null;
        Pump();
        replacement.Set("while-unloaded", 2);
        Pump();
        window.Content = selector;
        Pump();
        Check(Options().Contains("Property: while-unloaded"), "reattachment refreshes names");
        window.Close();
    }

    private sealed class Model : INotifyPropertyChanged
    {
        private string _property = "";
        private string _literal = "";
        public string Property { get => _property; set { _property = value; PropertyChanged?.Invoke(this, new(nameof(Property))); } }
        public string Literal { get => _literal; set { _literal = value; PropertyChanged?.Invoke(this, new(nameof(Literal))); } }
        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
