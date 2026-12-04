using System.Windows.Controls;
using System.Windows.Media;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager.Interfaces;

namespace LedsControl;

public sealed class LedsRegistrator : IAddInRegistrator
{
    public void RegisterAddIn(IServiceCollection services)
    {
        services.AddKeyedTransient<TreeItemOption>("leds-control", (provider, _) => new TreeItemOption("leds-control", "LEDs", "Controls", "Multi-channel LED state indicators", TreeItemOption.CreateDiamondImage(Colors.LimeGreen), provider));
        services.AddKeyedTransient<TreeItemNode>("leds-control", (provider, _) => new LedsViewModel(provider.GetRequiredService<IVariableHandler>()));
        services.AddMainAndDetail<LedsViewModel>("LedsControlMain", "LedsControlDetails");
    }

    public void InitializeAddIn(ServiceProvider serviceProvider, IDataTemplateManager templates)
    {
        templates.RegisterDataTemplate<LedsViewModel, LedsDocumentView>();
        templates.RegisterKeyedTemplate<Border>("LedsControlMain");
        templates.RegisterKeyedTemplate<LedsDetails>("LedsControlDetails");
    }
}
