using System.Windows.Controls;
using System.Windows.Media;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager.Interfaces;

namespace CheckListControl;

public sealed class CheckListRegistrator : IAddInRegistrator
{
    public void RegisterAddIn(IServiceCollection services)
    {
        services.AddKeyedTransient<TreeItemOption>("checklist-control", (provider, _) => new TreeItemOption("checklist-control", "Check list", "Controls", "List of check boxes", TreeItemOption.CreateDiamondImage(Colors.SeaGreen), provider));
        services.AddKeyedTransient<TreeItemNode>("checklist-control", (provider, _) => new CheckListViewModel(provider.GetRequiredService<IVariableHandler>()));
        services.AddMainAndDetail<CheckListViewModel>("CheckListControlMain", "CheckListControlDetails");
    }
    public void InitializeAddIn(ServiceProvider serviceProvider, IDataTemplateManager templates)
    {
        templates.RegisterDataTemplate<CheckListViewModel, CheckListDocumentView>();
        templates.RegisterKeyedTemplate<Border>("CheckListControlMain");
        templates.RegisterKeyedTemplate<CheckListDetails>("CheckListControlDetails");
    }
}
