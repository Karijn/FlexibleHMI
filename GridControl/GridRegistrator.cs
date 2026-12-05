using System.Windows;
using System.Windows.Media;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager.Interfaces;

namespace GridControl;

/// <summary>Registers the cell grid as a document-tree control.</summary>
public sealed class GridRegistrator : IAddInRegistrator
{
    public void RegisterAddIn(IServiceCollection services)
    {
        services.AddKeyedTransient<TreeItemOption>(GridControlViewModel.KindName, (provider, _) =>
            new TreeItemOption(GridControlViewModel.KindName, "Cell grid", "Containers", "Square grid of stack or wrap cells that hold controls", TreeItemOption.CreateDiamondImage(Colors.SeaGreen), provider));
        services.AddKeyedTransient<TreeItemNode>(GridControlViewModel.KindName, (provider, _) => new GridControlViewModel(provider.GetRequiredService<IVariableHandler>()));
        // The right panel's first slot is empty so the grid is not previewed above its details.
        services.AddSingleton(_ => new ViewTemplateRegistration(typeof(GridControlViewModel), ViewKind.MainView, new DataTemplate()));
        services.AddViewTemplate<GridControlViewModel>(ViewKind.DetailsView, "GridControlDetails");
    }

    public void InitializeAddIn(ServiceProvider serviceProvider, IDataTemplateManager dataTemplateManager)
    {
        dataTemplateManager.RegisterDataTemplate<GridControlViewModel, GridDocumentView>();
        dataTemplateManager.RegisterKeyedTemplate<GridDetails>("GridControlDetails");
    }
}
