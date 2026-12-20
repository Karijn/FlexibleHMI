using CommunicationManager.Interfaces;
using VariabeleManager.Interfaces;

namespace CommunicationManager;

/// <summary>Parses the MAUI editor's simple serial mapping format.</summary>
public static class SerialMappingText
{
    public static IReadOnlyList<CommunicationPropertyRoute> Parse(string text, bool sendUpdates, IVariableHandler variables)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(variables);
        var routes = new List<CommunicationPropertyRoute>();
        foreach (var line in text.Split('\n'))
        {
            var entry = line.Trim();
            if (entry.Length == 0) continue;
            int separator = entry.IndexOf('=');
            if (separator <= 0 || separator == entry.Length - 1) throw new InvalidDataException("Each mapping must have the form external-name=variable-name.");
            string external = entry[..separator].Trim(), property = entry[(separator + 1)..].Trim();
            if (external.Length == 0 || property.Length == 0) throw new InvalidDataException("Each mapping must have a nonempty external name and variable name.");
            if (!variables.TryGet<object>(property, out var value) || value is null) throw new InvalidDataException($"Variable '{property}' does not exist.");
            routes.Add(new CommunicationPropertyRoute(external, property, sendUpdates));
        }
        return routes.AsReadOnly();
    }
}
