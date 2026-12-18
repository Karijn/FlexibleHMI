using System.Windows;
using System.Windows.Controls;

namespace CommunicationManager.UI;

public partial class MqttConnectionView : UserControl
{
    public MqttConnectionView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs args)
    {
        PasswordInput.Password = (args.NewValue as MqttConnectionViewModel)?.Password ?? string.Empty;
    }

    private void OnPasswordChanged(object sender, RoutedEventArgs args)
    {
        if (DataContext is MqttConnectionViewModel connection)
            connection.Password = PasswordInput.Password;
    }
}
