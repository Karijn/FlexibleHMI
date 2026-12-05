using System.IO;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Threading;
using Controls.UI;
using FlexibleHMI.Interfaces;
using VariabeleManager.Interfaces;

namespace PotmeterControl;

/// <summary>Document settings and optional property binding for a PotMeter.</summary>
public sealed class PotMeterViewModel : BaseControlViewModel
{
    private readonly IVariableHandler _variables;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private bool _detached = true;
    private int _version;
    private double _minimum, _maximum = 100, _value, _step = 1;
    private bool _showScale;
    private double _center = 50, _returnSpeed = 100, _minimumAngle = 225, _maximumAngle = 135;
    private bool _returnToCenter;
    private int _scaleSteps = 10;
    private Color _needleColor = Colors.Red, _scaleColor = Colors.Black, _clockfaceColor = Colors.Transparent;
    private string _valueProperty = "";
    private string _status = "";

    public PotMeterViewModel(IVariableHandler variables) : base(variables ?? throw new ArgumentNullException(nameof(variables)), true)
    {
        _variables = variables;
        Name = "PotMeter";
        Title = "PotMeter";
        Description = "Property-bound potentiometer";
        Image = TreeItemOption.CreateDiamondImage(Colors.SteelBlue);
        AddBinding(nameof(Minimum), BaseControlVariabeleKind.Signed, () => Minimum);
        AddBinding(nameof(Maximum), BaseControlVariabeleKind.Signed, () => Maximum);
        AddBinding(nameof(Step), BaseControlVariabeleKind.Number, () => Step);
        AddBinding(nameof(ShowScale), BaseControlVariabeleKind.Boolean, () => ShowScale);
        AddBinding(nameof(ScaleSteps), BaseControlVariabeleKind.Number, () => ScaleSteps);
        AddBinding(nameof(NeedleColor), BaseControlVariabeleKind.ColorOrBrush, () => NeedleColor);
        AddBinding(nameof(ScaleColor), BaseControlVariabeleKind.ColorOrBrush, () => ScaleColor);
        AddBinding(nameof(ClockfaceColor), BaseControlVariabeleKind.ColorOrBrush, () => ClockfaceColor);
        AddBinding(nameof(Center), BaseControlVariabeleKind.Signed, () => Center);
        AddBinding(nameof(ReturnToCenter), BaseControlVariabeleKind.Boolean, () => ReturnToCenter);
        AddBinding(nameof(ReturnSpeed), BaseControlVariabeleKind.Number, () => ReturnSpeed);
        AddBinding(nameof(MinimumAngle), BaseControlVariabeleKind.Number, () => MinimumAngle);
        AddBinding(nameof(MaximumAngle), BaseControlVariabeleKind.Number, () => MaximumAngle);
    }

    private double Number(string name, double fallback) => Bindings[name].Effective is double number && double.IsFinite(number) ? number : fallback;
    private (double Minimum, double Maximum) EffectiveRange()
    {
        var minimum = Number(nameof(Minimum), _minimum);
        var maximum = Number(nameof(Maximum), _maximum);
        return minimum < maximum ? (minimum, maximum) : (_minimum, _maximum);
    }
    public double EffectiveMinimum => EffectiveRange().Minimum;
    public double EffectiveMaximum => EffectiveRange().Maximum;
    public double EffectiveStep { get { var step = Number(nameof(Step), _step); return step > 0 ? step : _step; } }
    public bool EffectiveShowScale => Bindings[nameof(ShowScale)].Effective is bool show ? show : _showScale;
    public int EffectiveScaleSteps => (int)Math.Clamp(Math.Round(Number(nameof(ScaleSteps), _scaleSteps)), 1, 50);
    public Color EffectiveNeedleColor => Bindings[nameof(NeedleColor)].Effective is Color color ? color : _needleColor;
    public Color EffectiveScaleColor => Bindings[nameof(ScaleColor)].Effective is Color color ? color : _scaleColor;
    public Color EffectiveClockfaceColor => Bindings[nameof(ClockfaceColor)].Effective is Color color ? color : _clockfaceColor;

