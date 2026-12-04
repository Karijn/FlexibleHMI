using CommunicationManager.Interfaces;
using VariabeleManager.Interfaces;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CommunicationManager;

internal static class ArrayStructConversion
{
    internal static void Validate(CommunicationArrayStructMapping mapping, StructTypeDefinition definition)
    {
        if (mapping.Fields is null || mapping.Fields.Count == 0 || mapping.Fields.Any(field => field is null || string.IsNullOrWhiteSpace(field.FieldName) || field.Index is < 0 or > 4095))
            throw new InvalidDataException("Array mappings need field names and indexes between 0 and 4095.");
        if (mapping.Fields.Select(field => field.FieldName).Distinct(StringComparer.Ordinal).Count() != mapping.Fields.Count ||
            mapping.Fields.Select(field => field.Index).Distinct().Count() != mapping.Fields.Count)
            throw new InvalidDataException("Each struct field and array index must be mapped only once.");
        if (mapping.Fields.Count != definition.Fields.Count || definition.Fields.Any(field => !mapping.Fields.Any(item => item.FieldName == field.Name)))
            throw new InvalidDataException($"The array mapping must cover every field in struct '{definition.Name}'.");
    }

    internal static string ToObject(string json, CommunicationArrayStructMapping mapping, StructTypeDefinition definition)
    {
        Validate(mapping, definition);
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array) throw new InvalidDataException("The mapped value must be a JSON array.");
        var array = document.RootElement;
        var result = new JsonObject();
        foreach (var field in mapping.Fields)
        {
            if (field.Index >= array.GetArrayLength()) throw new InvalidDataException($"Array index {field.Index} for field '{field.FieldName}' is missing.");
            result.Add(field.FieldName, JsonNode.Parse(array[field.Index].GetRawText()));
        }
        return result.ToJsonString();
    }

    internal static string ToArray(string json, CommunicationArrayStructMapping mapping, StructTypeDefinition definition)
    {
        Validate(mapping, definition);
        using var document = JsonDocument.Parse(json);
        var result = new JsonArray();
        var fields = mapping.Fields.ToDictionary(field => field.Index);
        for (var index = 0; index <= fields.Keys.Max(); index++)
            result.Add(fields.TryGetValue(index, out var field) ? JsonNode.Parse(document.RootElement.GetProperty(field.FieldName).GetRawText()) : null);
        return result.ToJsonString();
    }
}
