using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Controls.UI;
using VariabeleManager.Interfaces;

namespace FlexibleHMI.ViewModels;

/// <summary>Resolves a document property source while retaining its direct fallback.</summary>
public sealed class DocumentPropertyBinding : ObservableObject
{
    private readonly Func<object> _fallback;
    private readonly IVariableHandler? _variables;
    private readonly DocumentPropertyKind _kind;
    private string _propertyName = "";

    internal DocumentPropertyBinding(IVariableHandler? variables, DocumentPropertyKind kind, Func<object> fallback)
    {
        _variables = variables; _kind = kind; _fallback = fallback;
    }

    public event EventHandler? SourceChanged;
    public string PropertyName
    {
        get => _propertyName;
        set
        {
            if (!SetProperty(ref _propertyName, value?.Trim() ?? "")) return;
            Refresh();
            SourceChanged?.Invoke(this, EventArgs.Empty);
        }
    }
    public object Effective => TryResolve(out var value) ? value! : _fallback();
    public string Status => PropertyName.Length > 0 && !TryResolve(out _) ? $"Property '{PropertyName}' is unavailable or invalid; using the direct value." : "";
    internal bool IsAffected(string name) => VariabeleBinding.IsAffected(PropertyName, name);
    internal void Refresh() { OnPropertyChanged(nameof(Effective)); OnPropertyChanged(nameof(Status)); }

    private bool TryResolve(out object? value)
    {
        value = null;
        if (_variables is null || PropertyName.Length == 0) return false;
        if (_kind == DocumentPropertyKind.Number)
        {
            double number;
            if (VariabeleBinding.TryGet<double>(_variables, PropertyName, out var d)) number = d;
            else if (VariabeleBinding.TryGet<int>(_variables, PropertyName, out var i)) number = i;
            else return false;
            if (!double.IsFinite(number) || number < 0) return false;
            value = number; return true;
        }
        if (_kind == DocumentPropertyKind.Boolean)
        {
            if (!VariabeleBinding.TryGet<bool>(_variables, PropertyName, out var boolean)) return false;
            value = boolean; return true;
        }
        if (VariableBrush.TryGet(_variables, PropertyName, out var brush)) { value = brush; return true; }
        if (!VariabeleBinding.TryGet<System.Drawing.Color>(_variables, PropertyName, out var color)) return false;
        var solid = new SolidColorBrush(Color.FromArgb(color.A, color.R, color.G, color.B));
        solid.Freeze(); value = solid; return true;
    }
}

internal enum DocumentPropertyKind { Number, Boolean, ColorOrBrush }
