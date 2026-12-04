using FlexibleHMI.Interfaces;
using Inputs.UI.CheckBox;
using Inputs.UI.JoyStick;
using Inputs.UI.OnOffButton;
using VariabeleManager.Interfaces;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Threading;

namespace Inputs.UI;

internal abstract class InputViewModelBase : TreeItemNode, ITreeItemDocumentData, IDocumentDataChangeNotifier, IDocumentItemDetached, IVariabeleUsageProvider
{
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private bool _detached = true;
    private int _version;
    private string _propertyName = "";
    private string _status = "";
    private bool _isAvailable;
    protected string SavedYPropertyName = "";
    protected string SavedOptionsText = "Option 1\nOption 2";
    protected double SavedMinimum;
    protected double SavedMaximum = 100;
    protected bool SavedReturnToCenter;
    protected double SavedReturnSpeed = 1;
    protected bool SavedSliderVertical;
    protected double SavedSliderLength = 240;
    protected double SavedSliderThickness = 48;
    protected bool SavedSliderKeepAspectRatio = true;
    protected double SavedJoystickWidth = 160;
    protected double SavedJoystickHeight = 160;
    protected bool SavedJoystickKeepAspectRatio = true;
    protected double SavedPotentiometerWidth = 120;
    protected double SavedPotentiometerHeight = 120;
    protected bool SavedPotentiometerKeepAspectRatio = true;
    protected double SavedCheckBoxWidth = 120;
    protected double SavedCheckBoxHeight = 24;
    protected bool SavedCheckBoxKeepAspectRatio = true;
    protected double SavedComboBoxWidth = 200;
    protected double SavedComboBoxHeight = 24;
    protected bool SavedComboBoxKeepAspectRatio = true;
    protected bool SavedComboBoxKeepDefaultHeight;
    protected double SavedRadioButtonSetWidth = 160;
    protected double SavedRadioButtonSetHeight = 100;
    protected bool SavedRadioButtonSetKeepAspectRatio = true;
    protected double SavedOnOffButtonWidth = 100;
    protected double SavedOnOffButtonHeight = 40;
    protected bool SavedOnOffButtonKeepAspectRatio = true;
    protected double SavedMinimumAngle = -135;
    protected double SavedMaximumAngle = 135;
    protected double? SavedCenter;
    protected double? SavedYCenter;
    protected string SavedCenterProperty = "";
    protected string SavedYCenterProperty = "";
    protected bool SavedShowScale;
    protected int SavedScaleSteps = 10;
    protected int SavedYScaleSteps = 10;
    protected string SavedShowScaleProperty = "";
    protected string SavedScaleStepsProperty = "";
    protected string SavedYScaleStepsProperty = "";
    protected JoystickGuideLineMode SavedGuideLineMode;

    protected Color _foreColor = Colors.Red;
    public Color ForeColor
    {
        get => _foreColor;
        set
        {
            if (SetProperty(ref _foreColor, value))
                SettingsChanged();
        }
    }

    protected Color _backColor = Colors.SteelBlue;
    public Color BackColor
    {
        get => _backColor;
        set
        {
            if (SetProperty(ref _backColor, value))
                SettingsChanged();
        }
    }

    protected Color _backColorDisabled = Colors.LightGray;
    public Color BackColorDisabled
    {
        get => _backColorDisabled;
        set
        {
            if (SetProperty(ref _backColorDisabled, value))
                SettingsChanged();
        }
    }

    protected Color _borderColor = Colors.Black;
    public Color BorderColor
    {
        get => _borderColor;
        set
        {
            if (SetProperty(ref _borderColor, value))
                SettingsChanged();
        }
    }

    protected InputViewModelBase(IVariableHandler variables, string title)
    {
        Variables = variables;
        Title = new InputCaptionSource(variables, 16, SettingsChanged);
        Subtitle = new InputCaptionSource(variables, 12, SettingsChanged);
        Name = title;
        Description = "Property-bound input control";
        Image = TreeItemOption.CreateDiamondImage(Colors.SteelBlue);
    }

