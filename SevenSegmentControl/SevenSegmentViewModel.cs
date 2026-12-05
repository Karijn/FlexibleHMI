using System.Collections.ObjectModel;
using System.Globalization;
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

namespace SevenSegmentControl;

public sealed class SevenSegmentViewModel : BaseControlViewModel
{
    internal const int MaximumChannels = 16;
    private readonly IVariableHandler _variables;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private bool _detached = true, _loading;
    private int _version;

    public SevenSegmentViewModel(IVariableHandler variables) : base(variables)
    {
        _variables = variables;
        Name = "7-segment display"; Title = "7-segment display"; Description = "Multi-channel 7-segment display";
        Image = TreeItemOption.CreateDiamondImage(Colors.OrangeRed);
        Bindings[nameof(Width)].PropertyName = ""; Bindings[nameof(Height)].PropertyName = "";
        SetSizeDirect(240, 240);
        ChannelCount = MeterSource.Number(variables, 1, 1, MaximumChannels, true, Changed);
        AddChannelCommand = new RelayCommand(() => ChannelCount.Text = (EffectiveChannelCount + 1).ToString(CultureInfo.InvariantCulture), () => ChannelCount.PropertyName.Length == 0 && EffectiveChannelCount < MaximumChannels);
        RemoveChannelCommand = new RelayCommand(() => ChannelCount.Text = (EffectiveChannelCount - 1).ToString(CultureInfo.InvariantCulture), () => ChannelCount.PropertyName.Length == 0 && EffectiveChannelCount > 1);
        Update();
    }

    public override string Kind => "sevensegment-control";
    public MeterSource ChannelCount { get; }
    public int EffectiveChannelCount => (int)ChannelCount.NumberValue;
    public ObservableCollection<SegmentChannel> Channels { get; } = [];
    public ObservableCollection<SegmentChannel> ActiveChannels { get; } = [];
    public IRelayCommand AddChannelCommand { get; }
    public IRelayCommand RemoveChannelCommand { get; }

    private void Changed() { if (_loading) return; RaiseDocumentDataChanged(); Update(); }
    private void Update()
    {
        ChannelCount.Refresh();
        while (Channels.Count < EffectiveChannelCount) Channels.Add(new SegmentChannel(_variables, Changed, Channels.Count + 1));
        for (int i = 0; i < Channels.Count; i++) { Channels[i].IsActive = i < EffectiveChannelCount; Channels[i].Refresh(); }
        if (!ActiveChannels.SequenceEqual(Channels.Take(EffectiveChannelCount)))
        {
            ActiveChannels.Clear(); foreach (var channel in Channels.Take(EffectiveChannelCount)) ActiveChannels.Add(channel);
        }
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
            if (ChannelCount.PropertyName.Length > 0 && VariabeleBinding.IsAffected(ChannelCount.PropertyName, change.Name) ||
                Channels.SelectMany(c => c.Sources).Any(s => VariabeleBinding.IsAffected(s.PropertyName, change.Name))) Update();
        }
        if (_dispatcher.CheckAccess()) Apply(); else _dispatcher.BeginInvoke(new Action(Apply));
    }

    public override IEnumerable<VariabeleReference> GetPropertyReferences() => VariabeleReference.WithRoots(
        GetBindingReferences().Concat(VariabeleReference.From((ChannelCount.PropertyName, "Channel count")))
            .Concat(Channels.SelectMany((channel, index) => channel.References(index + 1))),
        name => VariabeleBinding.GetRootName(_variables, name));

    private sealed record Settings(JsonElement Base, MeterSource.Settings ChannelCount, List<SegmentChannel.Settings> Channels);
    public override JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(new Settings(base.SaveDocumentData(), ChannelCount.Save(), Channels.Select(c => c.Save()).ToList()));
    public override void LoadDocumentData(JsonElement data)
    {
        Settings saved;
        try { saved = data.Deserialize<Settings>() ?? throw new InvalidDataException("Invalid 7-segment settings."); }
        catch (JsonException ex) { throw new InvalidDataException("Invalid 7-segment settings.", ex); }
        if (saved.Base.ValueKind != JsonValueKind.Object || saved.Channels is null || saved.Channels.Count is < 1 or > MaximumChannels) throw new InvalidDataException("Invalid 7-segment settings.");
        var channels = saved.Channels.Select((settings, index) => SegmentChannel.Restore(settings, _variables, Changed, index + 1)).ToList();
        _loading = true;
        try
        {
            base.LoadDocumentData(saved.Base);
            ChannelCount.Restore(saved.ChannelCount);
            Channels.Clear(); foreach (var channel in channels) Channels.Add(channel);
        }
        finally { _loading = false; }
        Update();
    }
    public override TreeItemNode Copy() { var copy = new SevenSegmentViewModel(_variables); copy.LoadDocumentData(SaveDocumentData()); return Copy(copy); }
}

