using System.Collections.ObjectModel;
using System.Globalization;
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

namespace RadioButtonControl;

public sealed class RadioListViewModel : BaseControlViewModel
{
    private const int MaximumItems = 32;
    private readonly IVariableHandler _variables;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private bool _detached = true, _loading;
    private int _version;
    private string _selectStatus = "";
    private bool _useStateTextColors;

    public RadioListViewModel(IVariableHandler variables) : base(variables)
    {
        _variables = variables;
        Name = "Radio buttons"; Title = "Radio buttons"; Description = "List of radio buttons";
        Image = TreeItemOption.CreateDiamondImage(Colors.SteelBlue);
        Bindings[nameof(Width)].PropertyName = ""; Bindings[nameof(Height)].PropertyName = "";
        SetSizeDirect(240, 240);
        ItemCount = MeterSource.Number(variables, 3, 1, MaximumItems, true, Changed);
        ColumnCount = MeterSource.Number(variables, 1, 1, MaximumItems, true, Changed);
        FillDirection = MeterSource.Choice(variables, "Horizontal", ColumnGrid.DirectionChoices, Changed);
        Selected = MeterSource.Number(variables, 0, -1, MaximumItems - 1, true, Changed);
        TextAlignment = MeterSource.Choice(variables, "Left", TextAlignmentChoices, Changed);
        Indicator = MeterSource.Choice(variables, "RadioButton", IndicatorChoices, Changed);
        LabelColor = MeterSource.ColorOrBrush(variables, "Black", Changed);
        SelectedTextColor = MeterSource.ColorOrBrush(variables, "Black", Changed);
        UnselectedTextColor = MeterSource.ColorOrBrush(variables, "Black", Changed);
        CheckedColor = MeterSource.ColorOrBrush(variables, "ForestGreen", Changed);
        UncheckedColor = MeterSource.ColorOrBrush(variables, "Gray", Changed);
        CheckedText = MeterSource.String(variables, "On", Changed);
        UncheckedText = MeterSource.String(variables, "Off", Changed);
        FontFamily = MeterSource.String(variables, "Segoe UI", Changed);
        FontSize = MeterSource.Number(variables, 12, 1, 200, false, Changed);
        AddItemCommand = new RelayCommand(() => ItemCount.Text = (EffectiveItemCount + 1).ToString(CultureInfo.InvariantCulture), () => ItemCount.PropertyName.Length == 0 && EffectiveItemCount < MaximumItems);
        RemoveItemCommand = new RelayCommand(() => ItemCount.Text = (EffectiveItemCount - 1).ToString(CultureInfo.InvariantCulture), () => ItemCount.PropertyName.Length == 0 && EffectiveItemCount > 1);
        Update();
    }

    public override string Kind => "radiolist-control";
    public static IReadOnlyList<string> TextAlignmentChoices { get; } = Array.AsReadOnly(new[] { "Left", "Center", "Right" });
    public static IReadOnlyList<string> IndicatorChoices { get; } = Array.AsReadOnly(new[] { "RadioButton", "CheckBox", "Tick", "Tick/Cross", "Tick/Cross in a box", "Tick/- in a box", "LED", "OnOff", "CustomText" });
    public MeterSource ItemCount { get; }
    public MeterSource ColumnCount { get; }
    public MeterSource FillDirection { get; }
    public MeterSource Selected { get; }
    public MeterSource TextAlignment { get; }
    public MeterSource Indicator { get; }
    public MeterSource LabelColor { get; }
    public MeterSource SelectedTextColor { get; }
    public MeterSource UnselectedTextColor { get; }
    public bool UseStateTextColors { get => _useStateTextColors; set { if (SetProperty(ref _useStateTextColors, value)) Changed(); } }
    public MeterSource CheckedColor { get; }
    public MeterSource UncheckedColor { get; }
    public MeterSource CheckedText { get; }
    public MeterSource UncheckedText { get; }
    public MeterSource FontFamily { get; }
    public MeterSource FontSize { get; }
    public int EffectiveItemCount => (int)ItemCount.NumberValue;
    public int EffectiveColumnCount => (int)ColumnCount.NumberValue;
    public int SelectedIndex => (int)Selected.NumberValue;
    public double EffectiveFontSize => FontSize.NumberValue;
    public ObservableCollection<RadioItem> Items { get; } = [];
    public IRelayCommand AddItemCommand { get; }
    public IRelayCommand RemoveItemCommand { get; }
    public string SelectStatus { get => _selectStatus; private set => SetProperty(ref _selectStatus, value); }

