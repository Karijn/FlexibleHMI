using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using VariabeleManager.Interfaces;

namespace LedBarControl;

/// <summary>A validated literal or Variable Manager source for a meter setting.</summary>
public sealed class LedBarSource : ObservableObject
{
    private readonly Action _changed;
    private readonly Func<string, bool> _valid;
    private readonly Func<string, string?> _resolve;
    private Func<string, System.Windows.Media.Brush?>? _resolveBrush;
    private System.Windows.Media.Brush? _effectiveBrush;
    private readonly string _description;
    private readonly bool _numeric;
    private string _text, _propertyName = "", _status = "", _inputStatus = "";

    internal LedBarSource(string initial, string description, Func<string, bool> valid, Func<string, string?> resolve, Action changed, bool numeric = false)
    {
        _text = initial; _description = description; _valid = valid; _resolve = resolve; _changed = changed; _numeric = numeric;
    }

    public string Text
    {
        get => _numeric ? double.Parse(_text, CultureInfo.InvariantCulture).ToString("R", CultureInfo.CurrentCulture) : _text;
        set
        {
            string normalized = value;
            if (_numeric)
            {
                if (!double.TryParse(value, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var number)) { _inputStatus = $"Enter {_description}."; Refresh(); return; }
                normalized = number.ToString("R", CultureInfo.InvariantCulture);
            }
            if (!_valid(normalized)) { _inputStatus = $"Enter {_description}."; Refresh(); return; }
            _inputStatus = "";
            if (SetProperty(ref _text, normalized)) { Refresh(); _changed(); }
            else Refresh();
        }
    }
    public string PropertyName
    {
        get => _propertyName;
        set { if (SetProperty(ref _propertyName, value?.Trim() ?? "")) { Refresh(); _changed(); } }
    }
    public string Status { get => _status; private set => SetProperty(ref _status, value); }
    public string Effective { get; private set; } = "";
    public object EffectivePaint => (object?)_effectiveBrush ?? Effective;
    internal void Refresh()
    {
        var previous = Effective;
        var previousBrush = _effectiveBrush;
        _effectiveBrush = PropertyName.Length == 0 ? null : _resolveBrush?.Invoke(PropertyName);
        if (PropertyName.Length == 0) { Effective = _text; Status = _inputStatus; }
        else if (_effectiveBrush is not null) { Effective = _text; Status = ""; }
        else
        {
            var value = _resolve(PropertyName);
            if (value is not null && _valid(value)) { Effective = value; Status = ""; }
            else { Effective = _text; Status = $"Property '{PropertyName}' must be {_description}; using the direct value."; }
        }
        if (previous != Effective) OnPropertyChanged(nameof(Effective));
        if (previous != Effective || !ReferenceEquals(previousBrush, _effectiveBrush)) OnPropertyChanged(nameof(EffectivePaint));
    }
    internal void Restore(SourceSettings? settings)
    {
        if (settings is null || settings.Text is null || settings.PropertyName is null || !_valid(settings.Text)) throw new System.IO.InvalidDataException($"Invalid {_description} setting.");
        _text = settings.Text; _propertyName = settings.PropertyName.Trim(); _inputStatus = "";
        OnPropertyChanged(nameof(Text)); OnPropertyChanged(nameof(PropertyName)); Refresh();
    }
    internal SourceSettings Save() => new(_text, PropertyName);
    internal sealed record SourceSettings(string Text, string PropertyName);

    internal static LedBarSource Number(IVariableHandler vars, double initial, double min, double max, bool integer, Action changed)
    {
        bool Valid(string text) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && double.IsFinite(n) && n >= min && n <= max && (!integer || n == Math.Truncate(n));
        string? Resolve(string name) => VariabeleBinding.TryGet<double>(vars, name, out var n) ? n.ToString("R", CultureInfo.InvariantCulture) : VariabeleBinding.TryGet<int>(vars, name, out var i) ? i.ToString(CultureInfo.InvariantCulture) : null;
        return new(initial.ToString("R", CultureInfo.InvariantCulture), $"{(integer ? "an integer" : "a number")} between {min} and {max}", Valid, Resolve, changed, true);
    }
    internal static LedBarSource Boolean(IVariableHandler vars, bool initial, Action changed) => new(initial.ToString(), "a Boolean", s => bool.TryParse(s, out _), name => VariabeleBinding.TryGet<bool>(vars, name, out var b) ? b.ToString() : null, changed);
    internal static LedBarSource String(IVariableHandler vars, string initial, Action changed) => new(initial, "a string", s => s is not null, name => VariabeleBinding.TryGet<string>(vars, name, out var s) ? s : null, changed);
    internal static LedBarSource Color(IVariableHandler vars, string initial, Action changed) => new(initial, "a color or brush", s => ColorValue.TryParse(s, out _), name => VariabeleBinding.TryGet<System.Drawing.Color>(vars, name, out var c) ? ColorValue.Format(c) : null, changed) { _resolveBrush = name => Controls.UI.VariableBrush.TryGet(vars, name, out var brush) ? brush : null };
    internal double NumberValue => double.Parse(Effective, CultureInfo.InvariantCulture);
    internal bool BooleanValue => bool.Parse(Effective);
}
