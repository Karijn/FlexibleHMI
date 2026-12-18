using System.Windows.Media;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager.Interfaces;

namespace ColorPickerControl;

/// <summary>Registers the color picker document control.</summary>
public sealed class ColorPickerRegistrator : IAddInRegistrator
{
    public void RegisterAddIn(IServiceCollection services)
    {
        services.AddKeyedTransient<TreeItemOption>("colorpicker", (provider, _) =>
            new TreeItemOption("colorpicker", "Color picker", "Controls", "Editable color picker", TreeItemOption.CreateDiamondImage(Colors.MediumPurple), provider));
        services.AddKeyedTransient<TreeItemNode>("colorpicker", (provider, _) => new ColorPickerViewModel(provider.GetRequiredService<IVariableHandler>()));
        services.AddMainAndDetail<ColorPickerViewModel>("ColorPickerMain", "ColorPickerDetails");
    }

    public void InitializeAddIn(ServiceProvider serviceProvider, IDataTemplateManager dataTemplateManager)
    {
        dataTemplateManager.RegisterDataTemplate<ColorPickerViewModel, ColorPickerDocumentView>();
        dataTemplateManager.RegisterKeyedTemplate<System.Windows.Controls.Border>("ColorPickerMain");
        dataTemplateManager.RegisterKeyedTemplate<ColorPickerDetails>("ColorPickerDetails");
    }
}
