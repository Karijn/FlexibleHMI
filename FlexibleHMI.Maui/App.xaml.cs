using Microsoft.Extensions.DependencyInjection;

namespace FlexibleHMI.Maui;

public partial class App : Application
{
	private readonly IServiceProvider _services;

	public App(IServiceProvider services)
	{
		_services = services;
		InitializeComponent();
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		var window = new Window(_services.GetRequiredService<MainPage>());
		window.Destroying += (_, _) => _services.GetRequiredService<CommunicationPage>().Dispose();
		return window;
	}
}