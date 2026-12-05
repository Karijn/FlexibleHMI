using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.Input;
using Controls.UI;
using FlexibleHMI.Interfaces;
using VariabeleManager.Interfaces;

namespace VuMeterControl;

/// <summary>Multi-channel VU meter document settings and live levels.</summary>
public class VuMeterViewModel : BaseControlViewModel
{
    private const int MaximumChannels = 32;
    private static readonly string[] Palette = ["LimeGreen", "Cyan", "Orange", "Magenta", "Yellow", "Red"];
    private readonly IVariableHandler _variables;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private bool _detached = true, _loading;
    private int _version;
    private double _lastUpdate;

    public VuMeterViewModel(IVariableHandler variables) : base(variables ?? throw new ArgumentNullException(nameof(variables)), true)
    {
        _variables = variables;
        Name = "VU Meter"; Title = "VU Meter"; Description = "Multi-channel VU meter with peak indicators";
        Image = TreeItemOption.CreateDiamondImage(Colors.LimeGreen);
        Bindings[nameof(Width)].PropertyName = ""; Bindings[nameof(Height)].PropertyName = "";
        SetSizeDirect(240, 240);
        ChannelCount = MeterSource.Number(variables, 1, 1, MaximumChannels, true, Changed);
        ChannelCount.Refresh();
        Segments = MeterSource.Number(variables, 20, 1, 200, true, Changed);
        Segments.Refresh();
        AddChannelCommand = new RelayCommand(() => ChannelCount.Text = (EffectiveChannelCount + 1).ToString(), () => ChannelCount.PropertyName.Length == 0 && EffectiveChannelCount < MaximumChannels);
        RemoveChannelCommand = new RelayCommand(() => ChannelCount.Text = (EffectiveChannelCount - 1).ToString(), () => ChannelCount.PropertyName.Length == 0 && EffectiveChannelCount > 1);
        _timer = new DispatcherTimer(DispatcherPriority.Render, _dispatcher) { Interval = TimeSpan.FromMilliseconds(20) };
        _timer.Tick += (_, _) => Update();
        EnsureChannels();
        Update();
    }
    public override string Kind => "vu-meter-control";
    public MeterSource ChannelCount { get; }
    public MeterSource Segments { get; }
    public int EffectiveSegments => (int)Segments.NumberValue;
    public int EffectiveChannelCount => (int)ChannelCount.NumberValue;
    public IRelayCommand AddChannelCommand { get; }
    public IRelayCommand RemoveChannelCommand { get; }
    public ObservableCollection<VuMeterChannel> Channels { get; } = [];
    public event EventHandler? DisplayChanged;

