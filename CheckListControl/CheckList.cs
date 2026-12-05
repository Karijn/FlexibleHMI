using System.Globalization;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Controls.UI;

namespace CheckListControl;

public sealed class CheckList : BaseControl
{
    public static readonly DependencyProperty ModelProperty = DependencyProperty.Register(nameof(Model), typeof(CheckListViewModel), typeof(CheckList));
    public CheckListViewModel? Model { get => (CheckListViewModel?)GetValue(ModelProperty); set => SetValue(ModelProperty, value); }
    public CheckList()
    {
        var panel = new CheckListPanel();
        panel.SetBinding(DataContextProperty, new Binding(nameof(Model)) { Source = this });
        Content = panel;
    }
}

/// <summary>A toggle that never changes its own state; the bound state follows the command and the Variable Manager.</summary>
public sealed class CheckItemToggle : ToggleButton
{
    protected override void OnToggle() { }
}