    private IEnumerable<MeterSource> SharedSources => new[] { ItemCount, ColumnCount, FillDirection, Selected, TextAlignment, Indicator, LabelColor, SelectedTextColor, UnselectedTextColor, CheckedColor, UncheckedColor, CheckedText, UncheckedText, FontFamily, FontSize };

    private void Changed() { if (_loading) return; RaiseDocumentDataChanged(); Update(); }
    private void Update()
    {
        foreach (var source in SharedSources) source.Refresh();
        while (Items.Count < EffectiveItemCount) Items.Add(new RadioItem(this, _variables, Changed, Items.Count + 1));
        for (int i = 0; i < Items.Count; i++) { Items[i].IsActive = i < EffectiveItemCount; Items[i].Refresh(); }
        OnPropertyChanged(nameof(EffectiveFontSize)); OnPropertyChanged(nameof(SelectedIndex)); OnPropertyChanged(nameof(EffectiveColumnCount));
        AddItemCommand.NotifyCanExecuteChanged(); RemoveItemCommand.NotifyCanExecuteChanged();
    }

    internal void Select(RadioItem item)
    {
        int index = item.Number - 1;
        if (Selected.PropertyName.Length == 0)
        {
            SelectStatus = ""; Selected.Text = index.ToString(CultureInfo.InvariantCulture); Update(); return;
        }
        string name = Selected.PropertyName;
        bool written = Selected.Status.Length == 0 &&
            (VariabeleBinding.TryGet<int>(_variables, name, out _) ? VariabeleBinding.TrySet(_variables, name, index) :
             VariabeleBinding.TryGet<double>(_variables, name, out _) && VariabeleBinding.TrySet(_variables, name, (double)index));
        if (!written) { SelectStatus = $"Property '{name}' must be an existing writable integer or numeric value; the selection was not changed."; return; }
        SelectStatus = ""; Update();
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
            if (SharedSources.Concat(Items.Select(i => i.Name)).Any(s => VariabeleBinding.IsAffected(s.PropertyName, change.Name))) Update();
        }
        if (_dispatcher.CheckAccess()) Apply(); else _dispatcher.BeginInvoke(new Action(Apply));
    }

    public override IEnumerable<VariabeleReference> GetPropertyReferences() => VariabeleReference.WithRoots(
        GetBindingReferences().Concat(VariabeleReference.From(
                (ItemCount.PropertyName, "Item count"), (ColumnCount.PropertyName, "Column count"), (FillDirection.PropertyName, "Fill direction"), (Selected.PropertyName, "Selected item"), (TextAlignment.PropertyName, "Text alignment"), (Indicator.PropertyName, "Indicator"),
                (LabelColor.PropertyName, "Label color"), (SelectedTextColor.PropertyName, "Selected text color"), (UnselectedTextColor.PropertyName, "Unselected text color"), (CheckedColor.PropertyName, "Selected color"), (UncheckedColor.PropertyName, "Unselected color"),
                (CheckedText.PropertyName, "Selected text"), (UncheckedText.PropertyName, "Unselected text"), (FontFamily.PropertyName, "Font"), (FontSize.PropertyName, "Font size")))
            .Concat(Items.Select((item, index) => new VariabeleReference(item.Name.PropertyName, $"Item {index + 1} name")).Where(r => r.PropertyName.Length > 0)),
        name => VariabeleBinding.GetRootName(_variables, name));

    private sealed record Settings(JsonElement Base, MeterSource.Settings ItemCount, MeterSource.Settings Selected, List<RadioItem.Settings> Items, MeterSource.Settings TextAlignment, MeterSource.Settings Indicator,
        MeterSource.Settings LabelColor, MeterSource.Settings CheckedColor, MeterSource.Settings UncheckedColor, MeterSource.Settings CheckedText, MeterSource.Settings UncheckedText, MeterSource.Settings FontFamily, MeterSource.Settings FontSize, MeterSource.Settings? ColumnCount = null, MeterSource.Settings? FillDirection = null, bool UseStateTextColors = false, MeterSource.Settings? SelectedTextColor = null, MeterSource.Settings? UnselectedTextColor = null);
    public override JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(new Settings(base.SaveDocumentData(), ItemCount.Save(), Selected.Save(), Items.Select(i => i.Save()).ToList(), TextAlignment.Save(), Indicator.Save(),
        LabelColor.Save(), CheckedColor.Save(), UncheckedColor.Save(), CheckedText.Save(), UncheckedText.Save(), FontFamily.Save(), FontSize.Save(), ColumnCount.Save(), FillDirection.Save(), UseStateTextColors, SelectedTextColor.Save(), UnselectedTextColor.Save()));
    public override void LoadDocumentData(JsonElement data)
    {
        Settings saved;
        try { saved = data.Deserialize<Settings>() ?? throw new InvalidDataException("Invalid radio button settings."); }
        catch (JsonException ex) { throw new InvalidDataException("Invalid radio button settings.", ex); }
        if (saved.Base.ValueKind != JsonValueKind.Object || saved.Items is null || saved.Items.Count is < 1 or > MaximumItems) throw new InvalidDataException("Invalid radio button settings.");
        var items = saved.Items.Select((settings, index) => RadioItem.Restore(settings, this, _variables, Changed, index + 1)).ToList();
        _loading = true;
        try
        {
            base.LoadDocumentData(saved.Base);
            ItemCount.Restore(saved.ItemCount); ColumnCount.Restore(data.TryGetProperty(nameof(Settings.ColumnCount), out _) ? saved.ColumnCount : new MeterSource.Settings("1", ""));
            FillDirection.Restore(data.TryGetProperty(nameof(Settings.FillDirection), out _) ? saved.FillDirection : new MeterSource.Settings("Horizontal", "")); Selected.Restore(saved.Selected); TextAlignment.Restore(saved.TextAlignment); Indicator.Restore(saved.Indicator);
            LabelColor.Restore(saved.LabelColor); CheckedColor.Restore(saved.CheckedColor); UncheckedColor.Restore(saved.UncheckedColor);
            UseStateTextColors = saved.UseStateTextColors;
            SelectedTextColor.Restore(saved.SelectedTextColor ?? new MeterSource.Settings("Black", ""));
            UnselectedTextColor.Restore(saved.UnselectedTextColor ?? new MeterSource.Settings("Black", ""));
            CheckedText.Restore(saved.CheckedText); UncheckedText.Restore(saved.UncheckedText); FontFamily.Restore(saved.FontFamily); FontSize.Restore(saved.FontSize);
            Items.Clear(); foreach (var item in items) Items.Add(item);
        }
        finally { _loading = false; }
        Update();
    }
    public override TreeItemNode Copy() { var copy = new RadioListViewModel(_variables); copy.LoadDocumentData(SaveDocumentData()); return Copy(copy); }
}

