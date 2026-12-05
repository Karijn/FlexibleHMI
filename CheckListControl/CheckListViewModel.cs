using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Controls.UI;
using Controls.Layout;
using FlexibleHMI.Interfaces;
using VariabeleManager.Interfaces;
using VuMeterControl;

namespace CheckListControl;

public sealed class CheckListViewModel : BaseControlViewModel
{
    private const int MaximumItems = 32;
    private readonly IVariableHandler _variables;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private bool _detached = true, _loading;
    private int _version;

    public CheckListViewModel(IVariableHandler variables) : base(variables)
    {
        _variables = variables;
        Name = "Check list"; Title = "Check list"; Description = "List of check boxes";
        Image = TreeItemOption.CreateDiamondImage(Colors.SeaGreen);
        Bindings[nameof(Width)].PropertyName = ""; Bindings[nameof(Height)].PropertyName = "";
        SetSizeDirect(240, 240);
        ItemCount = MeterSource.Number(variables, 1, 1, MaximumItems, true, Changed); ItemCount.Refresh();
        ColumnCount = MeterSource.Number(variables, 1, 1, MaximumItems, true, Changed);
        FillDirection = MeterSource.Choice(variables, "Horizontal", ColumnGrid.DirectionChoices, Changed);
        TextAlignment = MeterSource.Choice(variables, "Left", TextAlignmentChoices, Changed);
        AddItemCommand = new RelayCommand(() => ItemCount.Text = (EffectiveItemCount + 1).ToString(), () => ItemCount.PropertyName.Length == 0 && EffectiveItemCount < MaximumItems);
        RemoveItemCommand = new RelayCommand(() => ItemCount.Text = (EffectiveItemCount - 1).ToString(), () => ItemCount.PropertyName.Length == 0 && EffectiveItemCount > 1);
        Update();
    }

    public override string Kind => "checklist-control";
    public static IReadOnlyList<string> TextAlignmentChoices { get; } = Array.AsReadOnly(new[] { "Left", "Center", "Right" });
    public static IReadOnlyList<string> PositionChoices { get; } = Array.AsReadOnly(new[] { "TopLeft", "TopCenter", "TopRight", "MiddleLeft", "MiddleCenter", "MiddleRight", "BottomLeft", "BottomCenter", "BottomRight" });
    public static IReadOnlyList<string> IndicatorChoices { get; } = Array.AsReadOnly(new[] { "CheckBox", "Tick", "Tick/Cross", "Tick/Cross in a box", "Tick/- in a box", "LED", "OnOff", "CustomText" });
    public MeterSource ItemCount { get; }
    public MeterSource ColumnCount { get; }
    public MeterSource FillDirection { get; }
    public MeterSource TextAlignment { get; }
    public int EffectiveItemCount => (int)ItemCount.NumberValue;
    public int EffectiveColumnCount => (int)ColumnCount.NumberValue;
    public ObservableCollection<CheckItem> Items { get; } = [];
    public IRelayCommand AddItemCommand { get; }
    public IRelayCommand RemoveItemCommand { get; }

    private void Changed() { if (_loading) return; RaiseDocumentDataChanged(); Update(); }
    private void Update()
    {
        ItemCount.Refresh(); ColumnCount.Refresh(); FillDirection.Refresh(); TextAlignment.Refresh();
        OnPropertyChanged(nameof(EffectiveColumnCount));
        while (Items.Count < EffectiveItemCount) Items.Add(new CheckItem(_variables, Changed, Items.Count + 1));
        for (int i = 0; i < Items.Count; i++) { Items[i].IsActive = i < EffectiveItemCount; Items[i].Refresh(); }
        AddItemCommand.NotifyCanExecuteChanged(); RemoveItemCommand.NotifyCanExecuteChanged();
    }

    public override void OnDocumentItemReattached()
    {
        base.OnDocumentItemReattached(); if (!_detached) return;
        _detached = false; Interlocked.Increment(ref _version); _variables.VariableChanged += OnVariableChanged; Update();
    }
    public override void OnDocumentItemDetached()
    {
        base.OnDocumentItemDetached(); if (_detached) return;
        _detached = true; Interlocked.Increment(ref _version); _variables.VariableChanged -= OnVariableChanged;
    }
    private void OnVariableChanged(object? sender, VariableChanged change)
    {
        int version = Volatile.Read(ref _version);
        void Apply()
        {
            if (_detached || version != Volatile.Read(ref _version)) return;
            if (VariabeleBinding.IsAffected(ItemCount.PropertyName, change.Name) || VariabeleBinding.IsAffected(ColumnCount.PropertyName, change.Name) || VariabeleBinding.IsAffected(FillDirection.PropertyName, change.Name) || VariabeleBinding.IsAffected(TextAlignment.PropertyName, change.Name) ||
                Items.SelectMany(c => c.Sources).Any(s => VariabeleBinding.IsAffected(s.PropertyName, change.Name))) Update();
        }
        if (_dispatcher.CheckAccess()) Apply(); else _dispatcher.BeginInvoke(new Action(Apply));
    }

