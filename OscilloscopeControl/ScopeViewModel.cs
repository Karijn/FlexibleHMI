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

namespace OscilloscopeControl;

/// <summary>Document settings, channels and sampling for an oscilloscope.</summary>
public sealed class ScopeViewModel : BaseControlViewModel
{
    private const double DefaultSize = 240;
    private readonly IVariableHandler _variables;
    private readonly IApplicationLog? _applicationLog;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private bool _detached = true, _suppressChanges;
    private int _version;
    private double _speed = 0.1, _speedValue = 0.1, _time;
    private int _horizontalDivisions = 10, _verticalDivisions = 10;
    private string _speedProperty = "", _horizontalDivisionsProperty = "", _verticalDivisionsProperty = "";
    private string _speedInputStatus = "", _horizontalInputStatus = "", _verticalInputStatus = "";

    public ScopeViewModel(IVariableHandler variables, IApplicationLog? applicationLog = null) : base(variables ?? throw new ArgumentNullException(nameof(variables)), true)
    {
        _variables = variables;
        _applicationLog = applicationLog;
        Name = "Scope";
        Title = "Scope";
        Description = "Multi-channel oscilloscope";
        Image = TreeItemOption.CreateDiamondImage(Colors.LimeGreen);
        // Square by default; Width and Height stay independently editable for other aspect ratios.
        Bindings[nameof(Width)].PropertyName = "";
        Bindings[nameof(Height)].PropertyName = "";
        SetSizeDirect(DefaultSize, DefaultSize);
        _timer = new DispatcherTimer(DispatcherPriority.Render, _dispatcher) { Interval = TimeSpan.FromMilliseconds(20) };
        _timer.Tick += (_, _) => Tick();
        Channels.CollectionChanged += (_, _) => { SyncTraces(); NotifyChanged(); };
        AddChannelCommand = new RelayCommand(() => AddChannel());
        RemoveChannelCommand = new RelayCommand<ScopeChannelViewModel>(channel => { if (channel is not null) Channels.Remove(channel); });
    }

    public override string Kind => "scope";
    public ObservableCollection<ScopeChannelViewModel> Channels { get; } = [];
    public ObservableCollection<ScopeTrace> Traces { get; } = [];
    public ICommand AddChannelCommand { get; }
    public ICommand RemoveChannelCommand { get; }

