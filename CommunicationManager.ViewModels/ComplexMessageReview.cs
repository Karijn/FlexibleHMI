using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VariabeleManager.Interfaces;
using System.Collections.ObjectModel;
using System.Text.Json;

namespace CommunicationManager.ViewModels;

/// <summary>Editable field in a proposed incoming struct definition.</summary>
public sealed partial class ComplexMessageField : ObservableObject
{
    /// <summary>Creates a proposed field.</summary>
    public ComplexMessageField(string name, string typeName) { _name = name; _typeName = typeName; }
    /// <summary>Gets or sets the JSON field name.</summary>
    [ObservableProperty] private string _name;
    /// <summary>Gets or sets the field type.</summary>
    [ObservableProperty] private string _typeName;
}

/// <summary>Editable proposed struct definition.</summary>
public sealed partial class ComplexMessageStruct : ObservableObject
{
    /// <summary>Creates a proposed struct.</summary>
    public ComplexMessageStruct(string name) { _name = name; }
    /// <summary>Gets or sets the struct type name.</summary>
    [ObservableProperty] private string _name;
    /// <summary>Gets the proposed fields.</summary>
    public ObservableCollection<ComplexMessageField> Fields { get; } = [];
    [RelayCommand] private void AddField() => Fields.Add(new ComplexMessageField("", ""));
    [RelayCommand] private void RemoveField(ComplexMessageField? field) { if (field is not null) Fields.Remove(field); }
    internal StructTypeDefinition ToDefinition() => new(Name.Trim(), Fields.Select(field => new StructFieldDefinition(field.Name.Trim(), field.TypeName.Trim())).ToArray());
}

/// <summary>Holds the initial incoming value and an editable proposed property schema.</summary>
public sealed partial class ComplexMessageReview : ObservableObject
{
    private readonly HashSet<string> _reservedNames;
    private readonly string _arraySuffix;
    private IReadOnlyList<StructTypeDefinition> _existingDefinitions = [];
    private string _proposedTypeName = "";
    private bool _refreshingExistingTypes;

    /// <summary>Creates a review and proposes a type for the received argument.</summary>
    public ComplexMessageReview(string externalName, string json, bool isComplex, IReadOnlyList<StructTypeDefinition> existing, string? propertyName = null)
    {
        ExternalName = externalName;
        PropertyName = propertyName ?? externalName;
        Json = json;
        IsComplex = isComplex;
        _arraySuffix = isComplex ? GetArraySuffix(json) : "";
        RefreshExistingTypes(existing);
        _reservedNames = existing.Select(item => item.Name).ToHashSet(StringComparer.Ordinal);
        _reservedNames.UnionWith(["Integer", "Double", "Boolean", "String", "DateTime", "TimeSpan", "Color"]);
        if (isComplex)
        {
            using var document = JsonDocument.Parse(json);
            TypeName = Infer(document.RootElement, externalName + "Type");
        }
        else TypeName = global::CommunicationManager.CommunicationManager.InferScalarType(json);
    }

    /// <summary>Gets whether the argument is a JSON object or array.</summary>
    public bool IsComplex { get; }
    /// <summary>Gets the protocol name.</summary>
    public string ExternalName { get; }
    /// <summary>Gets the proposed property name.</summary>
    public string PropertyName { get; }
    /// <summary>Gets the first message held for review.</summary>
    public string Json { get; }
    /// <summary>Gets whether the scalar value can also be interpreted as a Boolean.</summary>
    public bool CanChooseBinaryBoolean => !IsComplex && Json is "0" or "1";
    /// <summary>Gets or sets the complete property type, including array suffixes.</summary>
    [ObservableProperty] private string _typeName = "";
    /// <summary>Gets or sets whether to use an existing struct definition instead of proposed definitions.</summary>
    [ObservableProperty] private bool _useExistingStructType;
    /// <summary>Gets or sets the selected existing struct type.</summary>
    [ObservableProperty] private string? _selectedExistingStructType;
    /// <summary>Gets available existing struct type names.</summary>
    public ObservableCollection<string> ExistingStructTypes { get; } = [];
    /// <summary>Gets whether the received value is an array that can be mapped to struct fields.</summary>
    public bool CanMapArrayToStruct => IsComplex && _arraySuffix.Length > 0;
    /// <summary>Gets or sets whether to map array indexes to fields of a single struct.</summary>
    [ObservableProperty] private bool _mapArrayToStruct;
    /// <summary>Gets the editable array field mapping.</summary>
    [ObservableProperty] private ArrayStructMappingViewModel? _arrayMapping;
    /// <summary>Gets or sets review validation feedback.</summary>
    [ObservableProperty] private string _error = "";
    /// <summary>Gets all editable proposed struct definitions.</summary>
    public ObservableCollection<ComplexMessageStruct> Structs { get; } = [];

