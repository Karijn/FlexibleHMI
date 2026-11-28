using System.Windows.Controls;
using System.Windows.Input;

namespace CommunicationManager.UI;

/// <summary>Edits and sends a direct message for a serial channel.</summary>
public partial class DirectMessageView : UserControl
{
    /// <summary>Creates the direct-message editor.</summary>
    public DirectMessageView() => InitializeComponent();

    private void DirectMessageTextBox_PreviewKeyDown(object sender, KeyEventArgs eventArgs)
    {
        if (sender is not TextBox { DataContext: CommunicationChannelViewModel channelViewModel } textBox)
        {
            return;
        }

        if (eventArgs.Key == Key.Enter)
        {
            eventArgs.Handled = true;
            if (channelViewModel.SendDirectMessageCommand.CanExecute(null))
            {
                channelViewModel.SendDirectMessageCommand.Execute(null);
            }

            return;
        }

        var recalled = eventArgs.Key switch
        {
            Key.Up => channelViewModel.RecallPreviousDirectMessage(),
            Key.Down => channelViewModel.RecallNextDirectMessage(),
            _ => false
        };

        if (recalled)
        {
            eventArgs.Handled = true;
            textBox.CaretIndex = textBox.Text.Length;
        }
    }
}