    /// <summary>Time base in seconds per horizontal division.</summary>
    public double Speed
    {
        get => _speed;
        set
        {
            if (!double.IsFinite(value) || value <= 0) throw new ArgumentOutOfRangeException(nameof(value), "Speed must be finite and greater than zero.");
            if (SetProperty(ref _speed, value)) { OnPropertyChanged(nameof(SpeedText)); UpdateSpeed(); NotifyChanged(); }
        }
    }
    public string SpeedProperty
    {
        get => _speedProperty;
        set { if (SetProperty(ref _speedProperty, value?.Trim() ?? "")) { UpdateSpeed(); NotifyChanged(); } }
    }
    /// <summary>The speed in effect, from the bound property when available.</summary>
    public double EffectiveSpeed { get => _speedValue; private set => SetProperty(ref _speedValue, value); }
    public int HorizontalDivisions
    {
        get => _horizontalDivisions;
        set
        {
            if (value is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(value), "Use 1 to 100 horizontal grid divisions.");
            if (SetProperty(ref _horizontalDivisions, value)) { OnPropertyChanged(nameof(HorizontalText)); NotifyGrid(); NotifyChanged(); }
        }
    }
    public int VerticalDivisions
    {
        get => _verticalDivisions;
        set
        {
            if (value is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(value), "Use 1 to 100 vertical grid divisions.");
            if (SetProperty(ref _verticalDivisions, value)) { OnPropertyChanged(nameof(VerticalText)); NotifyGrid(); NotifyChanged(); }
        }
    }
    public string HorizontalDivisionsProperty { get => _horizontalDivisionsProperty; set { if (SetProperty(ref _horizontalDivisionsProperty, value?.Trim() ?? "")) { NotifyGrid(); NotifyChanged(); } } }
    public string VerticalDivisionsProperty { get => _verticalDivisionsProperty; set { if (SetProperty(ref _verticalDivisionsProperty, value?.Trim() ?? "")) { NotifyGrid(); NotifyChanged(); } } }
    public int EffectiveHorizontalDivisions => ResolveGrid(HorizontalDivisionsProperty, HorizontalDivisions);
    public int EffectiveVerticalDivisions => ResolveGrid(VerticalDivisionsProperty, VerticalDivisions);
    public string HorizontalStatus => GridStatus(HorizontalDivisionsProperty, _horizontalInputStatus);
    public string VerticalStatus => GridStatus(VerticalDivisionsProperty, _verticalInputStatus);
    public string SpeedStatus => SpeedProperty.Length == 0 ? _speedInputStatus : TryNumber(SpeedProperty) is { } n && double.IsFinite(n) && n > 0 ? "" : "Speed property is unavailable or invalid; using the direct value.";
    public string SpeedText { get => ScopeSelectorText.Format(Speed); set { _speedInputStatus = ScopeSelectorText.TryDouble(value, n => n > 0, out var n) ? "" : "Enter a finite speed greater than zero."; if (_speedInputStatus.Length == 0) Speed = n; OnPropertyChanged(nameof(SpeedStatus)); } }
    public string HorizontalText { get => HorizontalDivisions.ToString(System.Globalization.CultureInfo.CurrentCulture); set { _horizontalInputStatus = ScopeSelectorText.TryInteger(value, 1, 100, out var n) ? "" : "Enter an integer from 1 to 100."; if (_horizontalInputStatus.Length == 0) HorizontalDivisions = n; OnPropertyChanged(nameof(HorizontalStatus)); } }
    public string VerticalText { get => VerticalDivisions.ToString(System.Globalization.CultureInfo.CurrentCulture); set { _verticalInputStatus = ScopeSelectorText.TryInteger(value, 1, 100, out var n) ? "" : "Enter an integer from 1 to 100."; if (_verticalInputStatus.Length == 0) VerticalDivisions = n; OnPropertyChanged(nameof(VerticalStatus)); } }

    /// <summary>Seconds on the scope clock at the right edge of the display.</summary>
    public double Time { get => _time; private set => SetProperty(ref _time, value); }

    public IEnumerable<string> NumericPropertyNames => VariabeleBinding.GetNames<double>(_variables).Concat(VariabeleBinding.GetNames<int>(_variables)).Distinct(StringComparer.Ordinal).OrderBy(name => name, StringComparer.Ordinal);
    public IEnumerable<string> StringPropertyNames => VariabeleBinding.GetNames<string>(_variables).OrderBy(name => name, StringComparer.Ordinal);
    public IEnumerable<string> ColorPropertyNames => VariabeleBinding.GetNames<System.Drawing.Color>(_variables).OrderBy(name => name, StringComparer.Ordinal);

    public ScopeChannelViewModel AddChannel()
    {
        var channel = CreateChannel();
        channel.Name = $"Channel {Channels.Count + 1}";
        channel.Color = Palette[Channels.Count % Palette.Length];
        Channels.Add(channel);
        return channel;
    }

    private static readonly Color[] Palette = [Colors.Lime, Colors.Yellow, Colors.Cyan, Colors.Magenta, Colors.Orange, Colors.Red];

    private ScopeChannelViewModel CreateChannel() => new(_variables, NotifyChanged);

    private void SyncTraces()
    {
        Traces.Clear();
        foreach (var channel in Channels) Traces.Add(channel.Trace);
    }

    private void NotifyChanged()
    {
        if (!_suppressChanges) RaiseDocumentDataChanged();
    }

    private void UpdateSpeed()
    {
        EffectiveSpeed = SpeedProperty.Length > 0 && TryNumber(SpeedProperty) is { } number && double.IsFinite(number) && number > 0 ? number : Speed;
        OnPropertyChanged(nameof(SpeedStatus));
    }