    partial void OnUseExistingStructTypeChanged(bool value)
    {
        if (value)
        {
            _proposedTypeName = TypeName;
            TypeName = SelectedExistingStructType is null ? "" : SelectedExistingStructType + (MapArrayToStruct ? "" : _arraySuffix);
        }
        else TypeName = _proposedTypeName;
        Error = "";
    }

    partial void OnSelectedExistingStructTypeChanged(string? value)
    {
        if (_refreshingExistingTypes) return;
        if (UseExistingStructType) TypeName = value is null ? "" : value + (MapArrayToStruct ? "" : _arraySuffix);
        var definition = _existingDefinitions.FirstOrDefault(item => item.Name == value);
        ArrayMapping = definition is null ? null : new ArrayStructMappingViewModel(definition.Fields.Select((field, index) => new global::CommunicationManager.Interfaces.CommunicationArrayFieldMapping(field.Name, index)));
    }

    partial void OnMapArrayToStructChanged(bool value)
    {
        if (UseExistingStructType) TypeName = SelectedExistingStructType is null ? "" : SelectedExistingStructType + (value ? "" : _arraySuffix);
        Error = "";
    }

    internal void RefreshExistingTypes(IReadOnlyList<StructTypeDefinition> definitions)
    {
        _existingDefinitions = definitions;
        var names = definitions.Select(item => item.Name).OrderBy(name => name, StringComparer.Ordinal).ToArray();
        if (ExistingStructTypes.SequenceEqual(names)) return;
        var selected = SelectedExistingStructType;
        _refreshingExistingTypes = true;
        try
        {
            ExistingStructTypes.Clear();
            foreach (var name in names) ExistingStructTypes.Add(name);
            SelectedExistingStructType = names.Contains(selected, StringComparer.Ordinal) ? selected : null;
        }
        finally { _refreshingExistingTypes = false; }
        if (selected is not null && SelectedExistingStructType is null) OnSelectedExistingStructTypeChanged(null);
    }

    private static string GetArraySuffix(string json)
    {
        using var document = JsonDocument.Parse(json);
        var value = document.RootElement;
        var suffix = "";
        while (value.ValueKind == JsonValueKind.Array)
        {
            suffix += "[]";
            if (value.GetArrayLength() == 0) break;
            value = value[0];
        }
        return suffix;
    }

    [RelayCommand(CanExecute = nameof(CanChooseBinaryBoolean))]
    private void ChooseBinaryBoolean() => TypeName = "Boolean";
    [RelayCommand]
    private void AddStruct() => Structs.Add(new ComplexMessageStruct(UniqueName(ExternalName + "Type")));
    [RelayCommand]
    private void RemoveStruct(ComplexMessageStruct? definition) { if (definition is not null) Structs.Remove(definition); }

    private string Infer(JsonElement value, string suggestedName)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                var definition = new ComplexMessageStruct(UniqueName(suggestedName));
                Structs.Add(definition);
                foreach (var field in value.EnumerateObject())
                    definition.Fields.Add(new ComplexMessageField(field.Name, Infer(field.Value, definition.Name + "_" + field.Name)));
                return definition.Name;
            case JsonValueKind.Array:
                var items = value.EnumerateArray().ToArray();
                if (items.Length == 0)
                {
                    Error = "Empty arrays need an explicit element type.";
                    return "[]";
                }
                var elementType = Infer(items[0], suggestedName + "Item");
                if (elementType == "Integer" && items.Any(item => item.ValueKind == JsonValueKind.Number && !item.TryGetInt32(out _))) elementType = "Double";
                return elementType + "[]";
            case JsonValueKind.Number:
                return value.TryGetInt32(out _) ? "Integer" : "Double";
            case JsonValueKind.True:
            case JsonValueKind.False:
                return "Boolean";
            case JsonValueKind.String:
                return "String";
            default:
                Error = "Null values cannot be represented; review the schema and incoming value.";
                return "";
        }
    }

    private string UniqueName(string suggested)
    {
        var name = new string(suggested.Select(character => char.IsLetterOrDigit(character) || character == '_' ? character : '_').ToArray());
        if (string.IsNullOrWhiteSpace(name)) name = "MessageType";
        var candidate = name;
        for (var index = 2; !_reservedNames.Add(candidate); index++) candidate = name + index;
        return candidate;
    }
}
