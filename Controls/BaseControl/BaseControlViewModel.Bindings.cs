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
    [Browsable(false)] public IVariableHandler? Variables { get; }
    [Browsable(false)] public IReadOnlyDictionary<string, BaseControlPropertyBinding> Bindings { get; private set; } = null!;
    [Browsable(false)] public IEnumerable<BaseControlPropertyBinding> BindingSources => Bindings.Values;

    private void InitializeBindings()
    {
        var bindings = new Dictionary<string, BaseControlPropertyBinding>(StringComparer.Ordinal);
        void Add(string name, BaseControlPropertyKind kind, Func<object> literal) => bindings.Add(name, new(this, name, kind, literal));
        Add(nameof(Title), BaseControlPropertyKind.String, () => Title);
        Add(nameof(TitleFont), BaseControlPropertyKind.Font, () => TitleFont);
        Add(nameof(TitleFontSize), BaseControlPropertyKind.FontSize, () => TitleFontSize);
        Add(nameof(TitlePlacement), BaseControlPropertyKind.Placement, () => TitlePlacement);
        Add(nameof(TitleColor), BaseControlPropertyKind.Color, () => TitleColor);
        Add(nameof(SubTitle), BaseControlPropertyKind.String, () => SubTitle);
        Add(nameof(SubTitleFont), BaseControlPropertyKind.Font, () => SubTitleFont);
        Add(nameof(SubTitleFontSize), BaseControlPropertyKind.FontSize, () => SubTitleFontSize);
        Add(nameof(SubTitlePlacement), BaseControlPropertyKind.Placement, () => SubTitlePlacement);
        Add(nameof(SubTitleColor), BaseControlPropertyKind.Color, () => SubTitleColor);
        Add(nameof(BackgroundColor), BaseControlPropertyKind.Color, () => BackgroundColor);
        Add(nameof(DisabledBackgroundColor), BaseControlPropertyKind.Color, () => DisabledBackgroundColor);
        Add(nameof(BorderColor), BaseControlPropertyKind.Color, () => BorderColor);
        Add(nameof(BorderWidth), BaseControlPropertyKind.Number, () => BorderWidth);
        Add(nameof(BorderCornerRadius), BaseControlPropertyKind.Number, () => BorderCornerRadius);
        Add(nameof(SelectedBorderColor), BaseControlPropertyKind.Color, () => SelectedBorderColor);
        Add(nameof(ErrorBorderColor), BaseControlPropertyKind.Color, () => ErrorBorderColor);
        Add(nameof(IsEnabled), BaseControlPropertyKind.Boolean, () => IsEnabled);
        Add(nameof(IsSelected), BaseControlPropertyKind.Boolean, () => IsSelected);
        Add(nameof(HasError), BaseControlPropertyKind.Boolean, () => HasError);
        Add(nameof(SelectedBorderWidth), BaseControlPropertyKind.Number, () => SelectedBorderWidth);
        Add(nameof(ErrorBorderWidth), BaseControlPropertyKind.Number, () => ErrorBorderWidth);
        Add(nameof(Width), BaseControlPropertyKind.Size, () => Width);
        Add(nameof(Height), BaseControlPropertyKind.Size, () => Height);
        Add(nameof(KeepAspectRatio), BaseControlPropertyKind.Boolean, () => KeepAspectRatio);
        Add(nameof(FitToGridCell), BaseControlPropertyKind.Boolean, () => FitToGridCell);
        Add(nameof(MarginLeft), BaseControlPropertyKind.Number, () => MarginLeft);
        Add(nameof(MarginTop), BaseControlPropertyKind.Number, () => MarginTop);
        Add(nameof(MarginRight), BaseControlPropertyKind.Number, () => MarginRight);
        Add(nameof(MarginBottom), BaseControlPropertyKind.Number, () => MarginBottom);
        Add(nameof(PaddingLeft), BaseControlPropertyKind.Number, () => PaddingLeft);
        Add(nameof(PaddingTop), BaseControlPropertyKind.Number, () => PaddingTop);
        Add(nameof(PaddingRight), BaseControlPropertyKind.Number, () => PaddingRight);
        Add(nameof(PaddingBottom), BaseControlPropertyKind.Number, () => PaddingBottom);
        Bindings = new ReadOnlyDictionary<string, BaseControlPropertyBinding>(bindings);
    }

    internal void BindingResolved(string name)
    {
        if (name.StartsWith("Margin", StringComparison.Ordinal)) OnPropertyChanged(nameof(EffectiveMargin));
        else if (name.StartsWith("Padding", StringComparison.Ordinal)) OnPropertyChanged(nameof(EffectivePadding));
    }

    internal void BindingChanged() { if (!_loading) DocumentDataChanged?.Invoke(this, EventArgs.Empty); }
    protected IEnumerable<PropertyReference> GetBindingReferences() =>
        BindingSources.Where(binding => binding.PropertyName.Length > 0).Select(binding => new PropertyReference(binding.PropertyName, binding.Name));

    public virtual IEnumerable<PropertyReference> GetPropertyReferences() => PropertyReference.WithRoots(
        GetBindingReferences(),
        name => Variables is null ? null : PropertyBinding.GetRootName(Variables, name));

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
                if (PropertyBinding.IsAffected(binding.PropertyName, change.Name)) binding.NotifyResolved();
        }
        if (_dispatcher.CheckAccess()) Apply(); else _dispatcher.BeginInvoke(new Action(Apply));
    }
}
