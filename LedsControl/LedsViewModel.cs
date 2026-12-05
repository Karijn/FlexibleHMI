using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Controls.UI;
using FlexibleHMI.Interfaces;
using VariabeleManager.Interfaces;
using VuMeterControl;

namespace LedsControl;

public sealed class LedsViewModel : BaseControlViewModel
{
    private const int MaximumChannels = 32;
    private readonly IVariableHandler _variables;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private bool _detached = true, _loading;
    private int _version;

    public LedsViewModel(IVariableHandler variables) : base(variables)
    {
        _variables = variables;
        Name = "LEDs"; Title = "LEDs"; Description = "Multi-channel LED state indicators";
        Image = TreeItemOption.CreateDiamondImage(Colors.LimeGreen);
        Bindings[nameof(Width)].PropertyName = ""; Bindings[nameof(Height)].PropertyName = "";
        SetSizeDirect(240, 240);
        ChannelCount = MeterSource.Number(variables, 1, 1, MaximumChannels, true, Changed);
        Orientation = MeterSource.Choice(variables, "Horizontal", OrientationChoices, Changed);
        LedPosition = MeterSource.Choice(variables, "TopCenter", PositionChoices, Changed);
        TextPosition = MeterSource.Choice(variables, "BottomCenter", PositionChoices, Changed);
        TextAlignment = MeterSource.Choice(variables, "Center", TextAlignmentChoices, Changed);
        GroupAlignment = MeterSource.Choice(variables, "MiddleCenter", PositionChoices, Changed);
        LedReference = MeterSource.Choice(variables, "Control", HorizontalLayout.LedReferenceChoices, Changed);
        TextReference = MeterSource.Choice(variables, "Control", HorizontalLayout.TextReferenceChoices, Changed);
        LedStretch = MeterSource.Boolean(variables, false, Changed);
        TextStretch = MeterSource.Boolean(variables, false, Changed);
        LedSize = MeterSource.Number(variables, 48, 1, 1000, false, Changed);
        ChannelCount.Refresh();
        AddChannelCommand = new RelayCommand(() => ChannelCount.Text = (EffectiveChannelCount + 1).ToString(), () => ChannelCount.PropertyName.Length == 0 && EffectiveChannelCount < MaximumChannels);
        RemoveChannelCommand = new RelayCommand(() => ChannelCount.Text = (EffectiveChannelCount - 1).ToString(), () => ChannelCount.PropertyName.Length == 0 && EffectiveChannelCount > 1);
        Update();
    }

    public override string Kind => "leds-control";
    public IReadOnlyList<string> OrientationChoices { get; } = Array.AsReadOnly(new[] { "Horizontal", "Vertical" });
    public static IReadOnlyList<string> PositionChoices { get; } = Array.AsReadOnly(new[] { "TopLeft", "TopCenter", "TopRight", "MiddleLeft", "MiddleCenter", "MiddleRight", "BottomLeft", "BottomCenter", "BottomRight" });
    public MeterSource Orientation { get; }
    public MeterSource LedPosition { get; }
    public MeterSource TextPosition { get; }
    public static IReadOnlyList<string> TextAlignmentChoices { get; } = Array.AsReadOnly(new[] { "Left", "Center", "Right" });
    public MeterSource TextAlignment { get; }
    public MeterSource GroupAlignment { get; }
    public MeterSource LedReference { get; }
    public MeterSource TextReference { get; }
    public MeterSource LedStretch { get; }
    public MeterSource TextStretch { get; }
    public string HorizontalReferenceStatus => HorizontalLayout.IsCircular(LedReference.Effective, TextReference.Effective) ? "LED and text cannot both follow each other; both are aligned to the control width." : "";
    private bool SideBySide { get { var s = HorizontalLayout.Resolve(LedReference.Effective, TextReference.Effective, LedPosition.Effective, TextPosition.Effective); return s.LedSpan < 3 || s.TextSpan < 3; } }
    public double TextMaxWidth => SideBySide ? 80 : CellWidth;
    public MeterSource LedSize { get; }
    public double EffectiveLedSize => LedSize.NumberValue;
    public double CellWidth => SideBySide ? EffectiveLedSize + 4 + 80 : Math.Max(80, EffectiveLedSize);
    public double CellHeight => EffectiveLedSize + 4 + 1.5 * Channels.Where(c => c.IsActive).Select(c => c.FontSize.NumberValue).DefaultIfEmpty(12).Max();
    public MeterSource ChannelCount { get; }
    public int EffectiveChannelCount => (int)ChannelCount.NumberValue;
    public ObservableCollection<LedChannel> Channels { get; } = [];
    public IRelayCommand AddChannelCommand { get; }
    public IRelayCommand RemoveChannelCommand { get; }