    public IVariableHandler Variables { get; }
    public InputCaptionSource Title { get; }
    public InputCaptionSource Subtitle { get; }
    public override int MaxChildren => 0;
    public override string ChildRule => "No children";
    public override bool CanAcceptChildren => false;
    public event EventHandler? DocumentDataChanged;
    public ObservableCollection<string> PropertyNames { get; } = [];

    public IEnumerable<VariabeleReference> GetPropertyReferences() => VariabeleReference.WithRoots(
        (this is JoystickViewModel
            ? VariabeleReference.From((PropertyName, "Input"), (SavedYPropertyName, "Y input"), (SavedCenterProperty, "X center"), (SavedYCenterProperty, "Y center"), (SavedShowScaleProperty, "Scale visibility"), (SavedScaleStepsProperty, "X scale steps"), (SavedYScaleStepsProperty, "Y scale steps"))
            : this is NumericInputViewModel
                ? VariabeleReference.From((PropertyName, "Input"), (SavedCenterProperty, "Center"), (SavedShowScaleProperty, "Scale visibility"), (SavedScaleStepsProperty, "Scale steps"))
                : VariabeleReference.From((PropertyName, "Input")))
        .Concat(VariabeleReference.From((Title.PropertyName, "Title"), (Title.FontProperty, "Title font"), (Title.SizeProperty, "Title font size"), (Title.PlacementProperty, "Title placement"), (Title.Color.PropertyName, "Title color"),
            (Subtitle.PropertyName, "Subtitle"), (Subtitle.FontProperty, "Subtitle font"), (Subtitle.SizeProperty, "Subtitle font size"), (Subtitle.PlacementProperty, "Subtitle placement"), (Subtitle.Color.PropertyName, "Subtitle color"))),
        name => VariabeleBinding.GetRootName(Variables, name));

    public string PropertyName
    {
        get => _propertyName;
        set
        {
            if (SetProperty(ref _propertyName, value?.Trim() ?? ""))
                SettingsChanged();
        }
    }
    public string Status
    {
        get => _status;
        protected set => SetProperty(ref _status, value);
    }
    public bool IsAvailable
    {
        get => _isAvailable;
        protected set => SetProperty(ref _isAvailable, value);
    }
    [Browsable(false)] public ChoiceInputViewModel? ChoiceSettings => this as ChoiceInputViewModel;
    [Browsable(false)] public NumericInputViewModel? NumericSettings => this as NumericInputViewModel;
    [Browsable(false)] public JoystickViewModel? JoystickSettings => this as JoystickViewModel;
    [Browsable(false)] public CheckBoxViewModel? CheckBoxSettings => this as CheckBoxViewModel;
    [Browsable(false)] public ComboBoxViewModel? ComboBoxSettings => this as ComboBoxViewModel;
    [Browsable(false)] public RadioButtonSetViewModel? RadioButtonSetSettings => this as RadioButtonSetViewModel;
    [Browsable(false)] public OnOffButtonViewModel? OnOffButtonSettings => this as OnOffButtonViewModel;

    protected void InitializeInput()
    {
        RefreshNames();
        RefreshValue();
    }
    protected void SettingsChanged()
    {
        RefreshValue();
        DocumentDataChanged?.Invoke(this, EventArgs.Empty);
    }
    protected abstract IEnumerable<string> GetNames();
    protected abstract void RefreshValue();
    protected virtual bool IsRelevantVariable(string name) => VariabeleBinding.IsAffected(PropertyName, name);
    protected virtual void SettingsLoaded()
    {
    }
    protected abstract InputViewModelBase CreateCopy();

    private void RefreshNames()
    {
        var ordered = GetNames().Distinct(StringComparer.Ordinal).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        for (var i = PropertyNames.Count - 1; i >= 0; i--)
            if (!ordered.Contains(PropertyNames[i], StringComparer.Ordinal))
                PropertyNames.RemoveAt(i);

        foreach (var name in ordered)
            if (!PropertyNames.Contains(name, StringComparer.Ordinal))
                PropertyNames.Add(name);
        if (this is NumericInputViewModel)
            OnPropertyChanged(nameof(NumericInputViewModel.BooleanPropertyNames));
    }

