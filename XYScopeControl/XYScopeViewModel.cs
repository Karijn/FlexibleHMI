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

/// <summary>Document settings and live acquisition for an XY oscilloscope.</summary>
public sealed class XYScopeViewModel : BaseControlViewModel
{
    private readonly IVariableHandler _variables;
    private readonly IApplicationLog? _applicationLog;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly DispatcherTimer _timer;
    private bool _detached = true, _loading;
    private int _version, _horizontalLines = 9, _verticalLines = 9;
    private string _horizontalLinesProperty = "", _verticalLinesProperty = "", _gridStatus = "";
    private static readonly Color[] Palette = [Colors.Lime, Colors.Yellow, Colors.Cyan, Colors.Magenta, Colors.Orange, Colors.Red];

    public XYScopeViewModel(IVariableHandler variables, IApplicationLog? applicationLog = null) : base(variables ?? throw new ArgumentNullException(nameof(variables)), true)
    {
        _variables = variables;
        _applicationLog = applicationLog;
        HorizontalLinesEditor = new(this, nameof(HorizontalLines), () => HorizontalLines, value => HorizontalLines = (int)value, () => HorizontalLinesProperty, 0, 100, true);
        VerticalLinesEditor = new(this, nameof(VerticalLines), () => VerticalLines, value => VerticalLines = (int)value, () => VerticalLinesProperty, 0, 100, true);
        Name = "XY Oscilloscope"; Title = "XY Oscilloscope"; Description = "Multi-channel XY oscilloscope";
        Image = TreeItemOption.CreateDiamondImage(Colors.Cyan);
        _timer = new DispatcherTimer(DispatcherPriority.Render, _dispatcher) { Interval = TimeSpan.FromMilliseconds(20) };
        _timer.Tick += (_, _) => Refresh(true);
        Channels.CollectionChanged += (_, _) => Changed();
        AddChannelCommand = new RelayCommand(() => AddChannel());
        RemoveChannelCommand = new RelayCommand<XYScopeChannel>(channel => { if (channel is not null) Channels.Remove(channel); });
    }

    public override string Kind => "xy-scope";
    public ObservableCollection<XYScopeChannel> Channels { get; } = [];
    public ICommand AddChannelCommand { get; }
    public ICommand RemoveChannelCommand { get; }
    public event EventHandler? PlotChanged;
    public double Time => _clock.Elapsed.TotalSeconds;
    public int HorizontalLines { get => _horizontalLines; set => SetLines(ref _horizontalLines, value, nameof(HorizontalLines)); }
    public int VerticalLines { get => _verticalLines; set => SetLines(ref _verticalLines, value, nameof(VerticalLines)); }
    public XYScopeNumberEditor HorizontalLinesEditor { get; }
    public XYScopeNumberEditor VerticalLinesEditor { get; }
    public string HorizontalLinesProperty { get => _horizontalLinesProperty; set { if (SetProperty(ref _horizontalLinesProperty, value?.Trim() ?? "")) Changed(); } }
    public string VerticalLinesProperty { get => _verticalLinesProperty; set { if (SetProperty(ref _verticalLinesProperty, value?.Trim() ?? "")) Changed(); } }
    public int EffectiveHorizontalLines { get; private set; } = 9;
    public int EffectiveVerticalLines { get; private set; } = 9;
    public string GridStatus { get => _gridStatus; private set => SetProperty(ref _gridStatus, value); }
    public IEnumerable<string> NumericPropertyNames => VariabeleBinding.GetNames<double>(_variables).Concat(VariabeleBinding.GetNames<int>(_variables)).Distinct(StringComparer.Ordinal).OrderBy(n => n, StringComparer.Ordinal);
    public IEnumerable<string> StringPropertyNames => VariabeleBinding.GetNames<string>(_variables).OrderBy(n => n, StringComparer.Ordinal);
    public IEnumerable<string> ColorPropertyNames => VariabeleBinding.GetNames<System.Drawing.Color>(_variables).OrderBy(n => n, StringComparer.Ordinal);

    private void SetLines(ref int field, int value, string name)
    {
        if (value is < 0 or > 100) throw new ArgumentOutOfRangeException(name, "Grid line count must be between 0 and 100.");
        if (SetProperty(ref field, value, name)) Changed();
    }
    public XYScopeChannel AddChannel()
    {
        var channel = new XYScopeChannel(_variables, Changed) { Name = $"Channel {Channels.Count + 1}", Color = Palette[Channels.Count % Palette.Length] };
        Channels.Add(channel);
        return channel;
    }
    private void Changed()
    {
        if (_loading) return;
        RaiseDocumentDataChanged();
        Refresh(false);
    }
    private void Refresh(bool sample)
    {
        var errors = new List<string>();
        EffectiveHorizontalLines = ResolveLines(HorizontalLinesProperty, HorizontalLines, "Horizontal grid lines", errors);
        EffectiveVerticalLines = ResolveLines(VerticalLinesProperty, VerticalLines, "Vertical grid lines", errors);
        GridStatus = string.Join(" ", errors);
        double time = Time;
        foreach (var channel in Channels) channel.Update(time, sample);
        PlotChanged?.Invoke(this, EventArgs.Empty);
    }
    private int ResolveLines(string property, int direct, string label, List<string> errors)
    {
        if (property.Length == 0) return direct;
        double value;
        if (VariabeleBinding.TryGet<int>(_variables, property, out var integer)) value = integer;
        else if (VariabeleBinding.TryGet<double>(_variables, property, out var number)) value = number;
        else { errors.Add($"{label}: property '{property}' is unavailable or not numeric."); return direct; }
        if (!double.IsFinite(value) || value < 0 || value > 100 || value != Math.Truncate(value))
        { errors.Add($"{label}: property '{property}' must be an integer between 0 and 100."); return direct; }
        return (int)value;
    }

