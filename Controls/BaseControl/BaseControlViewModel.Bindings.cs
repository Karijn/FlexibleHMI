using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Threading;
using FlexibleHMI.Interfaces;
using VariabeleManager.Interfaces;

namespace Controls.UI;

public partial class BaseControlViewModel
{
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private bool _detached = true;
    private int _bindingVersion;
    private readonly Dictionary<string, BaseControlVariabeleBinding> _bindingMap = new(StringComparer.Ordinal);
    [Browsable(false)] public IVariableHandler? Variables { get; }
    [Browsable(false)] public IReadOnlyDictionary<string, BaseControlVariabeleBinding> Bindings { get; private set; } = null!;
    [Browsable(false)] public IEnumerable<BaseControlVariabeleBinding> BindingSources => Bindings.Values;

    private void InitializeBindings()
    {
        var bindings = _bindingMap;
        void Add(string name, BaseControlVariabeleKind kind, Func<object> literal) => bindings.Add(name, new(this, name, kind, literal));
        Add(nameof(Title), BaseControlVariabeleKind.String, () => Title);
        Add(nameof(TitleFont), BaseControlVariabeleKind.Font, () => TitleFont);
        Add(nameof(TitleFontSize), BaseControlVariabeleKind.FontSize, () => TitleFontSize);
        Add(nameof(TitlePlacement), BaseControlVariabeleKind.Placement, () => TitlePlacement);
        Add(nameof(TitleColor), BaseControlVariabeleKind.ColorOrBrush, () => TitleColor);
        Add(nameof(SubTitle), BaseControlVariabeleKind.String, () => SubTitle);
        Add(nameof(SubTitleFont), BaseControlVariabeleKind.Font, () => SubTitleFont);
        Add(nameof(SubTitleFontSize), BaseControlVariabeleKind.FontSize, () => SubTitleFontSize);
        Add(nameof(SubTitlePlacement), BaseControlVariabeleKind.Placement, () => SubTitlePlacement);
        Add(nameof(SubTitleColor), BaseControlVariabeleKind.ColorOrBrush, () => SubTitleColor);
        Add(nameof(BackgroundColor), BaseControlVariabeleKind.ColorOrBrush, () => BackgroundColor);
        Add(nameof(DisabledBackgroundColor), BaseControlVariabeleKind.ColorOrBrush, () => DisabledBackgroundColor);
        Add(nameof(BorderColor), BaseControlVariabeleKind.ColorOrBrush, () => BorderColor);
        Add(nameof(BorderWidth), BaseControlVariabeleKind.Number, () => BorderWidth);
        Add(nameof(BorderCornerRadius), BaseControlVariabeleKind.Number, () => BorderCornerRadius);
        Add(nameof(SelectedBorderColor), BaseControlVariabeleKind.ColorOrBrush, () => SelectedBorderColor);
        Add(nameof(ErrorBorderColor), BaseControlVariabeleKind.ColorOrBrush, () => ErrorBorderColor);
        Add(nameof(IsEnabled), BaseControlVariabeleKind.Boolean, () => IsEnabled);
        Add(nameof(IsSelected), BaseControlVariabeleKind.Boolean, () => IsSelected);
        Add(nameof(HasError), BaseControlVariabeleKind.Boolean, () => HasError);
        Add(nameof(SelectedBorderWidth), BaseControlVariabeleKind.Number, () => SelectedBorderWidth);
        Add(nameof(ErrorBorderWidth), BaseControlVariabeleKind.Number, () => ErrorBorderWidth);
        Add(nameof(Width), BaseControlVariabeleKind.Size, () => Width);
        Add(nameof(Height), BaseControlVariabeleKind.Size, () => Height);
        Add(nameof(KeepAspectRatio), BaseControlVariabeleKind.Boolean, () => KeepAspectRatio);
        Add(nameof(FitToGridCell), BaseControlVariabeleKind.Boolean, () => FitToGridCell);
        Add(nameof(MarginLeft), BaseControlVariabeleKind.Number, () => MarginLeft);
        Add(nameof(MarginTop), BaseControlVariabeleKind.Number, () => MarginTop);
        Add(nameof(MarginRight), BaseControlVariabeleKind.Number, () => MarginRight);
        Add(nameof(MarginBottom), BaseControlVariabeleKind.Number, () => MarginBottom);
        Add(nameof(PaddingLeft), BaseControlVariabeleKind.Number, () => PaddingLeft);
        Add(nameof(PaddingTop), BaseControlVariabeleKind.Number, () => PaddingTop);
        Add(nameof(PaddingRight), BaseControlVariabeleKind.Number, () => PaddingRight);
        Add(nameof(PaddingBottom), BaseControlVariabeleKind.Number, () => PaddingBottom);
        Bindings = new ReadOnlyDictionary<string, BaseControlVariabeleBinding>(bindings);
    }

    /// <summary>Registers an additional variable binding for a derived control.</summary>
    protected BaseControlVariabeleBinding AddBinding(string name, BaseControlVariabeleKind kind, Func<object> literal)
    {
        var binding = new BaseControlVariabeleBinding(this, name, kind, literal);
        _bindingMap.Add(name, binding);
        return binding;
    }

    /// <summary>Creates a binding that is not part of <see cref="Bindings"/>; the derived control saves and resolves it itself.</summary>
    protected BaseControlVariabeleBinding CreateUnregisteredBinding(string name, BaseControlVariabeleKind kind, Func<object> literal) => new(this, name, kind, literal);

    protected internal virtual void BindingResolved(string name)
    {
        if (name.StartsWith("Margin", StringComparison.Ordinal)) OnPropertyChanged(nameof(EffectiveMargin));
        else if (name.StartsWith("Padding", StringComparison.Ordinal)) OnPropertyChanged(nameof(EffectivePadding));
    }

    internal void BindingChanged() { if (!_loading) DocumentDataChanged?.Invoke(this, EventArgs.Empty); }
    protected IEnumerable<VariabeleReference> GetBindingReferences() =>
        BindingSources.Where(binding => binding.PropertyName.Length > 0).Select(binding => new VariabeleReference(binding.PropertyName, binding.Name));

    public virtual IEnumerable<VariabeleReference> GetPropertyReferences() => VariabeleReference.WithRoots(
        GetBindingReferences(),
        name => Variables is null ? null : VariabeleBinding.GetRootName(Variables, name));

    public virtual void OnDocumentItemDetached()
    {
        if (_detached) return;
        _detached = true;
        Interlocked.Increment(ref _bindingVersion);
        if (Variables is not null) Variables.VariableChanged -= OnVariableChanged;
    }

    public virtual void OnDocumentItemReattached()
    {
        if (!_detached) return;
        _detached = false;
        Interlocked.Increment(ref _bindingVersion);
        if (Variables is not null) Variables.VariableChanged += OnVariableChanged;
        foreach (var binding in BindingSources) binding.NotifyResolved();
    }

    private void OnVariableChanged(object? sender, VariableChanged change)
    {
        int version = Volatile.Read(ref _bindingVersion);
        void Apply()
        {
            if (_detached || version != Volatile.Read(ref _bindingVersion)) return;
            foreach (var binding in BindingSources)
                if (VariabeleBinding.IsAffected(binding.PropertyName, change.Name)) binding.NotifyResolved();
        }
        if (_dispatcher.CheckAccess()) Apply(); else _dispatcher.BeginInvoke(new Action(Apply));
    }
}
