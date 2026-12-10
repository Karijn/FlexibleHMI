using FlexibleHMI.Interfaces;
using FlexibleHMI.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace FlexibleHMI.Services;

/// <summary>Searches the current document's items for explicitly reported property references.</summary>
public sealed class VariabeleUsageSearch(IServiceProvider services) : IVariabeleUsageSearch
{
    /// <inheritdoc />
    public IReadOnlyList<VariabeleUsage> FindUsages(string propertyName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);
        var results = new List<VariabeleUsage>();
        var mainWindow = services.GetRequiredService<MainWindowViewModel>();
        Visit(mainWindow.DocumentSize, mainWindow.DocumentSize.Name, propertyName, results);
        foreach (var root in mainWindow.RootItems)
        {
            Visit(root, root.Name, propertyName, results);
        }
        return results;
    }

    /// <inheritdoc />
    public bool TrySelectUsage(VariabeleUsage usage)
    {
        ArgumentNullException.ThrowIfNull(usage);
        var mainWindow = services.GetRequiredService<MainWindowViewModel>();
        if (ReferenceEquals(usage.Item, mainWindow.DocumentSize))
        {
            mainWindow.ShowDocumentProperties();
            return true;
        }
        if (!ContainsItem(mainWindow.RootItems, usage.Item)) return false;
        mainWindow.SelectAndRevealTreeItem(usage.Item);
        return true;
    }

    private static bool ContainsItem(IEnumerable<TreeItemNode> nodes, TreeItemNode item) =>
        nodes.Any(node => ReferenceEquals(node, item) || ContainsItem(node.Children, item));

    private static void Visit(TreeItemNode node, string path, string propertyName, List<VariabeleUsage> results)
    {
        if (node is IVariabeleUsageProvider provider)
        {
            foreach (var reference in provider.GetPropertyReferences())
            {
                if (string.Equals(reference.PropertyName, propertyName, StringComparison.Ordinal) ||
                    string.Equals(reference.RootPropertyName, propertyName, StringComparison.Ordinal))
                {
                    results.Add(new VariabeleUsage(path, reference.Location, node));
                }
            }
        }

        foreach (var child in node.Children)
        {
            Visit(child, $"{path} / {child.Name}", propertyName, results);
        }
    }
}
