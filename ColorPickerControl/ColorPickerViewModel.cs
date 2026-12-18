using System.IO;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Threading;
using Controls.UI;
using FlexibleHMI.Interfaces;
using VariabeleManager.Interfaces;
using DrawingColor = System.Drawing.Color;

namespace ColorPickerControl;

/// <summary>Document settings and editable color output for a color picker.</summary>
public sealed class ColorPickerViewModel : BaseControlViewModel
{
    private readonly IVariableHandler _variables;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private bool _detached = true;
    private int _version;
    private Color _directValue = Colors.Black, _currentValue = Colors.Black;
    private string _valueProperty = "", _status = "";
    private bool _canEditValue = true;

    public ColorPickerViewModel(IVariableHandler variables) : base(variables ?? throw new ArgumentNullException(nameof(variables)), true)
    {
        _variables = variables;
        Name = "Color picker";
        Title = "Color picker";
        Description = "Editable color picker";
        Image = TreeItemOption.CreateDiamondImage(Colors.MediumPurple);
        Bindings[nameof(Width)].PropertyName = "";
        Bindings[nameof(Height)].PropertyName = "";
        SetSizeDirect(120, 40);
    }

    public override string Kind => "colorpicker";

    /// <summary>The selected color; writes to the selected variable or to the saved direct value.</summary>
    public Color Value
    {
        get => _currentValue;
        set
        {
            if (_valueProperty.Length == 0)
            {
                if (_directValue != value)
                {
                    _directValue = value;
                    RefreshValue();
                    RaiseDocumentDataChanged();
                }
                return;
            }
            try
            {
                bool written;
                if (VariabeleBinding.TryGet<DrawingColor>(_variables, _valueProperty, out _))
                    written = VariabeleBinding.TrySet(_variables, _valueProperty, DrawingColor.FromArgb(value.A, value.R, value.G, value.B));
                else if (VariabeleBinding.TryGet<Brush>(_variables, _valueProperty, out var brush) && brush is SolidColorBrush solid)
                {
                    var replacement = OnBrushThread(solid, () =>
                    {
                        var clone = solid.CloneCurrentValue();
                        clone.Color = value;
                        if (!clone.CanFreeze) throw new InvalidOperationException("The solid brush cannot be frozen safely.");
                        clone.Freeze();
                        return clone;
                    });
                    written = VariabeleBinding.TrySet<Brush>(_variables, _valueProperty, replacement);
                }
                else
                {
                    RefreshValue();
                    if (Status.Length == 0) Status = "The selected property cannot be written.";
                    OnPropertyChanged(nameof(Value));
                    return;
                }
                RefreshValue();
                if (!written) Status = "The selected property could not be written.";
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or NotSupportedException)
            {
                RefreshValue();
                Status = $"Could not write the selected property: {ex.Message}";
            }
            // Restore the displayed value after failed writes as well as conversions.
            OnPropertyChanged(nameof(Value));
        }
    }

    /// <summary>Variable or struct-field path, or empty to use the direct value.</summary>
    public string ValueProperty
    {
        get => _valueProperty;
        set
        {
            if (SetProperty(ref _valueProperty, value?.Trim() ?? ""))
            {
                RefreshValue();
                RaiseDocumentDataChanged();
            }
        }
    }

    /// <summary>Validation or write error; empty when the current value is usable.</summary>
    public string Status { get => _status; private set => SetProperty(ref _status, value); }
    /// <summary>False when the selected value is unavailable or is not a solid color.</summary>
    public bool CanEditValue { get => _canEditValue; private set => SetProperty(ref _canEditValue, value); }

    private static T OnBrushThread<T>(Brush brush, Func<T> action)
    {
        if (!brush.CheckAccess()) throw new InvalidOperationException("The selected brush belongs to another thread and is not frozen.");
        return action();
    }

    private void RefreshValue()
    {
        Color color = _directValue;
        string status = "";
        if (_valueProperty.Length != 0)
        {
            try
            {
                if (VariabeleBinding.TryGet<DrawingColor>(_variables, _valueProperty, out var drawing))
                    color = Color.FromArgb(drawing.A, drawing.R, drawing.G, drawing.B);
                else if (VariabeleBinding.TryGet<Brush>(_variables, _valueProperty, out var brush) && brush is not null)
                {
                    if (brush is SolidColorBrush solid) color = OnBrushThread(solid, () => solid.Color);
                    else status = "The selected brush is not a solid color brush and cannot be edited.";
                }
                else status = "The selected property is unavailable or is not a Color or Brush.";
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or NotSupportedException)
            {
                status = $"Could not read the selected property: {ex.Message}";
            }
        }
        Status = status;
        CanEditValue = status.Length == 0;
        if (_currentValue != color)
        {
            _currentValue = color;
            OnPropertyChanged(nameof(Value));
        }
    }

    public override IEnumerable<VariabeleReference> GetPropertyReferences() => VariabeleReference.WithRoots(
        GetBindingReferences().Concat(VariabeleReference.From((ValueProperty, "Value"))),
        name => VariabeleBinding.GetRootName(_variables, name));

    public override void OnDocumentItemReattached()
    {
        base.OnDocumentItemReattached();
        if (!_detached) return;
        _detached = false;
        Interlocked.Increment(ref _version);
        _variables.VariableChanged += OnVariableChanged;
        RefreshValue();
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
            if (!_detached && version == Volatile.Read(ref _version) && VariabeleBinding.IsAffected(ValueProperty, change.Name))
                RefreshValue();
        }
        if (_dispatcher.CheckAccess()) Apply();
        else if (!_dispatcher.HasShutdownStarted && !_dispatcher.HasShutdownFinished) _dispatcher.BeginInvoke(new Action(Apply));
    }

    private sealed record Settings(JsonElement Base, string DirectValue, string ValueProperty);

    public override JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(new Settings(base.SaveDocumentData(), _directValue.ToString(), ValueProperty));

    public override void LoadDocumentData(JsonElement data)
    {
        Settings saved;
        Color direct;
        try
        {
            saved = data.Deserialize<Settings>() ?? throw new InvalidDataException("Invalid color picker settings.");
            if (saved.Base.ValueKind != JsonValueKind.Object || string.IsNullOrWhiteSpace(saved.DirectValue) || saved.ValueProperty is null)
                throw new InvalidDataException("Invalid color picker settings.");
            direct = (Color)ColorConverter.ConvertFromString(saved.DirectValue);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or FormatException or NotSupportedException)
        {
            throw new InvalidDataException("Invalid color picker settings.", ex);
        }
        base.LoadDocumentData(saved.Base);
        _directValue = direct;
        _valueProperty = saved.ValueProperty.Trim();
        OnPropertyChanged(nameof(ValueProperty));
        RefreshValue();
    }

    public override TreeItemNode Copy()
    {
        var copy = new ColorPickerViewModel(_variables);
        copy.LoadDocumentData(SaveDocumentData());
        return Copy(copy);
    }
}
