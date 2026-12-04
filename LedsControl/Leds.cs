using System.Windows;
using System.Windows.Data;
using Controls.UI;

namespace LedsControl;

public sealed class Leds : BaseControl
{
    public static readonly DependencyProperty ModelProperty = DependencyProperty.Register(nameof(Model), typeof(LedsViewModel), typeof(Leds));
    public LedsViewModel? Model { get => (LedsViewModel?)GetValue(ModelProperty); set => SetValue(ModelProperty, value); }

    public Leds()
    {
        var panel = new LedsPanel();
        panel.SetBinding(DataContextProperty, new Binding(nameof(Model)) { Source = this });
        Content = panel;
    }
}
