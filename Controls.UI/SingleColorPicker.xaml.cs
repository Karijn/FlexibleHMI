using ColorPicker;
using ColorPicker.Models;
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace Controls.UI;

/// <summary>
/// Interaction logic for SingleColorPicker.xaml
/// </summary>
public partial class SingleColorPicker : PickerControlBase
{
    public static readonly DependencyProperty SmallChangeProperty =
        DependencyProperty.Register(nameof(SmallChange), typeof(double), typeof(SingleColorPicker),
            new PropertyMetadata(1.0));

    public static readonly DependencyProperty ShowAlphaProperty =
        DependencyProperty.Register(nameof(ShowAlpha), typeof(bool), typeof(SingleColorPicker),
            new PropertyMetadata(true));

    public static readonly DependencyProperty PickerTypeProperty
        = DependencyProperty.Register(nameof(PickerType), typeof(PickerType), typeof(SingleColorPicker),
            new PropertyMetadata(PickerType.HSV));

    public static readonly DependencyProperty ShowFractionalPartProperty =
        DependencyProperty.Register(nameof(ShowFractionalPart), typeof(bool), typeof(SingleColorPicker),
            new PropertyMetadata(true));

    public static readonly DependencyProperty HexRepresentationProperty =
        DependencyProperty.Register(nameof(HexRepresentation), typeof(HexRepresentationType), typeof(SingleColorPicker),
            new PropertyMetadata(HexRepresentationType.RGBA));

    public HexRepresentationType HexRepresentation
    {
        get => (HexRepresentationType)GetValue(HexRepresentationProperty);
        set => SetValue(HexRepresentationProperty, value);
    }

    public SingleColorPicker()
    {
        InitializeComponent();
    }

    public double SmallChange
    {
        get => (double)GetValue(SmallChangeProperty);
        set => SetValue(SmallChangeProperty, value);
    }

    public bool ShowAlpha
    {
        get => (bool)GetValue(ShowAlphaProperty);
        set => SetValue(ShowAlphaProperty, value);
    }

    public PickerType PickerType
    {
        get => (PickerType)GetValue(PickerTypeProperty);
        set => SetValue(PickerTypeProperty, value);
    }

    public bool ShowFractionalPart
    {
        get => (bool)GetValue(ShowFractionalPartProperty);
        set => SetValue(ShowFractionalPartProperty, value);
    }
}