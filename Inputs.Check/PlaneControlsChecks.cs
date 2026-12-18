using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Controls.UI;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using PlaneControls;
using VariabeleManager;
using VariabeleManager.Interfaces;

internal static class PlaneControlsChecks
{
    public static void Run()
    {
        var variables = new VariableHandler();
        variables.Set("Pitch", 12d);
        variables.Set("Roll", -8d);
        variables.Set("Heading", 359);
        variables.Set("Plane", new StructValue("Plane", new Dictionary<string, object?> { ["Airspeed"] = 220d, ["Altitude"] = 32000d, ["VerticalSpeed"] = -500d }));
        var services = new ServiceCollection();
        services.AddSingleton<IVariableHandler>(variables);
        var registrator = new PlaneControlsRegistrator();
        registrator.RegisterAddIn(services);
        using var provider = services.BuildServiceProvider();
        var resources = new ResourceDictionary();
        registrator.InitializeAddIn(provider, new DataTemplateManager(resources));
        Check(resources.Contains(new DataTemplateKey(typeof(AttitudeViewModel))) && resources.Contains(new DataTemplateKey(typeof(CompassViewModel))) && resources.Contains(new DataTemplateKey(typeof(PfdViewModel))), "all plane document templates registered");
        Check(resources.Contains("AttitudeMain") && resources.Contains("CompassMain") && resources.Contains("PfdMain") && resources.Contains("PfdDetails"), "all keyed plane templates registered");
        foreach (var key in new[] { "AttitudeMain", "CompassMain", "PfdMain" })
        {
            var preview = new ContentPresenter { ContentTemplate = (DataTemplate)resources[key] };
            var previewWindow = new Window { Content = preview, ShowInTaskbar = false }; previewWindow.Show(); Pump();
            Check(!Descendants(previewWindow).OfType<FlightDisplay>().Any(), "plane details main preview is empty");
            previewWindow.Close();
        }
        var attitude = (AttitudeViewModel)provider.GetRequiredKeyedService<TreeItemNode>("attitude-indicator");
        var compass = (CompassViewModel)provider.GetRequiredKeyedService<TreeItemNode>("compass");
        var pfd = (PfdViewModel)provider.GetRequiredKeyedService<TreeItemNode>("pfd");
        Check(attitude.Values.Select(item => item.Name).SequenceEqual(["Pitch", "Roll"]) && compass.Values.Single().Name == "Heading" && pfd.Values.Count == 6, "plane controls expose their expected inputs");
        attitude.Value("Pitch").Source.PropertyName = "Pitch";
        attitude.Value("Roll").Source.PropertyName = "Roll";
        compass.Value("Heading").Source.PropertyName = "Heading";
        pfd.Value("Pitch").Source.PropertyName = "Plane.Airspeed";
        pfd.Value("Roll").Source.PropertyName = "Roll";
        pfd.Value("Heading").Source.PropertyName = "Heading";
        pfd.Value("Airspeed").Source.PropertyName = "Plane.Airspeed";
        pfd.Value("Altitude").Source.PropertyName = "Plane.Altitude";
        pfd.Value("VerticalSpeed").Source.PropertyName = "Plane.VerticalSpeed";
        Check(pfd.GetPropertyReferences().Any(item => item.PropertyName == "Plane.Altitude" && item.RootPropertyName == "Plane"), "PFD usage references retain struct root");
        foreach (var model in new FlightInstrumentViewModel[] { attitude, compass, pfd }) model.OnDocumentItemReattached();
        var view = new FlightDocumentView { DataContext = pfd };
        var details = new FlightDetails { DataContext = pfd };
        var panel = new StackPanel(); panel.Children.Add(view); panel.Children.Add(details);
        var window = new Window { Content = panel, Width = 900, Height = 850, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var instrument = Descendants(view).OfType<FlightDisplay>().Single();
            var texts = Descendants(instrument).OfType<TextBlock>().Select(item => item.Text).ToArray();
            Check(texts.Any(text => text.Contains("220")) && texts.Any(text => text.Contains("32000")) && texts.Any(text => text.Contains("-500")), "PFD renders airspeed, altitude, and vertical speed");
            Check(attitude.Effective("Pitch") == 12 && attitude.Effective("Roll") == -8 && compass.Effective("Heading") == 359, "attitude and compass resolve live inputs");
            Task.Run(() => variables.Set("Roll", 25d)).GetAwaiter().GetResult(); Pump();
            Check(attitude.Effective("Roll") == 25 && pfd.Effective("Roll") == 25, "worker-thread numeric changes update all bound instruments");
            var selectors = Descendants(details).OfType<PropertyValueSelector>().Where(item => item.GetBindingExpression(PropertyValueSelector.PropertyNameProperty)?.ParentBinding.Path.Path == "Source.PropertyName").ToArray();
            Check(selectors.Length == 6 && selectors.All(item => item.Kind == VariabeleValueKind.Number), "details expose a numeric selector for every PFD input");
            variables.Remove("Roll"); Pump();
            Check(attitude.Value("Roll").Source.Status.Contains("unavailable") && attitude.Effective("Roll") == 0, "missing numeric binding reports status and falls back to direct zero");
            variables.Set("Roll", "invalid"); Pump();
            Check(attitude.Value("Roll").Source.Status.Contains("invalid"), "wrong type binding remains invalid");
            variables.Set("Roll", 3d); Pump();
            Check(attitude.Value("Roll").Source.Status.Length == 0 && attitude.Effective("Roll") == 3, "restored numeric binding resumes");
            var dirty = 0; attitude.DocumentDataChanged += (_, _) => dirty++;
            attitude.Value("Pitch").DirectText = "14.5"; Pump();
            Check(attitude.Value("Pitch").Direct == 14.5 && dirty > 0, "direct fallback edits persist while a source is selected");
            attitude.Value("Pitch").Source.PropertyName = ""; Pump();
            Check(attitude.Effective("Pitch") == 14.5, "direct mode uses edited fallback");
            var saved = pfd.SaveDocumentData();
            var copy = (PfdViewModel)pfd.Copy();
            Check(copy.SaveDocumentData().GetRawText() == saved.GetRawText(), "PFD copy preserves all direct values and bindings");
            copy.OnDocumentItemDetached();
            var restored = new PfdViewModel(variables); restored.LoadDocumentData(saved);
            Check(restored.Value("Altitude").Source.PropertyName == "Plane.Altitude" && restored.Value("Airspeed").Effective == 220, "PFD settings restore and retain struct bindings");
            var invalid = JsonNode.Parse(saved.GetRawText())!;
            invalid["DirectValues"]!["Pitch"] = "invalid";
            using var invalidDocument = JsonDocument.Parse(invalid.ToJsonString());
            try { restored.LoadDocumentData(invalidDocument.RootElement); throw new InvalidOperationException("invalid PFD setting accepted"); } catch (System.IO.InvalidDataException) { }
            pfd.OnDocumentItemDetached();
            var displayedBeforeDetachChange = Descendants(instrument).OfType<TextBlock>().Select(item => item.Text).ToArray();
            variables.Set("Plane", new StructValue("Plane", new Dictionary<string, object?> { ["Airspeed"] = 300d, ["Altitude"] = 40000d, ["VerticalSpeed"] = 100d })); Pump();
            Check(Descendants(instrument).OfType<TextBlock>().Select(item => item.Text).SequenceEqual(displayedBeforeDetachChange), "detached PFD does not redraw variable changes");
            pfd.OnDocumentItemReattached(); Pump();
            Check(pfd.Effective("Airspeed") == 300 && Descendants(instrument).OfType<TextBlock>().Any(item => item.Text.Contains("300")), "reattachment applies current struct values");
        }
        finally { attitude.OnDocumentItemDetached(); compass.OnDocumentItemDetached(); pfd.OnDocumentItemDetached(); window.Close(); }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame(); var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; }; timer.Start(); Dispatcher.PushFrame(frame);
    }
    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
