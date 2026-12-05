using System.IO;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Threading;
using Controls.UI;
using FlexibleHMI.Interfaces;
using VariabeleManager.Interfaces;

namespace JoystickControl;

/// <summary>Document settings and Variable Manager bindings for a <see cref="Joystick"/>.</summary>
public sealed class JoystickViewModel : BaseControlViewModel
{
    private const double DefaultSize = 200;
    private readonly IVariableHandler _variables;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private bool _detached = true;
    private int _version;
    private double _minimumX = -100, _maximumX = 100, _minimumY = -100, _maximumY = 100, _valueX, _valueY, _step = 1;
    private double _centerX, _centerY, _returnSpeed = 100;
    private bool _returnToCenter, _showScale;
    private int _scaleSteps = 4;
    private JoystickScaleStyle _scaleStyle = JoystickScaleStyle.Lines;
    private Color _knobColor = Colors.DarkOrange, _scaleColor = Colors.Gray;
    private string _valueXProperty = "", _valueYProperty = "", _statusX = "", _statusY = "";

    public JoystickViewModel(IVariableHandler variables) : base(variables ?? throw new ArgumentNullException(nameof(variables)), true)
    {
        _variables = variables;
        Name = "Joystick";
        Title = "Joystick";
        Description = "Two-axis joystick pad";
        Image = TreeItemOption.CreateDiamondImage(Colors.DarkOrange);
        // Square by default; the global width/height defaults are not square.
        Bindings[nameof(Width)].PropertyName = "";
        Bindings[nameof(Height)].PropertyName = "";
        SetSizeDirect(DefaultSize, DefaultSize);
        AddBinding(nameof(MinimumX), BaseControlVariabeleKind.Signed, () => MinimumX);
        AddBinding(nameof(MaximumX), BaseControlVariabeleKind.Signed, () => MaximumX);
        AddBinding(nameof(MinimumY), BaseControlVariabeleKind.Signed, () => MinimumY);
        AddBinding(nameof(MaximumY), BaseControlVariabeleKind.Signed, () => MaximumY);
        AddBinding(nameof(Step), BaseControlVariabeleKind.Number, () => Step);
        AddBinding(nameof(CenterX), BaseControlVariabeleKind.Signed, () => CenterX);
        AddBinding(nameof(CenterY), BaseControlVariabeleKind.Signed, () => CenterY);
        AddBinding(nameof(ReturnToCenter), BaseControlVariabeleKind.Boolean, () => ReturnToCenter);
        AddBinding(nameof(ReturnSpeed), BaseControlVariabeleKind.Number, () => ReturnSpeed);
        AddBinding(nameof(ShowScale), BaseControlVariabeleKind.Boolean, () => ShowScale);
        AddBinding(nameof(ScaleStyle), BaseControlVariabeleKind.String, () => ScaleStyle.ToString());
        AddBinding(nameof(ScaleSteps), BaseControlVariabeleKind.Number, () => ScaleSteps);
        AddBinding(nameof(KnobColor), BaseControlVariabeleKind.ColorOrBrush, () => KnobColor);
        AddBinding(nameof(ScaleColor), BaseControlVariabeleKind.ColorOrBrush, () => ScaleColor);
    }

    public override string Kind => "joystick";
    public static IReadOnlyList<string> ScaleStyles { get; } = Enum.GetNames<JoystickScaleStyle>();

