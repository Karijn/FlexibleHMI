using System.Windows;
using System.Windows.Data;
using Controls.UI;

namespace FormattedTextControl;

public sealed class FormattedText : BaseControl
{
    public static readonly DependencyProperty ModelProperty = DependencyProperty.Register(nameof(Model), typeof(FormattedTextViewModel), typeof(FormattedText));
    public FormattedTextViewModel? Model { get => (FormattedTextViewModel?)GetValue(ModelProperty); set => SetValue(ModelProperty, value); }
    public FormattedText()
    {
        var panel = new FormattedTextPanel();
        panel.SetBinding(DataContextProperty, new Binding(nameof(Model)) { Source = this });
        Content = panel;
    }
}
