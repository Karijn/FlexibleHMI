using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using FlexibleHMI.Services;
using VariabeleManager.Interfaces;

namespace FlexibleHMI.ViewModels;

/// <summary>Editable document margin, padding, and border appearance.</summary>
public sealed class DocumentAppearanceViewModel : ObservableObject
{
    private double _margin, _padding, _borderWidth, _cornerRadius;
    private Color _borderColor = Colors.Black, _innerColor = Colors.Transparent, _outerColor = Colors.Transparent;

    public DocumentAppearanceViewModel(IVariableHandler? variables = null)
    {
        Variables = variables;
        Bindings = new Dictionary<string, DocumentPropertyBinding>
        {
            [nameof(Margin)] = new(variables, DocumentPropertyKind.Number, () => Margin),
            [nameof(Padding)] = new(variables, DocumentPropertyKind.Number, () => Padding),
            [nameof(BorderWidth)] = new(variables, DocumentPropertyKind.Number, () => BorderWidth),
            [nameof(CornerRadius)] = new(variables, DocumentPropertyKind.Number, () => CornerRadius),
            [nameof(BorderColor)] = new(variables, DocumentPropertyKind.ColorOrBrush, () => new SolidColorBrush(BorderColor)),
            [nameof(InnerColor)] = new(variables, DocumentPropertyKind.ColorOrBrush, () => new SolidColorBrush(InnerColor)),
            [nameof(OuterColor)] = new(variables, DocumentPropertyKind.ColorOrBrush, () => new SolidColorBrush(OuterColor))
        };
        foreach (var binding in Bindings.Values)
        {
            binding.SourceChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
            binding.PropertyChanged += BindingChanged;
        }
    }

    public IVariableHandler? Variables { get; }
    public IReadOnlyDictionary<string, DocumentPropertyBinding> Bindings { get; }
    public event EventHandler? Changed;
    public double Margin { get => _margin; set => SetNumber(ref _margin, value); }
    public double Padding { get => _padding; set => SetNumber(ref _padding, value); }
    public double BorderWidth { get => _borderWidth; set => SetNumber(ref _borderWidth, value); }
    public double CornerRadius { get => _cornerRadius; set => SetNumber(ref _cornerRadius, value); }
    public Color BorderColor { get => _borderColor; set => SetColor(ref _borderColor, value); }
    public Color InnerColor { get => _innerColor; set => SetColor(ref _innerColor, value); }
    public Color OuterColor { get => _outerColor; set => SetColor(ref _outerColor, value); }
    public Thickness MarginThickness => new((double)Bindings[nameof(Margin)].Effective);
    public Thickness PaddingThickness => new((double)Bindings[nameof(Padding)].Effective);
    public Thickness BorderThickness => new((double)Bindings[nameof(BorderWidth)].Effective);
    public CornerRadius BorderCornerRadius => new((double)Bindings[nameof(CornerRadius)].Effective);
    public Brush BorderBrush => (Brush)Bindings[nameof(BorderColor)].Effective;
    public Brush InnerBrush => (Brush)Bindings[nameof(InnerColor)].Effective;
    public Brush OuterBrush => (Brush)Bindings[nameof(OuterColor)].Effective;

    public DocumentAppearanceSettings Save() => new(Margin, Padding, BorderWidth, CornerRadius, BorderColor.ToString(), InnerColor.ToString(), OuterColor.ToString(),
        Bindings[nameof(Margin)].PropertyName, Bindings[nameof(Padding)].PropertyName, Bindings[nameof(BorderWidth)].PropertyName, Bindings[nameof(CornerRadius)].PropertyName,
        Bindings[nameof(BorderColor)].PropertyName, Bindings[nameof(InnerColor)].PropertyName, Bindings[nameof(OuterColor)].PropertyName);

    public void Load(DocumentAppearanceSettings? settings)
    {
        settings ??= new DocumentAppearanceSettings();
        settings.Validate();
        Margin = settings.Margin; Padding = settings.Padding; BorderWidth = settings.BorderWidth; CornerRadius = settings.CornerRadius;
        BorderColor = DocumentAppearanceSettings.ParseColor(settings.BorderColor);
        InnerColor = DocumentAppearanceSettings.ParseColor(settings.InnerColor);
        OuterColor = DocumentAppearanceSettings.ParseColor(settings.OuterColor);
        Bindings[nameof(Margin)].PropertyName = settings.MarginSource ?? "";
        Bindings[nameof(Padding)].PropertyName = settings.PaddingSource ?? "";
        Bindings[nameof(BorderWidth)].PropertyName = settings.BorderWidthSource ?? "";
        Bindings[nameof(CornerRadius)].PropertyName = settings.CornerRadiusSource ?? "";
        Bindings[nameof(BorderColor)].PropertyName = settings.BorderColorSource ?? "";
        Bindings[nameof(InnerColor)].PropertyName = settings.InnerColorSource ?? "";
        Bindings[nameof(OuterColor)].PropertyName = settings.OuterColorSource ?? "";
    }

    internal void Refresh(string variableName)
    {
        foreach (var binding in Bindings.Values)
            if (binding.IsAffected(variableName)) binding.Refresh();
    }

    private void BindingChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(DocumentPropertyBinding.Effective)) return;
        OnPropertyChanged(nameof(MarginThickness)); OnPropertyChanged(nameof(PaddingThickness));
        OnPropertyChanged(nameof(BorderThickness)); OnPropertyChanged(nameof(BorderCornerRadius));
        OnPropertyChanged(nameof(BorderBrush)); OnPropertyChanged(nameof(InnerBrush)); OnPropertyChanged(nameof(OuterBrush));
    }

    private void SetNumber(ref double field, double value, [CallerMemberName] string name = "")
    {
        if (!double.IsFinite(value) || value < 0) throw new ArgumentOutOfRangeException(name, "Enter a finite, non-negative value.");
        if (!SetProperty(ref field, value, name)) return;
        Bindings[name].Refresh();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void SetColor(ref Color field, Color value, [CallerMemberName] string name = "")
    {
        if (!SetProperty(ref field, value, name)) return;
        Bindings[name].Refresh();
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
