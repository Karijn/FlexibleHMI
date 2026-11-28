using System.Windows.Controls;

namespace CommunicationManager.UI;

/// <summary>Displays pending complex-message reviews for a communication channel.</summary>
public partial class ComplexMessageReviewView : UserControl
{
    /// <summary>Initializes the review view.</summary>
    public ComplexMessageReviewView() => InitializeComponent();

    private void OnExistingTypesDropDownOpened(object sender, System.EventArgs e)
    {
        if (sender is ComboBox { DataContext: ComplexMessageReview review } && DataContext is CommunicationChannelViewModel channel)
            channel.RefreshExistingStructTypes(review);
    }
}
