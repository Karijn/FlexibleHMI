using System.ComponentModel;
using System.IO;
using VariabeleManager.Interfaces;

namespace Controls.UI;

/// <summary>Provides an optional direct or property-bound caption color.</summary>
public sealed class CaptionColorSource : INotifyPropertyChanged
{
    private readonly IVariableHandler _variables;
    private readonly Action _changed;
    private string _value = "Black", _propertyName = "";
    private bool _configured;
    public CaptionColorSource(IVariableHandler variables, Action changed) { _variables = variables ?? throw new ArgumentNullException(nameof(variables)); _changed = changed ?? throw new ArgumentNullException(nameof(changed)); }
    public event PropertyChangedEventHandler? PropertyChanged;
    public string Value
    {
        get => _value;
        set
        {
            if (!ColorValue.TryParse(value, out _)) throw new ArgumentException("Invalid caption color.", nameof(value));
            if (_value == value && _configured) return;
            _value = value; _configured = true; Changed();
        }
    }
    public string PropertyName
    {
        get => _propertyName;
        set
        {
            value = value?.Trim() ?? "";
            if (_propertyName == value) return;
            _propertyName = value; _configured = true; Changed();
        }
    }
    public bool Configured
    {
        get => _configured;
        set { if (_configured != value) { _configured = value; Changed(); } }
    }
    public string Effective => PropertyName.Length != 0 && VariabeleBinding.TryGet<System.Drawing.Color>(_variables, PropertyName, out var color) ? ColorValue.Format(color) : Value;
    public string Status => PropertyName.Length != 0 && !VariabeleBinding.TryGet<System.Drawing.Color>(_variables, PropertyName, out _) ? $"Property '{PropertyName}' must be an available Color; using the direct color." : "";
    private void Changed() { NotifyResolved(); _changed(); }
    public void NotifyResolved()
    {
        foreach (var name in new[] { nameof(Value), nameof(PropertyName), nameof(Configured), nameof(Effective), nameof(Status) }) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
    public CaptionColorSettings Save() => new(Value, PropertyName, Configured);
    public static bool IsValid(CaptionColorSettings? settings) => settings is null || (ColorValue.TryParse(settings.Value, out _) && settings.PropertyName is not null);
    public void Load(CaptionColorSettings? settings)
    {
        if (!IsValid(settings)) throw new InvalidDataException("Invalid caption color settings.");
        var loaded = settings is null ? new CaptionColorSettings("Black", "", false) : settings with { PropertyName = settings.PropertyName.Trim() };
        var changed = Save() != loaded;
        _configured = loaded.Configured;
        _value = loaded.Value;
        _propertyName = loaded.PropertyName;
        NotifyResolved();
        if (changed) _changed();
    }
}

/// <summary>Persisted direct and property-bound caption color.</summary>
public sealed record CaptionColorSettings(string Value, string PropertyName = "", bool Configured = true);
