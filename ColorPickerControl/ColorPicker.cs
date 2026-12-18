using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using Controls.UI;
using ColorPickerBase = ColorPicker.PickerControlBase;

namespace ColorPickerControl;

/// <summary>A color picker with the standard HMI control appearance.</summary>
public class ColorPicker : BaseControl
{
    public static readonly DependencyProperty SelectedColorProperty = DependencyProperty.Register(
        nameof(SelectedColor), typeof(Color), typeof(ColorPicker),
        new FrameworkPropertyMetadata(Colors.Black, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));
    public static readonly DependencyProperty CanEditValueProperty = DependencyProperty.Register(
        nameof(CanEditValue), typeof(bool), typeof(ColorPicker), new PropertyMetadata(true));
    public static readonly DependencyProperty ValueStatusProperty = DependencyProperty.Register(
        nameof(ValueStatus), typeof(string), typeof(ColorPicker), new PropertyMetadata(string.Empty));

    public Color SelectedColor { get => (Color)GetValue(SelectedColorProperty); set => SetValue(SelectedColorProperty, value); }
    public bool CanEditValue { get => (bool)GetValue(CanEditValueProperty); set => SetValue(CanEditValueProperty, value); }
    public string ValueStatus { get => (string)GetValue(ValueStatusProperty); set => SetValue(ValueStatusProperty, value); }

    public ColorPicker()
    {
        var picker = new SingleColorPicker();
        BindingOperations.SetBinding(picker, ColorPickerBase.SelectedColorProperty, new Binding(nameof(SelectedColor)) { Source = this, Mode = BindingMode.TwoWay });
        BindingOperations.SetBinding(picker, IsEnabledProperty, new Binding(nameof(CanEditValue)) { Source = this });
        BindingOperations.SetBinding(picker, ToolTipProperty, new Binding(nameof(ValueStatus)) { Source = this });
        Content = picker;
    }
}
