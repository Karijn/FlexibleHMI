using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using FlexibleHMI.Interfaces;
using FlexibleHMI.Services;
using Microsoft.Extensions.DependencyInjection;
using OscilloscopeControl;
using PropertyManager;
using PropertyManager.Interfaces;

internal static class ScopeRegistrationChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }

    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var variables = new VariableHandler();
        variables.Set("signal", 2d);
        var resources = new ResourceDictionary();
        var services = new ServiceCollection();
        services.AddSingleton(resources);
        services.AddSingleton<IVariableHandler>(variables);
        services.AddSingleton<IApplicationLog, ApplicationLogService>();
        var registration = new ScopeRegistrator();
        registration.RegisterAddIn(services);
        using var provider = services.BuildServiceProvider();
        var log = provider.GetRequiredService<IApplicationLog>();
        registration.InitializeAddIn(provider, new DataTemplateManager(resources));
        var option = provider.GetRequiredKeyedService<TreeItemOption>("scope");
        var model = (ScopeViewModel)option.Create();
        Check(model.Kind == "scope" && !model.CanAcceptChildren, "registered option creates a leaf scope");
        Check(model.Width == 240 && model.Height == 240, "default size is square");
        var templates = provider.GetServices<ViewTemplateRegistration>().Where(t => t.ViewModelType == typeof(ScopeViewModel)).ToArray();
        Check(templates.Single(t => t.View == ViewKind.MainView).Template.LoadContent() is Border { Child: null }, "details panel has no scope preview");
        Check(templates.Single(t => t.View == ViewKind.DetailsView).Template.LoadContent() is ScopeDetails, "details view template");
        Check(((DataTemplate)resources[new DataTemplateKey(typeof(ScopeViewModel))]).LoadContent() is ScopeDocumentView, "document scope view remains registered");

        model.Bindings["Width"].PropertyName = "";
        model.Bindings["Height"].PropertyName = "";
        model.Width = 400;
        Check(model.Width == 400 && model.Height == 240, "aspect ratio can differ");
        model.HorizontalDivisions = 8; model.VerticalDivisions = 4; model.Speed = 0.5;
        var channel = model.AddChannel();
        channel.SignalProperty = "signal"; channel.Offset = 1; channel.Amplitude = 2; channel.Name = "A";
        model.AddChannel();
        Check(model.Channels.Count == 2, "channels added");

        var saved = model.SaveDocumentData();
        var copy = (ScopeViewModel)model.Copy();
        Check(copy.SaveDocumentData().GetRawText() == saved.GetRawText() && copy.Channels.Count == 2, "copy preserves settings");

        model.OnDocumentItemReattached();
        Check(log.Entries.Any(entry => entry.Source == model.Name && entry.Message.Contains("sampling started", StringComparison.Ordinal)), "scope lifecycle is logged through dependency injection");
        var view = new ScopeDocumentView { DataContext = model };
        var details = new ScopeDetails { DataContext = model };
        var panel = new StackPanel(); panel.Children.Add(view); panel.Children.Add(details);
        var window = new Window { Content = panel, Width = 900, Height = 900, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            Check(model.GetPropertyReferences().Any(r => r.PropertyName == "signal"), "channel property appears in usages");
            Check(model.Traces[0].Offset == 1 && model.Traces[0].Amplitude == 2 && model.Traces[0].Name == "A", "trace reflects channel settings");
        }
        finally { model.OnDocumentItemDetached(); window.Close(); }
        Check(log.Entries.Any(entry => entry.Source == model.Name && entry.Message.Contains("sampling stopped", StringComparison.Ordinal)), "scope detach is logged");
        log.Clear();
        Check(log.Entries.Count == 0, "application log can be cleared");
        ScopeSelectorChecks.Run();
    }
}