    protected override void BindingResolved(string name)
    {
        base.BindingResolved(name);
        switch (name)
        {
            case nameof(Minimum): case nameof(Maximum):
                OnPropertyChanged(nameof(EffectiveMinimum)); OnPropertyChanged(nameof(EffectiveMaximum)); OnPropertyChanged(nameof(Value)); break;
            case nameof(Step): OnPropertyChanged(nameof(EffectiveStep)); break;
            case nameof(ShowScale): OnPropertyChanged(nameof(EffectiveShowScale)); break;
            case nameof(ScaleSteps): OnPropertyChanged(nameof(EffectiveScaleSteps)); break;
            case nameof(NeedleColor): OnPropertyChanged(nameof(EffectiveNeedleColor)); break;
            case nameof(ScaleColor): OnPropertyChanged(nameof(EffectiveScaleColor)); break;
            case nameof(ClockfaceColor): OnPropertyChanged(nameof(EffectiveClockfaceColor)); break;
            case nameof(Center): OnPropertyChanged(nameof(EffectiveCenter)); break;
            case nameof(ReturnToCenter): OnPropertyChanged(nameof(EffectiveReturnToCenter)); break;
            case nameof(ReturnSpeed): OnPropertyChanged(nameof(EffectiveReturnSpeed)); break;
            case nameof(MinimumAngle): OnPropertyChanged(nameof(EffectiveMinimumAngle)); break;
            case nameof(MaximumAngle): OnPropertyChanged(nameof(EffectiveMaximumAngle)); break;
        }
    }