    public override IEnumerable<VariabeleReference> GetPropertyReferences() => VariabeleReference.WithRoots(
        GetBindingReferences().Concat(VariabeleReference.From((ItemCount.PropertyName, "Item count"), (ColumnCount.PropertyName, "Column count"), (FillDirection.PropertyName, "Fill direction"), (TextAlignment.PropertyName, "Text alignment")))
            .Concat(Items.SelectMany((item, index) => item.References.Select(r => new VariabeleReference(r.Source.PropertyName, $"Item {index + 1} {r.Label}")).Where(r => r.PropertyName.Length > 0))),
        name => VariabeleBinding.GetRootName(_variables, name));

    private sealed record Settings(JsonElement Base, MeterSource.Settings ItemCount, List<CheckItem.Settings> Items, MeterSource.Settings? TextAlignment = null, MeterSource.Settings? ColumnCount = null, MeterSource.Settings? FillDirection = null);
    public override JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(new Settings(base.SaveDocumentData(), ItemCount.Save(), Items.Select(c => c.Save()).ToList(), TextAlignment.Save(), ColumnCount.Save(), FillDirection.Save()));
    public override void LoadDocumentData(JsonElement data)
    {
        Settings saved;
        try { saved = data.Deserialize<Settings>() ?? throw new InvalidDataException("Invalid check list settings."); }
        catch (JsonException ex) { throw new InvalidDataException("Invalid check list settings.", ex); }
        if (saved.Base.ValueKind != JsonValueKind.Object || saved.Items is null || saved.Items.Count is < 1 or > MaximumItems) throw new InvalidDataException("Invalid check list settings.");
        var items = saved.Items.Select((settings, index) => CheckItem.Restore(settings, _variables, Changed, index + 1)).ToList();
        _loading = true;
        try
        {
            base.LoadDocumentData(saved.Base);
            ItemCount.Restore(saved.ItemCount);
            ColumnCount.Restore(data.TryGetProperty(nameof(Settings.ColumnCount), out _) ? saved.ColumnCount : new MeterSource.Settings("1", ""));
            FillDirection.Restore(data.TryGetProperty(nameof(Settings.FillDirection), out _) ? saved.FillDirection : new MeterSource.Settings("Horizontal", ""));
            if (saved.TextAlignment is not null) TextAlignment.Restore(saved.TextAlignment);
            Items.Clear(); foreach (var item in items) Items.Add(item);
        }
        finally { _loading = false; }
        Update();
    }
    public override TreeItemNode Copy() { var copy = new CheckListViewModel(_variables); copy.LoadDocumentData(SaveDocumentData()); return Copy(copy); }
}

public sealed class CheckItem : ObservableObject
{
    private readonly IVariableHandler _variables;
    private readonly Action _changed;
    private bool _isActive, _useStateTextColors;
    private string _writeStatus = "";

    internal CheckItem(IVariableHandler variables, Action changed, int number)
    {
        _variables = variables; _changed = changed; Number = number;
        Name = MeterSource.String(variables, $"Item {number}", changed);
        Color = MeterSource.ColorOrBrush(variables, "Black", changed);
        SelectedTextColor = MeterSource.ColorOrBrush(variables, "Black", changed);
        UnselectedTextColor = MeterSource.ColorOrBrush(variables, "Black", changed);
        State = MeterSource.Number(variables, 0, 0, 1, true, changed, allowBoolean: true);
        FontFamily = MeterSource.String(variables, "Segoe UI", changed);
        FontSize = MeterSource.Number(variables, 12, 1, 200, false, changed);
        TextPosition = MeterSource.Choice(variables, "MiddleLeft", CheckListViewModel.PositionChoices, changed);
        Indicator = MeterSource.Choice(variables, "CheckBox", CheckListViewModel.IndicatorChoices, changed);
        CheckedColor = MeterSource.ColorOrBrush(variables, "ForestGreen", changed);
        UncheckedColor = MeterSource.ColorOrBrush(variables, "Gray", changed);
        CheckedText = MeterSource.String(variables, "On", changed);
        UncheckedText = MeterSource.String(variables, "Off", changed);
        ToggleCommand = new RelayCommand(Toggle);
        Refresh();
    }