    private void OnVariableChanged(object? sender, VariableChanged change)
    {
        var namesChanged = change.OldValue is null || change.NewValue is null || change.OldValue.GetType() != change.NewValue.GetType() || change.OldValue is StructValue || change.NewValue is StructValue;
        var version = Volatile.Read(ref _version);
        void Apply()
        {
            if (_detached || version != Volatile.Read(ref _version))
                return;
            if (namesChanged)
                RefreshNames();
            if (IsRelevantVariable(change.Name))
                RefreshValue();
            if (Title.IsAffected(change.Name)) Title.NotifyResolved();
            if (Subtitle.IsAffected(change.Name)) Subtitle.NotifyResolved();
        }
        if (_dispatcher.CheckAccess())
            Apply();
        else
            _dispatcher.BeginInvoke(new Action(Apply));
    }

    public void OnDocumentItemDetached()
    {
        _detached = true;
        Interlocked.Increment(ref _version);
        Variables.VariableChanged -= OnVariableChanged;
    }
    public void OnDocumentItemReattached()
    {
        if (!_detached)
            return;
        _detached = false;
        Interlocked.Increment(ref _version);
        Variables.VariableChanged += OnVariableChanged;
        RefreshNames();
        RefreshValue();
        Title.NotifyResolved();
        Subtitle.NotifyResolved();
    }

    public JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(
        new Settings(PropertyName, SavedYPropertyName, SavedOptionsText, SavedMinimum, SavedMaximum, BackColor, BackColorDisabled, ForeColor, BorderColor, SavedReturnToCenter, SavedReturnSpeed, SavedSliderVertical, SavedMinimumAngle, SavedMaximumAngle, SavedCenter, SavedYCenter, SavedCenterProperty, SavedYCenterProperty, SavedShowScale, SavedScaleSteps, SavedYScaleSteps, SavedShowScaleProperty, SavedScaleStepsProperty, SavedYScaleStepsProperty, SavedGuideLineMode,
            this is Slider.SliderViewModel ? SavedSliderLength : null, this is Slider.SliderViewModel ? SavedSliderThickness : null, this is Slider.SliderViewModel ? SavedSliderKeepAspectRatio : null,
            this is JoystickViewModel ? SavedJoystickWidth : null, this is JoystickViewModel ? SavedJoystickHeight : null, this is JoystickViewModel ? SavedJoystickKeepAspectRatio : null,
            this is Potmeter.PotentiometerViewModel ? SavedPotentiometerWidth : null, this is Potmeter.PotentiometerViewModel ? SavedPotentiometerHeight : null, this is Potmeter.PotentiometerViewModel ? SavedPotentiometerKeepAspectRatio : null,
            this is CheckBoxViewModel ? SavedCheckBoxWidth : null, this is CheckBoxViewModel ? SavedCheckBoxHeight : null, this is CheckBoxViewModel ? SavedCheckBoxKeepAspectRatio : null,
            this is ComboBoxViewModel ? SavedComboBoxWidth : null, this is ComboBoxViewModel ? SavedComboBoxHeight : null, this is ComboBoxViewModel ? SavedComboBoxKeepAspectRatio : null,
            this is RadioButtonSetViewModel ? SavedRadioButtonSetWidth : null, this is RadioButtonSetViewModel ? SavedRadioButtonSetHeight : null, this is RadioButtonSetViewModel ? SavedRadioButtonSetKeepAspectRatio : null,
            this is OnOffButtonViewModel ? SavedOnOffButtonWidth : null, this is OnOffButtonViewModel ? SavedOnOffButtonHeight : null, this is OnOffButtonViewModel ? SavedOnOffButtonKeepAspectRatio : null,
            this is ComboBoxViewModel ? SavedComboBoxKeepDefaultHeight : null, Title.Save(), Subtitle.Save()));