public sealed class RadioItem : ObservableObject
{
    private bool _isActive;

    internal RadioItem(RadioListViewModel owner, IVariableHandler variables, Action changed, int number)
    {
        Owner = owner; Number = number;
        Name = MeterSource.String(variables, $"Option {number}", changed);
        SelectCommand = new RelayCommand(() => Owner.Select(this));
        Refresh();
    }

    public RadioListViewModel Owner { get; }
    public int Number { get; }
    public MeterSource Name { get; }
    public IRelayCommand SelectCommand { get; }
    public bool IsSelected => IsActive && Owner.SelectedIndex == Number - 1;
    public bool IsActive { get => _isActive; internal set { if (SetProperty(ref _isActive, value)) OnPropertyChanged(nameof(IsSelected)); } }

    internal void Refresh() { Name.Refresh(); OnPropertyChanged(nameof(IsSelected)); }

    internal sealed record Settings(MeterSource.Settings Name);
    internal Settings Save() => new(Name.Save());
    internal static RadioItem Restore(Settings? settings, RadioListViewModel owner, IVariableHandler vars, Action changed, int number)
    {
        if (settings is null) throw new InvalidDataException("Invalid radio button item settings.");
        var item = new RadioItem(owner, vars, changed, number);
        item.Name.Restore(settings.Name);
        item.Refresh(); return item;
    }
}
