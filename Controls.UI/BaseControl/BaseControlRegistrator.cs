using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager.Interfaces;
using System.Windows.Media;

namespace Controls.UI;

public sealed class BaseControlRegistrator : IAddInRegistrator
{
    public void RegisterAddIn(IServiceCollection services)
    {
        services.AddKeyedTransient<TreeItemOption>("base-control", (provider, _) =>
            new TreeItemOption("base-control", "Base control", "Controls", "Basic control", TreeItemOption.CreateDiamondImage(Colors.SteelBlue), provider));
        services.AddKeyedTransient<TreeItemNode>("base-control", (provider, _) => new BaseControlViewModel(provider.GetRequiredService<IVariableHandler>()));
        services.AddMainAndDetail<BaseControlViewModel>("BaseControlMain", "BaseControlDetails");
    }

    public void InitializeAddIn(ServiceProvider serviceProvider, IDataTemplateManager dataTemplateManager)
    {
        dataTemplateManager.RegisterDataTemplate<BaseControlViewModel, BaseControlDocumentView>();
        dataTemplateManager.RegisterKeyedTemplate<BaseControlDocumentView>("BaseControlMain");
        dataTemplateManager.RegisterKeyedTemplate<BaseControlDocumentDetails>("BaseControlDetails");
    }
}
