using System.Windows.Controls;
using System.Windows.Media;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager.Interfaces;

namespace ButtonsControl;

public sealed class ButtonsRegistrator : IAddInRegistrator
{
    public void RegisterAddIn(IServiceCollection services)
    {
        services.AddKeyedTransient<TreeItemOption>("buttons-control", (provider, _) => new TreeItemOption("buttons-control", "Buttons", "Controls", "Multi-state buttons with optional LEDs", TreeItemOption.CreateDiamondImage(Colors.SteelBlue), provider));
        services.AddKeyedTransient<TreeItemNode>("buttons-control", (provider, _) => new ButtonsViewModel(provider.GetRequiredService<IVariableHandler>()));
        services.AddMainAndDetail<ButtonsViewModel>("ButtonsControlMain", "ButtonsControlDetails");
    }
    public void InitializeAddIn(ServiceProvider serviceProvider, IDataTemplateManager templates)
    {
        templates.RegisterDataTemplate<ButtonsViewModel, ButtonsDocumentView>();
        templates.RegisterKeyedTemplate<Border>("ButtonsControlMain");
        templates.RegisterKeyedTemplate<ButtonsDetails>("ButtonsControlDetails");
    }
}