    private void EnsureChannels()
    {
        while (Channels.Count < EffectiveChannelCount)
        {
            int index = Channels.Count;
            Channels.Add(new VuMeterChannel(_variables, Changed, index + 1, Palette[index % Palette.Length]));
        }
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
        ChannelCount.Refresh(); Segments.Refresh();
        EnsureChannels();
        AddChannelCommand.NotifyCanExecuteChanged();
        RemoveChannelCommand.NotifyCanExecuteChanged();
        for (int i = 0; i < Channels.Count; i++)
        {
            Channels[i].IsActive = i < EffectiveChannelCount;
            if (i < EffectiveChannelCount) Channels[i].Update(elapsed);
            else { Channels[i].Refresh(); Channels[i].Reset(); }
        }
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
            if (VariabeleBinding.IsAffected(ChannelCount.PropertyName, change.Name) || VariabeleBinding.IsAffected(Segments.PropertyName, change.Name) || Channels.SelectMany(c => c.Sources).Any(s => s.PropertyName.Length > 0 && VariabeleBinding.IsAffected(s.PropertyName, change.Name))) Update();
        }
        if (_dispatcher.CheckAccess()) Apply(); else _dispatcher.BeginInvoke(new Action(Apply));
    }
    public override IEnumerable<VariabeleReference> GetPropertyReferences() => VariabeleReference.WithRoots(
        GetBindingReferences().Concat(VariabeleReference.From((ChannelCount.PropertyName, "Channel count"), (Segments.PropertyName, "LED segments")))
            .Concat(Channels.SelectMany((channel, index) => VariabeleReference.From(channel.References.Select(r => ((string?)r.Source.PropertyName, $"Channel {index + 1} {r.Label}")).ToArray()))),
        name => VariabeleBinding.GetRootName(_variables, name));

    private sealed record Settings(JsonElement Base, MeterSource.Settings ChannelCount, List<VuMeterChannel.Settings> Channels, MeterSource.Settings? Segments = null);
    public override JsonElement SaveDocumentData() => SaveDocumentData(includeInactiveChannels: true);
    protected JsonElement SaveDocumentData(bool includeInactiveChannels) => JsonSerializer.SerializeToElement(new Settings(
        base.SaveDocumentData(), ChannelCount.Save(),
        (includeInactiveChannels ? Channels.AsEnumerable() : Channels.Take(EffectiveChannelCount)).Select(c => c.Save()).ToList(), Segments.Save()));
    public override void LoadDocumentData(JsonElement data)
    {
        Settings saved;
        try { saved = data.Deserialize<Settings>() ?? throw new InvalidDataException("Invalid VU meter settings."); }
        catch (JsonException ex) { throw new InvalidDataException("Invalid VU meter settings.", ex); }
        if (saved.Base.ValueKind != JsonValueKind.Object || saved.Channels is null || saved.Channels.Count is < 1 or > MaximumChannels) throw new InvalidDataException("Invalid VU meter settings.");
        var validation = MeterSource.Number(_variables, 1, 1, MaximumChannels, true, () => { });
        validation.Restore(saved.ChannelCount);
        if (saved.Segments is not null) MeterSource.Number(_variables, 20, 1, 200, true, () => { }).Restore(saved.Segments);
        var channels = saved.Channels.Select((settings, index) => VuMeterChannel.Restore(settings, _variables, Changed, index + 1)).ToList();
        _loading = true;
        try
        {
            base.LoadDocumentData(saved.Base);
            ChannelCount.Restore(saved.ChannelCount);
            if (saved.Segments is not null) Segments.Restore(saved.Segments);
            Channels.Clear(); foreach (var channel in channels) Channels.Add(channel);
        }
        finally { _loading = false; }
        Update();
    }
    public override TreeItemNode Copy()
    {
        var copy = new VuMeterViewModel(_variables);
        copy.LoadDocumentData(SaveDocumentData());
        return Copy(copy);
    }
}

