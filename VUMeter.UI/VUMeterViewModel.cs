using CommunityToolkit.Mvvm.Input;
using Controls.UI;
using FlexibleHMI.Interfaces;
using VariabeleManager.Interfaces;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Windows.Threading;

namespace VUMeter.UI;

internal sealed partial class VUMeterViewModel : BaseControlViewModel, IPlotSizeSettings
{
    private const double FallbackWidth = 500;
    private const double FallbackHeight = 300;
    private readonly IVariableHandler _variables;
    private readonly Dispatcher _dispatcher;
    private bool _detached = true;
    private int _version;
    private bool _showLegend;
    private string _showLegendProperty = "";
    private bool _autoSelect = true;

    /// <summary>
    /// Initializes a new instance of VUMeterViewModel.
    /// </summary>
    public VUMeterViewModel(IVariableHandler variables) : base(variables ?? throw new ArgumentNullException(nameof(variables)), true)
    {
        _variables = variables;
        _dispatcher = Dispatcher.CurrentDispatcher;
        InitializeAppearance();
        Title = "VU";
        SubTitle = "NEEDLE ANGLE";
        Name = "VU Meter";
        Description = "Display numeric properties as needle angles.";
        Image = VUMeterCreator.GetIcon();
        Bindings[nameof(Width)].PropertyChanged += (_, _) => NotifySizeChanged();
        Bindings[nameof(Height)].PropertyChanged += (_, _) => NotifySizeChanged();
        Inputs.Add(new VUMeterInputViewModel(InputChanged));
        RefreshNames();
        UpdateInput(Inputs[0]);
    }
    /// <summary>
    /// Gets the available numeric variable names that can be monitored by meter inputs.
    /// </summary>
    public ObservableCollection<string> NumericPropertyNames { get; } = [];
    /// <summary>
    /// Gets the available Boolean variable names used for conditional legend visibility.
    /// </summary>
    public ObservableCollection<string> BooleanPropertyNames { get; } = [];
    /// <summary>
    /// Gets the editable meter input rows.
    /// </summary>
    public ObservableCollection<VUMeterInputViewModel> Inputs { get; } = [];
    public override IEnumerable<VariabeleReference> GetPropertyReferences() => VariabeleReference.WithRoots(
        GetBindingReferences()
            .Concat(VariabeleReference.From((ShowLegendProperty, "Legend visibility"), (ShowScaleProperty, "Scale visibility"), (ScaleStepsProperty, "Scale steps"),
                (ScaleColor.PropertyName, "Scale color"), (TextColor.PropertyName, "Text color")))
            .Concat(Inputs.SelectMany((input, index) => VariabeleReference.From((input.PropertyName, $"Input {index + 1}"), (input.ColorProperty, $"Input {index + 1} color"), (input.NameProperty, $"Input {index + 1} name")))),
        name => VariabeleBinding.GetRootName(_variables, name));
    /// <summary>
    /// Gets the supported colors offered for meter inputs.
    /// </summary>
    public IReadOnlyList<string> Colors => XYPointViewModel.Colors;
    /// <summary>Gets the width used for rendering, falling back to a default when the base width is not a valid size.</summary>
    public double EffectiveWidth => ResolveSize(nameof(Width), FallbackWidth);
    /// <summary>Gets the height used for rendering, falling back to a default when the base height is not a valid size.</summary>
    public double EffectiveHeight => ResolveSize(nameof(Height), FallbackHeight);
    public bool CanResize => Bindings[nameof(Width)].PropertyName.Length == 0 && Bindings[nameof(Height)].PropertyName.Length == 0;
    private static bool ValidPlotSize(double value) => double.IsFinite(value) && value >= 1 && value <= 10000;
    private double ResolveSize(string name, double fallback) => Bindings[name].Effective is double size && ValidPlotSize(size) ? size : fallback;
    double IPlotSizeSettings.PlotWidth => EffectiveWidth;
    double IPlotSizeSettings.PlotHeight => EffectiveHeight;
    bool IPlotSizeSettings.KeepAspectRatio => Bindings[nameof(KeepAspectRatio)].Effective is true;
    void IPlotSizeSettings.SetPlotSize(double width, double height)
    {
        if (!ValidPlotSize(width) || !ValidPlotSize(height))
            throw new ArgumentOutOfRangeException(nameof(width), "Meter size must be between 1 and 10000 device-independent pixels.");
        SetSizeDirect(width, height);
    }
    private void NotifySizeChanged()
    {
        OnPropertyChanged(nameof(EffectiveWidth));
        OnPropertyChanged(nameof(EffectiveHeight));
        OnPropertyChanged(nameof(CanResize));
    }
    /// <summary>
    /// Gets the maximum needle angle, in degrees.
    /// </summary>
    public double MaximumAngle => 50;
    /// <summary>
    /// Gets or sets the manual legend visibility used when no visibility variable is selected.
    /// </summary>
    public bool ShowLegend
    {
        get => _showLegend;
        set { if (SetProperty(ref _showLegend, value)) { NotifyLegendChanged(); RaiseDocumentDataChanged(); } }
    }
    /// <summary>
    /// Gets or sets the optional Boolean variable name that controls legend visibility.
    /// </summary>
    public string ShowLegendProperty
    {
        get => _showLegendProperty;
        set { if (SetProperty(ref _showLegendProperty, value ?? "")) { NotifyLegendChanged(); RaiseDocumentDataChanged(); } }
    }
    /// <summary>
    /// Gets the resolved legend visibility after applying the optional variable binding.
    /// </summary>
    public bool EffectiveShowLegend => LegendVisibility.Evaluate(_variables, ShowLegendProperty, ShowLegend).Visible;
    /// <summary>
    /// Gets the status message for the optional legend visibility binding.
    /// </summary>
    public string LegendStatus => LegendVisibility.Evaluate(_variables, ShowLegendProperty, ShowLegend).Status;
    private void NotifyLegendChanged()
    {
        OnPropertyChanged(nameof(EffectiveShowLegend));
        OnPropertyChanged(nameof(LegendStatus));
    }
    /// <summary>
    /// Gets the kind.
    /// </summary>
    public override string Kind => VUMeterCreator.jsonkey;
    /// <summary>
    /// Gets the max children.
    /// </summary>
    public override int MaxChildren => 0;
    /// <summary>
    /// Gets the child rule.
    /// </summary>
    public override string ChildRule => "No Children here";
    /// <summary>
    /// Gets the can accept children.
    /// </summary>
    public override bool CanAcceptChildren => false;

