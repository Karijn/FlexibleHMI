using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.Input;
using Controls.UI;
using FlexibleHMI.Interfaces;
using VariabeleManager.Interfaces;

namespace LedBarControl;

/// <summary>Document settings and live levels for a multi-channel LED bar.</summary>
public sealed class LedBarViewModel : BaseControlViewModel
{
    private readonly IVariableHandler _variables;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private bool _detached = true, _loading;
    private int _version;
    private double _lastUpdate;
    private static readonly string[] Palette = ["Lime", "Yellow", "Cyan", "Magenta", "Orange", "Red"];

    public LedBarViewModel(IVariableHandler variables) : base(variables ?? throw new ArgumentNullException(nameof(variables)), true)
    {
        _variables = variables;
        Name = "LED Bar"; Title = "LED Bar"; Description = "Multi-channel LED bar VU meter";
        Image = TreeItemOption.CreateDiamondImage(Colors.LimeGreen);
        Bindings[nameof(Width)].PropertyName = ""; Bindings[nameof(Height)].PropertyName = "";
        SetSizeDirect(240, 240);
        Segments = LedBarSource.Number(variables, 20, 1, 200, true, Changed);
        LitRows = LedBarSource.Number(variables, 0, 0, 200, true, Changed);
        FallDown = LedBarSource.Boolean(variables, false, Changed);
        FallSpeed = LedBarSource.Number(variables, 10, 0.01, 10000, false, Changed);
        PeakRow = LedBarSource.Boolean(variables, false, Changed);
        PeakHold = LedBarSource.Number(variables, 1, 0, 100, false, Changed);
        PeakFallSpeed = LedBarSource.Number(variables, 5, 0.01, 10000, false, Changed);
        foreach (var source in Sources) source.Refresh();
        Channels.CollectionChanged += (_, _) => Changed();
        AddChannelCommand = new RelayCommand(() => AddChannel());
        RemoveChannelCommand = new RelayCommand<LedBarChannel>(channel => { if (channel is not null) Channels.Remove(channel); });
        _timer = new DispatcherTimer(DispatcherPriority.Render, _dispatcher) { Interval = TimeSpan.FromMilliseconds(20) };
        _timer.Tick += (_, _) => Update();
        AddChannel();
    }

    public override string Kind => "led-bar-control";
    public LedBarSource Segments { get; }
    public LedBarSource LitRows { get; }
    public LedBarSource FallDown { get; }
    public LedBarSource FallSpeed { get; }
    public LedBarSource PeakRow { get; }
    public LedBarSource PeakHold { get; }
    public LedBarSource PeakFallSpeed { get; }
    private IEnumerable<LedBarSource> Sources => [Segments, LitRows, FallDown, FallSpeed, PeakRow, PeakHold, PeakFallSpeed];
    public ObservableCollection<LedBarChannel> Channels { get; } = [];
    public ICommand AddChannelCommand { get; }
    public ICommand RemoveChannelCommand { get; }
    public event EventHandler? DisplayChanged;
    public int EffectiveSegments => (int)Segments.NumberValue;
    public int EffectiveLitRows => (int)LitRows.NumberValue;

