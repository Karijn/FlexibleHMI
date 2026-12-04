using System.Windows.Controls;
using System.Windows.Media;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager.Interfaces;

namespace LedBarControl;

/// <summary>Registers the LED bar as a document-tree control.</summary>
public sealed class LedBarRegistrator : IAddInRegistrator
{
    public void RegisterAddIn(IServiceCollection services)
    {
        services.AddKeyedTransient<TreeItemOption>("led-bar-control", (provider, _) => new TreeItemOption("led-bar-control", "LED Bar", "Controls", "Multi-channel LED bar VU meter", TreeItemOption.CreateDiamondImage(Colors.LimeGreen), provider));
        services.AddKeyedTransient<TreeItemNode>("led-bar-control", (provider, _) => new LedBarViewModel(provider.GetRequiredService<IVariableHandler>()));
        services.AddMainAndDetail<LedBarViewModel>("LedBarControlMain", "LedBarControlDetails");
    }
    public void InitializeAddIn(ServiceProvider serviceProvider, IDataTemplateManager templates)
    {
        templates.RegisterDataTemplate<LedBarViewModel, LedBarDocumentView>();
        templates.RegisterKeyedTemplate<Border>("LedBarControlMain");
        templates.RegisterKeyedTemplate<LedBarDetails>("LedBarControlDetails");
    }
}