    private void Changed() { if (_loading) return; RaiseDocumentDataChanged(); Update(); }
    private void Update()
    {
        Orientation.Refresh(); LedPosition.Refresh(); TextPosition.Refresh(); TextAlignment.Refresh(); GroupAlignment.Refresh();
        LedReference.Refresh(); TextReference.Refresh(); LedStretch.Refresh(); TextStretch.Refresh(); OnPropertyChanged(nameof(HorizontalReferenceStatus)); OnPropertyChanged(nameof(TextMaxWidth)); LedSize.Refresh(); ChannelCount.Refresh();
        OnPropertyChanged(nameof(EffectiveLedSize));
        while (Channels.Count < EffectiveChannelCount) Channels.Add(new LedChannel(_variables, Changed, Channels.Count + 1));
        for (int i = 0; i < Channels.Count; i++) { Channels[i].IsActive = i < EffectiveChannelCount; Channels[i].Refresh(); }
                OnPropertyChanged(nameof(CellWidth)); OnPropertyChanged(nameof(CellHeight));
        AddChannelCommand.NotifyCanExecuteChanged(); RemoveChannelCommand.NotifyCanExecuteChanged();
    }

    public override void OnDocumentItemReattached()
    {
        base.OnDocumentItemReattached();
        if (!_detached) return;
        _detached = false; Interlocked.Increment(ref _version); _variables.VariableChanged += OnVariableChanged; Update();
    }
    public override void OnDocumentItemDetached()
    {
        base.OnDocumentItemDetached();
        if (_detached) return;
        _detached = true; Interlocked.Increment(ref _version); _variables.VariableChanged -= OnVariableChanged;
    }
    private void OnVariableChanged(object? sender, VariableChanged change)
    {
        int version = Volatile.Read(ref _version);
        void Apply()
        {
            if (_detached || version != Volatile.Read(ref _version)) return;
            if (VariabeleBinding.IsAffected(Orientation.PropertyName, change.Name) || VariabeleBinding.IsAffected(LedPosition.PropertyName, change.Name) || VariabeleBinding.IsAffected(TextPosition.PropertyName, change.Name) || VariabeleBinding.IsAffected(TextAlignment.PropertyName, change.Name) || VariabeleBinding.IsAffected(GroupAlignment.PropertyName, change.Name) ||
                new[] { LedReference, TextReference, LedStretch, TextStretch }.Any(s => VariabeleBinding.IsAffected(s.PropertyName, change.Name)) || VariabeleBinding.IsAffected(LedSize.PropertyName, change.Name) || VariabeleBinding.IsAffected(ChannelCount.PropertyName, change.Name) || Channels.SelectMany(c => c.Sources).Any(s => VariabeleBinding.IsAffected(s.PropertyName, change.Name))) Update();
        }
        if (_dispatcher.CheckAccess()) Apply(); else _dispatcher.BeginInvoke(new Action(Apply));
    }

    public override IEnumerable<VariabeleReference> GetPropertyReferences() => VariabeleReference.WithRoots(
        GetBindingReferences().Concat(VariabeleReference.From((Orientation.PropertyName, "Orientation"), (LedPosition.PropertyName, "LED position"), (TextPosition.PropertyName, "Text position"), (TextAlignment.PropertyName, "Text alignment"), (GroupAlignment.PropertyName, "Content alignment"), (LedReference.PropertyName, "LED horizontal reference"), (TextReference.PropertyName, "Text horizontal reference"), (LedStretch.PropertyName, "LED stretch"), (TextStretch.PropertyName, "Text stretch"), (LedSize.PropertyName, "LED size"), (ChannelCount.PropertyName, "Channel count")))
            .Concat(Channels.SelectMany((channel, index) => channel.References.Select(r => new VariabeleReference(r.Source.PropertyName, $"Channel {index + 1} {r.Label}")).Where(r => r.PropertyName.Length > 0))),
        name => VariabeleBinding.GetRootName(_variables, name));

