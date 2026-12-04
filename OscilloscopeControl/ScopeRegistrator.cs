using System.Windows.Controls;
using System.Windows.Media;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager.Interfaces;

namespace OscilloscopeControl;

/// <summary>Registers the oscilloscope as a document-tree control.</summary>
public sealed class ScopeRegistrator : IAddInRegistrator
{
    public void RegisterAddIn(IServiceCollection services)
    {
        services.AddKeyedTransient<TreeItemOption>("scope", (provider, _) =>
            new TreeItemOption("scope", "Scope", "Controls", "Multi-channel oscilloscope", TreeItemOption.CreateDiamondImage(Colors.LimeGreen), provider));
        services.AddKeyedTransient<TreeItemNode>("scope", (provider, _) => new ScopeViewModel(
            provider.GetRequiredService<IVariableHandler>(), provider.GetRequiredService<IApplicationLog>()));
        services.AddMainAndDetail<ScopeViewModel>("ScopeMain", "ScopeDetails");
    }

    public void InitializeAddIn(ServiceProvider serviceProvider, IDataTemplateManager dataTemplateManager)
    {
        dataTemplateManager.RegisterDataTemplate<ScopeViewModel, ScopeDocumentView>();
        dataTemplateManager.RegisterKeyedTemplate<Border>("ScopeMain");
        dataTemplateManager.RegisterKeyedTemplate<ScopeDetails>("ScopeDetails");
    }
}
