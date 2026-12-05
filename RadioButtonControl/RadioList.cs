using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Controls.UI;

namespace RadioButtonControl;

public sealed class RadioList : BaseControl
{
    public static readonly DependencyProperty ModelProperty = DependencyProperty.Register(nameof(Model), typeof(RadioListViewModel), typeof(RadioList));
    public RadioListViewModel? Model { get => (RadioListViewModel?)GetValue(ModelProperty); set => SetValue(ModelProperty, value); }
    public RadioList()
    {
        var panel = new RadioListPanel();
        panel.SetBinding(DataContextProperty, new Binding(nameof(Model)) { Source = this });
        Content = panel;
    }
}

/// <summary>A toggle that never changes its own state; the bound state follows the command and the Variable Manager.</summary>
public sealed class RadioItemToggle : ToggleButton
{
    protected override void OnToggle() { }
}
