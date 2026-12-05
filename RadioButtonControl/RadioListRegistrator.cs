using System.Windows.Controls;
using System.Windows.Media;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager.Interfaces;

namespace RadioButtonControl;

public sealed class RadioListRegistrator : IAddInRegistrator
{
    public void RegisterAddIn(IServiceCollection services)
    {
        services.AddKeyedTransient<TreeItemOption>("radiolist-control", (provider, _) => new TreeItemOption("radiolist-control", "Radio buttons", "Controls", "List of radio buttons", TreeItemOption.CreateDiamondImage(Colors.SteelBlue), provider));
        services.AddKeyedTransient<TreeItemNode>("radiolist-control", (provider, _) => new RadioListViewModel(provider.GetRequiredService<IVariableHandler>()));
        services.AddMainAndDetail<RadioListViewModel>("RadioListControlMain", "RadioListControlDetails");
    }
    public void InitializeAddIn(ServiceProvider serviceProvider, IDataTemplateManager templates)
    {
        templates.RegisterDataTemplate<RadioListViewModel, RadioListDocumentView>();
        templates.RegisterKeyedTemplate<Border>("RadioListControlMain");
        templates.RegisterKeyedTemplate<RadioListDetails>("RadioListControlDetails");
    }
}
