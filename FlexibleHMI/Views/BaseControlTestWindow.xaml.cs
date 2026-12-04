using System.Windows;
using System.Windows.Media;
using global::Controls.UI;
using VariabeleManager.Interfaces;

namespace FlexibleHMI.Views;

public partial class BaseControlTestWindow : Window
{
    public BaseControlTestWindow() : this(null) { }

    public BaseControlTestWindow(IVariableHandler? variables)
    {
        InitializeComponent();
        var model = new BaseControlViewModel(variables)
        {
            Title = "Title",
            SubTitle = "Subtitle",
            BackgroundColor = Colors.White
        };
        DataContext = model;
        model.OnDocumentItemReattached();
        Closed += (_, _) => model.OnDocumentItemDetached();
    }
}