    private sealed record Settings(JsonElement Base, MeterSource.Settings ChannelCount, List<LedChannel.Settings> Channels, MeterSource.Settings? Orientation = null, MeterSource.Settings? LedSize = null, MeterSource.Settings? LedPosition = null, MeterSource.Settings? TextPosition = null, MeterSource.Settings? TextAlignment = null, MeterSource.Settings? GroupAlignment = null, MeterSource.Settings? LedReference = null, MeterSource.Settings? TextReference = null, MeterSource.Settings? LedStretch = null, MeterSource.Settings? TextStretch = null);
    public override JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(new Settings(base.SaveDocumentData(), ChannelCount.Save(), Channels.Select(c => c.Save()).ToList(), Orientation.Save(), LedSize.Save(), LedPosition.Save(), TextPosition.Save(), TextAlignment.Save(), GroupAlignment.Save(), LedReference.Save(), TextReference.Save(), LedStretch.Save(), TextStretch.Save()));
    public override void LoadDocumentData(JsonElement data)
    {
        Settings saved;
        try { saved = data.Deserialize<Settings>() ?? throw new InvalidDataException("Invalid LEDs settings."); }
        catch (JsonException ex) { throw new InvalidDataException("Invalid LEDs settings.", ex); }
        if (saved.Base.ValueKind != JsonValueKind.Object || saved.Channels is null || saved.Channels.Count is < 1 or > MaximumChannels) throw new InvalidDataException("Invalid LEDs settings.");
        var validation = MeterSource.Number(_variables, 1, 1, MaximumChannels, true, () => { });
        validation.Restore(saved.ChannelCount);
        var orientation = MeterSource.Choice(_variables, "Horizontal", OrientationChoices, () => { });
        var ledPosition = MeterSource.Choice(_variables, "TopCenter", PositionChoices, () => { });
        var textPosition = MeterSource.Choice(_variables, "BottomCenter", PositionChoices, () => { });
        var ledRef = MeterSource.Choice(_variables, "Control", HorizontalLayout.LedReferenceChoices, () => { });
        var textRef = MeterSource.Choice(_variables, "Control", HorizontalLayout.TextReferenceChoices, () => { });
        var ledStretch = MeterSource.Boolean(_variables, false, () => { });
        var textStretch = MeterSource.Boolean(_variables, false, () => { });
        if (data.TryGetProperty(nameof(Settings.LedReference), out _)) ledRef.Restore(saved.LedReference);
        if (data.TryGetProperty(nameof(Settings.TextReference), out _)) textRef.Restore(saved.TextReference);
        if (data.TryGetProperty(nameof(Settings.LedStretch), out _)) ledStretch.Restore(saved.LedStretch);
        if (data.TryGetProperty(nameof(Settings.TextStretch), out _)) textStretch.Restore(saved.TextStretch);
        var textAlignment = MeterSource.Choice(_variables, "Center", TextAlignmentChoices, () => { });
        var groupAlignment = MeterSource.Choice(_variables, "MiddleCenter", PositionChoices, () => { });
        if (data.TryGetProperty(nameof(Settings.TextAlignment), out _)) textAlignment.Restore(saved.TextAlignment);
        if (data.TryGetProperty(nameof(Settings.GroupAlignment), out _)) groupAlignment.Restore(saved.GroupAlignment);
        var ledSize = MeterSource.Number(_variables, 48, 1, 1000, false, () => { });
        if (data.TryGetProperty(nameof(Settings.Orientation), out _)) orientation.Restore(saved.Orientation);
        if (data.TryGetProperty(nameof(Settings.LedPosition), out _)) ledPosition.Restore(saved.LedPosition);
        if (data.TryGetProperty(nameof(Settings.TextPosition), out _)) textPosition.Restore(saved.TextPosition);
        if (data.TryGetProperty(nameof(Settings.LedSize), out _)) ledSize.Restore(saved.LedSize);
        var channels = saved.Channels.Select((settings, index) => LedChannel.Restore(settings, _variables, Changed, index + 1)).ToList();
        _loading = true;
        try { base.LoadDocumentData(saved.Base); ChannelCount.Restore(saved.ChannelCount); Orientation.Restore(orientation.Save()); TextPosition.Restore(textPosition.Save()); TextAlignment.Restore(textAlignment.Save()); GroupAlignment.Restore(groupAlignment.Save()); LedReference.Restore(ledRef.Save()); TextReference.Restore(textRef.Save()); LedStretch.Restore(ledStretch.Save()); TextStretch.Restore(textStretch.Save());
 LedPosition.Restore(ledPosition.Save()); LedSize.Restore(ledSize.Save()); Channels.Clear(); foreach (var channel in channels) Channels.Add(channel); }
        finally { _loading = false; }
        Update();
    }
    public override TreeItemNode Copy() { var copy = new LedsViewModel(_variables); copy.LoadDocumentData(SaveDocumentData()); return Copy(copy); }
}

public sealed class LedChannel : ObservableObject
{
    private const int MaximumStates = 16;
    private readonly IVariableHandler _variables;
    private readonly Action _changed;
    private bool _isActive;

