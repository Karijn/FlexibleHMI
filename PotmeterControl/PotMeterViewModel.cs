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
    private int _scaleSteps = 10;
    private Color _needleColor = Colors.Red, _scaleColor = Colors.Black;
    private string _valueProperty = "";
    private string _status = "";

    public PotMeterViewModel(IVariableHandler variables) : base(variables ?? throw new ArgumentNullException(nameof(variables)), true)
    {
        _variables = variables;
        Name = "PotMeter";
        Title = "PotMeter";
        Description = "Property-bound potentiometer";
        Image = TreeItemOption.CreateDiamondImage(Colors.SteelBlue);
    }

    public override string Kind => "potmeter";
    public double Minimum { get => _minimum; set { if (!double.IsFinite(value) || value >= Maximum) throw new ArgumentOutOfRangeException(nameof(value), "Minimum must be finite and less than maximum."); if (SetProperty(ref _minimum, value)) { NotifyValue(); RaiseDocumentDataChanged(); } } }
    public double Maximum { get => _maximum; set { if (!double.IsFinite(value) || value <= Minimum) throw new ArgumentOutOfRangeException(nameof(value), "Maximum must be finite and greater than minimum."); if (SetProperty(ref _maximum, value)) { NotifyValue(); RaiseDocumentDataChanged(); } } }
    public double Step { get => _step; set { if (!double.IsFinite(value) || value <= 0) throw new ArgumentOutOfRangeException(nameof(value)); if (SetProperty(ref _step, value)) RaiseDocumentDataChanged(); } }
    public bool ShowScale { get => _showScale; set { if (SetProperty(ref _showScale, value)) RaiseDocumentDataChanged(); } }
    public int ScaleSteps { get => _scaleSteps; set { if (value is < 1 or > 50) throw new ArgumentOutOfRangeException(nameof(value)); if (SetProperty(ref _scaleSteps, value)) RaiseDocumentDataChanged(); } }
    public Color NeedleColor { get => _needleColor; set { if (SetProperty(ref _needleColor, value)) RaiseDocumentDataChanged(); } }
    public Color ScaleColor { get => _scaleColor; set { if (SetProperty(ref _scaleColor, value)) RaiseDocumentDataChanged(); } }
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
            if (ValueProperty.Length == 0) return Math.Clamp(_value, Minimum, Maximum);
            if (VariabeleBinding.TryGet<double>(_variables, ValueProperty, out var number) && double.IsFinite(number)) return Math.Clamp(number, Minimum, Maximum);
            if (VariabeleBinding.TryGet<int>(_variables, ValueProperty, out var integer)) return Math.Clamp(integer, Minimum, Maximum);
            return Math.Clamp(_value, Minimum, Maximum);
        }
        set
        {
            if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
            value = Math.Clamp(value, Minimum, Maximum);
            if (ValueProperty.Length == 0)
            {
                if (SetProperty(ref _value, value)) RaiseDocumentDataChanged();
                return;
            }
            bool written;
            if (VariabeleBinding.TryGet<int>(_variables, ValueProperty, out _))
            {
                var low = Math.Max(Math.Ceiling(Minimum), int.MinValue);
                var high = Math.Min(Math.Floor(Maximum), int.MaxValue);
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

    private sealed record Settings(JsonElement Base, double Minimum, double Maximum, double Value, double Step, bool ShowScale, int ScaleSteps, string NeedleColor, string ScaleColor, string ValueProperty);
    public override JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(new Settings(base.SaveDocumentData(), Minimum, Maximum, _value, Step, ShowScale, ScaleSteps, NeedleColor.ToString(), ScaleColor.ToString(), ValueProperty));
    public override void LoadDocumentData(JsonElement data)
    {
        var saved = data.Deserialize<Settings>() ?? throw new InvalidDataException("Invalid PotMeter settings.");
        if (saved.Base.ValueKind != JsonValueKind.Object || !double.IsFinite(saved.Minimum) || !double.IsFinite(saved.Maximum) || saved.Minimum >= saved.Maximum || !double.IsFinite(saved.Value) || !double.IsFinite(saved.Step) || saved.Step <= 0 || saved.ScaleSteps is < 1 or > 50 || saved.ValueProperty is null || string.IsNullOrWhiteSpace(saved.NeedleColor) || string.IsNullOrWhiteSpace(saved.ScaleColor))
            throw new InvalidDataException("Invalid PotMeter range or settings.");
        Color needle, scale;
        try
        {
            needle = (Color)ColorConverter.ConvertFromString(saved.NeedleColor);
            scale = (Color)ColorConverter.ConvertFromString(saved.ScaleColor);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or NotSupportedException) { throw new InvalidDataException("Invalid PotMeter color.", ex); }
        base.LoadDocumentData(saved.Base);
        _minimum = saved.Minimum; _maximum = saved.Maximum; _value = saved.Value; _step = saved.Step;
        _showScale = saved.ShowScale; _scaleSteps = saved.ScaleSteps; _needleColor = needle; _scaleColor = scale; _valueProperty = saved.ValueProperty.Trim();
        OnPropertyChanged(nameof(Minimum)); OnPropertyChanged(nameof(Maximum)); OnPropertyChanged(nameof(Step));
        OnPropertyChanged(nameof(ShowScale)); OnPropertyChanged(nameof(ScaleSteps)); OnPropertyChanged(nameof(NeedleColor));
        OnPropertyChanged(nameof(ScaleColor)); OnPropertyChanged(nameof(ValueProperty)); NotifyValue();
    }
    public override TreeItemNode Copy()
    {
        var copy = new PotMeterViewModel(_variables);
        copy.LoadDocumentData(SaveDocumentData());
        return Copy(copy);
    }
}