    public LedBarChannel AddChannel()
    {
        var channel = new LedBarChannel(_variables, Changed, $"Channel {Channels.Count + 1}", Palette[Channels.Count % Palette.Length]);
        Channels.Add(channel);
        return channel;
    }
    private void Changed()
    {
        if (_loading) return;
        RaiseDocumentDataChanged();
        Update();
    }
    private void Update()
    {
        double now = _clock.Elapsed.TotalSeconds;
        double elapsed = _detached ? 0 : Math.Max(0, now - _lastUpdate);
        _lastUpdate = now;
        foreach (var source in Sources) source.Refresh();
        foreach (var channel in Channels) channel.Update(EffectiveSegments, FallDown.BooleanValue, FallSpeed.NumberValue, elapsed, PeakRow.BooleanValue, PeakHold.NumberValue, PeakFallSpeed.NumberValue);
        DisplayChanged?.Invoke(this, EventArgs.Empty);
    }
    public override void OnDocumentItemReattached()
    {
        base.OnDocumentItemReattached();
        if (!_detached) return;
        _detached = false; Interlocked.Increment(ref _version);
        _variables.VariableChanged += OnVariableChanged;
        _lastUpdate = _clock.Elapsed.TotalSeconds; Update(); _timer.Start();
    }
    public override void OnDocumentItemDetached()
    {
        base.OnDocumentItemDetached();
        if (_detached) return;
        _detached = true; Interlocked.Increment(ref _version);
        _variables.VariableChanged -= OnVariableChanged; _timer.Stop();
        foreach (var channel in Channels) channel.Reset();
        DisplayChanged?.Invoke(this, EventArgs.Empty);
    }
    private void OnVariableChanged(object? sender, VariableChanged change)
    {
        int version = Volatile.Read(ref _version);
        void Apply()
        {
            if (_detached || version != Volatile.Read(ref _version)) return;
            if (Sources.Concat(Channels.SelectMany(c => c.Sources)).Any(s => s.PropertyName.Length > 0 && VariabeleBinding.IsAffected(s.PropertyName, change.Name))) Update();
        }
        if (_dispatcher.CheckAccess()) Apply(); else _dispatcher.BeginInvoke(new Action(Apply));
    }
    public override IEnumerable<VariabeleReference> GetPropertyReferences() => VariabeleReference.WithRoots(
        GetBindingReferences().Concat(VariabeleReference.From((Segments.PropertyName, "Segments"), (LitRows.PropertyName, "Lit rows"), (FallDown.PropertyName, "Fall down"), (FallSpeed.PropertyName, "Fall speed"), (PeakRow.PropertyName, "Peak row"), (PeakHold.PropertyName, "Peak hold"), (PeakFallSpeed.PropertyName, "Peak fall speed")))
            .Concat(Channels.SelectMany((channel, index) => VariabeleReference.From(channel.References.Select(r => ((string?)r.Source.PropertyName, $"Channel {index + 1} {r.Label}")).ToArray()))),
        name => VariabeleBinding.GetRootName(_variables, name));

    private sealed record Settings(JsonElement Base, LedBarSource.SourceSettings Segments, LedBarSource.SourceSettings LitRows, LedBarSource.SourceSettings FallDown, LedBarSource.SourceSettings FallSpeed, List<LedBarChannel.Settings> Channels, LedBarSource.SourceSettings? PeakRow = null, LedBarSource.SourceSettings? PeakHold = null, LedBarSource.SourceSettings? PeakFallSpeed = null);
    public override JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(new Settings(base.SaveDocumentData(), Segments.Save(), LitRows.Save(), FallDown.Save(), FallSpeed.Save(), Channels.Select(c => c.Save()).ToList(), PeakRow.Save(), PeakHold.Save(), PeakFallSpeed.Save()));
    public override void LoadDocumentData(JsonElement data)
    {
        Settings saved;
        try { saved = data.Deserialize<Settings>() ?? throw new InvalidDataException("Invalid LED bar settings."); }
        catch (JsonException ex) { throw new InvalidDataException("Invalid LED bar settings.", ex); }
        if (saved.Base.ValueKind != JsonValueKind.Object || saved.Channels is null) throw new InvalidDataException("Invalid LED bar settings.");
        var validation = new LedBarViewModel(_variables);
        validation.Segments.Restore(saved.Segments); validation.LitRows.Restore(saved.LitRows); validation.FallDown.Restore(saved.FallDown); validation.FallSpeed.Restore(saved.FallSpeed);
        if (saved.PeakRow is not null) validation.PeakRow.Restore(saved.PeakRow);
        if (saved.PeakHold is not null) validation.PeakHold.Restore(saved.PeakHold);
        if (saved.PeakFallSpeed is not null) validation.PeakFallSpeed.Restore(saved.PeakFallSpeed);

        var channels = saved.Channels.Select(c => LedBarChannel.Restore(c, _variables, Changed)).ToList();
        _loading = true;
        try
        {
            base.LoadDocumentData(saved.Base);
            Segments.Restore(saved.Segments); LitRows.Restore(saved.LitRows); FallDown.Restore(saved.FallDown); FallSpeed.Restore(saved.FallSpeed);
            if (saved.PeakRow is not null) PeakRow.Restore(saved.PeakRow); else PeakRow.Restore(new LedBarViewModel(_variables).PeakRow.Save());
            if (saved.PeakHold is not null) PeakHold.Restore(saved.PeakHold); else PeakHold.Restore(new LedBarViewModel(_variables).PeakHold.Save());
            if (saved.PeakFallSpeed is not null) PeakFallSpeed.Restore(saved.PeakFallSpeed); else PeakFallSpeed.Restore(new LedBarViewModel(_variables).PeakFallSpeed.Save());
            Channels.Clear(); foreach (var channel in channels) Channels.Add(channel);
        }
        finally { _loading = false; }
        Update();
    }
    public override TreeItemNode Copy()
    {
        var copy = new LedBarViewModel(_variables);
        copy.LoadDocumentData(SaveDocumentData());
        return Copy(copy);
    }
}