    public int Number { get; }
    public MeterSource Name { get; }
    public MeterSource Color { get; }
    public MeterSource SelectedTextColor { get; }
    public MeterSource UnselectedTextColor { get; }
    public bool UseStateTextColors { get => _useStateTextColors; set { if (SetProperty(ref _useStateTextColors, value)) _changed(); } }
    public MeterSource State { get; }
    public MeterSource FontFamily { get; }
    public MeterSource FontSize { get; }
    public MeterSource TextPosition { get; }
    public MeterSource Indicator { get; }
    public MeterSource CheckedColor { get; }
    public MeterSource UncheckedColor { get; }
    public MeterSource CheckedText { get; }
    public MeterSource UncheckedText { get; }
    public double EffectiveFontSize => FontSize.NumberValue;
    public bool IsChecked => State.NumberValue != 0;
    public IRelayCommand ToggleCommand { get; }
    public bool IsActive { get => _isActive; internal set => SetProperty(ref _isActive, value); }
    public string WriteStatus { get => _writeStatus; private set => SetProperty(ref _writeStatus, value); }
    internal IEnumerable<MeterSource> Sources => new[] { Name, Color, SelectedTextColor, UnselectedTextColor, State, FontFamily, FontSize, TextPosition, Indicator, CheckedColor, UncheckedColor, CheckedText, UncheckedText };
    internal IEnumerable<(MeterSource Source, string Label)> References => new (MeterSource, string)[] { (Name, "name"), (Color, "color"), (SelectedTextColor, "selected text color"), (UnselectedTextColor, "unselected text color"), (State, "checked state"), (FontFamily, "font"), (FontSize, "font size"), (TextPosition, "text position"), (Indicator, "indicator"), (CheckedColor, "checked color"), (UncheckedColor, "unchecked color"), (CheckedText, "checked text"), (UncheckedText, "unchecked text") };

    internal void Refresh()
    {
        foreach (var source in Sources) source.Refresh();
        OnPropertyChanged(nameof(IsChecked)); OnPropertyChanged(nameof(EffectiveFontSize));
    }

    private void Toggle()
    {
        int next = IsChecked ? 0 : 1;
        if (State.PropertyName.Length == 0) { WriteStatus = ""; State.Text = next.ToString(System.Globalization.CultureInfo.InvariantCulture); return; }
        string name = State.PropertyName;
        bool written = State.Status.Length == 0 &&
            (VariabeleBinding.TryGet<bool>(_variables, name, out _) ? VariabeleBinding.TrySet(_variables, name, next == 1) :
             VariabeleBinding.TryGet<int>(_variables, name, out _) ? VariabeleBinding.TrySet(_variables, name, next) :
             VariabeleBinding.TryGet<double>(_variables, name, out _) && VariabeleBinding.TrySet(_variables, name, (double)next));
        if (!written) { WriteStatus = $"Property '{name}' must be an existing writable Boolean or numeric value (0 or 1); the check box was not changed."; return; }
        WriteStatus = ""; Refresh();
    }

    internal sealed record Settings(MeterSource.Settings Name, MeterSource.Settings Color, MeterSource.Settings State, MeterSource.Settings? FontFamily = null, MeterSource.Settings? FontSize = null, MeterSource.Settings? TextPosition = null, MeterSource.Settings? Indicator = null, MeterSource.Settings? CheckedColor = null, MeterSource.Settings? UncheckedColor = null, MeterSource.Settings? CheckedText = null, MeterSource.Settings? UncheckedText = null, bool UseStateTextColors = false, MeterSource.Settings? SelectedTextColor = null, MeterSource.Settings? UnselectedTextColor = null);
    internal Settings Save() => new(Name.Save(), Color.Save(), State.Save(), FontFamily.Save(), FontSize.Save(), TextPosition.Save(), Indicator.Save(), CheckedColor.Save(), UncheckedColor.Save(), CheckedText.Save(), UncheckedText.Save(), UseStateTextColors, SelectedTextColor.Save(), UnselectedTextColor.Save());
    internal static CheckItem Restore(Settings? settings, IVariableHandler vars, Action changed, int number)
    {
        if (settings is null) throw new InvalidDataException("Invalid check list item settings.");
        var item = new CheckItem(vars, changed, number);
        item.Name.Restore(settings.Name); item.Color.Restore(settings.Color); item.State.Restore(settings.State);
        if (settings.FontFamily is not null) item.FontFamily.Restore(settings.FontFamily);
        if (settings.FontSize is not null) item.FontSize.Restore(settings.FontSize);
        if (settings.TextPosition is not null) item.TextPosition.Restore(settings.TextPosition);
        if (settings.Indicator is not null) item.Indicator.Restore(settings.Indicator);
        if (settings.CheckedColor is not null) item.CheckedColor.Restore(settings.CheckedColor);
        if (settings.UncheckedColor is not null) item.UncheckedColor.Restore(settings.UncheckedColor);
        if (settings.CheckedText is not null) item.CheckedText.Restore(settings.CheckedText);
        if (settings.UncheckedText is not null) item.UncheckedText.Restore(settings.UncheckedText);
        item._useStateTextColors = settings.UseStateTextColors;
        if (settings.SelectedTextColor is not null) item.SelectedTextColor.Restore(settings.SelectedTextColor);
        if (settings.UnselectedTextColor is not null) item.UnselectedTextColor.Restore(settings.UnselectedTextColor);
        item.Refresh(); return item;
    }
}
