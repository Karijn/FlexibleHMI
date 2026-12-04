using CommunityToolkit.Mvvm.ComponentModel;
using VariabeleManager.Interfaces;
using System.Windows;

namespace VUMeter.UI;

internal sealed class CaptionPlacementSource : ObservableObject
{
    private static readonly string[] Values = ["Above left", "Above center", "Above right", "Below left", "Below center", "Below right"];
    private readonly IVariableHandler _variables;
    private readonly Action _changed;
    private readonly bool _legacyDefault;
    private string _value, _propertyName = "";
    public CaptionPlacementSource(IVariableHandler variables, Action changed, bool legacyDefault = false)
    {
        _variables = variables; _changed = changed; _legacyDefault = legacyDefault;
        _value = legacyDefault ? "Original" : "Above left";
    }
    public IVariableHandler Variables => _variables;
    public IEnumerable<string> Choices => _legacyDefault ? new[] { "Original" }.Concat(Values) : Values;
    public string Value
    {
        get => _value;
        set { if (!Choices.Contains(value, StringComparer.Ordinal)) throw new ArgumentException("Choose a valid caption placement.", nameof(value)); if (SetProperty(ref _value, value)) Changed(); }
    }
    public string PropertyName { get => _propertyName; set { if (SetProperty(ref _propertyName, value?.Trim() ?? "")) Changed(); } }
    private string? BoundValue()
    {
        if (PropertyName.Length == 0) return null;
        string? text = null;
        if (VariabeleBinding.TryGet<string>(_variables, PropertyName, out var value)) text = value;
        else if (VariabeleBinding.TryGet<Controls.Interfaces.CaptionPlacement>(_variables, PropertyName, out var placement) && Enum.IsDefined(placement)) text = placement.ToString();
        if (string.IsNullOrWhiteSpace(text)) return null;
        static string Compact(string s) => s.Replace(" ", "", StringComparison.Ordinal).Replace("_", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal);
        var compact = Compact(text.Trim());
        return Values.FirstOrDefault(choice => string.Equals(Compact(choice), compact, StringComparison.OrdinalIgnoreCase));
    }
    public string Effective => PropertyName.Length != 0 ? BoundValue() ?? Value : Value;
    public string Status => PropertyName.Length != 0 && BoundValue() is null ? $"Property '{PropertyName}' must contain a valid placement; using the direct placement." : "";
    public bool IsOriginal => Effective == "Original";
    public bool IsExternal => !IsOriginal;
    public bool IsAbove => Effective.StartsWith("Above", StringComparison.Ordinal);
    public bool IsBelow => Effective.StartsWith("Below", StringComparison.Ordinal);
    public int TitleRow => IsBelow ? 3 : 0;
    public int SubtitleRow => IsBelow ? 4 : 1;
    public HorizontalAlignment Alignment => Effective.EndsWith("left", StringComparison.Ordinal) ? HorizontalAlignment.Left : Effective.EndsWith("right", StringComparison.Ordinal) ? HorizontalAlignment.Right : HorizontalAlignment.Center;
    public bool IsAffected(string name) => VariabeleBinding.IsAffected(PropertyName, name);
    private void Changed() { NotifyResolved(); _changed(); }
    public void NotifyResolved() { OnPropertyChanged(nameof(Effective)); OnPropertyChanged(nameof(Status)); OnPropertyChanged(nameof(IsOriginal)); OnPropertyChanged(nameof(IsExternal)); OnPropertyChanged(nameof(IsAbove)); OnPropertyChanged(nameof(IsBelow)); OnPropertyChanged(nameof(TitleRow)); OnPropertyChanged(nameof(SubtitleRow)); OnPropertyChanged(nameof(Alignment)); }
    public CaptionPlacementSettings Save() => new(Value, PropertyName);
    public bool IsValid(CaptionPlacementSettings? settings) => settings is null || (settings.Value is not null && Choices.Contains(settings.Value, StringComparer.Ordinal) && settings.PropertyName is not null);
    public void Load(CaptionPlacementSettings? settings)
    {
        if (!IsValid(settings)) throw new System.IO.InvalidDataException("Invalid caption placement.");
        Value = settings?.Value ?? (_legacyDefault ? "Original" : "Above left"); PropertyName = settings?.PropertyName ?? ""; NotifyResolved();
    }
}

internal sealed record CaptionPlacementSettings(string Value, string PropertyName = "");