    private int ResolveGrid(string property, int direct) => TryNumber(property) is { } n && double.IsFinite(n) && n is >= 1 and <= 100 && Math.Truncate(n) == n ? (int)n : direct;
    private string GridStatus(string property, string directStatus) => property.Length == 0 ? directStatus : TryNumber(property) is { } n && double.IsFinite(n) && n is >= 1 and <= 100 && Math.Truncate(n) == n ? "" : "Grid property must be an integer from 1 to 100; using the direct value.";
    private void NotifyGrid()
    {
        OnPropertyChanged(nameof(EffectiveHorizontalDivisions)); OnPropertyChanged(nameof(EffectiveVerticalDivisions));
        OnPropertyChanged(nameof(HorizontalStatus)); OnPropertyChanged(nameof(VerticalStatus));
    }

    private double? TryNumber(string property)
    {
        if (VariabeleBinding.TryGet<double>(_variables, property, out var number)) return number;
        if (VariabeleBinding.TryGet<int>(_variables, property, out var integer)) return integer;
        return null;
    }

    private void Tick()
    {
        double now = _clock.Elapsed.TotalSeconds;
        double keepFrom = now - EffectiveSpeed * EffectiveHorizontalDivisions * 1.1;
        foreach (var channel in Channels)
        {
            channel.Refresh();
            if (channel.TryReadSignal(out var value)) channel.Trace.Add(now, value);
            channel.Trace.TrimBefore(keepFrom);
        }
        Time = now;
    }

    public override IEnumerable<VariabeleReference> GetPropertyReferences() => VariabeleReference.WithRoots(
        GetBindingReferences()
            .Concat(VariabeleReference.From((SpeedProperty, "Speed"), (HorizontalDivisionsProperty, "Horizontal divisions"), (VerticalDivisionsProperty, "Vertical divisions")))
            .Concat(Channels.SelectMany((channel, index) => VariabeleReference.From(channel.References.Select(r => ((string?)r.Name, $"Channel {index + 1} {r.Setting}")).ToArray()))),
        name => VariabeleBinding.GetRootName(_variables, name));

    public override void OnDocumentItemReattached()
    {
        base.OnDocumentItemReattached();
        if (!_detached) return;
        _detached = false;
        Interlocked.Increment(ref _version);
        _variables.VariableChanged += OnVariableChanged;
        UpdateSpeed();
        NotifyGrid();
        NotifyNames();
        _timer.Start();
        _applicationLog?.Write(ApplicationLogLevel.Information, Name, "Scope attached; sampling started.");
    }

    public override void OnDocumentItemDetached()
    {
        base.OnDocumentItemDetached();
        if (_detached) return;
        _detached = true;
        Interlocked.Increment(ref _version);
        _variables.VariableChanged -= OnVariableChanged;
        _timer.Stop();
        _applicationLog?.Write(ApplicationLogLevel.Information, Name, "Scope detached; sampling stopped.");
    }

    private void NotifyNames()
    {
        OnPropertyChanged(nameof(NumericPropertyNames));
        OnPropertyChanged(nameof(StringPropertyNames));
        OnPropertyChanged(nameof(ColorPropertyNames));
    }

    private void OnVariableChanged(object? sender, VariableChanged change)
    {
        int version = Volatile.Read(ref _version);
        void Apply()
        {
            if (_detached || version != Volatile.Read(ref _version)) return;
            if (change.OldValue is null || change.NewValue is null || change.OldValue.GetType() != change.NewValue.GetType() || change.NewValue is StructValue || change.OldValue is StructValue)
                NotifyNames();
            if (SpeedProperty.Length > 0 && VariabeleBinding.IsAffected(SpeedProperty, change.Name)) UpdateSpeed();
            if ((HorizontalDivisionsProperty.Length > 0 && VariabeleBinding.IsAffected(HorizontalDivisionsProperty, change.Name)) || (VerticalDivisionsProperty.Length > 0 && VariabeleBinding.IsAffected(VerticalDivisionsProperty, change.Name))) NotifyGrid();
        }
        if (_dispatcher.CheckAccess()) Apply(); else _dispatcher.BeginInvoke(new Action(Apply));
    }

    private sealed record ChannelSettings(string Name, string NameProperty, string Color, string ColorProperty, double Offset, string OffsetProperty, double Amplitude, string AmplitudeProperty, string SignalProperty, double? DirectSignal = null);
    private sealed record Settings(JsonElement Base, double Speed, string SpeedProperty, int HorizontalDivisions, int VerticalDivisions, List<ChannelSettings> Channels, string HorizontalDivisionsProperty = "", string VerticalDivisionsProperty = "");

