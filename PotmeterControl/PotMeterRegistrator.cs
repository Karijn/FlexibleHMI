using System.Windows.Media;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager.Interfaces;

namespace PotmeterControl;

/// <summary>Registers PotMeter as a document-tree control.</summary>
public sealed class PotMeterRegistrator : IAddInRegistrator
{
    public void RegisterAddIn(IServiceCollection services)
    {
        services.AddKeyedTransient<TreeItemOption>("potmeter", (provider, _) =>
            new TreeItemOption("potmeter", "PotMeter", "Controls", "Property-bound potentiometer", TreeItemOption.CreateDiamondImage(Colors.SteelBlue), provider));
        services.AddKeyedTransient<TreeItemNode>("potmeter", (provider, _) => new PotMeterViewModel(provider.GetRequiredService<IVariableHandler>()));
        services.AddMainAndDetail<PotMeterViewModel>("PotMeterMain", "PotMeterDetails");
    }

    public void InitializeAddIn(ServiceProvider serviceProvider, IDataTemplateManager dataTemplateManager)
    {
        dataTemplateManager.RegisterDataTemplate<PotMeterViewModel, PotMeterDocumentView>();
        dataTemplateManager.RegisterKeyedTemplate<System.Windows.Controls.Border>("PotMeterMain");
        dataTemplateManager.RegisterKeyedTemplate<PotMeterDetails>("PotMeterDetails");
    }
}