    public void LoadDocumentData(JsonElement data)
    {
        var settings = data.Deserialize<Settings>() ?? throw new InvalidDataException("Invalid input settings.");
        if (settings.PropertyName is null ||
            settings.YPropertyName is null ||
            settings.OptionsText is null ||
            !double.IsFinite(settings.Minimum) ||
            !double.IsFinite(settings.Maximum) ||
            settings.Minimum >= settings.Maximum ||
            !double.IsFinite(settings.Maximum - settings.Minimum) ||
            !double.IsFinite(settings.ReturnSpeed) || settings.ReturnSpeed <= 0 ||
            !Potmeter.PotentiometerControl.IsValidAngleRange(settings.MinimumAngle, settings.MaximumAngle) ||
            (settings.Center is double center && !double.IsFinite(center)) ||
            (settings.YCenter is double yCenter && !double.IsFinite(yCenter)) ||
            settings.CenterProperty is null || settings.YCenterProperty is null ||
            settings.ScaleSteps is < 1 or > 50 || settings.YScaleSteps is < 1 or > 50 ||
            settings.ShowScaleProperty is null || settings.ScaleStepsProperty is null || settings.YScaleStepsProperty is null ||
            (settings.SliderLength is double length && (!double.IsFinite(length) || length < 1 || length > 10000)) ||
            (settings.SliderThickness is double thickness && (!double.IsFinite(thickness) || thickness < 1 || thickness > 10000)) ||
            (settings.JoystickWidth is double width && (!double.IsFinite(width) || width < 1 || width > 10000)) ||
            (settings.JoystickHeight is double height && (!double.IsFinite(height) || height < 1 || height > 10000)) ||
            (settings.PotentiometerWidth is double potWidth && (!double.IsFinite(potWidth) || potWidth < 1 || potWidth > 10000)) ||
            (settings.PotentiometerHeight is double potHeight && (!double.IsFinite(potHeight) || potHeight < 1 || potHeight > 10000)) ||
            (settings.CheckBoxWidth is double checkWidth && (!double.IsFinite(checkWidth) || checkWidth < 1 || checkWidth > 10000)) ||
            (settings.CheckBoxHeight is double checkHeight && (!double.IsFinite(checkHeight) || checkHeight < 1 || checkHeight > 10000)) ||
            (settings.ComboBoxWidth is double comboWidth && (!double.IsFinite(comboWidth) || comboWidth < 1 || comboWidth > 10000)) ||
            (settings.ComboBoxHeight is double comboHeight && (!double.IsFinite(comboHeight) || comboHeight < 1 || comboHeight > 10000)) ||
            (settings.RadioButtonSetWidth is double radioWidth && (!double.IsFinite(radioWidth) || radioWidth < 1 || radioWidth > 10000)) ||
            (settings.RadioButtonSetHeight is double radioHeight && (!double.IsFinite(radioHeight) || radioHeight < 1 || radioHeight > 10000)) ||
            (settings.OnOffButtonWidth is double onOffWidth && (!double.IsFinite(onOffWidth) || onOffWidth < 1 || onOffWidth > 10000)) ||
            (settings.OnOffButtonHeight is double onOffHeight && (!double.IsFinite(onOffHeight) || onOffHeight < 1 || onOffHeight > 10000)) ||
            !InputCaptionSource.IsValid(settings.Title) || !InputCaptionSource.IsValid(settings.Subtitle) ||
            !Enum.IsDefined(settings.GuideLineMode))
            throw new InvalidDataException("Invalid input settings, range, center, or scale settings.");

        var yPropertyName = settings.YPropertyName.Trim();
        var additionalSettingsChanged = SavedYPropertyName != yPropertyName ||
                                        SavedOptionsText != settings.OptionsText ||
                                        SavedReturnToCenter != settings.ReturnToCenter ||
                                        SavedReturnSpeed != settings.ReturnSpeed ||
                                        SavedSliderVertical != settings.SliderVertical ||
                                        SavedMinimumAngle != settings.MinimumAngle ||
                                        SavedMaximumAngle != settings.MaximumAngle ||
                                        SavedCenter != settings.Center || SavedYCenter != settings.YCenter ||
                                        SavedCenterProperty != settings.CenterProperty.Trim() || SavedYCenterProperty != settings.YCenterProperty.Trim() ||
                                        SavedShowScale != settings.ShowScale || SavedScaleSteps != settings.ScaleSteps || SavedYScaleSteps != settings.YScaleSteps ||
                                        SavedShowScaleProperty != settings.ShowScaleProperty.Trim() || SavedScaleStepsProperty != settings.ScaleStepsProperty.Trim() || SavedYScaleStepsProperty != settings.YScaleStepsProperty.Trim() ||
                                        SavedGuideLineMode != settings.GuideLineMode ||
                                        SavedSliderLength != (settings.SliderLength ?? 240) || SavedSliderThickness != (settings.SliderThickness ?? 48) ||
                                        SavedSliderKeepAspectRatio != (settings.SliderKeepAspectRatio ?? true) ||
                                        SavedJoystickWidth != (settings.JoystickWidth ?? 160) || SavedJoystickHeight != (settings.JoystickHeight ?? 160) ||
                                        SavedJoystickKeepAspectRatio != (settings.JoystickKeepAspectRatio ?? true) ||
                                        SavedPotentiometerWidth != (settings.PotentiometerWidth ?? 120) || SavedPotentiometerHeight != (settings.PotentiometerHeight ?? 120) ||
                                        SavedPotentiometerKeepAspectRatio != (settings.PotentiometerKeepAspectRatio ?? true) ||
                                        SavedCheckBoxWidth != (settings.CheckBoxWidth ?? 120) || SavedCheckBoxHeight != (settings.CheckBoxHeight ?? 24) ||
                                        SavedCheckBoxKeepAspectRatio != (settings.CheckBoxKeepAspectRatio ?? true) ||
                                        SavedComboBoxWidth != (settings.ComboBoxWidth ?? 200) || SavedComboBoxHeight != (settings.ComboBoxHeight ?? 24) ||
                                        SavedComboBoxKeepAspectRatio != (settings.ComboBoxKeepAspectRatio ?? true) ||
                                        SavedComboBoxKeepDefaultHeight != (settings.ComboBoxKeepDefaultHeight ?? false) ||
                                        SavedRadioButtonSetWidth != (settings.RadioButtonSetWidth ?? 160) || SavedRadioButtonSetHeight != (settings.RadioButtonSetHeight ?? 100) ||
                                        SavedRadioButtonSetKeepAspectRatio != (settings.RadioButtonSetKeepAspectRatio ?? true) ||
                                        SavedOnOffButtonWidth != (settings.OnOffButtonWidth ?? 100) || SavedOnOffButtonHeight != (settings.OnOffButtonHeight ?? 40) ||
                                        SavedOnOffButtonKeepAspectRatio != (settings.OnOffButtonKeepAspectRatio ?? true);
        SavedOnOffButtonWidth = settings.OnOffButtonWidth ?? 100;
        SavedOnOffButtonHeight = settings.OnOffButtonHeight ?? 40;
        SavedOnOffButtonKeepAspectRatio = settings.OnOffButtonKeepAspectRatio ?? true;
        SavedRadioButtonSetWidth = settings.RadioButtonSetWidth ?? 160;
        SavedRadioButtonSetHeight = settings.RadioButtonSetHeight ?? 100;
        SavedRadioButtonSetKeepAspectRatio = settings.RadioButtonSetKeepAspectRatio ?? true;
        SavedComboBoxWidth = settings.ComboBoxWidth ?? 200;
        SavedComboBoxHeight = settings.ComboBoxHeight ?? 24;
        SavedComboBoxKeepAspectRatio = settings.ComboBoxKeepAspectRatio ?? true;
        SavedComboBoxKeepDefaultHeight = settings.ComboBoxKeepDefaultHeight ?? false;
        SavedCheckBoxWidth = settings.CheckBoxWidth ?? 120;
        SavedCheckBoxHeight = settings.CheckBoxHeight ?? 24;
        SavedCheckBoxKeepAspectRatio = settings.CheckBoxKeepAspectRatio ?? true;
        SavedPotentiometerWidth = settings.PotentiometerWidth ?? 120;
        SavedPotentiometerHeight = settings.PotentiometerHeight ?? 120;
        SavedPotentiometerKeepAspectRatio = settings.PotentiometerKeepAspectRatio ?? true;
        SavedJoystickWidth = settings.JoystickWidth ?? 160;
        SavedJoystickHeight = settings.JoystickHeight ?? 160;
        SavedJoystickKeepAspectRatio = settings.JoystickKeepAspectRatio ?? true;
        SavedSliderLength = settings.SliderLength ?? 240;
        SavedSliderThickness = settings.SliderThickness ?? 48;
        SavedSliderKeepAspectRatio = settings.SliderKeepAspectRatio ?? true;
        SavedGuideLineMode = settings.GuideLineMode;
        SavedShowScale = settings.ShowScale;
        SavedScaleSteps = settings.ScaleSteps;
        SavedYScaleSteps = settings.YScaleSteps;
        SavedShowScaleProperty = settings.ShowScaleProperty.Trim();
        SavedScaleStepsProperty = settings.ScaleStepsProperty.Trim();
        SavedYScaleStepsProperty = settings.YScaleStepsProperty.Trim();
        SavedCenter = settings.Center;
        SavedYCenter = settings.YCenter;
        SavedCenterProperty = settings.CenterProperty.Trim();
        SavedYCenterProperty = settings.YCenterProperty.Trim();
        SavedMinimum = settings.Minimum;
        SavedMaximum = settings.Maximum;
        SavedReturnToCenter = settings.ReturnToCenter;
        SavedReturnSpeed = settings.ReturnSpeed;
        SavedSliderVertical = settings.SliderVertical;
        SavedMinimumAngle = settings.MinimumAngle;
        SavedMaximumAngle = settings.MaximumAngle;
        BackColor = settings.BackColor;
        BackColorDisabled = settings.BackColorDisabled;
        ForeColor = settings.ForeColor;
        BorderColor = settings.BorderColor;
        SavedYPropertyName = yPropertyName;
        SavedOptionsText = settings.OptionsText;
        PropertyName = settings.PropertyName;
        Title.Load(settings.Title);
        Subtitle.Load(settings.Subtitle);
        SettingsLoaded();
        RefreshValue();
        if (additionalSettingsChanged)
            DocumentDataChanged?.Invoke(this, EventArgs.Empty);
    }
    public override TreeItemNode Copy()
    {
        var copy = CreateCopy();
        Copy(copy);
        copy.LoadDocumentData(SaveDocumentData());
        return copy;
    }
    private sealed record Settings(string PropertyName, string YPropertyName, string OptionsText, double Minimum, double Maximum, Color BackColor, Color BackColorDisabled, Color ForeColor, Color BorderColor, bool ReturnToCenter = false, double ReturnSpeed = 1, bool SliderVertical = false, double MinimumAngle = -135, double MaximumAngle = 135, double? Center = null, double? YCenter = null, string CenterProperty = "", string YCenterProperty = "", bool ShowScale = false, int ScaleSteps = 10, int YScaleSteps = 10, string ShowScaleProperty = "", string ScaleStepsProperty = "", string YScaleStepsProperty = "", JoystickGuideLineMode GuideLineMode = JoystickGuideLineMode.None,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] double? SliderLength = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] double? SliderThickness = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? SliderKeepAspectRatio = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] double? JoystickWidth = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] double? JoystickHeight = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? JoystickKeepAspectRatio = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] double? PotentiometerWidth = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] double? PotentiometerHeight = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? PotentiometerKeepAspectRatio = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] double? CheckBoxWidth = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] double? CheckBoxHeight = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? CheckBoxKeepAspectRatio = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] double? ComboBoxWidth = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] double? ComboBoxHeight = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? ComboBoxKeepAspectRatio = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] double? RadioButtonSetWidth = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] double? RadioButtonSetHeight = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? RadioButtonSetKeepAspectRatio = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] double? OnOffButtonWidth = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] double? OnOffButtonHeight = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? OnOffButtonKeepAspectRatio = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? ComboBoxKeepDefaultHeight = null,
        InputCaptionSettings? Title = null, InputCaptionSettings? Subtitle = null);
}