    public override JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(new Settings(base.SaveDocumentData(), Speed, SpeedProperty, HorizontalDivisions, VerticalDivisions,
        [.. Channels.Select(c => new ChannelSettings(c.Name, c.NameProperty, c.Color.ToString(), c.ColorProperty, c.Offset, c.OffsetProperty, c.Amplitude, c.AmplitudeProperty, c.SignalProperty, c.DirectSignal))], HorizontalDivisionsProperty, VerticalDivisionsProperty));

    public override void LoadDocumentData(JsonElement data)
    {
        var saved = data.Deserialize<Settings>() ?? throw new InvalidDataException("Invalid scope settings.");
        if (saved.Base.ValueKind != JsonValueKind.Object || !double.IsFinite(saved.Speed) || saved.Speed <= 0 || saved.SpeedProperty is null ||
            saved.HorizontalDivisions is < 1 or > 100 || saved.VerticalDivisions is < 1 or > 100 || saved.Channels is null || saved.HorizontalDivisionsProperty is null || saved.VerticalDivisionsProperty is null)
            throw new InvalidDataException("Invalid scope settings.");
        var channels = new List<ScopeChannelViewModel>();
        foreach (var item in saved.Channels)
        {
            if (item is null || item.Name is null || item.NameProperty is null || item.ColorProperty is null || item.OffsetProperty is null || item.AmplitudeProperty is null || item.SignalProperty is null ||
                !double.IsFinite(item.Offset) || !double.IsFinite(item.Amplitude) || item.Amplitude <= 0 || (item.DirectSignal.HasValue && !double.IsFinite(item.DirectSignal.Value)) || string.IsNullOrWhiteSpace(item.Color))
                throw new InvalidDataException("Invalid scope channel settings.");
            Color color;
            try { color = (Color)ColorConverter.ConvertFromString(item.Color); }
            catch (Exception ex) when (ex is ArgumentException or FormatException or NotSupportedException) { throw new InvalidDataException("Invalid scope channel color.", ex); }
            channels.Add(new ScopeChannelViewModel(_variables, NotifyChanged)
            {
                Name = item.Name, NameProperty = item.NameProperty, Color = color, ColorProperty = item.ColorProperty, Offset = item.Offset,
                OffsetProperty = item.OffsetProperty, Amplitude = item.Amplitude, AmplitudeProperty = item.AmplitudeProperty, SignalProperty = item.SignalProperty, DirectSignal = item.DirectSignal
            });
        }
        _suppressChanges = true;
        try
        {
            base.LoadDocumentData(saved.Base);
            _speed = saved.Speed; _speedProperty = saved.SpeedProperty.Trim();
            _horizontalDivisions = saved.HorizontalDivisions; _verticalDivisions = saved.VerticalDivisions;
            _horizontalDivisionsProperty = saved.HorizontalDivisionsProperty.Trim(); _verticalDivisionsProperty = saved.VerticalDivisionsProperty.Trim();
            _speedInputStatus = _horizontalInputStatus = _verticalInputStatus = "";
            Channels.Clear();
            foreach (var channel in channels) Channels.Add(channel);
        }
        finally { _suppressChanges = false; }
        OnPropertyChanged(nameof(Speed)); OnPropertyChanged(nameof(SpeedProperty));
        OnPropertyChanged(nameof(HorizontalDivisions)); OnPropertyChanged(nameof(VerticalDivisions));
        OnPropertyChanged(nameof(SpeedText)); OnPropertyChanged(nameof(HorizontalText)); OnPropertyChanged(nameof(VerticalText));
        OnPropertyChanged(nameof(HorizontalDivisionsProperty)); OnPropertyChanged(nameof(VerticalDivisionsProperty));
        UpdateSpeed(); NotifyGrid();
    }

    public override TreeItemNode Copy()
    {
        var copy = new ScopeViewModel(_variables, _applicationLog);
        copy.LoadDocumentData(SaveDocumentData());
        return Copy(copy);
    }
}
