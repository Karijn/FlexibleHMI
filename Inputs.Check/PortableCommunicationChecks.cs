using CommunicationManager.ViewModels;
using FlexibleHMI.DocumentProperties;
using VariabeleManager;
using VariabeleManager.Interfaces;

internal static class PortableCommunicationChecks
{
    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }

    public static void Run()
    {
        var log = new CommunicationLogViewModel();
        var incoming = new CommunicationLogEntry(DateTime.Now, "serial", "Incoming", "!speed:4");
        var outgoing = new CommunicationLogEntry(DateTime.Now, "serial", "Outgoing", "!speed:5");
        var mqtt = new CommunicationLogEntry(DateTime.Now, "mqtt", "Incoming", "payload") { Topic = "sensor/temp" };
        Check(log.SelectedMessages == "No items", "empty log filter summary");
        log.Messages.Add(incoming); log.Messages.Add(outgoing); log.Messages.Add(mqtt);
        Check(log.MessageTypeFilters.SequenceEqual(["All message types", "Incoming", "Outgoing"]), "log discovers message directions");
        Check(log.MessageNameFilters.Count == 3 && mqtt.ExternalName == "sensor/temp" && log.Messages.All(log.IsVisible), "log discovers serial and MQTT names");
        int changes = 0; log.FilterChanged += (_, _) => changes++;
        log.MessageNameFilters.Single(filter => filter.Direction == "Incoming" && filter.ExternalName == "speed").IsChecked = false;
        Check(!log.IsVisible(incoming) && log.IsVisible(outgoing) && log.SelectedMessages == "Multiple items", "name filters are direction-specific");
        log.SelectedMessageTypeFilter = "Outgoing";
        Check(log.IsVisible(outgoing) && !log.IsVisible(mqtt) && changes == 2, "direction and name filters combine");
        log.DeselectAllMessageNamesCommand.Execute(null);
        Check(!log.Messages.Any(log.IsVisible) && log.SelectedMessages == "No items", "deselect all hides messages");
        log.SelectAllMessageNamesCommand.Execute(null); log.SelectedMessageTypeFilter = CommunicationLogViewModel.AllMessageTypes;
        Check(log.Messages.All(log.IsVisible) && log.SelectedMessages == "All items", "select all restores messages");

        var variables = new VariableHandler();
        variables.Set("size", 50); variables.Set("zero", 0d); variables.Set("invalid", double.NaN); variables.Set("show", true);
        variables.Set("nested", new StructValue("T", new Dictionary<string, object?> { ["width"] = 42d, ["show"] = false }));
        Check(DocumentPropertyResolver.TryGetNumber(variables, "size", false, out var value) && value == 50, "integer size resolves");
        Check(!DocumentPropertyResolver.TryGetNumber(variables, "zero", false, out _) && DocumentPropertyResolver.TryGetNumber(variables, "zero", true, out _), "zero allowed only for nonnegative dimensions");
        Check(!DocumentPropertyResolver.TryGetNumber(variables, "invalid", true, out _) && !DocumentPropertyResolver.TryGetNumber(variables, "missing", true, out _), "invalid and missing dimensions rejected");
        Check(DocumentPropertyResolver.TryGetNumber(variables, "nested.width", false, out value) && value == 42 && DocumentPropertyResolver.TryGetBoolean(variables, "nested.show", out var show) && !show, "nested fields resolve");
        Check(DocumentPropertyResolver.TryGetBoolean(variables, "show", out show) && show && !DocumentPropertyResolver.TryGetBoolean(variables, "size", out _), "boolean type validation");
    }
}
