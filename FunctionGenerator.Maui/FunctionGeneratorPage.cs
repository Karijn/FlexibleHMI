using VariabeleManager.Interfaces;

namespace FunctionGenerator.Maui;

/// <summary>Starting point for a MAUI function generator using the host's variable store.</summary>
public sealed class FunctionGeneratorPage : ContentPage
{
    public FunctionGeneratorPage(IVariableHandler variables)
    {
        Variables = variables ?? throw new ArgumentNullException(nameof(variables));
        Title = "Function Generator";
        Content = new VerticalStackLayout
        {
            Padding = 24,
            Spacing = 12,
            Children =
            {
                new Label { Text = "Function Generator", FontSize = 24 },
                new Label { Text = "Signal controls are not implemented in the MAUI scaffold yet." }
            }
        };
    }

    public IVariableHandler Variables { get; }
}
