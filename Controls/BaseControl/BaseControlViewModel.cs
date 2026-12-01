using Controls.Interfaces;
using FlexibleHMI.Interfaces;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;

namespace Controls.UI;

public partial class BaseControlViewModel : TreeItemNode, ITreeItemDocumentData, IDocumentDataChangeNotifier, IDocumentItemDetached, IPropertyUsageProvider
{
    private string _title = string.Empty, _subTitle = string.Empty;
    private FontFamily _titleFont = SystemFonts.MessageFontFamily, _subTitleFont = SystemFonts.MessageFontFamily;
    private double _titleFontSize = 16, _subTitleFontSize = 12;
    private CaptionPlacement _titlePlacement = CaptionPlacement.AboveLeft, _subTitlePlacement = CaptionPlacement.AboveLeft;
    private Color _titleColor = Colors.Black, _subTitleColor = Colors.Black;
    private Color _backgroundColor = Colors.Transparent, _disabledBackgroundColor = Colors.LightGray;
    private Color _borderColor = Colors.Black, _selectedBorderColor = Colors.DodgerBlue, _errorBorderColor = Colors.Red;
    private double _borderWidth = 1, _borderCornerRadius, _selectedBorderWidth = 2, _errorBorderWidth = 2;
    private double _width = double.NaN, _height = double.NaN;
    private bool _isEnabled = true, _isSelected, _hasError, _keepAspectRatio;
    private bool _loading;

    public BaseControlViewModel() : this(null) { }

    public BaseControlViewModel(PropertyManager.Interfaces.IVariableHandler? variables) : this(variables, true) { }

    protected BaseControlViewModel(PropertyManager.Interfaces.IVariableHandler? variables, bool bindDefaults)
    {
        Variables = variables;
        InitializeBindings();
        if (variables is not null && bindDefaults)
        {
            BaseControlDefaults.EnsureDefaults(variables);
            foreach (var setting in BaseControlDefaults.Settings) Bindings[setting].PropertyName = BaseControlDefaults.GetPropertyName(setting);
        }
        Name = "Base control";
        Description = "Base control";
        Image = TreeItemOption.CreateDiamondImage(Colors.SteelBlue);
    }

    public override string Kind => "base-control";
    public override int MaxChildren => 0;
    public override string ChildRule => "No children";
    public event EventHandler? DocumentDataChanged;

    public double Width { get => _width; set => SetSize(value, true); }
    public double Height { get => _height; set => SetSize(value, false); }
    public bool KeepAspectRatio { get => _keepAspectRatio; set => SetProperty(ref _keepAspectRatio, value); }

