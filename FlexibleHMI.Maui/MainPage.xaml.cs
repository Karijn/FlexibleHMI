using Calculator.Maui;
using FunctionGenerator.Maui;
using VariabeleManager.Maui;

namespace FlexibleHMI.Maui;

public sealed class MainPage : TabbedPage
{
	public MainPage(DocumentPage document, VariableManagerPage variables, CalculatorPage calculator, FunctionGeneratorPage functionGenerator, CommunicationPage communication)
	{
		Title = "Flexible HMI";
		Children.Add(document);
		Children.Add(variables);
		Children.Add(calculator);
		Children.Add(functionGenerator);
		Children.Add(communication);
	}
}