    internal LedChannel(IVariableHandler variables, Action changed, int number)
    {
        _variables = variables; _changed = changed; Number = number;
        Name = MeterSource.String(variables, $"LED {number}", changed);
        Color = MeterSource.ColorOrBrush(variables, "Black", changed);
        StateCount = MeterSource.Number(variables, 2, 1, MaximumStates, true, changed);
        State = MeterSource.Number(variables, 0, 0, MaximumStates - 1, true, changed, allowBoolean: true);
        FontFamily = MeterSource.String(variables, "Segoe UI", changed);
        FontSize = MeterSource.Number(variables, 12, 1, 200, false, changed);
        Refresh();
    }
    public int Number { get; }
    public MeterSource Name { get; }
    public MeterSource Color { get; }
    public MeterSource StateCount { get; }
    public MeterSource State { get; }
    public MeterSource FontFamily { get; }
    public MeterSource FontSize { get; }
    public double EffectiveFontSize => FontSize.NumberValue;
    public ObservableCollection<LedState> States { get; } = [];
    public bool IsActive { get => _isActive; internal set => SetProperty(ref _isActive, value); }
    public int EffectiveState => Math.Min((int)State.NumberValue, (int)StateCount.NumberValue - 1);
    public string StateRangeStatus => State.NumberValue >= StateCount.NumberValue ? "State exceeds the configured state count; showing the last state." : "";
    public string LedColor => States[EffectiveState].Color.Effective;
    public object LedPaint => States[EffectiveState].Color.EffectivePaint;
    internal IEnumerable<MeterSource> Sources => new[] { Name, Color, StateCount, State, FontFamily, FontSize }.Concat(States.Select(s => s.Color));
    internal IEnumerable<(MeterSource Source, string Label)> References => new (MeterSource, string)[] { (Name, "name"), (Color, "label color"), (StateCount, "state count"), (State, "state"), (FontFamily, "font"), (FontSize, "font size") }.Concat(States.Select((s, i) => (s.Color, $"state {i} LED color")));

    internal void Refresh()
    {
        Name.Refresh(); Color.Refresh(); StateCount.Refresh(); State.Refresh();
        FontFamily.Refresh(); FontSize.Refresh();
        while (States.Count < (int)StateCount.NumberValue) States.Add(new LedState(_variables, _changed, States.Count));
        for (int i = 0; i < States.Count; i++) { States[i].IsActive = i < (int)StateCount.NumberValue; States[i].Color.Refresh(); }
        OnPropertyChanged(nameof(EffectiveState)); OnPropertyChanged(nameof(StateRangeStatus)); OnPropertyChanged(nameof(LedColor)); OnPropertyChanged(nameof(LedPaint)); OnPropertyChanged(nameof(EffectiveFontSize));
    }
    internal sealed record Settings(MeterSource.Settings Name, MeterSource.Settings Color, MeterSource.Settings StateCount, MeterSource.Settings State, List<MeterSource.Settings> States, MeterSource.Settings? FontFamily = null, MeterSource.Settings? FontSize = null);
    internal Settings Save() => new(Name.Save(), Color.Save(), StateCount.Save(), State.Save(), States.Select(s => s.Color.Save()).ToList(), FontFamily.Save(), FontSize.Save());
    internal static LedChannel Restore(Settings? settings, IVariableHandler variables, Action changed, int number)
    {
        if (settings is null || settings.States is null || settings.States.Count is < 1 or > MaximumStates) throw new InvalidDataException("Invalid LED channel settings.");
        var channel = new LedChannel(variables, changed, number);
        channel.Name.Restore(settings.Name); channel.Color.Restore(settings.Color); channel.StateCount.Restore(settings.StateCount); channel.State.Restore(settings.State);
        if (settings.FontFamily is not null) channel.FontFamily.Restore(settings.FontFamily);
        if (settings.FontSize is not null) channel.FontSize.Restore(settings.FontSize);
        channel.States.Clear();
        for (int i = 0; i < settings.States.Count; i++) { var state = new LedState(variables, changed, i); state.Color.Restore(settings.States[i]); channel.States.Add(state); }
        channel.Refresh(); return channel;
    }
}

public sealed class LedState : ObservableObject
{
    private bool _isActive;
    internal LedState(IVariableHandler variables, Action changed, int number)
    {
        Number = number; Color = MeterSource.ColorOrBrush(variables, number == 0 ? "Gray" : "LimeGreen", changed); Color.Refresh();
    }
    public int Number { get; }
    public MeterSource Color { get; }
    public bool IsActive { get => _isActive; internal set => SetProperty(ref _isActive, value); }
}
