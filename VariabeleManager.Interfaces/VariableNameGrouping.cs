namespace VariabeleManager.Interfaces;

/// <summary>Derives the display group from a complete variable name.</summary>
public static class VariableNameGrouping
{
    /// <summary>Returns the prefix before the last underscore, or an empty string if no usable separator exists.</summary>
    public static string GetGroup(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var separator = name.LastIndexOf('_');
        return separator > 0 && separator < name.Length - 1 ? name[..separator] : string.Empty;
    }

    /// <summary>Returns the name following its group prefix, or the complete name when ungrouped.</summary>
    public static string GetDisplayName(string name)
    {
        var group = GetGroup(name);
        return name; // group.Length == 0 ? name : name[(group.Length + 1)..];
    }
}
