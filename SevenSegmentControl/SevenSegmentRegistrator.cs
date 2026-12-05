using System.Windows.Controls;
using System.Windows.Media;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager.Interfaces;

namespace SevenSegmentControl;

public sealed class SevenSegmentRegistrator : IAddInRegistrator
{
    public void RegisterAddIn(IServiceCollection services)
    {
        services.AddKeyedTransient<TreeItemOption>("sevensegment-control", (provider, _) => new TreeItemOption("sevensegment-control", "7-segment display", "Controls", "Multi-channel 7-segment display", TreeItemOption.CreateDiamondImage(Colors.OrangeRed), provider));
        services.AddKeyedTransient<TreeItemNode>("sevensegment-control", (provider, _) => new SevenSegmentViewModel(provider.GetRequiredService<IVariableHandler>()));
        services.AddMainAndDetail<SevenSegmentViewModel>("SevenSegmentControlMain", "SevenSegmentControlDetails");
    }
    public void InitializeAddIn(ServiceProvider serviceProvider, IDataTemplateManager templates)
    {
        templates.RegisterDataTemplate<SevenSegmentViewModel, SevenSegmentDocumentView>();
        templates.RegisterKeyedTemplate<Border>("SevenSegmentControlMain");
        templates.RegisterKeyedTemplate<SevenSegmentDetails>("SevenSegmentControlDetails");
    }
}