    public override string Kind => "potmeter";
    public double Minimum { get => _minimum; set { if (!double.IsFinite(value) || value >= Maximum) throw new ArgumentOutOfRangeException(nameof(value), "Minimum must be finite and less than maximum."); if (SetProperty(ref _minimum, value)) { NotifyValue(); RaiseDocumentDataChanged(); } } }
    public double Maximum { get => _maximum; set { if (!double.IsFinite(value) || value <= Minimum) throw new ArgumentOutOfRangeException(nameof(value), "Maximum must be finite and greater than minimum."); if (SetProperty(ref _maximum, value)) { NotifyValue(); RaiseDocumentDataChanged(); } } }
    public double Step { get => _step; set { if (!double.IsFinite(value) || value <= 0) throw new ArgumentOutOfRangeException(nameof(value)); if (SetProperty(ref _step, value)) RaiseDocumentDataChanged(); } }
    public bool ShowScale { get => _showScale; set { if (SetProperty(ref _showScale, value)) RaiseDocumentDataChanged(); } }
    public int ScaleSteps { get => _scaleSteps; set { if (value is < 1 or > 50) throw new ArgumentOutOfRangeException(nameof(value)); if (SetProperty(ref _scaleSteps, value)) RaiseDocumentDataChanged(); } }
    public double Center { get => _center; set { if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value)); if (SetProperty(ref _center, value)) RaiseDocumentDataChanged(); } }
    public bool ReturnToCenter { get => _returnToCenter; set { if (SetProperty(ref _returnToCenter, value)) RaiseDocumentDataChanged(); } }
    public double ReturnSpeed { get => _returnSpeed; set { if (!double.IsFinite(value) || value <= 0) throw new ArgumentOutOfRangeException(nameof(value), "Return speed must be greater than zero."); if (SetProperty(ref _returnSpeed, value)) RaiseDocumentDataChanged(); } }
    public double MinimumAngle { get => _minimumAngle; set { ValidateAngle(value); if (SetProperty(ref _minimumAngle, value)) RaiseDocumentDataChanged(); } }
    public double MaximumAngle { get => _maximumAngle; set { ValidateAngle(value); if (SetProperty(ref _maximumAngle, value)) RaiseDocumentDataChanged(); } }
    private static void ValidateAngle(double value) { if (!double.IsFinite(value) || value is < 0 or > 360) throw new ArgumentOutOfRangeException(nameof(value), "Angle must be between 0 and 360 degrees."); }
    private double Angle(string name, double fallback) { var angle = Number(name, fallback); return angle is >= 0 and <= 360 ? angle : fallback; }
    public double EffectiveMinimumAngle => Angle(nameof(MinimumAngle), _minimumAngle);
    public double EffectiveMaximumAngle => Angle(nameof(MaximumAngle), _maximumAngle);
    public double EffectiveCenter => Number(nameof(Center), _center);
    public bool EffectiveReturnToCenter => Bindings[nameof(ReturnToCenter)].Effective is bool on ? on : _returnToCenter;
    public double EffectiveReturnSpeed { get { var speed = Number(nameof(ReturnSpeed), _returnSpeed); return speed > 0 ? speed : _returnSpeed; } }
    public Color NeedleColor { get => _needleColor; set { if (SetProperty(ref _needleColor, value)) RaiseDocumentDataChanged(); } }
    public Color ScaleColor { get => _scaleColor; set { if (SetProperty(ref _scaleColor, value)) RaiseDocumentDataChanged(); } }
    public Color ClockfaceColor { get => _clockfaceColor; set { if (SetProperty(ref _clockfaceColor, value)) RaiseDocumentDataChanged(); } }
    public string ValueProperty
    {
        get => _valueProperty;
        set { if (SetProperty(ref _valueProperty, value?.Trim() ?? "")) { NotifyValue(); RaiseDocumentDataChanged(); } }
    }
    public IEnumerable<string> NumericPropertyNames => VariabeleBinding.GetNames<double>(_variables).Concat(VariabeleBinding.GetNames<int>(_variables)).Distinct(StringComparer.Ordinal).OrderBy(name => name, StringComparer.Ordinal);
    public string Status { get => _status; private set => SetProperty(ref _status, value); }
    public double Value
    {
        get
        {
            if (ValueProperty.Length == 0) return Math.Clamp(_value, EffectiveMinimum, EffectiveMaximum);
            if (VariabeleBinding.TryGet<double>(_variables, ValueProperty, out var number) && double.IsFinite(number)) return Math.Clamp(number, EffectiveMinimum, EffectiveMaximum);
            if (VariabeleBinding.TryGet<int>(_variables, ValueProperty, out var integer)) return Math.Clamp(integer, EffectiveMinimum, EffectiveMaximum);
            return Math.Clamp(_value, EffectiveMinimum, EffectiveMaximum);
        }
        set
        {
            if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
            var (minimum, maximum) = EffectiveRange();
            value = Math.Clamp(value, minimum, maximum);
            if (ValueProperty.Length == 0)
            {
                if (SetProperty(ref _value, value)) RaiseDocumentDataChanged();
                return;
            }
            bool written;
            if (VariabeleBinding.TryGet<int>(_variables, ValueProperty, out _))
            {
                var low = Math.Max(Math.Ceiling(minimum), int.MinValue);
                var high = Math.Min(Math.Floor(maximum), int.MaxValue);
                written = low <= high && VariabeleBinding.TrySet(_variables, ValueProperty, (int)Math.Clamp(Math.Round(value), low, high));
            }
            else written = VariabeleBinding.TryGet<double>(_variables, ValueProperty, out var current) && double.IsFinite(current) && VariabeleBinding.TrySet(_variables, ValueProperty, value);
            NotifyValue();
            if (!written) Status = "The selected numeric property is unavailable or cannot represent the configured range.";
        }
    }
    private void NotifyValue()
    {
        Status = ValueProperty.Length != 0 && !(VariabeleBinding.TryGet<double>(_variables, ValueProperty, out var number) && double.IsFinite(number)) && !VariabeleBinding.TryGet<int>(_variables, ValueProperty, out _)
            ? "The selected numeric property is unavailable or invalid." : "";
        OnPropertyChanged(nameof(Value));
    }
    public override IEnumerable<VariabeleReference> GetPropertyReferences() => VariabeleReference.WithRoots(
        GetBindingReferences().Concat(VariabeleReference.From((ValueProperty, "Value"))), name => VariabeleBinding.GetRootName(_variables, name));

    public override void OnDocumentItemReattached()
    {
        base.OnDocumentItemReattached();
        if (!_detached) return;
        _detached = false;
        Interlocked.Increment(ref _version);
        _variables.VariableChanged += OnVariableChanged;
        OnPropertyChanged(nameof(NumericPropertyNames));
        NotifyValue();
    }
    public override void OnDocumentItemDetached()
    {
        base.OnDocumentItemDetached();
        if (_detached) return;
        _detached = true;
        Interlocked.Increment(ref _version);
        _variables.VariableChanged -= OnVariableChanged;
    }
    private void OnVariableChanged(object? sender, VariableChanged change)
    {
        int version = Volatile.Read(ref _version);
        void Apply()
        {
            if (_detached || version != Volatile.Read(ref _version)) return;
            if (change.OldValue is null || change.NewValue is null || change.OldValue.GetType() != change.NewValue.GetType() || change.NewValue is StructValue || change.OldValue is StructValue)
                OnPropertyChanged(nameof(NumericPropertyNames));
            if (VariabeleBinding.IsAffected(ValueProperty, change.Name)) NotifyValue();
        }
        if (_dispatcher.CheckAccess()) Apply(); else _dispatcher.BeginInvoke(new Action(Apply));
    }

    private sealed record Settings(JsonElement Base, double Minimum, double Maximum, double Value, double Step, bool ShowScale, int ScaleSteps, string NeedleColor, string ScaleColor, string ValueProperty, double Center = 50, bool ReturnToCenter = false, double ReturnSpeed = 100, double MinimumAngle = 225, double MaximumAngle = 135, string? ClockfaceColor = null);
    public override JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(new Settings(base.SaveDocumentData(), Minimum, Maximum, _value, Step, ShowScale, ScaleSteps, NeedleColor.ToString(), ScaleColor.ToString(), ValueProperty, Center, ReturnToCenter, ReturnSpeed, MinimumAngle, MaximumAngle, ClockfaceColor.ToString()));
    public override void LoadDocumentData(JsonElement data)
    {
        var saved = data.Deserialize<Settings>() ?? throw new InvalidDataException("Invalid PotMeter settings.");
        if (saved.Base.ValueKind != JsonValueKind.Object || !double.IsFinite(saved.Minimum) || !double.IsFinite(saved.Maximum) || saved.Minimum >= saved.Maximum || !double.IsFinite(saved.Value) || !double.IsFinite(saved.Step) || saved.Step <= 0 || saved.ScaleSteps is < 1 or > 50 || saved.ValueProperty is null || string.IsNullOrWhiteSpace(saved.NeedleColor) || string.IsNullOrWhiteSpace(saved.ScaleColor))
            throw new InvalidDataException("Invalid PotMeter range or settings.");
        Color needle, scale, clockface = Colors.Transparent;
        try
        {
            needle = (Color)ColorConverter.ConvertFromString(saved.NeedleColor);
            scale = (Color)ColorConverter.ConvertFromString(saved.ScaleColor);
            if (saved.ClockfaceColor is not null) clockface = (Color)ColorConverter.ConvertFromString(saved.ClockfaceColor);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or NotSupportedException) { throw new InvalidDataException("Invalid PotMeter color.", ex); }
        base.LoadDocumentData(saved.Base);
        _minimum = saved.Minimum; _maximum = saved.Maximum; _value = saved.Value; _step = saved.Step;
        _showScale = saved.ShowScale; _scaleSteps = saved.ScaleSteps; _needleColor = needle; _scaleColor = scale; _clockfaceColor = clockface; _valueProperty = saved.ValueProperty.Trim();
        _center = double.IsFinite(saved.Center) ? saved.Center : 50; _returnToCenter = saved.ReturnToCenter; _returnSpeed = double.IsFinite(saved.ReturnSpeed) && saved.ReturnSpeed > 0 ? saved.ReturnSpeed : 100;
        OnPropertyChanged(nameof(Center)); OnPropertyChanged(nameof(ReturnToCenter)); OnPropertyChanged(nameof(ReturnSpeed));
        _minimumAngle = saved.MinimumAngle is >= 0 and <= 360 ? saved.MinimumAngle : 225; _maximumAngle = saved.MaximumAngle is >= 0 and <= 360 ? saved.MaximumAngle : 135;
        OnPropertyChanged(nameof(MinimumAngle)); OnPropertyChanged(nameof(MaximumAngle));
        OnPropertyChanged(nameof(Minimum)); OnPropertyChanged(nameof(Maximum)); OnPropertyChanged(nameof(Step));
        OnPropertyChanged(nameof(ShowScale)); OnPropertyChanged(nameof(ScaleSteps)); OnPropertyChanged(nameof(NeedleColor));
        OnPropertyChanged(nameof(ScaleColor)); OnPropertyChanged(nameof(ClockfaceColor)); OnPropertyChanged(nameof(ValueProperty)); NotifyValue();
    }
    public override TreeItemNode Copy()
    {
        var copy = new PotMeterViewModel(_variables);
        copy.LoadDocumentData(SaveDocumentData());
        return Copy(copy);
    }
}
