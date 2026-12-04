using System.Windows.Controls;
using System.Windows.Media;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager.Interfaces;

namespace AnalogVuMeterControl;

public sealed class AnalogVuMeterRegistrator : IAddInRegistrator
{
    public void RegisterAddIn(IServiceCollection services)
    {
        services.AddKeyedTransient<TreeItemOption>("analog-vu-meter-control", (provider, _) => new TreeItemOption("analog-vu-meter-control", "Analog VU Meter", "Controls", "Multi-channel analog VU meter with peak indicators", TreeItemOption.CreateDiamondImage(Colors.Goldenrod), provider));
        services.AddKeyedTransient<TreeItemNode>("analog-vu-meter-control", (provider, _) => new AnalogVuMeterViewModel(provider.GetRequiredService<IVariableHandler>()));
        services.AddMainAndDetail<AnalogVuMeterViewModel>("AnalogVuMeterMain", "AnalogVuMeterDetails");
    }

    public void InitializeAddIn(ServiceProvider serviceProvider, IDataTemplateManager templates)
    {
        templates.RegisterDataTemplate<AnalogVuMeterViewModel, AnalogVuMeterDocumentView>();
        templates.RegisterKeyedTemplate<Border>("AnalogVuMeterMain");
        templates.RegisterKeyedTemplate<AnalogVuMeterDetails>("AnalogVuMeterDetails");
    }
}