/// <summary>One input and display column.</summary>
public sealed class LedBarChannel
{
    internal LedBarChannel(IVariableHandler variables, Action changed, string name, string color)
    {
        Name = LedBarSource.String(variables, name, changed); ShowName = LedBarSource.Boolean(variables, true, changed); Color = LedBarSource.Color(variables, color, changed);
        Signal = LedBarSource.Number(variables, 0, -1e12, 1e12, false, changed);
        Offset = LedBarSource.Number(variables, 0, -1e12, 1e12, false, changed);
        Amplitude = LedBarSource.Number(variables, 1, 1e-9, 1e12, false, changed);
        foreach (var source in Sources) source.Refresh();
    }
    public LedBarSource Name { get; }
    public LedBarSource ShowName { get; }
    public LedBarSource Color { get; }
    public LedBarSource Signal { get; }
    public LedBarSource Offset { get; }
    public LedBarSource Amplitude { get; }
    internal IEnumerable<LedBarSource> Sources => [Name, ShowName, Color, Signal, Offset, Amplitude];
    internal IEnumerable<(LedBarSource Source, string Label)> References => [(Name, "name"), (ShowName, "show name"), (Color, "color"), (Signal, "signal"), (Offset, "offset"), (Amplitude, "amplitude")];
    public double Level { get; private set; }
    public double Peak { get; private set; }
    private double _peakAge;
    internal void Update(int segments, bool fall, double speed, double elapsed, bool peakRow, double hold, double peakSpeed)
    {
        foreach (var source in Sources) source.Refresh();
        double target = Math.Clamp((Signal.NumberValue + Offset.NumberValue) / Amplitude.NumberValue, 0, 1);
        Level = !fall || target >= Level ? target : Math.Max(target, Level - speed * elapsed / segments);
        if (!peakRow || Level >= Peak) { Peak = Level; _peakAge = 0; return; }
        _peakAge += elapsed;
        if (_peakAge > hold) Peak = Math.Max(Level, Peak - peakSpeed * elapsed / segments);
    }
    internal void Reset() { Level = 0; Peak = 0; _peakAge = 0; }
    internal sealed record Settings(LedBarSource.SourceSettings Name, LedBarSource.SourceSettings Color, LedBarSource.SourceSettings Signal, LedBarSource.SourceSettings Offset, LedBarSource.SourceSettings Amplitude, LedBarSource.SourceSettings? ShowName = null);
    internal Settings Save() => new(Name.Save(), Color.Save(), Signal.Save(), Offset.Save(), Amplitude.Save(), ShowName.Save());
    internal static LedBarChannel Restore(Settings? settings, IVariableHandler vars, Action changed)
    {
        if (settings is null) throw new InvalidDataException("Invalid LED bar channel.");
        var channel = new LedBarChannel(vars, changed, "Channel", "Lime");
        channel.Name.Restore(settings.Name); channel.Color.Restore(settings.Color); channel.Signal.Restore(settings.Signal); channel.Offset.Restore(settings.Offset); channel.Amplitude.Restore(settings.Amplitude);
        if (settings.ShowName is not null) channel.ShowName.Restore(settings.ShowName);
        return channel;
    }
}
