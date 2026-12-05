using System.Windows.Controls;
using System.Windows.Media;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager.Interfaces;

namespace FormattedTextControl;

public sealed class FormattedTextRegistrator : IAddInRegistrator
{
    public void RegisterAddIn(IServiceCollection services)
    {
        services.AddKeyedTransient<TreeItemOption>("formattedtext-control", (provider, _) => new TreeItemOption("formattedtext-control", "Formatted text", "Controls", "Multi-channel text with formatted variables", TreeItemOption.CreateDiamondImage(Colors.MediumSeaGreen), provider));
        services.AddKeyedTransient<TreeItemNode>("formattedtext-control", (provider, _) => new FormattedTextViewModel(provider.GetRequiredService<IVariableHandler>()));
        services.AddMainAndDetail<FormattedTextViewModel>("FormattedTextControlMain", "FormattedTextControlDetails");
    }
    public void InitializeAddIn(ServiceProvider serviceProvider, IDataTemplateManager templates)
    {
        templates.RegisterDataTemplate<FormattedTextViewModel, FormattedTextDocumentView>();
        templates.RegisterKeyedTemplate<Border>("FormattedTextControlMain");
        templates.RegisterKeyedTemplate<FormattedTextDetails>("FormattedTextControlDetails");
    }
}
