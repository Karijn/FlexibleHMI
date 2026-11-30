using CommunityToolkit.Mvvm.Input;
using FlexibleHMI.Interfaces;
using PropertyManager.Interfaces;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows.Threading;

namespace VUMeter.UI;

internal sealed partial class VUMeterViewModel : TreeItemNode, ITreeItemDocumentData, IDocumentDataChangeNotifier, IDocumentItemDetached, IPropertyUsageProvider, IPlotSizeSettings
{
    private readonly IVariableHandler _variables;
    private readonly Dispatcher _dispatcher;
    private bool _detached = true;
    private int _version;
    private bool _showLegend;
    private string _showLegendProperty = "";
    private bool _autoSelect = true;
    private double _plotWidth = 500;
    private double _plotHeight = 300;
    private string _widthProperty = "";
    private string _heightProperty = "";
    private string _widthInputError = "";
    private string _heightInputError = "";
    private bool _keepAspectRatio = true;
    /// <summary>
    /// Initializes a new instance of VUMeterViewModel.
    /// </summary>
    public VUMeterViewModel(IVariableHandler variables)
    {
        _variables = variables ?? throw new ArgumentNullException(nameof(variables));
        _dispatcher = Dispatcher.CurrentDispatcher;
        InitializePlacement();
        InitializeAppearance();
        Name = "VU Meter";
        Description = "Display numeric properties as needle angles.";
        Image = VUMeterCreator.GetIcon();
        Inputs.Add(new VUMeterInputViewModel(InputChanged));
        RefreshNames();
        UpdateInput(Inputs[0]);
    }
    /// <summary>
    /// Occurs when meter settings change and the host should mark the document as modified.
    /// </summary>
    public event EventHandler? DocumentDataChanged;
    /// <summary>Gets the shared property store used by the legend selector.</summary>
    public IVariableHandler Variables => _variables;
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
    public IEnumerable<PropertyReference> GetPropertyReferences() => PropertyReference.WithRoots(
        PropertyReference.From((ShowLegendProperty, "Legend visibility"), (WidthProperty, "Meter width"), (HeightProperty, "Meter height"),
            (ShowScaleProperty, "Scale visibility"), (ScaleStepsProperty, "Scale steps"), (BorderColor.PropertyName, "Border color"), (BorderWidth.PropertyName, "Border width"),
            (BackColor.PropertyName, "Background color"), (ScaleColor.PropertyName, "Scale color"), (DisabledBackColor.PropertyName, "Disabled background color"),
            (TitleProperty, "Title"), (SubtitleProperty, "Subtitle"), (TextColor.PropertyName, "Text color"),
            (TitleColor.PropertyName, "Title color"), (SubtitleColor.PropertyName, "Subtitle color"), (TitlePlacement.PropertyName, "Title placement"), (SubtitlePlacement.PropertyName, "Subtitle placement"),
            (TitleFontProperty, "Title font"), (SubtitleFontProperty, "Subtitle font"), (TitleFontSizeProperty, "Title font size"), (SubtitleFontSizeProperty, "Subtitle font size"))
            .Concat(Inputs.SelectMany((input, index) => PropertyReference.From((input.PropertyName, $"Input {index + 1}"), (input.ColorProperty, $"Input {index + 1} color"), (input.NameProperty, $"Input {index + 1} name")))),
        name => PropertyBinding.GetRootName(_variables, name));
    /// <summary>
    /// Gets the supported colors offered for meter inputs.
    /// </summary>
    public IReadOnlyList<string> Colors => XYPointViewModel.Colors;
    public double PlotWidth
    {
        get => _plotWidth;
        set => SetPlotSize(value, KeepAspectRatio && CanResize ? _plotHeight * (value / _plotWidth) : _plotHeight);
    }
    public double PlotHeight
    {
        get => _plotHeight;
        set => SetPlotSize(KeepAspectRatio && CanResize ? _plotWidth * (value / _plotHeight) : _plotWidth, value);
    }
    public string WidthProperty
    {
        get => _widthProperty;
        set { if (SetProperty(ref _widthProperty, value ?? "")) { NotifySizeChanged(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } }
    }
    public string HeightProperty
    {
        get => _heightProperty;
        set { if (SetProperty(ref _heightProperty, value ?? "")) { NotifySizeChanged(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } }
    }
    public bool CanResize => string.IsNullOrWhiteSpace(WidthProperty) && string.IsNullOrWhiteSpace(HeightProperty);
    public double EffectiveWidth => ResolveSize(WidthProperty, PlotWidth, out _);
    public double EffectiveHeight => ResolveSize(HeightProperty, PlotHeight, out _);
    public string WidthStatus { get { ResolveSize(WidthProperty, PlotWidth, out var error); return string.IsNullOrEmpty(WidthProperty) ? _widthInputError : error; } }
    public string HeightStatus { get { ResolveSize(HeightProperty, PlotHeight, out var error); return string.IsNullOrEmpty(HeightProperty) ? _heightInputError : error; } }
    public string WidthText { get => PlotWidth.ToString("R", CultureInfo.CurrentCulture); set => SetSizeText(value, true); }
    public string HeightText { get => PlotHeight.ToString("R", CultureInfo.CurrentCulture); set => SetSizeText(value, false); }
    public bool KeepAspectRatio
    {
        get => _keepAspectRatio;
        set { if (SetProperty(ref _keepAspectRatio, value)) DocumentDataChanged?.Invoke(this, EventArgs.Empty); }
    }
    private static bool ValidPlotSize(double value) => double.IsFinite(value) && value >= 1 && value <= 10000;
    void IPlotSizeSettings.SetPlotSize(double width, double height) => SetPlotSize(width, height);
    private void SetPlotSize(double width, double height)
    {
        if (!ValidPlotSize(width) || !ValidPlotSize(height))
            throw new ArgumentOutOfRangeException(nameof(width), "Meter size must be between 1 and 10000 device-independent pixels.");
        var changed = SetProperty(ref _plotWidth, width, nameof(PlotWidth));
        changed |= SetProperty(ref _plotHeight, height, nameof(PlotHeight));
        if (changed)
        {
            OnPropertyChanged(nameof(WidthText));
            OnPropertyChanged(nameof(HeightText));
            NotifySizeChanged();
            DocumentDataChanged?.Invoke(this, EventArgs.Empty);
        }
    }
    private void SetSizeText(string? text, bool width)
    {
        var error = "";
        if (!double.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var value) || !ValidPlotSize(value))
            error = "Enter a finite size between 1 and 10000.";
        else
        {
            try { if (width) PlotWidth = value; else PlotHeight = value; }
            catch (ArgumentOutOfRangeException) { error = "The aspect-locked size must remain between 1 and 10000."; }
        }
        if (width) { _widthInputError = error; OnPropertyChanged(nameof(WidthStatus)); }
        else { _heightInputError = error; OnPropertyChanged(nameof(HeightStatus)); }
    }
    private double ResolveSize(string property, double direct, out string error)
    {
        error = "";
        if (string.IsNullOrWhiteSpace(property)) return direct;
        if (PropertyBinding.TryGet<double>(_variables, property, out var number) && ValidPlotSize(number)) return number;
        if (PropertyBinding.TryGet<int>(_variables, property, out var integer) && ValidPlotSize(integer)) return integer;
        error = $"Property '{property}' must be an available numeric size between 1 and 10000; using the direct size.";
        return direct;
    }
    private void NotifySizeChanged()
    {
        OnPropertyChanged(nameof(EffectiveWidth));
        OnPropertyChanged(nameof(EffectiveHeight));
        OnPropertyChanged(nameof(WidthStatus));
        OnPropertyChanged(nameof(HeightStatus));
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
        set { if (SetProperty(ref _showLegend, value)) { NotifyLegendChanged(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } }
    }
    /// <summary>
    /// Gets or sets the optional Boolean variable name that controls legend visibility.
    /// </summary>
    public string ShowLegendProperty
    {
        get => _showLegendProperty;
        set { if (SetProperty(ref _showLegendProperty, value ?? "")) { NotifyLegendChanged(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } }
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
        DocumentDataChanged?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void RemoveInput(VUMeterInputViewModel? input)
    {
        if (input is null || !Inputs.Remove(input)) return;
        _autoSelect = false;
        DocumentDataChanged?.Invoke(this, EventArgs.Empty);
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
    public JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(new Settings(null,
        Inputs.Select(i => new InputSettings(i.PropertyName, i.Color, i.DirectAngle, i.ColorProperty, i.NeedleName, i.NameProperty)).ToList(), ShowLegend, ShowLegendProperty, PlotWidth, PlotHeight, KeepAspectRatio, WidthProperty, HeightProperty,
        BorderColor.Save(), BackColor.Save(), ScaleColor.Save(), DisabledBackColor.Save(), ShowScale, ShowScaleProperty, ScaleSteps, ScaleStepsProperty,
        TextColor: TextColor.Save(), Title: Title, TitleProperty: TitleProperty, Subtitle: Subtitle, SubtitleProperty: SubtitleProperty,
        TitleFont: TitleFont, SubtitleFont: SubtitleFont, TitleFontSize: TitleFontSize, SubtitleFontSize: SubtitleFontSize,
        TitleColor: TitleColor.Save(), SubtitleColor: SubtitleColor.Save(), TitleFontProperty: TitleFontProperty, SubtitleFontProperty: SubtitleFontProperty,
        TitleFontSizeProperty: TitleFontSizeProperty, SubtitleFontSizeProperty: SubtitleFontSizeProperty, BorderWidth: BorderWidth.Save(), TitlePlacement: TitlePlacement.Save(), SubtitlePlacement: SubtitlePlacement.Save()));
    /// <summary>
    /// Loads document data.
    /// </summary>
    public void LoadDocumentData(JsonElement data)
    {
        var settings = data.Deserialize<Settings>() ?? throw new InvalidDataException("Invalid VU meter settings.");
        var title = data.TryGetProperty("Title", out _) ? settings.Title : data.TryGetProperty("Text", out _) ? settings.Text : "VU";
        var titleProperty = data.TryGetProperty("TitleProperty", out _) ? settings.TitleProperty : data.TryGetProperty("TextProperty", out _) ? settings.TextProperty : "";
        var titleFont = data.TryGetProperty("TitleFont", out _) ? settings.TitleFont : "Times New Roman";
        var subtitleFont = data.TryGetProperty("SubtitleFont", out _) ? settings.SubtitleFont : System.Windows.SystemFonts.MessageFontFamily.Source;
        if (!ValidPlotSize(settings.PlotWidth) || !ValidPlotSize(settings.PlotHeight) || settings.ShowLegendProperty is null || settings.WidthProperty is null || settings.HeightProperty is null || settings.ShowScaleProperty is null || settings.ScaleStepsProperty is null || settings.ScaleSteps is < 1 or > 50 ||
            title is null || titleProperty is null || settings.Subtitle is null || settings.SubtitleProperty is null || string.IsNullOrWhiteSpace(titleFont) || string.IsNullOrWhiteSpace(subtitleFont) || !ValidFontSize(settings.TitleFontSize) || !ValidFontSize(settings.SubtitleFontSize) || !MeterColorSource.IsValid(settings.TextColor) ||
            settings.TitleFontProperty is null || settings.SubtitleFontProperty is null || settings.TitleFontSizeProperty is null || settings.SubtitleFontSizeProperty is null || !MeterColorSource.IsValid(settings.TitleColor) || !MeterColorSource.IsValid(settings.SubtitleColor) ||
            !TitlePlacement.IsValid(settings.TitlePlacement) || !SubtitlePlacement.IsValid(settings.SubtitlePlacement) ||
            !MeterColorSource.IsValid(settings.BorderColor) || !MeterColorSource.IsValid(settings.BackColor) || !MeterColorSource.IsValid(settings.ScaleColor) || !MeterColorSource.IsValid(settings.DisabledBackColor) || !BorderWidthSource.IsValid(settings.BorderWidth) ||
            (settings.Inputs is not null && settings.Inputs.Any(i => i is null || i.PropertyName is null || i.ColorProperty is null || i.NameProperty is null || !ColorValue.TryParse(i.Color, out _) || (i.DirectAngle.HasValue && !double.IsFinite(i.DirectAngle.Value)))))
            throw new InvalidDataException("Invalid VU meter input, size, text, color or scale settings.");
        Title = title;
        TitleProperty = titleProperty;
        Subtitle = settings.Subtitle;
        SubtitleProperty = settings.SubtitleProperty;
        TitleFont = titleFont;
        SubtitleFont = subtitleFont;
        TitleFontSize = settings.TitleFontSize;
        SubtitleFontSize = settings.SubtitleFontSize;
        TitleFontProperty = settings.TitleFontProperty;
        SubtitleFontProperty = settings.SubtitleFontProperty;
        TitleFontSizeProperty = settings.TitleFontSizeProperty;
        SubtitleFontSizeProperty = settings.SubtitleFontSizeProperty;
        _titleFontSizeError = _subtitleFontSizeError = "";
        OnPropertyChanged(nameof(TitleFontSizeText));
        OnPropertyChanged(nameof(SubtitleFontSizeText));
        NotifyFonts();
        TextColor.Load(settings.TextColor);
        TitleColor.Load(settings.TitleColor ?? settings.TextColor);
        SubtitleColor.Load(settings.SubtitleColor ?? settings.TextColor);
        TitlePlacement.Load(settings.TitlePlacement); SubtitlePlacement.Load(settings.SubtitlePlacement);
        BorderColor.Load(settings.BorderColor);
        BorderWidth.Load(settings.BorderWidth);
        BackColor.Load(settings.BackColor);
        ScaleColor.Load(settings.ScaleColor);
        DisabledBackColor.Load(settings.DisabledBackColor);
        ShowScale = settings.ShowScale;
        ShowScaleProperty = settings.ShowScaleProperty;
        ScaleSteps = settings.ScaleSteps;
        ScaleStepsProperty = settings.ScaleStepsProperty;
        _scaleStepsInputError = "";
        NotifyScale();
        SetPlotSize(settings.PlotWidth, settings.PlotHeight);
        _widthInputError = _heightInputError = "";
        OnPropertyChanged(nameof(WidthText));
        OnPropertyChanged(nameof(HeightText));
        WidthProperty = settings.WidthProperty;
        HeightProperty = settings.HeightProperty;
        NotifySizeChanged();
        KeepAspectRatio = settings.KeepAspectRatio;
        _autoSelect = false;
        Inputs.Clear();
        foreach (var saved in settings.Inputs ?? [new InputSettings(settings.PropertyName ?? string.Empty, "Black")])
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
    public void OnDocumentItemDetached()
    {
        _detached = true;
        Interlocked.Increment(ref _version);
        _variables.VariableChanged -= OnVariableChanged;
    }
    /// <summary>
    /// Handles the document item reattached notification.
    /// </summary>
    public void OnDocumentItemReattached()
    {
        if (!_detached) return;
        _detached = false;
        Interlocked.Increment(ref _version);
        _variables.VariableChanged += OnVariableChanged;
        RefreshNames();
        foreach (var input in Inputs) UpdateInput(input);
        NotifyLegendChanged();
        NotifySizeChanged();
        foreach (var source in ColorSources) source.NotifyResolved();
        BorderWidth.NotifyResolved();
        NotifyScale();
        NotifyCaptions();
        NotifyFonts();
        TitlePlacement.NotifyResolved(); SubtitlePlacement.NotifyResolved();
    }

    private void InputChanged(VUMeterInputViewModel input)
    {
        _autoSelect = false;
        UpdateInput(input);
        DocumentDataChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnVariableChanged(object? sender, VariableChanged change)
    {
        var version = Volatile.Read(ref _version);
        void Apply()
        {
            if (_detached || version != Volatile.Read(ref _version)) return;
            if (change.OldValue is null || change.NewValue is null || change.OldValue.GetType() != change.NewValue.GetType() || change.OldValue is StructValue || change.NewValue is StructValue) RefreshNames();
            foreach (var input in Inputs)
                if (PropertyBinding.IsAffected(input.PropertyName, change.Name) || PropertyBinding.IsAffected(input.ColorProperty, change.Name) || PropertyBinding.IsAffected(input.NameProperty, change.Name)) UpdateInput(input);
            if (PropertyBinding.IsAffected(ShowLegendProperty, change.Name)) NotifyLegendChanged();
            if (PropertyBinding.IsAffected(WidthProperty, change.Name) || PropertyBinding.IsAffected(HeightProperty, change.Name)) NotifySizeChanged();
            foreach (var source in ColorSources)
                if (PropertyBinding.IsAffected(source.PropertyName, change.Name)) source.NotifyResolved();
            if (PropertyBinding.IsAffected(BorderWidth.PropertyName, change.Name)) BorderWidth.NotifyResolved();
            if (PropertyBinding.IsAffected(ShowScaleProperty, change.Name) || PropertyBinding.IsAffected(ScaleStepsProperty, change.Name)) NotifyScale();
            if (TitlePlacement.IsAffected(change.Name)) TitlePlacement.NotifyResolved();
            if (SubtitlePlacement.IsAffected(change.Name)) SubtitlePlacement.NotifyResolved();
            if (PropertyBinding.IsAffected(TitleProperty, change.Name) || PropertyBinding.IsAffected(SubtitleProperty, change.Name)) NotifyCaptions();
            if (PropertyBinding.IsAffected(TitleFontProperty, change.Name) || PropertyBinding.IsAffected(SubtitleFontProperty, change.Name) || PropertyBinding.IsAffected(TitleFontSizeProperty, change.Name) || PropertyBinding.IsAffected(SubtitleFontSizeProperty, change.Name)) NotifyFonts();
        }
        if (_dispatcher.CheckAccess()) Apply();
        else _dispatcher.BeginInvoke(new Action(Apply));
    }

    private void RefreshNames()
    {
        var names = PropertyBinding.GetNames<double>(_variables).Concat(PropertyBinding.GetNames<int>(_variables))
            .Distinct(StringComparer.Ordinal).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        for (var index = NumericPropertyNames.Count - 1; index >= 0; index--)
            if (!names.Contains(NumericPropertyNames[index], StringComparer.Ordinal)) NumericPropertyNames.RemoveAt(index);
        foreach (var name in names)
            if (!NumericPropertyNames.Contains(name, StringComparer.Ordinal)) NumericPropertyNames.Add(name);
        var booleanNames = PropertyBinding.GetNames<bool>(_variables).Distinct(StringComparer.Ordinal).OrderBy(n => n, StringComparer.Ordinal).ToArray();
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
            if (PropertyBinding.TryGet<string>(_variables, input.NameProperty, out var propertyName) && propertyName is not null) name = propertyName;
            else nameStatus = $"Property '{input.NameProperty}' must be an available String; using the direct name.";
        }
        input.UpdateName(name, nameStatus);
        double? value = null;
        if (string.IsNullOrWhiteSpace(input.PropertyName)) value = input.DirectAngle;
        else
        {
            if (PropertyBinding.TryGet<double>(_variables, input.PropertyName, out var number) && double.IsFinite(number)) value = number;
            else if (PropertyBinding.TryGet<int>(_variables, input.PropertyName, out var integer)) value = integer;
        }
        input.Update(value, MaximumAngle);
        System.Drawing.Color color;
        var validColor = string.IsNullOrWhiteSpace(input.ColorProperty)
            ? ColorValue.TryParse(input.Color, out color)
            : PropertyBinding.TryGet(_variables, input.ColorProperty, out color);
        input.UpdateColor(validColor ? ColorValue.Format(color) : null,
            validColor ? "" : $"Color property '{input.ColorProperty}' must be an available Color.");
    }

    private sealed record Settings(string? PropertyName = null, List<InputSettings>? Inputs = null, bool ShowLegend = false, string ShowLegendProperty = "", double PlotWidth = 500, double PlotHeight = 300, bool KeepAspectRatio = true, string WidthProperty = "", string HeightProperty = "", MeterColorSettings? BorderColor = null, MeterColorSettings? BackColor = null, MeterColorSettings? ScaleColor = null, MeterColorSettings? DisabledBackColor = null, bool ShowScale = true, string ShowScaleProperty = "", int ScaleSteps = 20, string ScaleStepsProperty = "", [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? Text = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? TextProperty = null, MeterColorSettings? TextColor = null, string? Title = null, string? TitleProperty = null, string Subtitle = "NEEDLE ANGLE", string SubtitleProperty = "", string? TitleFont = null, string? SubtitleFont = null, double TitleFontSize = 26, double SubtitleFontSize = 10, MeterColorSettings? TitleColor = null, MeterColorSettings? SubtitleColor = null, string TitleFontProperty = "", string SubtitleFontProperty = "", string TitleFontSizeProperty = "", string SubtitleFontSizeProperty = "", BorderWidthSettings? BorderWidth = null, CaptionPlacementSettings? TitlePlacement = null, CaptionPlacementSettings? SubtitlePlacement = null);
    private sealed record InputSettings(string PropertyName, string Color, double? DirectAngle = null, string ColorProperty = "", string? NeedleName = null, string NameProperty = "");
}
