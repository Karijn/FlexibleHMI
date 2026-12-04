namespace VariabeleManager.Interfaces;

/// <summary>Resolves top-level variabeles and fields of document-backed structs.</summary>
public static class VariabeleBinding
{
    /// <summary>Lists available top-level properties and unambiguous struct fields of the requested type.</summary>
    public static IEnumerable<string> GetNames<T>(IVariableHandler variables)
    {
        var names = variables.GetVariableNames().ToArray();
        var topLevel = names.ToHashSet(StringComparer.Ordinal);
        var results = new HashSet<string>(variables.GetVariableNames<T>(), StringComparer.Ordinal);
        foreach (var name in names)
            if (variables.TryGet<StructValue>(name, out var value) && value is not null)
                AddFields<T>(name, value, topLevel, results);
        return results.Where(name => TryGet<T>(variables, name, out _)).ToArray();
    }

    private static void AddFields<T>(string prefix, StructValue value, HashSet<string> topLevel, HashSet<string> results)
    {
        foreach (var field in value.Fields)
        {
            var name = prefix + "." + field.Key;
            if (topLevel.Contains(name)) continue;
            if (field.Value is T && TryResolveField(value, field.Key, out _)) results.Add(name);
            if (field.Value is StructValue nested) AddFields<T>(name, nested, topLevel, results);
        }
    }

    /// <summary>Reads a property or struct field, preferring an exact top-level property name.</summary>
    public static bool TryGet<T>(IVariableHandler variables, string name, out T? value)
    {
        value = default;
        if (string.IsNullOrWhiteSpace(name)) return false;
        if (variables.GetVariableNames().Contains(name, StringComparer.Ordinal)) return variables.TryGet(name, out value);
        if (!TryResolveRoot(variables, name, out _, out var structure, out var path) || !TryResolveField(structure, path, out var field) || field is not T typed) return false;
        value = typed;
        return true;
    }

    /// <summary>Writes an existing field atomically, or writes an existing top-level property.</summary>
    public static bool TrySet<T>(IVariableHandler variables, string name, T value)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        if (variables.GetVariableNames().Contains(name, StringComparer.Ordinal))
        {
            if (!variables.TryGet<T>(name, out _)) return false;
            variables.Set(name, value);
            return true;
        }
        if (!TryResolveRoot(variables, name, out var root, out _, out var path)) return false;
        return variables.TrySetStructField(root, path, value);
    }

    /// <summary>Tests whether a change to a root property can affect a binding.</summary>
    public static bool IsAffected(string binding, string changedName) =>
        string.Equals(binding, changedName, StringComparison.Ordinal) ||
        (!string.IsNullOrEmpty(changedName) && binding.StartsWith(changedName + ".", StringComparison.Ordinal));

    /// <summary>Returns the existing top-level property from which a binding resolves, if any.</summary>
    public static string? GetRootName(IVariableHandler variables, string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        if (variables.GetVariableNames().Contains(name, StringComparer.Ordinal)) return name;
        return TryResolveRoot(variables, name, out var root, out _, out _) ? root : null;
    }

    private static bool TryResolveRoot(IVariableHandler variables, string name, out string root, out StructValue structure, out string path)
    {
        for (var index = name.LastIndexOf('.'); index > 0; index = name.LastIndexOf('.', index - 1))
        {
            root = name[..index];
            if (variables.TryGet<StructValue>(root, out var candidate) && candidate is not null && TryResolveField(candidate, name[(index + 1)..], out _))
            {
                structure = candidate;
                path = name[(index + 1)..];
                return true;
            }
        }
        root = path = "";
        structure = null!;
        return false;
    }

    /// <summary>Resolves a field path within a struct, preferring exact field names.</summary>
    public static bool TryResolveField(StructValue structure, string path, out object? value)
    {
        if (structure.Fields.TryGetValue(path, out value)) return true;
        for (var index = path.LastIndexOf('.'); index > 0; index = path.LastIndexOf('.', index - 1))
            if (structure.Fields.TryGetValue(path[..index], out var child) && child is StructValue nested && TryResolveField(nested, path[(index + 1)..], out value)) return true;
        value = null;
        return false;
    }
}