    public override IEnumerable<VariabeleReference> GetPropertyReferences() => VariabeleReference.WithRoots(
        GetBindingReferences().Concat(VariabeleReference.From((HorizontalLinesProperty, "Horizontal grid lines"), (VerticalLinesProperty, "Vertical grid lines"))).Concat(Channels.SelectMany((c, i) => VariabeleReference.From(c.References.Select(r => ((string?)r.Name, $"Channel {i + 1} {r.Label}")).ToArray()))),
        name => VariabeleBinding.GetRootName(_variables, name));

    public override void OnDocumentItemReattached()
    {
        base.OnDocumentItemReattached();
        if (!_detached) return;
        _detached = false;
        Interlocked.Increment(ref _version);
        _variables.VariableChanged += OnVariableChanged;
        NotifyNames(); Refresh(false); _timer.Start();
        _applicationLog?.Write(ApplicationLogLevel.Information, Name, "XY scope attached; sampling started.");
    }
    public override void OnDocumentItemDetached()
    {
        base.OnDocumentItemDetached();
        if (_detached) return;
        _detached = true;
        Interlocked.Increment(ref _version);
        _variables.VariableChanged -= OnVariableChanged;
        _timer.Stop();
        foreach (var channel in Channels) channel.ResetHistory();
        PlotChanged?.Invoke(this, EventArgs.Empty);
        _applicationLog?.Write(ApplicationLogLevel.Information, Name, "XY scope detached; sampling stopped.");
    }
    private void NotifyNames()
    {
        OnPropertyChanged(nameof(NumericPropertyNames)); OnPropertyChanged(nameof(StringPropertyNames)); OnPropertyChanged(nameof(ColorPropertyNames));
    }
    private void OnVariableChanged(object? sender, VariableChanged change)
    {
        int version = Volatile.Read(ref _version);
        void Apply()
        {
            if (_detached || version != Volatile.Read(ref _version)) return;
            if (change.OldValue is null || change.NewValue is null || change.OldValue.GetType() != change.NewValue.GetType() || change.NewValue is StructValue || change.OldValue is StructValue) NotifyNames();
            if ((HorizontalLinesProperty.Length > 0 && VariabeleBinding.IsAffected(HorizontalLinesProperty, change.Name)) ||
                (VerticalLinesProperty.Length > 0 && VariabeleBinding.IsAffected(VerticalLinesProperty, change.Name)) ||
                Channels.Any(c => c.References.Any(r => r.Name.Length > 0 && VariabeleBinding.IsAffected(r.Name, change.Name)))) Refresh(false);
        }
        if (_dispatcher.CheckAccess()) Apply(); else _dispatcher.BeginInvoke(new Action(Apply));
    }

    private sealed record Settings(JsonElement Base, int HorizontalLines, int VerticalLines, List<XYScopeChannel.Settings> Channels, string? HorizontalLinesProperty = "", string? VerticalLinesProperty = "");
    public override JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(new Settings(base.SaveDocumentData(), HorizontalLines, VerticalLines, Channels.Select(c => c.Save()).ToList(), HorizontalLinesProperty, VerticalLinesProperty));
    public override void LoadDocumentData(JsonElement data)
    {
        Settings saved;
        try { saved = data.Deserialize<Settings>() ?? throw new InvalidDataException("Invalid XY scope settings."); }
        catch (JsonException ex) { throw new InvalidDataException("Invalid XY scope settings.", ex); }
        if (saved.Base.ValueKind != JsonValueKind.Object || saved.HorizontalLines is < 0 or > 100 || saved.VerticalLines is < 0 or > 100 || saved.Channels is null || saved.HorizontalLinesProperty is null || saved.VerticalLinesProperty is null)
            throw new InvalidDataException("Invalid XY scope settings.");
        _loading = true;
        try
        {
            var channels = saved.Channels.Select(c => XYScopeChannel.Restore(c, _variables, Changed)).ToList();
            base.LoadDocumentData(saved.Base);
            _horizontalLines = saved.HorizontalLines; _verticalLines = saved.VerticalLines;
            HorizontalLinesProperty = saved.HorizontalLinesProperty; VerticalLinesProperty = saved.VerticalLinesProperty;
            Channels.Clear(); foreach (var channel in channels) Channels.Add(channel);
        }
        finally { _loading = false; }
        OnPropertyChanged(nameof(HorizontalLines)); OnPropertyChanged(nameof(VerticalLines));
        Refresh(false);
    }
    public override TreeItemNode Copy()
    {
        var copy = new XYScopeViewModel(_variables, _applicationLog);
        copy.LoadDocumentData(SaveDocumentData());
        return Copy(copy);
    }
}
