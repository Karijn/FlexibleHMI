using CommunityToolkit.Mvvm.ComponentModel;

namespace CommunicationManager.ViewModels;

public sealed partial class MqttMappingViewModel : ObservableObject
{
    [ObservableProperty]
    private string _propertyName = string.Empty;

    [ObservableProperty]
    private string _topic = string.Empty;

    [ObservableProperty]
    private string _format = "Text";

    [ObservableProperty]
    private string _selector = string.Empty;

    [ObservableProperty]
    private bool _receive = true;

    [ObservableProperty]
    private bool _send;
}
