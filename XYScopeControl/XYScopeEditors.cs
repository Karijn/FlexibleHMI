using System.ComponentModel;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using VariabeleManager.Interfaces;

namespace OscilloscopeControl;

/// <summary>Validates an editable numeric literal without replacing the last valid value.</summary>
public sealed class XYScopeNumberEditor : ObservableObject
{
    private readonly Func<double> _get;
    private readonly Action<double> _set;
    private readonly Func<string> _source;
    private readonly double _minimum, _maximum;
    private readonly bool _integer;
    private string? _pending;
    private string _status = "";

    internal XYScopeNumberEditor(INotifyPropertyChanged owner, string property, Func<double> get, Action<double> set, Func<string> source, double minimum, double maximum, bool integer = false)
    {
        _get = get; _set = set; _source = source; _minimum = minimum; _maximum = maximum; _integer = integer;
        owner.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == property) { _pending = null; Status = ""; OnPropertyChanged(nameof(Text)); }
            else if (e.PropertyName == property + "Property") OnPropertyChanged(nameof(Status));
        };
    }

    public string Text
    {
        get => _pending ?? _get().ToString(CultureInfo.CurrentCulture);
        set
        {
            _pending = value;
            if (!double.TryParse(value, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var number) ||
                !double.IsFinite(number) || number < _minimum || number > _maximum || (_integer && number != Math.Truncate(number)))
            {
                Status = $"Enter {(_integer ? "an integer" : "a number")} between {_minimum} and {_maximum}.";
                return;
            }
            Status = "";
            _set(number);
        }
    }
    public string Status { get => _source().Length == 0 ? _status : ""; private set => SetProperty(ref _status, value); }
}

public sealed class XYScopeBooleanTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is bool flag ? flag.ToString() : Binding.DoNothing;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is string text && BooleanValueParser.TryParse(text, out var flag) ? flag : Binding.DoNothing;
}

public sealed class XYScopeColorTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is Color color ? color.ToString() : Binding.DoNothing;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not string text || !ColorValue.TryParse(text, out _)) return Binding.DoNothing;
        try { return (Color)ColorConverter.ConvertFromString(text); }
        catch (Exception ex) when (ex is FormatException or ArgumentException or NotSupportedException) { return Binding.DoNothing; }
    }
}
