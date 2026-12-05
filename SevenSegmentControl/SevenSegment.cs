using System.Windows;
using System.Windows.Data;
using Controls.UI;

namespace SevenSegmentControl;

public sealed class SevenSegment : BaseControl
{
    public static readonly DependencyProperty ModelProperty = DependencyProperty.Register(nameof(Model), typeof(SevenSegmentViewModel), typeof(SevenSegment));
    public SevenSegmentViewModel? Model { get => (SevenSegmentViewModel?)GetValue(ModelProperty); set => SetValue(ModelProperty, value); }
    public SevenSegment()
    {
        var panel = new SevenSegmentPanel();
        panel.SetBinding(DataContextProperty, new Binding(nameof(Model)) { Source = this });
        Content = panel;
    }
}
