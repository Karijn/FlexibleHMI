using Calculator.Maui;
using FunctionGenerator.Maui;
using Microsoft.Extensions.Logging;
using VariabeleManager;
using VariabeleManager.Interfaces;
using VariabeleManager.Maui;

namespace FlexibleHMI.Maui;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

		builder.Services.AddSingleton<IVariableHandler, VariableHandler>();
		builder.Services.AddSingleton<IStructTypeRegistry, StructTypeRegistry>();
		builder.Services.AddTransient<DocumentPage>();
		builder.Services.AddTransient<VariableManagerPage>();
		builder.Services.AddTransient<CalculatorPage>();
		builder.Services.AddTransient<FunctionGeneratorPage>();
		builder.Services.AddSingleton<CommunicationPage>();
		builder.Services.AddTransient<MainPage>();

#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
