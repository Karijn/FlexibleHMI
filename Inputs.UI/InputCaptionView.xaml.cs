using System.Windows;
using System.Windows.Controls;

namespace Inputs.UI;

/// <summary>Displays an input control's title and subtitle.</summary>
public partial class InputCaptionView : UserControl
{
    public static readonly DependencyProperty IsBelowProperty = DependencyProperty.Register(nameof(IsBelow), typeof(bool), typeof(InputCaptionView), new PropertyMetadata(false));
    public bool IsBelow { get => (bool)GetValue(IsBelowProperty); set => SetValue(IsBelowProperty, value); }
    public InputCaptionView() => InitializeComponent();
}
