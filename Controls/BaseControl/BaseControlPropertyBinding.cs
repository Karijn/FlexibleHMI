using CommunityToolkit.Mvvm.ComponentModel;
using Controls.Interfaces;
using VariabeleManager.Interfaces;
using System.Windows.Media;

namespace Controls.UI;

public enum BaseControlPropertyKind { String, Font, Placement, Number, FontSize, Size, Boolean, Color }

public sealed class BaseControlPropertyBinding : ObservableObject
{
    private readonly BaseControlViewModel _owner;
    private readonly Func<object> _literal;
    private string _propertyName = "";

    internal BaseControlPropertyBinding(BaseControlViewModel owner, string name, BaseControlPropertyKind kind, Func<object> literal)
    {
        _owner = owner; Name = name; Kind = kind; _literal = literal;
    }

    public string Name { get; }
    public BaseControlPropertyKind Kind { get; }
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
    public object Effective => TryResolve(out var value) ? value! : _literal();
    public string Status => PropertyName.Length > 0 && !TryResolve(out _) ? $"Property '{PropertyName}' is unavailable or has an invalid value; using the direct value." : "";
    public void NotifyResolved() { OnPropertyChanged(nameof(Effective)); OnPropertyChanged(nameof(Status)); _owner.BindingResolved(Name); }

    private bool TryResolve(out object? result)
    {
        result = null;
        var variables = Variables;
        if (variables is null || PropertyName.Length == 0) return false;
        switch (Kind)
        {
            case BaseControlPropertyKind.String:
                if (PropertyBinding.TryGet<string>(variables, PropertyName, out var text) && text is not null) { result = text; return true; }
                break;
            case BaseControlPropertyKind.Font:
                if (PropertyBinding.TryGet<string>(variables, PropertyName, out var font) && !string.IsNullOrWhiteSpace(font))
                {
                    try { result = new FontFamily(font); return true; }
                    catch (Exception ex) when (ex is ArgumentException or FormatException) { return false; }
                }
                break;
            case BaseControlPropertyKind.Placement:
                if (PropertyBinding.TryGet<CaptionPlacement>(variables, PropertyName, out var typedPlacement) && Enum.IsDefined(typedPlacement))
                {
                    result = typedPlacement; return true;
                }
                if (PropertyBinding.TryGet<string>(variables, PropertyName, out var placement) && !string.IsNullOrWhiteSpace(placement))
                {
                    var compact = placement.Trim().Replace(" ", "", StringComparison.Ordinal).Replace("_", "", StringComparison.Ordinal);
                    foreach (var choice in Enum.GetValues<CaptionPlacement>())
                        if (string.Equals(compact, choice.ToString(), StringComparison.OrdinalIgnoreCase)) { result = choice; return true; }
                }
                break;
            case BaseControlPropertyKind.Number:
            case BaseControlPropertyKind.FontSize:
            case BaseControlPropertyKind.Size:
                double number;
                if (PropertyBinding.TryGet<double>(variables, PropertyName, out var d)) number = d;
                else if (PropertyBinding.TryGet<int>(variables, PropertyName, out var i)) number = i;
                else break;
                if (double.IsFinite(number) && (Kind == BaseControlPropertyKind.FontSize ? number > 0 : number >= 0)) { result = number; return true; }
                break;
            case BaseControlPropertyKind.Boolean:
                if (PropertyBinding.TryGet<bool>(variables, PropertyName, out var b)) { result = b; return true; }
                break;
            case BaseControlPropertyKind.Color:
                if (PropertyBinding.TryGet<System.Drawing.Color>(variables, PropertyName, out var color)) { result = Color.FromArgb(color.A, color.R, color.G, color.B); return true; }
                break;
        }
        return false;
    }
}
