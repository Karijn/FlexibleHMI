using FlexibleHMI.Interfaces;
using FlexibleHMI.Views;
using System.IO;
using System.Text.Json;

namespace FlexibleHMI.Services;

/// <summary>Persists HMI trees and document properties in versioned JSON files.</summary>
public sealed class TreeDocumentService : ITreeDocumentService
{
    private const int CurrentDocumentVersion = 1;
    private const int MaximumTreeDepth = 256;
    private const int MaximumItemCount = 100_000;

    private readonly ITreeDocumentVariabeles _treeDocumentProperties;

    /// <summary>Initializes a document service using the registered item creators and property provider.</summary>
    /// <param name="creators">The creators keyed by tree-item kind.</param>
    /// <param name="treeDocumentProperties">The provider for document-level properties.</param>
    public TreeDocumentService(
        IDictionary<string, TreeItemOption> creators,
        ITreeDocumentVariabeles treeDocumentProperties)
    {
        _creators = creators;
        _treeDocumentProperties = treeDocumentProperties;
    }

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };
    private static IDictionary<string, TreeItemOption>? _creators;

    /// <inheritdoc/>
    public string? Save(IReadOnlyCollection<TreeItemNode> items, string? currentFilePath, bool saveAs, DocumentSizeSettings size)
    {
        var path = !saveAs && !string.IsNullOrWhiteSpace(currentFilePath)
            ? currentFilePath
            : ThemedFileDialog.ShowSave(currentFilePath);

        if (path is null)
        {
            return null;
        }

        var document = new HmiTreeDocument
        {
            Version = CurrentDocumentVersion,
            Items = items.Select(ToDocumentItem).ToList(),
            Properties = _treeDocumentProperties.GetVariabeles().ToList(),
            Width = size.Width, Height = size.Height,
            WidthSource = size.WidthSource, HeightSource = size.HeightSource
        };

        var json = JsonSerializer.Serialize(document, SerializerOptions);
        File.WriteAllText(path, json);
        return path;
    }

    /// <inheritdoc/>
    public LoadedTreeDocument? Load()
    {
        var path = ThemedFileDialog.ShowOpen();
        return path is null ? null : Load(path);
    }

    /// <inheritdoc/>
    public LoadedTreeDocument Load(string filePath)
    {
        var json = File.ReadAllText(filePath);
        var document = JsonSerializer.Deserialize<HmiTreeDocument>(json, SerializerOptions)
            ?? throw new InvalidDataException("The selected file does not contain a tree document.");

        if (document.Version != CurrentDocumentVersion)
        {
            throw new InvalidDataException($"Unsupported HMI document version: {document.Version}.");
        }

        if (document.Items is null)
        {
            throw new InvalidDataException("The HMI document is missing its root items.");
        }

        if (document.Width.HasValue != document.Height.HasValue ||
            (document.Width.HasValue && (!double.IsFinite(document.Width.Value) || document.Width.Value <= 0 || !double.IsFinite(document.Height!.Value) || document.Height.Value <= 0)) ||
            (!document.Width.HasValue && (!string.IsNullOrEmpty(document.WidthSource) || !string.IsNullOrEmpty(document.HeightSource))))
            throw new InvalidDataException("Invalid document dimensions.");
        var size = document.Width.HasValue ? new DocumentSizeSettings(document.Width.Value, document.Height!.Value, document.WidthSource, document.HeightSource) : null;
        var itemCount = 0;
        var items = new List<TreeItemNode>(document.Items.Count);
        foreach (var item in document.Items)
        {
            var node = FromDocumentItem(item, 1, ref itemCount);
            if (node is not null)
            {
                items.Add(node);
            }
        }

        return new LoadedTreeDocument(filePath, items, document.Properties ?? [], size);
    }

    private static HmiTreeItem ToDocumentItem(TreeItemNode item)
    {
        var documentItem = new HmiTreeItem
        {
            Kind = item.Kind,
            Name = item.Name,
            Description = item.Description,
            Children = item.Children.Select(ToDocumentItem).ToList()
        };

        if (item is ITreeItemDocumentData documentData)
        {
            documentItem.Data = documentData.SaveDocumentData();
        }

        return documentItem;
    }

    private static TreeItemNode? FromDocumentItem(HmiTreeItem? item, int depth, ref int itemCount)
    {
        if (item is null)
        {
            throw new InvalidDataException("The HMI document contains a missing tree item.");
        }

        if (depth > MaximumTreeDepth)
        {
            throw new InvalidDataException($"Tree depth exceeds the maximum of {MaximumTreeDepth}.");
        }

        if (++itemCount > MaximumItemCount)
        {
            throw new InvalidDataException($"The document exceeds the maximum of {MaximumItemCount} items.");
        }

        if (string.IsNullOrWhiteSpace(item.Name))
        {
            item.Name = "No Name";
            //throw new InvalidDataException("Tree item names cannot be empty.");
        }

        if (item.Children is null)
        {
            throw new InvalidDataException($"Tree item '{item.Name}' is missing its children collection.");
        }

        string kind = item.Kind;
        TreeItemNode? node = null;
        if (_creators?.TryGetValue(kind, out TreeItemOption? creator) == true)
        {
            node = creator.Create();
            node.Name = creator.Name;
            if (item.Data is { ValueKind: not JsonValueKind.Undefined } data)
            {
                if (node is not ITreeItemDocumentData documentData)
                {
                    throw new InvalidDataException($"Tree item '{item.Name}' does not support saved item data.");
                }

                documentData.LoadDocumentData(data);
            }

            //node = item.Kind switch
            //{
            //    "leaf" => new LeafItemNode() { Name = item.Name, Description = item.Description },
            //    "singleChild" => new SingleChildItemNode() { Name = item.Name, Description = item.Description },
            //    "collection" => new CollectionItemNode() { Name = item.Name, Description = item.Description },
            //    "grid" => new GridItemNode() { Name = item.Name, Description = item.Description },
            //    "Vu meter" => new VuMeterNode() { Name = item.Name, Description = item.Description },
            //    _ => throw new InvalidDataException($"Unsupported tree item kind '{item.Kind}'.")
            //};

            foreach (var child in item.Children)
            {
                var childNode = FromDocumentItem(child, depth + 1, ref itemCount);
                try
                {
                    if (childNode is not null)
                    {
                        node.Children.Add(childNode);
                    }
                }
                catch (InvalidOperationException exception)
                {
                    throw new InvalidDataException($"Tree item '{item.Name}' has too many children.", exception);
                }
            }
        }
        return node;
    }

    private sealed class HmiTreeDocument
    {
        public HmiTreeDocument()
        {
        }

        public int Version { get; set; }

        public List<HmiTreeItem>? Items { get; set; }

        public List<TreeDocumentVariabele>? Properties { get; set; } = [];

        public double? Width { get; set; }
        public double? Height { get; set; }
        public string? WidthSource { get; set; }
        public string? HeightSource { get; set; }
    }

    private sealed class HmiTreeItem
    {
        public HmiTreeItem()
        {
        }

        public string Kind { get; set; } = "";

        public string Name { get; set; } = "";

        public string Description { get; set; } = "";

        public List<HmiTreeItem>? Children { get; set; }

        public JsonElement? Data { get; set; }
    }
}
