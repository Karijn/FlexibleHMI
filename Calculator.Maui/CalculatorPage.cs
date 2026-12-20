using VariabeleManager.Interfaces;

namespace Calculator.Maui;

/// <summary>Starting point for a MAUI calculator connected to the host's variable store.</summary>
public sealed class CalculatorPage : ContentPage
{
    public CalculatorPage(IVariableHandler variables)
    {
        Variables = variables ?? throw new ArgumentNullException(nameof(variables));
        Title = "Calculator";
        Content = new VerticalStackLayout
        {
            Padding = 24,
            Spacing = 12,
            Children =
            {
                new Label { Text = "Calculator", FontSize = 24 },
                new Label { Text = "Calculator expressions are not implemented in the MAUI scaffold yet." }
            }
        };
    }

    public IVariableHandler Variables { get; }
}