/// <summary>One displayed value with its own name, digit count, weight, color and slant.</summary>
public sealed class SegmentChannel : ObservableObject
{
    private bool _isActive;
    public static IReadOnlyList<string> WeightChoices { get; } = Array.AsReadOnly(new[] { "ExtraThin", "Thin", "Light", "Regular", "Medium", "SemiBold", "Bold", "ExtraBold" });
    private static readonly double[] WeightRatios = [0.05, 0.08, 0.11, 0.14, 0.17, 0.20, 0.24, 0.28];

    internal SegmentChannel(IVariableHandler variables, Action changed, int number)
    {
        Number = number;
        Name = MeterSource.String(variables, $"Channel {number}", changed);
        Value = MeterSource.Number(variables, 0, -1e12, 1e12, false, changed);
        Digits = MeterSource.Number(variables, 4, 1, 16, true, changed);
        Decimals = MeterSource.Number(variables, 0, 0, 15, true, changed);
        Weight = MeterSource.Choice(variables, "Regular", WeightChoices, changed);
        Color = MeterSource.ColorOrBrush(variables, "Red", changed);
        Italic = MeterSource.Boolean(variables, false, changed);
        Refresh();
    }

    public int Number { get; }
    public MeterSource Name { get; }
    public MeterSource Value { get; }
    public MeterSource Digits { get; }
    public MeterSource Decimals { get; }
    public MeterSource Weight { get; }
    public MeterSource Color { get; }
    public MeterSource Italic { get; }
    public bool IsActive { get => _isActive; internal set => SetProperty(ref _isActive, value); }
    public double EffectiveValue => Value.NumberValue;
    public int EffectiveDigits => (int)Digits.NumberValue;
    public int EffectiveDecimals => (int)Decimals.NumberValue;
    public double Thickness => WeightRatios[Math.Max(0, WeightChoices.ToList().IndexOf(Weight.Effective))];
    public bool IsItalic => Italic.BooleanValue;
    internal IEnumerable<MeterSource> Sources => [Name, Value, Digits, Decimals, Weight, Color, Italic];

    internal void Refresh()
    {
        foreach (var source in Sources) source.Refresh();
        OnPropertyChanged(nameof(EffectiveValue)); OnPropertyChanged(nameof(EffectiveDigits)); OnPropertyChanged(nameof(EffectiveDecimals));
        OnPropertyChanged(nameof(Thickness)); OnPropertyChanged(nameof(IsItalic));
    }

    internal IEnumerable<VariabeleReference> References(int number) => VariabeleReference.From(
        (Name.PropertyName, $"Channel {number} name"), (Value.PropertyName, $"Channel {number} value"), (Digits.PropertyName, $"Channel {number} digits"), (Decimals.PropertyName, $"Channel {number} decimals"),
        (Weight.PropertyName, $"Channel {number} weight"), (Color.PropertyName, $"Channel {number} color"), (Italic.PropertyName, $"Channel {number} italic"));

    internal sealed record Settings(MeterSource.Settings Name, MeterSource.Settings Value, MeterSource.Settings Digits, MeterSource.Settings Decimals, MeterSource.Settings Weight, MeterSource.Settings Color, MeterSource.Settings Italic);
    internal Settings Save() => new(Name.Save(), Value.Save(), Digits.Save(), Decimals.Save(), Weight.Save(), Color.Save(), Italic.Save());
    internal static SegmentChannel Restore(Settings? settings, IVariableHandler variables, Action changed, int number)
    {
        if (settings is null) throw new InvalidDataException("Invalid 7-segment channel settings.");
        var channel = new SegmentChannel(variables, changed, number);
        channel.Name.Restore(settings.Name); channel.Value.Restore(settings.Value); channel.Digits.Restore(settings.Digits); channel.Decimals.Restore(settings.Decimals);
        channel.Weight.Restore(settings.Weight); channel.Color.Restore(settings.Color); channel.Italic.Restore(settings.Italic);
        channel.Refresh(); return channel;
    }
}
