using System.Windows.Controls;
using System.Windows.Media;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager.Interfaces;

namespace PointViewers;

public sealed class PointViewersRegistrator : IAddInRegistrator
{
    public void RegisterAddIn(IServiceCollection services)
    {
        services.AddKeyedTransient<TreeItemOption>("points-2d", (p, _) => new("points-2d", "2D point viewer", "Point viewers", "Pan, rotate and zoom 2D point collections", TreeItemOption.CreateDiamondImage(Colors.Cyan), p));
        services.AddKeyedTransient<TreeItemOption>("points-3d", (p, _) => new("points-3d", "3D point viewer", "Point viewers", "Orbit, pan and zoom 3D point collections", TreeItemOption.CreateDiamondImage(Colors.DodgerBlue), p));
        services.AddKeyedTransient<TreeItemNode>("points-2d", (p, _) => new Points2DViewModel(p.GetRequiredService<IVariableHandler>()));
        services.AddKeyedTransient<TreeItemNode>("points-3d", (p, _) => new Points3DViewModel(p.GetRequiredService<IVariableHandler>()));
        services.AddMainAndDetail<Points2DViewModel>("Points2DMain", "Points2DDetails");
        services.AddMainAndDetail<Points3DViewModel>("Points3DMain", "Points3DDetails");
    }

    public void InitializeAddIn(ServiceProvider serviceProvider, IDataTemplateManager templates)
    {
        templates.RegisterDataTemplate<Points2DViewModel, PointViewerDocumentView>();
        templates.RegisterDataTemplate<Points3DViewModel, PointViewerDocumentView>();
        templates.RegisterKeyedTemplate<Border>("Points2DMain");
        templates.RegisterKeyedTemplate<Border>("Points3DMain");
        templates.RegisterKeyedTemplate<PointViewerDetails>("Points2DDetails");
        templates.RegisterKeyedTemplate<PointViewerDetails>("Points3DDetails");
    }
}
