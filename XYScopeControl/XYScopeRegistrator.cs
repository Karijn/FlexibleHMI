using System.Windows.Controls;
using System.Windows.Media;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager.Interfaces;

namespace OscilloscopeControl;

/// <summary>Registers the XY scope in the document tree.</summary>
public sealed class XYScopeRegistrator : IAddInRegistrator
{
    public void RegisterAddIn(IServiceCollection services)
    {
        services.AddKeyedTransient<TreeItemOption>("xy-scope", (provider, _) =>
            new TreeItemOption("xy-scope", "XY Oscilloscope", "Controls", "Multi-channel XY oscilloscope", TreeItemOption.CreateDiamondImage(Colors.Cyan), provider));
        services.AddKeyedTransient<TreeItemNode>("xy-scope", (provider, _) => new XYScopeViewModel(
            provider.GetRequiredService<IVariableHandler>(), provider.GetRequiredService<IApplicationLog>()));
        services.AddMainAndDetail<XYScopeViewModel>("XYScopeMain", "XYScopeDetails");
    }
    public void InitializeAddIn(ServiceProvider serviceProvider, IDataTemplateManager dataTemplateManager)
    {
        dataTemplateManager.RegisterDataTemplate<XYScopeViewModel, XYScopeDocumentView>();
        dataTemplateManager.RegisterKeyedTemplate<Border>("XYScopeMain");
        dataTemplateManager.RegisterKeyedTemplate<XYScopeDetails>("XYScopeDetails");
    }
}
