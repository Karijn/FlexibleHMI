using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Controls.UI;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using PotmeterControl;
using PropertyManager;
using PropertyManager.Interfaces;

internal static class PotMeterRegistrationChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var variables = new VariableHandler();
        variables.Set("level", 25d);
        var resources = new ResourceDictionary();
        var services = new ServiceCollection();
        services.AddSingleton(resources);
        services.AddSingleton<IVariableHandler>(variables);
        var registration = new PotMeterRegistrator();
        registration.RegisterAddIn(services);
        using var provider = services.BuildServiceProvider();
        registration.InitializeAddIn(provider, new DataTemplateManager(resources));
        var option = provider.GetRequiredKeyedService<TreeItemOption>("potmeter");
        var model = (PotMeterViewModel)option.Create();
        Check(model.Kind == "potmeter" && !model.CanAcceptChildren && model.Bindings["Width"].PropertyName == "Global_Width", "registered option creates a base-derived leaf with global defaults");
        var templates = provider.GetServices<ViewTemplateRegistration>().Where(t => t.ViewModelType == typeof(PotMeterViewModel)).ToArray();
        Check(templates.Single(t => t.View == ViewKind.MainView).Template.LoadContent() is Border, "details panel has no preview");
        Check(templates.Single(t => t.View == ViewKind.DetailsView).Template.LoadContent() is PotMeterDetails, "details view template");
        Check(((DataTemplate)resources[new DataTemplateKey(typeof(PotMeterViewModel))]).LoadContent() is PotMeterDocumentView, "document view template");
        model.OnDocumentItemReattached();
        model.ValueProperty = "level";
        var view = new PotMeterDocumentView { DataContext = model };
        var details = new PotMeterDetails { DataContext = model };
        var panel = new StackPanel(); panel.Children.Add(view); panel.Children.Add(details);
        var window = new Window { Content = panel, Width = 900, Height = 800, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var meter = (PotMeter)view.FindName("Meter");
            Check(meter.Value == 25 && meter.Width == 200 && meter.Title == "PotMeter", "registered view renders bound control");
            variables.Set("level", 150d); Pump();
            Check(meter.Value == 100 && variables.TryGet<double>("level", out var outside) && outside == 150, "out-of-range property is displayed clamped without being overwritten");
            variables.Set("level", 50d); Pump();
            Check(meter.Value == 50, "external property changes update the meter");
            var presentation = PresentationSource.FromVisual(meter)!;
            meter.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, presentation, 0, Key.Right) { RoutedEvent = Keyboard.KeyDownEvent });
            Pump();
            Check(variables.TryGet<double>("level", out var value) && value == 51, "keyboard writes to the selected property");
            variables.Set("integer", 4);
            model.ValueProperty = "integer";
            model.Value = 7.7;
            Check(variables.TryGet<int>("integer", out var integer) && integer == 8, "integer properties retain their type and are rounded");
            model.ValueProperty = "level";
            model.ShowScale = true; model.ScaleSteps = 7; model.Step = 2;
            var saved = model.SaveDocumentData();
            var copy = (PotMeterViewModel)model.Copy();
            Check(copy.Kind == "potmeter" && copy.SaveDocumentData().GetRawText() == saved.GetRawText(), "copy preserves base and meter settings");
            var restored = (PotMeterViewModel)option.Create();
            restored.LoadDocumentData(saved);
            Check(restored.SaveDocumentData().GetRawText() == saved.GetRawText(), "settings round trip");
            Check(model.GetPropertyReferences().Any(reference => reference.PropertyName == "level"), "numeric property appears in usages");
            restored.Maximum = 200; restored.Minimum = 150;
            variables.Set("level", 170d);
            model.LoadDocumentData(restored.SaveDocumentData()); Pump();
            Check(meter.Minimum == 150 && meter.Maximum == 200 && meter.Value == 170 && variables.TryGet<double>("level", out value) && value == 170, "loading a range updates an active view without changing its property");
            variables.Remove("level"); Pump();
            Check(model.Status.Length > 0, "missing value property reports a status");
            var beforeInvalid = restored.SaveDocumentData().GetRawText();
            using var invalid = JsonDocument.Parse("{\"Base\":{},\"Minimum\":2,\"Maximum\":1}");
            try { restored.LoadDocumentData(invalid.RootElement); throw new Exception("invalid range accepted"); }
            catch (System.IO.InvalidDataException) { }
            Check(restored.SaveDocumentData().GetRawText() == beforeInvalid, "invalid settings leave model unchanged");
        }
        finally { model.OnDocumentItemDetached(); window.Close(); }
    }
}