    [RelayCommand]
    private void AddInput()
    {
        var input = new VUMeterInputViewModel(InputChanged) { Color = Colors[Inputs.Count % Colors.Count] };
        Inputs.Add(input);
        UpdateInput(input);
        RaiseDocumentDataChanged();
    }

    [RelayCommand]
    private void RemoveInput(VUMeterInputViewModel? input)
    {
        if (input is null || !Inputs.Remove(input)) return;
        _autoSelect = false;
        RaiseDocumentDataChanged();
    }
    /// <inheritdoc/>
    public override TreeItemNode Copy()
    {
        var copy = new VUMeterViewModel(_variables);
        Copy(copy);
        copy.LoadDocumentData(SaveDocumentData());
        return copy;
    }
    /// <summary>
    /// Saves document data.
    /// </summary>
    public override JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(new Settings(base.SaveDocumentData(),
        Inputs.Select(i => new InputSettings(i.PropertyName, i.Color, i.DirectAngle, i.ColorProperty, i.NeedleName, i.NameProperty)).ToList(),
        ShowLegend, ShowLegendProperty, ScaleColor.Save(), TextColor.Save(), ShowScale, ShowScaleProperty, ScaleSteps, ScaleStepsProperty));
    /// <summary>
    /// Loads document data.
    /// </summary>
    public override void LoadDocumentData(JsonElement data)
    {
        var settings = data.Deserialize<Settings>() ?? throw new InvalidDataException("Invalid VU meter settings.");
        if (settings.Base.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Missing base control settings.");
        if (settings.ShowLegendProperty is null || settings.ShowScaleProperty is null || settings.ScaleStepsProperty is null || settings.ScaleSteps is < 1 or > 50 ||
            !MeterColorSource.IsValid(settings.TextColor) || !MeterColorSource.IsValid(settings.ScaleColor) ||
            (settings.Inputs is not null && settings.Inputs.Any(i => i is null || i.PropertyName is null || i.ColorProperty is null || i.NameProperty is null || !ColorValue.TryParse(i.Color, out _) || (i.DirectAngle.HasValue && !double.IsFinite(i.DirectAngle.Value)))))
            throw new InvalidDataException("Invalid VU meter input, color or scale settings.");
        base.LoadDocumentData(settings.Base);
        TextColor.Load(settings.TextColor);
        ScaleColor.Load(settings.ScaleColor);
        ShowScale = settings.ShowScale;
        ShowScaleProperty = settings.ShowScaleProperty;
        ScaleSteps = settings.ScaleSteps;
        ScaleStepsProperty = settings.ScaleStepsProperty;
        _scaleStepsInputError = "";
        NotifyScale();
        NotifySizeChanged();
        _autoSelect = false;
        Inputs.Clear();
        foreach (var saved in settings.Inputs ?? [new InputSettings(string.Empty, "Black")])
        {
            var input = new VUMeterInputViewModel(InputChanged) { PropertyName = saved.PropertyName, Color = saved.Color, DirectAngle = saved.DirectAngle, ColorProperty = saved.ColorProperty, NeedleName = saved.NeedleName, NameProperty = saved.NameProperty };
            Inputs.Add(input);
            UpdateInput(input);
        }
        ShowLegend = settings.ShowLegend;
        ShowLegendProperty = settings.ShowLegendProperty;
    }
    /// <summary>
    /// Handles the document item detached notification.
    /// </summary>
    public override void OnDocumentItemDetached()
    {
        base.OnDocumentItemDetached();
        _detached = true;
        Interlocked.Increment(ref _version);
        _variables.VariableChanged -= OnVariableChanged;
    }
    /// <summary>
    /// Handles the document item reattached notification.
    /// </summary>
    public override void OnDocumentItemReattached()
    {
        base.OnDocumentItemReattached();
        if (!_detached) return;
        _detached = false;
        Interlocked.Increment(ref _version);
        _variables.VariableChanged += OnVariableChanged;
        RefreshNames();
        foreach (var input in Inputs) UpdateInput(input);
        NotifyLegendChanged();
        NotifySizeChanged();
        foreach (var source in ColorSources) source.NotifyResolved();
        NotifyScale();
    }

    private void InputChanged(VUMeterInputViewModel input)
    {
        _autoSelect = false;
        UpdateInput(input);
        RaiseDocumentDataChanged();
    }

    private void OnVariableChanged(object? sender, VariableChanged change)
    {
        var version = Volatile.Read(ref _version);
        void Apply()
        {
            if (_detached || version != Volatile.Read(ref _version)) return;
            if (change.OldValue is null || change.NewValue is null || change.OldValue.GetType() != change.NewValue.GetType() || change.OldValue is StructValue || change.NewValue is StructValue) RefreshNames();
            foreach (var input in Inputs)
                if (VariabeleBinding.IsAffected(input.PropertyName, change.Name) || VariabeleBinding.IsAffected(input.ColorProperty, change.Name) || VariabeleBinding.IsAffected(input.NameProperty, change.Name)) UpdateInput(input);
            if (VariabeleBinding.IsAffected(ShowLegendProperty, change.Name)) NotifyLegendChanged();
            foreach (var source in ColorSources)
                if (VariabeleBinding.IsAffected(source.PropertyName, change.Name)) source.NotifyResolved();
            if (VariabeleBinding.IsAffected(ShowScaleProperty, change.Name) || VariabeleBinding.IsAffected(ScaleStepsProperty, change.Name)) NotifyScale();
        }
        if (_dispatcher.CheckAccess()) Apply();
        else _dispatcher.BeginInvoke(new Action(Apply));
    }

    private void RefreshNames()
    {
        var names = VariabeleBinding.GetNames<double>(_variables).Concat(VariabeleBinding.GetNames<int>(_variables))
            .Distinct(StringComparer.Ordinal).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        for (var index = NumericPropertyNames.Count - 1; index >= 0; index--)
            if (!names.Contains(NumericPropertyNames[index], StringComparer.Ordinal)) NumericPropertyNames.RemoveAt(index);
        foreach (var name in names)
            if (!NumericPropertyNames.Contains(name, StringComparer.Ordinal)) NumericPropertyNames.Add(name);
        var booleanNames = VariabeleBinding.GetNames<bool>(_variables).Distinct(StringComparer.Ordinal).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        for (var index = BooleanPropertyNames.Count - 1; index >= 0; index--)
            if (!booleanNames.Contains(BooleanPropertyNames[index], StringComparer.Ordinal)) BooleanPropertyNames.RemoveAt(index);
        foreach (var name in booleanNames)
            if (!BooleanPropertyNames.Contains(name, StringComparer.Ordinal)) BooleanPropertyNames.Add(name);
        if (_autoSelect && Inputs.Count == 1 && string.IsNullOrEmpty(Inputs[0].PropertyName) && names.Length > 0)
            Inputs[0].PropertyName = names[0];
    }

    private void UpdateInput(VUMeterInputViewModel input)
    {
        var name = input.NeedleName;
        var nameStatus = "";
        if (input.NameProperty.Length != 0)
        {
            if (VariabeleBinding.TryGet<string>(_variables, input.NameProperty, out var propertyName) && propertyName is not null) name = propertyName;
            else nameStatus = $"Property '{input.NameProperty}' must be an available String; using the direct name.";
        }
        input.UpdateName(name, nameStatus);
        double? value = null;
        if (string.IsNullOrWhiteSpace(input.PropertyName)) value = input.DirectAngle;
        else
        {
            if (VariabeleBinding.TryGet<double>(_variables, input.PropertyName, out var number) && double.IsFinite(number)) value = number;
            else if (VariabeleBinding.TryGet<int>(_variables, input.PropertyName, out var integer)) value = integer;
        }
        input.Update(value, MaximumAngle);
        System.Drawing.Color color;
        var validColor = string.IsNullOrWhiteSpace(input.ColorProperty)
            ? ColorValue.TryParse(input.Color, out color)
            : VariabeleBinding.TryGet(_variables, input.ColorProperty, out color);
        input.UpdateColor(validColor ? ColorValue.Format(color) : null,
            validColor ? "" : $"Color property '{input.ColorProperty}' must be an available Color.");
    }

    private sealed record Settings(JsonElement Base, List<InputSettings>? Inputs = null, bool ShowLegend = false, string ShowLegendProperty = "", MeterColorSettings? ScaleColor = null, MeterColorSettings? TextColor = null, bool ShowScale = true, string ShowScaleProperty = "", int ScaleSteps = 20, string ScaleStepsProperty = "");
    private sealed record InputSettings(string PropertyName, string Color, double? DirectAngle = null, string ColorProperty = "", string? NeedleName = null, string NameProperty = "");
}
