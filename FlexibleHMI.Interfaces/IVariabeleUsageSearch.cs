namespace FlexibleHMI.Interfaces;

/// <summary>Finds and navigates to property references in the current document.</summary>
public interface IVariabeleUsageSearch
{
    /// <summary>Finds usages of the exact case-sensitive property name.</summary>
    IReadOnlyList<VariabeleUsage> FindUsages(string propertyName);

    /// <summary>Selects a usage's item if it is still in the current document.</summary>
    bool TrySelectUsage(VariabeleUsage usage);
}
