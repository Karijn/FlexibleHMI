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

namespace ButtonsControl;

public sealed class ButtonsViewModel : BaseControlViewModel
{
    private const int MaximumChannels = 32;
    private readonly IVariableHandler _variables;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private bool _detached = true, _loading;
    private int _version;
    public ButtonsViewModel(IVariableHandler variables) : base(variables)
    {
        _variables = variables;
        Name = "Buttons"; Title = "Buttons"; Description = "Multi-state buttons with optional LEDs";
        Image = TreeItemOption.CreateDiamondImage(Colors.SteelBlue);
        Bindings[nameof(Width)].PropertyName = ""; Bindings[nameof(Height)].PropertyName = "";
        SetSizeDirect(240, 240);
        ChannelCount = MeterSource.Number(variables, 1, 1, MaximumChannels, true, Changed); ChannelCount.Refresh();
        ColumnCount = MeterSource.Number(variables, 1, 1, MaximumChannels, true, Changed);
        FillDirection = MeterSource.Choice(variables, "Horizontal", ColumnGrid.DirectionChoices, Changed);
        LedSize = MeterSource.Number(variables, 14, 1, 1000, false, Changed);
        LedPosition = MeterSource.Choice(variables, "MiddleRight", PositionChoices, Changed);
        TextAlignment = MeterSource.Choice(variables, "Left", TextAlignmentChoices, Changed);
        LedReference = MeterSource.Choice(variables, "Control", HorizontalLayout.LedReferenceChoices, Changed);
        TextReference = MeterSource.Choice(variables, "Control", HorizontalLayout.TextReferenceChoices, Changed);
        LedStretch = MeterSource.Boolean(variables, false, Changed);
        TextStretch = MeterSource.Boolean(variables, false, Changed);
        AddChannelCommand = new RelayCommand(() => ChannelCount.Text = (EffectiveChannelCount + 1).ToString(), () => ChannelCount.PropertyName.Length == 0 && EffectiveChannelCount < MaximumChannels);
        RemoveChannelCommand = new RelayCommand(() => ChannelCount.Text = (EffectiveChannelCount - 1).ToString(), () => ChannelCount.PropertyName.Length == 0 && EffectiveChannelCount > 1);
        Update();
    }
    public override string Kind => "buttons-control";
    public MeterSource ChannelCount { get; }
    public MeterSource ColumnCount { get; }
    public MeterSource FillDirection { get; }
    public MeterSource LedSize { get; }
    public MeterSource LedPosition { get; }
    public static IReadOnlyList<string> TextAlignmentChoices { get; } = Array.AsReadOnly(new[] { "Left", "Center", "Right" });
    public MeterSource TextAlignment { get; }
    public MeterSource LedReference { get; }
    public MeterSource TextReference { get; }
    public MeterSource LedStretch { get; }
    public MeterSource TextStretch { get; }
    public string HorizontalReferenceStatus => HorizontalLayout.IsCircular(LedReference.Effective, TextReference.Effective) ? "LED and text cannot both follow each other; both are aligned to the control width." : "";
    public static IReadOnlyList<string> PositionChoices { get; } = Array.AsReadOnly(new[] { "TopLeft", "TopCenter", "TopRight", "MiddleLeft", "MiddleCenter", "MiddleRight", "BottomLeft", "BottomCenter", "BottomRight" });
    public string EffectiveLedPosition => LedPosition.Effective;
    public double EffectiveLedSize => LedSize.NumberValue;
    public int EffectiveChannelCount => (int)ChannelCount.NumberValue;
    public int EffectiveColumnCount => (int)ColumnCount.NumberValue;
    public ObservableCollection<ButtonChannel> Channels { get; } = [];
    public IRelayCommand AddChannelCommand { get; }
    public IRelayCommand RemoveChannelCommand { get; }
    private void Changed() { if (_loading) return; RaiseDocumentDataChanged(); Update(); }
    private void Update()
    {
        ChannelCount.Refresh(); ColumnCount.Refresh(); FillDirection.Refresh(); LedSize.Refresh(); LedPosition.Refresh(); TextAlignment.Refresh();
        OnPropertyChanged(nameof(EffectiveColumnCount));
        LedReference.Refresh(); TextReference.Refresh(); LedStretch.Refresh(); TextStretch.Refresh(); OnPropertyChanged(nameof(HorizontalReferenceStatus));LedSize.Refresh(); LedPosition.Refresh();
        OnPropertyChanged(nameof(EffectiveLedSize)); OnPropertyChanged(nameof(EffectiveLedPosition));
        while (Channels.Count < EffectiveChannelCount) Channels.Add(new ButtonChannel(_variables, Changed, Channels.Count + 1));
        for (int i = 0; i < Channels.Count; i++) { Channels[i].IsActive = i < EffectiveChannelCount; Channels[i].Refresh(); }
        AddChannelCommand.NotifyCanExecuteChanged(); RemoveChannelCommand.NotifyCanExecuteChanged();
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
            if (VariabeleBinding.IsAffected(ChannelCount.PropertyName, change.Name) || VariabeleBinding.IsAffected(ColumnCount.PropertyName, change.Name) || VariabeleBinding.IsAffected(FillDirection.PropertyName, change.Name) || VariabeleBinding.IsAffected(LedSize.PropertyName, change.Name) || VariabeleBinding.IsAffected(LedPosition.PropertyName, change.Name) || VariabeleBinding.IsAffected(TextAlignment.PropertyName, change.Name) ||
                new[] { LedReference, TextReference, LedStretch, TextStretch }.Any(s => VariabeleBinding.IsAffected(s.PropertyName, change.Name)) || Channels.SelectMany(c => c.Sources).Any(s => VariabeleBinding.IsAffected(s.PropertyName, change.Name))) Update();
        }
        if (_dispatcher.CheckAccess()) Apply(); else _dispatcher.BeginInvoke(new Action(Apply));
    }
    public override IEnumerable<VariabeleReference> GetPropertyReferences() => VariabeleReference.WithRoots(
        GetBindingReferences().Concat(VariabeleReference.From((ChannelCount.PropertyName, "Channel count"), (ColumnCount.PropertyName, "Column count"), (FillDirection.PropertyName, "Fill direction"), (LedSize.PropertyName, "LED size"), (LedPosition.PropertyName, "LED position"), (TextAlignment.PropertyName, "Text alignment"), (LedReference.PropertyName, "LED horizontal reference"), (TextReference.PropertyName, "Text horizontal reference"), (LedStretch.PropertyName, "LED stretch"), (TextStretch.PropertyName, "Text stretch")))
            .Concat(Channels.SelectMany((channel, index) => channel.References.Select(r => new VariabeleReference(r.Source.PropertyName, $"Channel {index + 1} {r.Label}")).Where(r => r.PropertyName.Length > 0))),
        name => VariabeleBinding.GetRootName(_variables, name));
    private sealed record Settings(JsonElement Base, MeterSource.Settings ChannelCount, List<ButtonChannel.Settings> Channels, MeterSource.Settings? LedSize = null, MeterSource.Settings? LedPosition = null, MeterSource.Settings? TextAlignment = null, MeterSource.Settings? LedReference = null, MeterSource.Settings? TextReference = null, MeterSource.Settings? LedStretch = null, MeterSource.Settings? TextStretch = null, MeterSource.Settings? ColumnCount = null, MeterSource.Settings? FillDirection = null);
    public override JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(new Settings(base.SaveDocumentData(), ChannelCount.Save(), Channels.Select(c => c.Save()).ToList(), LedSize.Save(), LedPosition.Save(), TextAlignment.Save(), LedReference.Save(), TextReference.Save(), LedStretch.Save(), TextStretch.Save(), ColumnCount.Save(), FillDirection.Save()));
    public override void LoadDocumentData(JsonElement data)
    {
        Settings saved;
        try { saved = data.Deserialize<Settings>() ?? throw new InvalidDataException("Invalid buttons settings."); }
        catch (JsonException ex) { throw new InvalidDataException("Invalid buttons settings.", ex); }
        if (saved.Base.ValueKind != JsonValueKind.Object || saved.Channels is null || saved.Channels.Count is < 1 or > MaximumChannels) throw new InvalidDataException("Invalid buttons settings.");
        var validation = MeterSource.Number(_variables, 1, 1, MaximumChannels, true, () => { }); validation.Restore(saved.ChannelCount);
        var columnCount = MeterSource.Number(_variables, 1, 1, MaximumChannels, true, () => { });
        if (data.TryGetProperty(nameof(Settings.ColumnCount), out _)) columnCount.Restore(saved.ColumnCount);
        var fillDirection = MeterSource.Choice(_variables, "Horizontal", ColumnGrid.DirectionChoices, () => { });
        if (data.TryGetProperty(nameof(Settings.FillDirection), out _)) fillDirection.Restore(saved.FillDirection);
        var ledSize = MeterSource.Number(_variables, 14, 1, 1000, false, () => { });
        if (data.TryGetProperty(nameof(Settings.LedSize), out _)) ledSize.Restore(saved.LedSize);
        var ledRef = MeterSource.Choice(_variables, "Control", HorizontalLayout.LedReferenceChoices, () => { });
        var textRef = MeterSource.Choice(_variables, "Control", HorizontalLayout.TextReferenceChoices, () => { });
        var ledStretch = MeterSource.Boolean(_variables, false, () => { });
        var textStretch = MeterSource.Boolean(_variables, false, () => { });
        if (data.TryGetProperty(nameof(Settings.LedReference), out _)) ledRef.Restore(saved.LedReference);
        if (data.TryGetProperty(nameof(Settings.TextReference), out _)) textRef.Restore(saved.TextReference);
        if (data.TryGetProperty(nameof(Settings.LedStretch), out _)) ledStretch.Restore(saved.LedStretch);
        if (data.TryGetProperty(nameof(Settings.TextStretch), out _)) textStretch.Restore(saved.TextStretch);
        var textAlignment = MeterSource.Choice(_variables, "Left", TextAlignmentChoices, () => { });
        if (data.TryGetProperty(nameof(Settings.TextAlignment), out _)) textAlignment.Restore(saved.TextAlignment);
var ledPosition = MeterSource.Choice(_variables, "MiddleRight", PositionChoices, () => { });
        if (data.TryGetProperty(nameof(Settings.LedPosition), out _)) ledPosition.Restore(saved.LedPosition);
        var channels = saved.Channels.Select((settings, index) => ButtonChannel.Restore(settings, _variables, Changed, index + 1)).ToList();
        _loading = true;
        try { base.LoadDocumentData(saved.Base); ChannelCount.Restore(saved.ChannelCount); ColumnCount.Restore(columnCount.Save()); FillDirection.Restore(fillDirection.Save()); LedSize.Restore(ledSize.Save()); LedPosition.Restore(ledPosition.Save()); TextAlignment.Restore(textAlignment.Save()); LedReference.Restore(ledRef.Save()); TextReference.Restore(textRef.Save()); LedStretch.Restore(ledStretch.Save()); TextStretch.Restore(textStretch.Save()); Channels.Clear(); foreach (var channel in channels) Channels.Add(channel); }
        finally { _loading = false; }
        Update();
    }
    public override TreeItemNode Copy() { var copy = new ButtonsViewModel(_variables); copy.LoadDocumentData(SaveDocumentData()); return Copy(copy); }
}