/// <summary>Input, calibration and peak indicator settings for a channel.</summary>
public sealed class VuMeterChannel : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    private const int MaximumGradientStops = 16;
    private readonly IVariableHandler _variables;
    private readonly Action _changed;
    internal VuMeterChannel(IVariableHandler variables, Action changed, int number, string color)
    {
        _variables = variables; _changed = changed;
        Number = number;
        Name = MeterSource.String(variables, $"Channel {number}", changed);
        Color = MeterSource.ColorOrBrush(variables, color, changed);
        Signal = MeterSource.Number(variables, 0, -1e12, 1e12, false, changed);
        Offset = MeterSource.Number(variables, 0, -1e12, 1e12, false, changed);
        Amplitude = MeterSource.Number(variables, 1, 1e-9, 1e12, false, changed);
        ShowPeak = MeterSource.Boolean(variables, true, changed);
        PeakHold = MeterSource.Number(variables, 1, 0, 3600, false, changed);
        PeakFallSpeed = MeterSource.Number(variables, 0.5, 0.001, 1000, false, changed);
        PeakFallSpeedIncrement = MeterSource.Number(variables, 0.1, 0, 1000, false, changed);
        PeakLedSpeedIncrement = MeterSource.Number(variables, 0.1, 0, 1000, false, changed);
        PeakCount = MeterSource.Number(variables, 1, 1, 16, true, changed);
        PeakThickness = MeterSource.Number(variables, 1, 1, 200, true, changed);
        PeakFallRows = MeterSource.Number(variables, 1, 1, 200, true, changed);
        UseGradient = MeterSource.Boolean(variables, false, changed);
        GradientStops = new ReadOnlyObservableCollection<VuMeterGradientStop>(_gradientStops);
        _gradientStops.Add(new VuMeterGradientStop(variables, changed, 0, "LimeGreen"));
        _gradientStops.Add(new VuMeterGradientStop(variables, changed, 0.5, "Yellow"));
        _gradientStops.Add(new VuMeterGradientStop(variables, changed, 1, "Red"));
        AddGradientStopCommand = new RelayCommand(AddGradientStop, () => _gradientStops.Count < MaximumGradientStops);
        RemoveGradientStopCommand = new RelayCommand<VuMeterGradientStop>(RemoveGradientStop, stop => stop is not null && _gradientStops.Count > 2 && _gradientStops.Contains(stop));
        Refresh();
    }
    public int Number { get; }
    public MeterSource Name { get; }
    public MeterSource Color { get; }
    public MeterSource Signal { get; }
    public MeterSource Offset { get; }
    public MeterSource Amplitude { get; }
    public MeterSource ShowPeak { get; }
    public MeterSource PeakHold { get; }
    public MeterSource PeakFallSpeed { get; }
    public MeterSource PeakFallSpeedIncrement { get; }
    public MeterSource PeakLedSpeedIncrement { get; }
    public MeterSource PeakCount { get; }
    public MeterSource PeakThickness { get; }
    public MeterSource PeakFallRows { get; }
    public MeterSource UseGradient { get; }
    private readonly ObservableCollection<VuMeterGradientStop> _gradientStops = [];
    public ReadOnlyObservableCollection<VuMeterGradientStop> GradientStops { get; }
    public IRelayCommand AddGradientStopCommand { get; }
    public IRelayCommand<VuMeterGradientStop> RemoveGradientStopCommand { get; }
    private void AddGradientStop()
    {
        _gradientStops.Add(new VuMeterGradientStop(_variables, _changed, 0.5, "White"));
        GradientStopsChanged();
    }
    private void RemoveGradientStop(VuMeterGradientStop? stop)
    {
        if (stop is null || _gradientStops.Count <= 2 || !_gradientStops.Remove(stop)) return;
        GradientStopsChanged();
    }
    private void GradientStopsChanged()
    {
        AddGradientStopCommand.NotifyCanExecuteChanged();
        RemoveGradientStopCommand.NotifyCanExecuteChanged();
        _changed();
    }
    private bool _isActive;
    public bool IsActive { get => _isActive; internal set => SetProperty(ref _isActive, value); }
    internal IEnumerable<MeterSource> Sources => new[] { Name, Color, Signal, Offset, Amplitude, ShowPeak, PeakHold, PeakFallSpeed, PeakFallSpeedIncrement, PeakLedSpeedIncrement, PeakCount, PeakThickness, PeakFallRows, UseGradient }
        .Concat(GradientStops.SelectMany(stop => new[] { stop.Level, stop.Color }));
    internal IEnumerable<(MeterSource Source, string Label)> References =>
        new (MeterSource Source, string Label)[] { (Name, "name"), (Color, "color"), (Signal, "signal"), (Offset, "offset"), (Amplitude, "amplitude"), (ShowPeak, "peak visibility"), (PeakHold, "peak hold"), (PeakFallSpeed, "peak fall speed"), (PeakFallSpeedIncrement, "peak fall speed increment"), (PeakLedSpeedIncrement, "peak LED speed increment"), (PeakCount, "peak count"), (PeakThickness, "peak thickness"), (PeakFallRows, "peak fall rows"), (UseGradient, "gradient enabled") }
        .Concat(GradientStops.SelectMany((stop, index) => new[] { (stop.Level, $"gradient stop {index + 1} level"), (stop.Color, $"gradient stop {index + 1} color") }));
    public double Level { get; private set; }
    public double Peak { get; private set; }
    public bool PeakVisible => ShowPeak.BooleanValue;
    private sealed class FallingPeak(double position, double hold, int speedSlot)
    {
        public double Position = position;
        public double Anchor = position;
        public double HoldRemaining = hold;
        public int SpeedSlot = speedSlot;
        public double Spread;
    }
    private readonly List<FallingPeak> _additionalPeaks = [];
    private double _holdRemaining, _peakAnchor, _peakSpread;
    private bool _rising;
    internal void Refresh() { foreach (var source in Sources) source.Refresh(); }
    internal void Update(double elapsed)
    {
        Refresh();
        double previousLevel = Level;
        Level = Math.Clamp((Signal.NumberValue + Offset.NumberValue) / Amplitude.NumberValue, 0, 1);
        int extraLimit = (int)PeakCount.NumberValue - 1;
        while (_additionalPeaks.Count > extraLimit) _additionalPeaks.RemoveAt(0);
        if (!PeakVisible)
        {
            Peak = Level; _peakAnchor = Level; _peakSpread = 0; _holdRemaining = 0; _rising = false; _additionalPeaks.Clear();
            return;
        }

        foreach (var marker in _additionalPeaks)
        {
            double fallingTime = Math.Max(0, elapsed - marker.HoldRemaining);
            marker.HoldRemaining = Math.Max(0, marker.HoldRemaining - elapsed);
            double speed = PeakFallSpeed.NumberValue + marker.SpeedSlot * PeakFallSpeedIncrement.NumberValue;
            marker.Position = Math.Max(Level, marker.Position - speed * fallingTime);
            marker.Spread = Math.Min(1, marker.Spread + PeakLedSpeedIncrement.NumberValue * fallingTime);
        }
        _additionalPeaks.RemoveAll(marker => marker.Position <= Level);
        if (Level < previousLevel && _rising && previousLevel > 0 && previousLevel < Peak && extraLimit > 0)
        {
            if (_additionalPeaks.Count == extraLimit) _additionalPeaks.RemoveAt(0);
            int slot = Enumerable.Range(1, 15).First(candidate => _additionalPeaks.All(marker => marker.SpeedSlot != candidate));
            _additionalPeaks.Add(new FallingPeak(previousLevel, PeakHold.NumberValue, slot));
        }
        if (Level > previousLevel) _rising = true;
        else if (Level < previousLevel) _rising = false;

        if (Level >= Peak) { Peak = Level; _peakAnchor = Level; _peakSpread = 0; _holdRemaining = PeakHold.NumberValue; }
        else
        {
            double fallingTime = Math.Max(0, elapsed - _holdRemaining);
            _holdRemaining = Math.Max(0, _holdRemaining - elapsed);
            Peak = Math.Max(Level, Peak - PeakFallSpeed.NumberValue * fallingTime);
            _peakSpread = Math.Min(1, _peakSpread + PeakLedSpeedIncrement.NumberValue * fallingTime);
            if (Peak <= Level) { _peakAnchor = Level; _peakSpread = 0; }
        }
    }
    internal IEnumerable<int> PeakRows(int segments)
    {
        if (!PeakVisible) yield break;
        int Rows(double position, double anchor)
        {
            if (position <= 0) return 0;
            int step = (int)PeakFallRows.NumberValue;
            if (step == 1) return Math.Clamp((int)Math.Ceiling(position * segments - 1e-9), 1, segments);
            int start = Math.Clamp((int)Math.Ceiling(anchor * segments - 1e-9), 1, segments);
            int drops = (int)Math.Floor((anchor - position) * segments / step + 1e-9);
            return Math.Clamp(start - drops * step, 1, segments);
        }
        if (Peak > 0) yield return Rows(Peak, _peakAnchor);
        foreach (var marker in _additionalPeaks) yield return Rows(marker.Position, marker.Anchor);
    }
    internal IEnumerable<int> PeakLedRows(int segments)
    {
        using var rows = PeakRows(segments).GetEnumerator();
        if (!rows.MoveNext()) yield break;
        foreach (int row in Split(rows.Current, _peakSpread)) yield return row;
        foreach (var marker in _additionalPeaks)
        {
            if (!rows.MoveNext()) yield break;
            foreach (int row in Split(rows.Current, marker.Spread)) yield return row;
        }

        IEnumerable<int> Split(int peakRow, double spread)
        {
            int step = (int)PeakFallRows.NumberValue;
            int thickness = Math.Min(segments, (int)PeakThickness.NumberValue);
            for (int index = 0; index < thickness; index++)
            {
                int drop = (int)Math.Floor(index * spread * segments / step + 1e-9) * step;
                int row = peakRow - index - drop;
                if (row <= 0) break;
                yield return row;
            }
        }
    }
    internal void Reset() { Level = 0; Peak = 0; _holdRemaining = 0; _peakAnchor = 0; _peakSpread = 0; _rising = false; _additionalPeaks.Clear(); }
    internal sealed record Settings(MeterSource.Settings Name, MeterSource.Settings Color, MeterSource.Settings Signal, MeterSource.Settings Offset, MeterSource.Settings Amplitude, MeterSource.Settings ShowPeak, MeterSource.Settings PeakHold, MeterSource.Settings PeakFallSpeed, MeterSource.Settings? UseGradient = null, List<VuMeterGradientStop.Settings>? GradientStops = null, MeterSource.Settings? PeakCount = null, MeterSource.Settings? PeakThickness = null, MeterSource.Settings? PeakFallRows = null, MeterSource.Settings? PeakFallSpeedIncrement = null, MeterSource.Settings? PeakLedSpeedIncrement = null);
    internal Settings Save() => new(Name.Save(), Color.Save(), Signal.Save(), Offset.Save(), Amplitude.Save(), ShowPeak.Save(), PeakHold.Save(), PeakFallSpeed.Save(), UseGradient.Save(), GradientStops.Select(stop => stop.Save()).ToList(), PeakCount.Save(), PeakThickness.Save(), PeakFallRows.Save(), PeakFallSpeedIncrement.Save(), PeakLedSpeedIncrement.Save());
    internal static VuMeterChannel Restore(Settings? settings, IVariableHandler variables, Action changed, int number)
    {
        if (settings is null) throw new InvalidDataException("Invalid VU meter channel.");
        var channel = new VuMeterChannel(variables, changed, number, "LimeGreen");
        channel.Name.Restore(settings.Name); channel.Color.Restore(settings.Color); channel.Signal.Restore(settings.Signal);
        channel.Offset.Restore(settings.Offset); channel.Amplitude.Restore(settings.Amplitude); channel.ShowPeak.Restore(settings.ShowPeak);
        channel.PeakHold.Restore(settings.PeakHold); channel.PeakFallSpeed.Restore(settings.PeakFallSpeed);
        channel.PeakFallSpeedIncrement.Restore(settings.PeakFallSpeedIncrement ?? new MeterSource.Settings("0", ""));
        if (settings.PeakLedSpeedIncrement is not null) channel.PeakLedSpeedIncrement.Restore(settings.PeakLedSpeedIncrement);
        if (settings.PeakCount is not null) channel.PeakCount.Restore(settings.PeakCount);
        if (settings.PeakThickness is not null) channel.PeakThickness.Restore(settings.PeakThickness);
        if (settings.PeakFallRows is not null) channel.PeakFallRows.Restore(settings.PeakFallRows);
        if (settings.UseGradient is not null) channel.UseGradient.Restore(settings.UseGradient);
        if (settings.GradientStops is not null)
        {
            if (settings.GradientStops.Count is < 2 or > MaximumGradientStops) throw new InvalidDataException("A VU meter gradient must have 2 to 16 stops.");
            var stops = settings.GradientStops.Select(stop => VuMeterGradientStop.Restore(stop, variables, changed)).ToList();
            channel._gradientStops.Clear(); foreach (var stop in stops) channel._gradientStops.Add(stop);
            channel.AddGradientStopCommand.NotifyCanExecuteChanged(); channel.RemoveGradientStopCommand.NotifyCanExecuteChanged();
        }
        return channel;
    }
}