    public double MinimumX { get => _minimumX; set { if (!double.IsFinite(value) || value >= MaximumX) throw new ArgumentOutOfRangeException(nameof(value), "Minimum X must be finite and less than maximum X."); if (SetProperty(ref _minimumX, value)) NotifyValues(); } }
    public double MaximumX { get => _maximumX; set { if (!double.IsFinite(value) || value <= MinimumX) throw new ArgumentOutOfRangeException(nameof(value), "Maximum X must be finite and greater than minimum X."); if (SetProperty(ref _maximumX, value)) NotifyValues(); } }
    public double MinimumY { get => _minimumY; set { if (!double.IsFinite(value) || value >= MaximumY) throw new ArgumentOutOfRangeException(nameof(value), "Minimum Y must be finite and less than maximum Y."); if (SetProperty(ref _minimumY, value)) NotifyValues(); } }
    public double MaximumY { get => _maximumY; set { if (!double.IsFinite(value) || value <= MinimumY) throw new ArgumentOutOfRangeException(nameof(value), "Maximum Y must be finite and greater than minimum Y."); if (SetProperty(ref _maximumY, value)) NotifyValues(); } }
    public double Step { get => _step; set { if (!double.IsFinite(value) || value <= 0) throw new ArgumentOutOfRangeException(nameof(value), "Step must be greater than zero."); SetProperty(ref _step, value); } }
    public double CenterX { get => _centerX; set { if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value)); SetProperty(ref _centerX, value); } }
    public double CenterY { get => _centerY; set { if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value)); SetProperty(ref _centerY, value); } }
    public bool ReturnToCenter { get => _returnToCenter; set => SetProperty(ref _returnToCenter, value); }
    public double ReturnSpeed { get => _returnSpeed; set { if (!double.IsFinite(value) || value <= 0) throw new ArgumentOutOfRangeException(nameof(value), "Return speed must be greater than zero."); SetProperty(ref _returnSpeed, value); } }
    public bool ShowScale { get => _showScale; set => SetProperty(ref _showScale, value); }
    public JoystickScaleStyle ScaleStyle { get => _scaleStyle; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); SetProperty(ref _scaleStyle, value); } }
    public int ScaleSteps { get => _scaleSteps; set { if (value is < 1 or > 50) throw new ArgumentOutOfRangeException(nameof(value), "Scale steps must be between 1 and 50."); SetProperty(ref _scaleSteps, value); } }
    public Color KnobColor { get => _knobColor; set => SetProperty(ref _knobColor, value); }
    public Color ScaleColor { get => _scaleColor; set => SetProperty(ref _scaleColor, value); }

    public string ValueXProperty { get => _valueXProperty; set { if (SetProperty(ref _valueXProperty, value?.Trim() ?? "")) { NotifyValues(); RaiseDocumentDataChanged(); } } }
    public string ValueYProperty { get => _valueYProperty; set { if (SetProperty(ref _valueYProperty, value?.Trim() ?? "")) { NotifyValues(); RaiseDocumentDataChanged(); } } }
    public string StatusX { get => _statusX; private set => SetProperty(ref _statusX, value); }
    public string StatusY { get => _statusY; private set => SetProperty(ref _statusY, value); }

    private double Number(string name, double fallback) => Bindings[name].Effective is double number && double.IsFinite(number) ? number : fallback;
    private (double Minimum, double Maximum) Range(string min, string max, double storedMin, double storedMax)
    {
        double minimum = Number(min, storedMin), maximum = Number(max, storedMax);
        return minimum < maximum ? (minimum, maximum) : (storedMin, storedMax);
    }
    public double EffectiveMinimumX => Range(nameof(MinimumX), nameof(MaximumX), _minimumX, _maximumX).Minimum;
    public double EffectiveMaximumX => Range(nameof(MinimumX), nameof(MaximumX), _minimumX, _maximumX).Maximum;
    public double EffectiveMinimumY => Range(nameof(MinimumY), nameof(MaximumY), _minimumY, _maximumY).Minimum;
    public double EffectiveMaximumY => Range(nameof(MinimumY), nameof(MaximumY), _minimumY, _maximumY).Maximum;
    public double EffectiveStep { get { var step = Number(nameof(Step), _step); return step > 0 ? step : _step; } }
    public double EffectiveCenterX => Number(nameof(CenterX), _centerX);
    public double EffectiveCenterY => Number(nameof(CenterY), _centerY);
    public bool EffectiveReturnToCenter => Bindings[nameof(ReturnToCenter)].Effective is bool on ? on : _returnToCenter;
    public double EffectiveReturnSpeed { get { var speed = Number(nameof(ReturnSpeed), _returnSpeed); return speed > 0 ? speed : _returnSpeed; } }
    public bool EffectiveShowScale => Bindings[nameof(ShowScale)].Effective is bool show ? show : _showScale;
    public JoystickScaleStyle EffectiveScaleStyle => Bindings[nameof(ScaleStyle)].Effective is string text && Enum.TryParse<JoystickScaleStyle>(text.Trim(), true, out var style) && Enum.IsDefined(style) ? style : _scaleStyle;
    public int EffectiveScaleSteps => (int)Math.Clamp(Math.Round(Number(nameof(ScaleSteps), _scaleSteps)), 1, 50);
    public Color EffectiveKnobColor => Bindings[nameof(KnobColor)].Effective is Color color ? color : _knobColor;
    public Color EffectiveScaleColor => Bindings[nameof(ScaleColor)].Effective is Color color ? color : _scaleColor;

    public double ValueX { get => ReadAxis(_valueXProperty, _valueX, EffectiveMinimumX, EffectiveMaximumX); set => WriteAxis(value, ref _valueX, _valueXProperty, EffectiveMinimumX, EffectiveMaximumX, nameof(ValueX)); }
    public double ValueY { get => ReadAxis(_valueYProperty, _valueY, EffectiveMinimumY, EffectiveMaximumY); set => WriteAxis(value, ref _valueY, _valueYProperty, EffectiveMinimumY, EffectiveMaximumY, nameof(ValueY)); }

    private double ReadAxis(string property, double stored, double minimum, double maximum)
    {
        if (property.Length != 0)
        {
            if (VariabeleBinding.TryGet<double>(_variables, property, out var number) && double.IsFinite(number)) return Math.Clamp(number, minimum, maximum);
            if (VariabeleBinding.TryGet<int>(_variables, property, out var integer)) return Math.Clamp(integer, minimum, maximum);
        }
        return Math.Clamp(stored, minimum, maximum);
    }

    private void WriteAxis(double value, ref double stored, string property, double minimum, double maximum, string name)
    {
        if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
        value = Math.Clamp(value, minimum, maximum);
        if (property.Length == 0)
        {
            if (SetProperty(ref stored, value, name)) RaiseDocumentDataChanged();
            return;
        }
        bool written;
        if (VariabeleBinding.TryGet<int>(_variables, property, out _))
        {
            var low = Math.Max(Math.Ceiling(minimum), int.MinValue);
            var high = Math.Min(Math.Floor(maximum), int.MaxValue);
            written = low <= high && VariabeleBinding.TrySet(_variables, property, (int)Math.Clamp(Math.Round(value), low, high));
        }
        else written = VariabeleBinding.TryGet<double>(_variables, property, out var current) && double.IsFinite(current) && VariabeleBinding.TrySet(_variables, property, value);
        NotifyValues();
        if (!written) SetStatus(name, "The selected numeric property is unavailable or cannot represent the configured range.");
    }

    private void SetStatus(string axis, string text) { if (axis == nameof(ValueX)) StatusX = text; else StatusY = text; }
    private string Check(string property) =>
        property.Length != 0 && !(VariabeleBinding.TryGet<double>(_variables, property, out var number) && double.IsFinite(number)) && !VariabeleBinding.TryGet<int>(_variables, property, out _)
            ? "The selected numeric property is unavailable or invalid." : "";
    private void NotifyValues()
    {
        StatusX = Check(_valueXProperty);
        StatusY = Check(_valueYProperty);
        OnPropertyChanged(nameof(ValueX));
        OnPropertyChanged(nameof(ValueY));
    }

    protected override void BindingResolved(string name)
    {
        base.BindingResolved(name);
        switch (name)
        {
            case nameof(MinimumX): case nameof(MaximumX): case nameof(MinimumY): case nameof(MaximumY):
                OnPropertyChanged(nameof(EffectiveMinimumX)); OnPropertyChanged(nameof(EffectiveMaximumX));
                OnPropertyChanged(nameof(EffectiveMinimumY)); OnPropertyChanged(nameof(EffectiveMaximumY));
                OnPropertyChanged(nameof(ValueX)); OnPropertyChanged(nameof(ValueY)); break;
            case nameof(Step): OnPropertyChanged(nameof(EffectiveStep)); break;
            case nameof(CenterX): OnPropertyChanged(nameof(EffectiveCenterX)); break;
            case nameof(CenterY): OnPropertyChanged(nameof(EffectiveCenterY)); break;
            case nameof(ReturnToCenter): OnPropertyChanged(nameof(EffectiveReturnToCenter)); break;
            case nameof(ReturnSpeed): OnPropertyChanged(nameof(EffectiveReturnSpeed)); break;
            case nameof(ShowScale): OnPropertyChanged(nameof(EffectiveShowScale)); break;
            case nameof(ScaleStyle): OnPropertyChanged(nameof(EffectiveScaleStyle)); break;
            case nameof(ScaleSteps): OnPropertyChanged(nameof(EffectiveScaleSteps)); break;
            case nameof(KnobColor): OnPropertyChanged(nameof(EffectiveKnobColor)); break;
            case nameof(ScaleColor): OnPropertyChanged(nameof(EffectiveScaleColor)); break;
        }
    }

    public override IEnumerable<VariabeleReference> GetPropertyReferences() => VariabeleReference.WithRoots(
        GetBindingReferences().Concat(VariabeleReference.From((ValueXProperty, "Value X"), (ValueYProperty, "Value Y"))),
        name => VariabeleBinding.GetRootName(_variables, name));

    public override void OnDocumentItemReattached()
    {
        base.OnDocumentItemReattached();
        if (!_detached) return;
        _detached = false;
        Interlocked.Increment(ref _version);
        _variables.VariableChanged += OnVariableChanged;
        NotifyValues();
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
            if (VariabeleBinding.IsAffected(ValueXProperty, change.Name) || VariabeleBinding.IsAffected(ValueYProperty, change.Name)) NotifyValues();
        }
        if (_dispatcher.CheckAccess()) Apply(); else _dispatcher.BeginInvoke(new Action(Apply));
    }

    private sealed record Settings(
        JsonElement Base, double MinimumX, double MaximumX, double MinimumY, double MaximumY, double ValueX, double ValueY, double Step,
        double CenterX, double CenterY, bool ReturnToCenter, double ReturnSpeed, bool ShowScale, JoystickScaleStyle ScaleStyle, int ScaleSteps,
        string KnobColor, string ScaleColor, string ValueXProperty, string ValueYProperty);

    public override JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(new Settings(
        base.SaveDocumentData(), MinimumX, MaximumX, MinimumY, MaximumY, _valueX, _valueY, Step, CenterX, CenterY, ReturnToCenter, ReturnSpeed,
        ShowScale, ScaleStyle, ScaleSteps, KnobColor.ToString(), ScaleColor.ToString(), ValueXProperty, ValueYProperty));

    public override void LoadDocumentData(JsonElement data)
    {
        var saved = data.Deserialize<Settings>() ?? throw new InvalidDataException("Invalid joystick settings.");
        bool finite(params double[] numbers) => numbers.All(double.IsFinite);
        if (saved.Base.ValueKind != JsonValueKind.Object || !finite(saved.MinimumX, saved.MaximumX, saved.MinimumY, saved.MaximumY, saved.ValueX, saved.ValueY, saved.Step, saved.CenterX, saved.CenterY, saved.ReturnSpeed) ||
            saved.MinimumX >= saved.MaximumX || saved.MinimumY >= saved.MaximumY || saved.Step <= 0 || saved.ReturnSpeed <= 0 || saved.ScaleSteps is < 1 or > 50 ||
            !Enum.IsDefined(saved.ScaleStyle) || saved.ValueXProperty is null || saved.ValueYProperty is null ||
            string.IsNullOrWhiteSpace(saved.KnobColor) || string.IsNullOrWhiteSpace(saved.ScaleColor))
            throw new InvalidDataException("Invalid joystick range or settings.");
        Color knob, scale;
        try
        {
            knob = (Color)ColorConverter.ConvertFromString(saved.KnobColor);
            scale = (Color)ColorConverter.ConvertFromString(saved.ScaleColor);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or NotSupportedException) { throw new InvalidDataException("Invalid joystick color.", ex); }
        base.LoadDocumentData(saved.Base);
        _minimumX = saved.MinimumX; _maximumX = saved.MaximumX; _minimumY = saved.MinimumY; _maximumY = saved.MaximumY;
        _valueX = saved.ValueX; _valueY = saved.ValueY; _step = saved.Step; _centerX = saved.CenterX; _centerY = saved.CenterY;
        _returnToCenter = saved.ReturnToCenter; _returnSpeed = saved.ReturnSpeed; _showScale = saved.ShowScale; _scaleStyle = saved.ScaleStyle; _scaleSteps = saved.ScaleSteps;
        _knobColor = knob; _scaleColor = scale; _valueXProperty = saved.ValueXProperty.Trim(); _valueYProperty = saved.ValueYProperty.Trim();
        foreach (var name in new[] { nameof(MinimumX), nameof(MaximumX), nameof(MinimumY), nameof(MaximumY), nameof(Step), nameof(CenterX), nameof(CenterY), nameof(ReturnToCenter),
            nameof(ReturnSpeed), nameof(ShowScale), nameof(ScaleStyle), nameof(ScaleSteps), nameof(KnobColor), nameof(ScaleColor), nameof(ValueXProperty), nameof(ValueYProperty) })
            OnPropertyChanged(name);
        NotifyValues();
    }

    public override TreeItemNode Copy()
    {
        var copy = new JoystickViewModel(_variables);
        copy.LoadDocumentData(SaveDocumentData());
        return Copy(copy);
    }
}
