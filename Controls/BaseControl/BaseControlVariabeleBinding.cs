using CommunityToolkit.Mvvm.ComponentModel;
using Controls.Interfaces;
using VariabeleManager.Interfaces;
using System.Windows.Media;

namespace Controls.UI;

public sealed class BaseControlVariabeleBinding : ObservableObject
{
    private readonly BaseControlViewModel _owner;
    private readonly Func<object> _literal;
    private string _propertyName = "";

    internal BaseControlVariabeleBinding(BaseControlViewModel owner, string name, BaseControlVariabeleKind kind, Func<object> literal)
    {
        _owner = owner; Name = name; Kind = kind; _literal = literal;
    }

    public string Name { get; }
    public BaseControlVariabeleKind Kind { get; }
    public IVariableHandler? Variables => _owner.Variables;
    public string PropertyName
    {
        get => _propertyName;
        set
        {
            if (SetProperty(ref _propertyName, value?.Trim() ?? ""))
            {
                NotifyResolved();
                _owner.BindingChanged();
            }
        }
    }
    public object Effective => TryResolve(out var value) && value is not Brush ? value! : _literal();
    public Brush? EffectiveBrush => TryResolve(out var value) ? value as Brush : null;
    public object EffectivePaint => EffectiveBrush ?? Effective;
    public string Status => PropertyName.Length > 0 && !TryResolve(out _) ? $"Property '{PropertyName}' is unavailable or has an invalid value; using the direct value." : "";
    public void NotifyResolved() { OnPropertyChanged(nameof(Effective)); OnPropertyChanged(nameof(EffectiveBrush)); OnPropertyChanged(nameof(EffectivePaint)); OnPropertyChanged(nameof(Status)); _owner.BindingResolved(Name); }

    private bool TryResolve(out object? result)
    {
        result = null;
        var variables = Variables;
        if (variables is null || PropertyName.Length == 0) return false;
        switch (Kind)
        {
            case BaseControlVariabeleKind.String:
                if (VariabeleBinding.TryGet<string>(variables, PropertyName, out var text) && text is not null) { result = text; return true; }
                break;
            case BaseControlVariabeleKind.Font:
                if (VariabeleBinding.TryGet<string>(variables, PropertyName, out var font) && !string.IsNullOrWhiteSpace(font))
                {
                    try { result = new FontFamily(font); return true; }
                    catch (Exception ex) when (ex is ArgumentException or FormatException) { return false; }
                }
                break;
            case BaseControlVariabeleKind.Placement:
                if (VariabeleBinding.TryGet<CaptionPlacement>(variables, PropertyName, out var typedPlacement) && Enum.IsDefined(typedPlacement))
                {
                    result = typedPlacement; return true;
                }
                if (VariabeleBinding.TryGet<string>(variables, PropertyName, out var placement) && !string.IsNullOrWhiteSpace(placement))
                {
                    var compact = placement.Trim().Replace(" ", "", StringComparison.Ordinal).Replace("_", "", StringComparison.Ordinal);
                    foreach (var choice in Enum.GetValues<CaptionPlacement>())
                        if (string.Equals(compact, choice.ToString(), StringComparison.OrdinalIgnoreCase)) { result = choice; return true; }
                }
                break;
            case BaseControlVariabeleKind.Number:
            case BaseControlVariabeleKind.FontSize:
            case BaseControlVariabeleKind.Size:
            case BaseControlVariabeleKind.Signed:
                double number;
                if (VariabeleBinding.TryGet<double>(variables, PropertyName, out var d)) number = d;
                else if (VariabeleBinding.TryGet<int>(variables, PropertyName, out var i)) number = i;
                else break;
                if (double.IsFinite(number) && (Kind == BaseControlVariabeleKind.Signed || (Kind == BaseControlVariabeleKind.FontSize ? number > 0 : number >= 0))) { result = number; return true; }
                break;
            case BaseControlVariabeleKind.Boolean:
                if (VariabeleBinding.TryGet<bool>(variables, PropertyName, out var b)) { result = b; return true; }
                break;
            case BaseControlVariabeleKind.ColorOrBrush:
                if (VariabeleBinding.TryGet<Brush>(variables, PropertyName, out var brush) && brush is not null && brush.CheckAccess())
                {
                    if (brush.IsFrozen) { result = brush; return true; }
                    if (brush.CanFreeze) { var copy = brush.CloneCurrentValue(); copy.Freeze(); result = copy; return true; }
                }
                goto case BaseControlVariabeleKind.Color;
            case BaseControlVariabeleKind.Color:
                if (VariabeleBinding.TryGet<System.Drawing.Color>(variables, PropertyName, out var color)) { result = Color.FromArgb(color.A, color.R, color.G, color.B); return true; }
                break;
        }
        return false;
    }
}
