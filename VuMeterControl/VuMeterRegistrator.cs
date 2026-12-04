using System.Windows.Controls;
using System.Windows.Media;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager.Interfaces;

namespace VuMeterControl;

/// <summary>Registers the VU meter in the document tree.</summary>
public sealed class VuMeterRegistrator : IAddInRegistrator
{
    public void RegisterAddIn(IServiceCollection services)
    {
        services.AddKeyedTransient<TreeItemOption>("vu-meter-control", (provider, _) => new TreeItemOption("vu-meter-control", "VU Meter", "Controls", "Multi-channel VU meter with peak indicators", TreeItemOption.CreateDiamondImage(Colors.LimeGreen), provider));
        services.AddKeyedTransient<TreeItemNode>("vu-meter-control", (provider, _) => new VuMeterViewModel(provider.GetRequiredService<IVariableHandler>()));
        services.AddMainAndDetail<VuMeterViewModel>("VuMeterControlMain", "VuMeterControlDetails");
    }
    public void InitializeAddIn(ServiceProvider serviceProvider, IDataTemplateManager templates)
    {
        templates.RegisterDataTemplate<VuMeterViewModel, VuMeterDocumentView>();
        templates.RegisterKeyedTemplate<Border>("VuMeterControlMain");
        templates.RegisterKeyedTemplate<VuMeterDetails>("VuMeterControlDetails");
    }
}
