using CommunityToolkit.Mvvm.ComponentModel;
using CommunicationManager.Interfaces;
using System.Collections.ObjectModel;

namespace CommunicationManager.ViewModels;

/// <summary>One field and its zero-based position in a received array.</summary>
public sealed partial class ArrayStructFieldViewModel : ObservableObject
{
    /// <summary>Creates a field mapping.</summary>
    public ArrayStructFieldViewModel(string fieldName, int index) { FieldName = fieldName; _index = index.ToString(System.Globalization.CultureInfo.InvariantCulture); }
    /// <summary>Gets the struct field name.</summary>
    public string FieldName { get; }
    /// <summary>Gets or sets the zero-based array index as editable text.</summary>
    [ObservableProperty] private string _index;
}

/// <summary>Editable array-to-struct mapping for a connection route.</summary>
public sealed partial class ArrayStructMappingViewModel : ObservableObject
{
    /// <summary>Creates a mapping from its saved settings.</summary>
    public ArrayStructMappingViewModel(IEnumerable<CommunicationArrayFieldMapping> fields, bool sendAsArray = false)
    {
        foreach (var field in fields) Fields.Add(new ArrayStructFieldViewModel(field.FieldName, field.Index));
        SendAsArray = sendAsArray;
    }

    /// <summary>Gets the field mappings.</summary>
    public ObservableCollection<ArrayStructFieldViewModel> Fields { get; } = [];
    /// <summary>Gets or sets whether outgoing values use array format rather than JSON objects.</summary>
    [ObservableProperty] private bool _sendAsArray;
    internal CommunicationArrayStructMapping ToMapping() => new(Fields.Select(field =>
    {
        if (!int.TryParse(field.Index, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var index) || index > 4095)
            throw new System.IO.InvalidDataException($"Enter an array index from 0 to 4095 for '{field.FieldName}'.");
        return new CommunicationArrayFieldMapping(field.FieldName, index);
    }).ToArray(), SendAsArray);
}