public sealed class ButtonChannel : ObservableObject
{
    private const int MaximumStates = 16;
    private readonly IVariableHandler _variables;
    private readonly Action _changed;
    private bool _isActive;
    private bool _useStateTextColors;
    private string _writeStatus = "";
    internal ButtonChannel(IVariableHandler variables, Action changed, int number)
    {
        _variables = variables; _changed = changed; Number = number;
        Name = MeterSource.String(variables, $"Button {number}", changed);
        Color = MeterSource.ColorOrBrush(variables, "LightGray", changed);
        SelectedTextColor = MeterSource.ColorOrBrush(variables, "Black", changed);
        UnselectedTextColor = MeterSource.ColorOrBrush(variables, "Black", changed);
        StateCount = MeterSource.Number(variables, 2, 1, MaximumStates, true, changed);
        State = MeterSource.Number(variables, 0, 0, MaximumStates - 1, true, changed, allowBoolean: true);
        ShowLed = MeterSource.Boolean(variables, true, changed);
        FontFamily = MeterSource.String(variables, "Segoe UI", changed);
        FontSize = MeterSource.Number(variables, 12, 1, 200, false, changed);
        TextPosition = MeterSource.Choice(variables, "MiddleLeft", ButtonsViewModel.PositionChoices, changed);
        PressCommand = new RelayCommand(Press);
        Refresh();
    }
    public int Number { get; }
    public MeterSource Name { get; }
    public MeterSource Color { get; }
    public MeterSource SelectedTextColor { get; }
    public MeterSource UnselectedTextColor { get; }
    public bool UseStateTextColors { get => _useStateTextColors; set { if (SetProperty(ref _useStateTextColors, value)) _changed(); } }
    public MeterSource StateCount { get; }
    public MeterSource State { get; }
    public MeterSource ShowLed { get; }
    public MeterSource FontFamily { get; }
    public MeterSource FontSize { get; }
    public MeterSource TextPosition { get; }
    public double EffectiveFontSize => FontSize.NumberValue;
    public ObservableCollection<ButtonState> States { get; } = [];
    public IRelayCommand PressCommand { get; }
    public bool IsActive { get => _isActive; internal set => SetProperty(ref _isActive, value); }
    public string WriteStatus { get => _writeStatus; private set => SetProperty(ref _writeStatus, value); }
    public int EffectiveState => Math.Min((int)State.NumberValue, (int)StateCount.NumberValue - 1);
    public bool IsSelected => EffectiveState != 0;
    public string StateRangeStatus => State.NumberValue >= StateCount.NumberValue ? "State exceeds the configured state count; showing the last state." : "";
    public string LedColor => States[EffectiveState].Color.Effective;
    public object LedPaint => States[EffectiveState].Color.EffectivePaint;
    public bool LedVisible => ShowLed.BooleanValue;
    internal IEnumerable<MeterSource> Sources => new[] { Name, Color, SelectedTextColor, UnselectedTextColor, StateCount, State, ShowLed, FontFamily, FontSize, TextPosition }.Concat(States.Select(s => s.Color));
    internal IEnumerable<(MeterSource Source, string Label)> References => new (MeterSource, string)[] { (Name, "name"), (Color, "color"), (SelectedTextColor, "selected text color"), (UnselectedTextColor, "unselected text color"), (StateCount, "state count"), (State, "state"), (ShowLed, "LED visibility"), (FontFamily, "font"), (FontSize, "font size"), (TextPosition, "text position") }.Concat(States.Select((s, i) => (s.Color, $"state {i} LED color")));
    internal void Refresh()
    {
        Name.Refresh(); Color.Refresh(); SelectedTextColor.Refresh(); UnselectedTextColor.Refresh(); StateCount.Refresh(); State.Refresh(); ShowLed.Refresh(); FontFamily.Refresh(); FontSize.Refresh(); TextPosition.Refresh();
        while (States.Count < (int)StateCount.NumberValue) States.Add(new ButtonState(_variables, _changed, States.Count));
        for (int i = 0; i < States.Count; i++) { States[i].IsActive = i < (int)StateCount.NumberValue; States[i].Color.Refresh(); }
        OnPropertyChanged(nameof(EffectiveState)); OnPropertyChanged(nameof(IsSelected)); OnPropertyChanged(nameof(StateRangeStatus)); OnPropertyChanged(nameof(LedColor)); OnPropertyChanged(nameof(LedPaint)); OnPropertyChanged(nameof(LedVisible)); OnPropertyChanged(nameof(EffectiveFontSize));
    }
    private void Press()
    {
        int next = (EffectiveState + 1) % (int)StateCount.NumberValue;
        if (State.PropertyName.Length == 0) { WriteStatus = ""; State.Text = next.ToString(System.Globalization.CultureInfo.CurrentCulture); return; }
        string name = State.PropertyName;
        if (VariabeleBinding.TryGet<bool>(_variables, name, out var boolean))
        {
            if ((int)StateCount.NumberValue < 2)
            { WriteStatus = "A Boolean state requires at least two states; state was not changed."; return; }
            if (!VariabeleBinding.TrySet(_variables, name, !boolean))
            { WriteStatus = $"Property '{name}' could not be written; state was not changed."; return; }
            WriteStatus = ""; Refresh(); return;
        }
        bool written = State.Status.Length == 0 &&
            (VariabeleBinding.TryGet<int>(_variables, name, out _) ? VariabeleBinding.TrySet(_variables, name, next) :
             VariabeleBinding.TryGet<double>(_variables, name, out _) && VariabeleBinding.TrySet(_variables, name, (double)next));
        if (!written)
        { WriteStatus = $"Property '{name}' must be an existing writable Boolean or numeric state in the valid range; state was not changed."; return; }
        WriteStatus = ""; Refresh();
    }
    internal sealed record Settings(MeterSource.Settings Name, MeterSource.Settings Color, MeterSource.Settings StateCount, MeterSource.Settings State, MeterSource.Settings ShowLed, List<MeterSource.Settings> States, MeterSource.Settings? FontFamily = null, MeterSource.Settings? FontSize = null, MeterSource.Settings? TextPosition = null, bool UseStateTextColors = false, MeterSource.Settings? SelectedTextColor = null, MeterSource.Settings? UnselectedTextColor = null);
    internal Settings Save() => new(Name.Save(), Color.Save(), StateCount.Save(), State.Save(), ShowLed.Save(), States.Select(s => s.Color.Save()).ToList(), FontFamily.Save(), FontSize.Save(), TextPosition.Save(), UseStateTextColors, SelectedTextColor.Save(), UnselectedTextColor.Save());
    internal static ButtonChannel Restore(Settings? settings, IVariableHandler vars, Action changed, int number)
    {
        if (settings is null || settings.States is null || settings.States.Count is < 1 or > MaximumStates) throw new InvalidDataException("Invalid button channel settings.");
        var channel = new ButtonChannel(vars, changed, number);
        channel.Name.Restore(settings.Name); channel.Color.Restore(settings.Color); channel.StateCount.Restore(settings.StateCount); channel.State.Restore(settings.State); channel.ShowLed.Restore(settings.ShowLed);
        if (settings.FontFamily is not null) channel.FontFamily.Restore(settings.FontFamily);
        if (settings.FontSize is not null) channel.FontSize.Restore(settings.FontSize);
        if (settings.TextPosition is not null) channel.TextPosition.Restore(settings.TextPosition);
        channel._useStateTextColors = settings.UseStateTextColors;
        if (settings.SelectedTextColor is not null) channel.SelectedTextColor.Restore(settings.SelectedTextColor);
        if (settings.UnselectedTextColor is not null) channel.UnselectedTextColor.Restore(settings.UnselectedTextColor);

        channel.States.Clear();
        for (int i = 0; i < settings.States.Count; i++) { var state = new ButtonState(vars, changed, i); state.Color.Restore(settings.States[i]); channel.States.Add(state); }
        channel.Refresh(); return channel;
    }
}

public sealed class ButtonState : ObservableObject
{
    private bool _isActive;
    internal ButtonState(IVariableHandler variables, Action changed, int number)
    { Number = number; Color = MeterSource.ColorOrBrush(variables, number == 0 ? "Gray" : "LimeGreen", changed); Color.Refresh(); }
    public int Number { get; }
    public MeterSource Color { get; }
    public bool IsActive { get => _isActive; internal set => SetProperty(ref _isActive, value); }
}
