namespace FlexibleHMI.Interfaces;

/// <summary>Describes a property reference and its role in a document item.</summary>
public sealed record PropertyReference(string PropertyName, string Location)
{
    /// <summary>Gets the top-level property containing this reference, when resolved by its provider.</summary>
    public string? RootPropertyName { get; init; }

    /// <summary>Creates references for nonempty property names.</summary>
    public static IEnumerable<PropertyReference> From(params (string? Name, string Location)[] references) =>
        references.Where(reference => !string.IsNullOrWhiteSpace(reference.Name))
            .Select(reference => new PropertyReference(reference.Name!.Trim(), reference.Location));

    /// <summary>Annotates references with their resolved containing property.</summary>
    public static IEnumerable<PropertyReference> WithRoots(IEnumerable<PropertyReference> references, Func<string, string?> resolveRoot) =>
        references.Select(reference => reference with { RootPropertyName = resolveRoot(reference.PropertyName) });
}

/// <summary>Exposes the property references configured on a document item.</summary>
public interface IPropertyUsageProvider
{
    /// <summary>Returns the item's currently configured property references.</summary>
    IEnumerable<PropertyReference> GetPropertyReferences();
}

/// <summary>Describes a property reference in the current document.</summary>
public sealed record PropertyUsage(string ItemPath, string Location, TreeItemNode Item);

/// <summary>Finds and navigates to property references in the current document.</summary>
public interface IPropertyUsageSearch
{
    /// <summary>Finds usages of the exact case-sensitive property name.</summary>
    IReadOnlyList<PropertyUsage> FindUsages(string propertyName);

    /// <summary>Selects a usage's item if it is still in the current document.</summary>
    bool TrySelectUsage(PropertyUsage usage);
}
