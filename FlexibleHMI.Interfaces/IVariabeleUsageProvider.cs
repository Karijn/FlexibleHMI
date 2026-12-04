namespace FlexibleHMI.Interfaces;

/// <summary>Exposes the variabele references configured on a document item.</summary>
public interface IVariabeleUsageProvider
{
    /// <summary>Returns the item's currently configured variabele references.</summary>
    IEnumerable<VariabeleReference> GetPropertyReferences();
}

/// <summary>Describes a variabele reference in the current document.</summary>
public sealed record VariabeleUsage(string ItemPath, string Location, TreeItemNode Item);
