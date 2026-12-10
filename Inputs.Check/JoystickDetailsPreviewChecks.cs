using System.Windows;
using System.Windows.Controls;
using FlexibleHMI.Interfaces;
using JoystickControl;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager;
using VariabeleManager.Interfaces;

internal static class JoystickDetailsPreviewChecks
{
    public static void Run()
    {
        var resources = new ResourceDictionary { ["DefaultDetailsTemplate"] = new DataTemplate() };
        var services = new ServiceCollection();
        services.AddSingleton(resources);
        services.AddSingleton<IVariableHandler>(new VariableHandler());
        var registrator = new JoystickRegistrator();
        registrator.RegisterAddIn(services);
        using var provider = services.BuildServiceProvider();
        registrator.InitializeAddIn(provider, new DataTemplateManager(resources));
        var registrations = provider.GetServices<ViewTemplateRegistration>().Where(item => item.ViewModelType == typeof(JoystickViewModel)).ToList();
        var preview = registrations.Single(item => item.View == ViewKind.MainView).Template.LoadContent();
        var details = registrations.Single(item => item.View == ViewKind.DetailsView).Template.LoadContent();
        var document = ((DataTemplate)resources[new DataTemplateKey(typeof(JoystickViewModel))]).LoadContent();
        if (preview is not Border || details is not JoystickDetails || document is not JoystickDocumentView)
            throw new InvalidOperationException("Joystick details must have no preview, retain its editor, and keep the document view.");
    }
}