    public string Title { get => _title; set => SetProperty(ref _title, value ?? throw new ArgumentNullException(nameof(value))); }
    public FontFamily TitleFont { get => _titleFont; set => SetProperty(ref _titleFont, value ?? throw new ArgumentNullException(nameof(value))); }
    public double TitleFontSize { get => _titleFontSize; set => SetFontSize(ref _titleFontSize, value); }
    public CaptionPlacement TitlePlacement { get => _titlePlacement; set => SetPlacement(ref _titlePlacement, value); }
    public Color TitleColor { get => _titleColor; set => SetProperty(ref _titleColor, value); }
    public string SubTitle { get => _subTitle; set => SetProperty(ref _subTitle, value ?? throw new ArgumentNullException(nameof(value))); }
    public FontFamily SubTitleFont { get => _subTitleFont; set => SetProperty(ref _subTitleFont, value ?? throw new ArgumentNullException(nameof(value))); }
    public double SubTitleFontSize { get => _subTitleFontSize; set => SetFontSize(ref _subTitleFontSize, value); }
    public CaptionPlacement SubTitlePlacement { get => _subTitlePlacement; set => SetPlacement(ref _subTitlePlacement, value); }
    public Color SubTitleColor { get => _subTitleColor; set => SetProperty(ref _subTitleColor, value); }
    public Color BackgroundColor { get => _backgroundColor; set => SetProperty(ref _backgroundColor, value); }
    public Color DisabledBackgroundColor { get => _disabledBackgroundColor; set => SetProperty(ref _disabledBackgroundColor, value); }
    public Color BorderColor { get => _borderColor; set => SetProperty(ref _borderColor, value); }
    public double BorderWidth { get => _borderWidth; set => SetWidth(ref _borderWidth, value); }
    public double BorderCornerRadius { get => _borderCornerRadius; set => SetWidth(ref _borderCornerRadius, value); }
    public Color SelectedBorderColor { get => _selectedBorderColor; set => SetProperty(ref _selectedBorderColor, value); }
    public Color ErrorBorderColor { get => _errorBorderColor; set => SetProperty(ref _errorBorderColor, value); }
    public bool IsEnabled { get => _isEnabled; set => SetProperty(ref _isEnabled, value); }
    public bool IsSelected { get => _isSelected; set => SetProperty(ref _isSelected, value); }
    public bool HasError { get => _hasError; set => SetProperty(ref _hasError, value); }
    public double SelectedBorderWidth { get => _selectedBorderWidth; set => SetWidth(ref _selectedBorderWidth, value); }
    public double ErrorBorderWidth { get => _errorBorderWidth; set => SetWidth(ref _errorBorderWidth, value); }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is not null && Bindings is not null && Bindings.TryGetValue(e.PropertyName, out var binding)) binding.NotifyResolved();
        if (!_loading && e.PropertyName is not null && Bindings is not null && Bindings.ContainsKey(e.PropertyName))
            DocumentDataChanged?.Invoke(this, EventArgs.Empty);
    }

    protected void RaiseDocumentDataChanged() { if (!_loading) DocumentDataChanged?.Invoke(this, EventArgs.Empty); }

    /// <summary>Sets Width and Height together without applying the aspect ratio.</summary>
    protected void SetSizeDirect(double width, double height)
    {
        if (!double.IsFinite(width) || width < 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (!double.IsFinite(height) || height < 0) throw new ArgumentOutOfRangeException(nameof(height));
        bool widthChanged = !_width.Equals(width), heightChanged = !_height.Equals(height);
        _width = width;
        _height = height;
        if (widthChanged) OnPropertyChanged(nameof(Width));
        if (heightChanged) OnPropertyChanged(nameof(Height));
    }

    private void SetSize(double value, bool isWidth)
    {
        string name = isWidth ? nameof(Width) : nameof(Height);
        if (!double.IsNaN(value) && (!double.IsFinite(value) || value < 0)) throw new ArgumentOutOfRangeException(name);
        double previous = isWidth ? _width : _height;
        double other = isWidth ? _height : _width;
        if (previous.Equals(value)) return;
        double adjusted = other;
        if ((bool)Bindings[nameof(KeepAspectRatio)].Effective && Bindings[nameof(Width)].PropertyName.Length == 0 && Bindings[nameof(Height)].PropertyName.Length == 0 &&
            double.IsFinite(value) && value > 0 && double.IsFinite(previous) && previous > 0 && double.IsFinite(other) && other > 0)
        {
            adjusted = other * (value / previous);
            if (!double.IsFinite(adjusted) || adjusted <= 0) throw new ArgumentOutOfRangeException(name, "The resulting dimension must be finite and greater than zero.");
        }
        if (isWidth)
        {
            _width = value;
            _height = adjusted;
        }
        else
        {
            _height = value;
            _width = adjusted;
        }
        OnPropertyChanged(name);
        if (!other.Equals(adjusted)) OnPropertyChanged(isWidth ? nameof(Height) : nameof(Width));
    }

    private void SetFontSize(ref double field, double value, [CallerMemberName] string? propertyName = null)
    {
        if (!double.IsFinite(value) || value <= 0) throw new ArgumentOutOfRangeException(propertyName);
        SetProperty(ref field, value, propertyName);
    }

    private void SetWidth(ref double field, double value, [CallerMemberName] string? propertyName = null)
    {
        if (!double.IsFinite(value) || value < 0) throw new ArgumentOutOfRangeException(propertyName);
        SetProperty(ref field, value, propertyName);
    }

    private void SetPlacement(ref CaptionPlacement field, CaptionPlacement value, [CallerMemberName] string? propertyName = null)
    {
        if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(propertyName);
        SetProperty(ref field, value, propertyName);
    }
}
