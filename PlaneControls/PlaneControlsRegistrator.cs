using System.Windows.Controls;
using System.Windows.Media;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager.Interfaces;

namespace PlaneControls;
public sealed class PlaneControlsRegistrator : IAddInRegistrator
{
    public void RegisterAddIn(IServiceCollection services)
    {
        services.AddKeyedTransient<TreeItemOption>("attitude-indicator", (p, _) => new TreeItemOption("attitude-indicator", "Attitude indicator", "Plane controls", "Aircraft pitch and roll", TreeItemOption.CreateDiamondImage(Colors.SteelBlue), p));
        services.AddKeyedTransient<TreeItemOption>("compass", (p, _) => new TreeItemOption("compass", "Compass", "Plane controls", "Aircraft heading", TreeItemOption.CreateDiamondImage(Colors.SteelBlue), p));
        services.AddKeyedTransient<TreeItemOption>("pfd", (p, _) => new TreeItemOption("pfd", "Primary flight display", "Plane controls", "Combined flight instruments", TreeItemOption.CreateDiamondImage(Colors.SteelBlue), p));
        services.AddKeyedTransient<TreeItemNode>("attitude-indicator", (p, _) => new AttitudeViewModel(p.GetRequiredService<IVariableHandler>()));
        services.AddKeyedTransient<TreeItemNode>("compass", (p, _) => new CompassViewModel(p.GetRequiredService<IVariableHandler>()));
        services.AddKeyedTransient<TreeItemNode>("pfd", (p, _) => new PfdViewModel(p.GetRequiredService<IVariableHandler>()));
        services.AddMainAndDetail<AttitudeViewModel>("AttitudeMain", "AttitudeDetails");
        services.AddMainAndDetail<CompassViewModel>("CompassMain", "CompassDetails");
        services.AddMainAndDetail<PfdViewModel>("PfdMain", "PfdDetails");
    }
    public void InitializeAddIn(ServiceProvider serviceProvider, IDataTemplateManager templates)
    {
        templates.RegisterDataTemplate<AttitudeViewModel, FlightDocumentView>();
        templates.RegisterDataTemplate<CompassViewModel, FlightDocumentView>();
        templates.RegisterDataTemplate<PfdViewModel, FlightDocumentView>();
        templates.RegisterKeyedTemplate<Border>("AttitudeMain"); templates.RegisterKeyedTemplate<FlightDetails>("AttitudeDetails");
        templates.RegisterKeyedTemplate<Border>("CompassMain"); templates.RegisterKeyedTemplate<FlightDetails>("CompassDetails");
        templates.RegisterKeyedTemplate<Border>("PfdMain"); templates.RegisterKeyedTemplate<FlightDetails>("PfdDetails");
    }
}
