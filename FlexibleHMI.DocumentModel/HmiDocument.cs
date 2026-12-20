using System.Text.Json;

namespace FlexibleHMI.DocumentModel;

/// <summary>A read-only version 1 HMI document that retains all original JSON data.</summary>
public sealed class HmiDocument
{
    private const int MaximumItems = 100_000;
    private const int MaximumTreeDepth = 256;
    private readonly JsonElement _root;

    private HmiDocument(JsonElement root, IReadOnlyList<HmiItem> items)
    {
        _root = root;
        Items = items;
    }

    public IReadOnlyList<HmiItem> Items { get; }

    /// <summary>Gets the original saved variable records, or an undefined element for older documents.</summary>
    public JsonElement Properties => TryGetProperty(_root, "Properties", out var properties) ? properties : default;

    /// <summary>Parses and validates the document structure without discarding unknown fields or item kinds.</summary>
    public static async Task<HmiDocument> LoadAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var document = await JsonDocument.ParseAsync(stream, new JsonDocumentOptions { MaxDepth = 1024 }, cancellationToken);
        var root = document.RootElement.Clone();
        if (root.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("The selected file does not contain an HMI document.");
        if (!TryGetProperty(root, "Version", out var version) || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var number) || number != 1)
            throw new InvalidDataException("Only HMI document version 1 is supported.");
        if (!TryGetProperty(root, "Items", out var items) || items.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("The HMI document is missing its root items.");
        var count = 0;
        var parsed = ReadItems(items, 1, ref count);
        return new HmiDocument(root, parsed);
    }

    /// <summary>Writes the original document data, including unsupported items and unknown fields.</summary>
    public async Task WriteAsync(Stream destination, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destination);
        using var writer = new Utf8JsonWriter(destination, new JsonWriterOptions { Indented = true, MaxDepth = 1024 });
        _root.WriteTo(writer);
        await writer.FlushAsync(cancellationToken);
    }

    private static IReadOnlyList<HmiItem> ReadItems(JsonElement array, int depth, ref int count)
    {
        if (depth > MaximumTreeDepth && array.GetArrayLength() > 0)
            throw new InvalidDataException($"Tree depth exceeds the maximum of {MaximumTreeDepth}.");
        var result = new List<HmiItem>();
        foreach (var item in array.EnumerateArray())
        {
            if (++count > MaximumItems) throw new InvalidDataException($"The document exceeds the maximum of {MaximumItems} items.");
            if (item.ValueKind != JsonValueKind.Object || !TryGetProperty(item, "Kind", out var kind) || kind.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(kind.GetString()))
                throw new InvalidDataException("A document item is missing its kind.");
            if (!TryGetProperty(item, "Children", out var children) || children.ValueKind != JsonValueKind.Array)
                throw new InvalidDataException("A document item is missing its children collection.");
            var name = TryGetProperty(item, "Name", out var nameElement) && nameElement.ValueKind == JsonValueKind.String ? nameElement.GetString() : null;
            var childItems = ReadItems(children, depth + 1, ref count);
            result.Add(new HmiItem(kind.GetString()!, string.IsNullOrWhiteSpace(name) ? "No Name" : name, item, childItems));
        }
        return result.AsReadOnly();
    }

    private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
    {
        value = default;
        var found = false;
        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                found = true;
            }
        }
        return found;
    }
}

/// <summary>A document item retaining its original JSON, including control-specific settings.</summary>
public sealed record HmiItem(string Kind, string Name, JsonElement Raw, IReadOnlyList<HmiItem> Children);
