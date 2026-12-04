using CommunityToolkit.Mvvm.ComponentModel;
using VariabeleManager.Interfaces;
using System.Globalization;
using System.Windows.Media;

namespace VUMeter.UI;

internal sealed class LedBarColorStop : ObservableObject
{
    private readonly Action _changed;
    private readonly Func<double, bool> _isValid;
    private readonly IVariableHandler _variables;
    private double _height;
    private Color _color;
    private string _heightProperty = "", _colorProperty = "", _heightError = "";

    public LedBarColorStop(double height, Color color, Action changed, Func<double, bool> isValid, IVariableHandler variables, string heightProperty = "", string colorProperty = "")
    {
        _height = height;
        _color = color;
        _changed = changed;
        _isValid = isValid;
        _variables = variables;
        _heightProperty = heightProperty;
        _colorProperty = colorProperty;
    }

    public double Height
    {
        get => _height;
        set
        {
            if (!_isValid(value)) throw new ArgumentOutOfRangeException(nameof(value), "Height must be finite and within the current height range.");
            if (SetProperty(ref _height, value)) { OnPropertyChanged(nameof(HeightText)); NotifyResolved(); _changed(); }
        }
    }

    public Color Color
    {
        get => _color;
        set
        {
            if (SetProperty(ref _color, value))
            {
                OnPropertyChanged(nameof(ColorText));
                NotifyResolved();
                _changed();
            }
        }
    }

    public string ColorText
    {
        get => _color.ToString();
        set
        {
            object? parsed;
            try { parsed = ColorConverter.ConvertFromString(value?.Trim()); }
            catch (FormatException) { parsed = null; }
            if (parsed is not Color color) throw new FormatException("Enter a color such as #FF8800, #80FF8800 or Orange.");
            Color = color;
        }
    }

    public string HeightProperty { get => _heightProperty; set { if (SetProperty(ref _heightProperty, value?.Trim() ?? "")) { NotifyResolved(); _changed(); } } }
    public string ColorProperty { get => _colorProperty; set { if (SetProperty(ref _colorProperty, value?.Trim() ?? "")) { NotifyResolved(); _changed(); } } }
    public string HeightText
    {
        get => Height.ToString("R", CultureInfo.CurrentCulture);
        set
        {
            var valid = double.TryParse(value, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var number) && _isValid(number);
            _heightError = valid ? "" : "Enter a finite height within the current height range.";
            if (valid) Height = number;
            OnPropertyChanged(nameof(HeightStatus));
        }
    }
    private bool TryHeight(out double value)
    {
        if (VariabeleBinding.TryGet<double>(_variables, HeightProperty, out var number) && _isValid(number)) { value = number; return true; }
        if (VariabeleBinding.TryGet<int>(_variables, HeightProperty, out var integer) && _isValid(integer)) { value = integer; return true; }
        value = Height; return false;
    }
    public double EffectiveHeight => HeightProperty.Length != 0 && TryHeight(out var value) ? value : Height;
    public string HeightStatus => HeightProperty.Length == 0 ? _heightError : TryHeight(out _) ? "" : $"Property '{HeightProperty}' must be an available number within the current height range; using the direct height.";
    public Color EffectiveColor => ColorProperty.Length != 0 && VariabeleBinding.TryGet<System.Drawing.Color>(_variables, ColorProperty, out var color) ? Color.FromArgb(color.A, color.R, color.G, color.B) : Color;
    public string ColorStatus => ColorProperty.Length != 0 && !VariabeleBinding.TryGet<System.Drawing.Color>(_variables, ColorProperty, out _) ? $"Property '{ColorProperty}' must be an available Color; using the direct color." : "";
    internal void NotifyResolved() { OnPropertyChanged(nameof(EffectiveHeight)); OnPropertyChanged(nameof(HeightStatus)); OnPropertyChanged(nameof(EffectiveColor)); OnPropertyChanged(nameof(ColorStatus)); }
    internal void ConvertHeight(double value)
    {
        _height = value;
        OnPropertyChanged(nameof(Height));
        OnPropertyChanged(nameof(HeightText));
        NotifyResolved();
    }
}

internal enum LedBarHeightUnit { Percentage, Segment, PropertyValue }
