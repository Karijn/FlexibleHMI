using System.Windows;
using System.Windows.Data;
using Controls.UI;
namespace ButtonsControl;
public sealed class Buttons : BaseControl
{
    public static readonly DependencyProperty ModelProperty = DependencyProperty.Register(nameof(Model), typeof(ButtonsViewModel), typeof(Buttons));
    public ButtonsViewModel? Model { get => (ButtonsViewModel?)GetValue(ModelProperty); set => SetValue(ModelProperty, value); }
    public Buttons()
    {
        var panel = new ButtonsPanel();
        panel.SetBinding(DataContextProperty, new Binding(nameof(Model)) { Source = this });
        Content = panel;
    }
}
