using System.Windows.Media;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager.Interfaces;

namespace JoystickControl;

/// <summary>Registers the two-axis joystick as a document-tree control.</summary>
public sealed class JoystickRegistrator : IAddInRegistrator
{
    public void RegisterAddIn(IServiceCollection services)
    {
        services.AddKeyedTransient<TreeItemOption>("joystick", (provider, _) =>
            new TreeItemOption("joystick", "Joystick", "Controls", "Two-axis joystick pad", TreeItemOption.CreateDiamondImage(Colors.DarkOrange), provider));
        services.AddKeyedTransient<TreeItemNode>("joystick", (provider, _) => new JoystickViewModel(provider.GetRequiredService<IVariableHandler>()));
        services.AddMainAndDetail<JoystickViewModel>("JoystickMain", "JoystickDetails");
    }

    public void InitializeAddIn(ServiceProvider serviceProvider, IDataTemplateManager dataTemplateManager)
    {
        dataTemplateManager.RegisterDataTemplate<JoystickViewModel, JoystickDocumentView>();
        dataTemplateManager.RegisterKeyedTemplate<System.Windows.Controls.Border>("JoystickMain");
        dataTemplateManager.RegisterKeyedTemplate<JoystickDetails>("JoystickDetails");
    }
}
