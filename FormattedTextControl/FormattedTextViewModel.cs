using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Controls.UI;
using FlexibleHMI.Interfaces;
using VariabeleManager.Interfaces;
using VuMeterControl;

namespace FormattedTextControl;

public sealed class FormattedTextViewModel : BaseControlViewModel
{
    internal const int MaximumChannels = 16;
    private readonly IVariableHandler _variables;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private bool _detached = true, _loading;
    private int _version;

    public FormattedTextViewModel(IVariableHandler variables) : base(variables)
    {
        _variables = variables;
        Name = "Formatted text"; Title = "Formatted text"; Description = "Multi-channel text with formatted variables";
        Image = TreeItemOption.CreateDiamondImage(Colors.MediumSeaGreen);
        Bindings[nameof(Width)].PropertyName = ""; Bindings[nameof(Height)].PropertyName = "";
        SetSizeDirect(240, 240);
        ChannelCount = MeterSource.Number(variables, 1, 1, MaximumChannels, true, Changed);
        AddChannelCommand = new RelayCommand(() => ChannelCount.Text = (EffectiveChannelCount + 1).ToString(CultureInfo.InvariantCulture), () => ChannelCount.PropertyName.Length == 0 && EffectiveChannelCount < MaximumChannels);
        RemoveChannelCommand = new RelayCommand(() => ChannelCount.Text = (EffectiveChannelCount - 1).ToString(CultureInfo.InvariantCulture), () => ChannelCount.PropertyName.Length == 0 && EffectiveChannelCount > 1);
        Update();
    }

    public override string Kind => "formattedtext-control";
    public MeterSource ChannelCount { get; }
    public int EffectiveChannelCount => (int)ChannelCount.NumberValue;
    public ObservableCollection<TextChannel> Channels { get; } = [];
    public ObservableCollection<TextChannel> ActiveChannels { get; } = [];
    public IRelayCommand AddChannelCommand { get; }
    public IRelayCommand RemoveChannelCommand { get; }

    private void Changed() { if (_loading) return; RaiseDocumentDataChanged(); Update(); }
    private void Update()
    {
        ChannelCount.Refresh();
        while (Channels.Count < EffectiveChannelCount) Channels.Add(new TextChannel(_variables, Changed, Channels.Count + 1));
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
                Channels.Any(c => c.Sources.Concat(c.TemplateSources).Any(s => s.Length > 0 && VariabeleBinding.IsAffected(s, change.Name)))) Update();
        }
        if (_dispatcher.CheckAccess()) Apply(); else _dispatcher.BeginInvoke(new Action(Apply));
    }

    public override IEnumerable<VariabeleReference> GetPropertyReferences() => VariabeleReference.WithRoots(
        GetBindingReferences().Concat(VariabeleReference.From((ChannelCount.PropertyName, "Channel count")))
            .Concat(Channels.SelectMany((channel, index) => channel.References(index + 1))),
        name => VariabeleBinding.GetRootName(_variables, name));

    private sealed record Settings(JsonElement Base, MeterSource.Settings ChannelCount, List<TextChannel.Settings> Channels);
    public override JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(new Settings(base.SaveDocumentData(), ChannelCount.Save(), Channels.Select(c => c.Save()).ToList()));
    public override void LoadDocumentData(JsonElement data)
    {
        Settings saved;
        try { saved = data.Deserialize<Settings>() ?? throw new InvalidDataException("Invalid formatted text settings."); }
        catch (JsonException ex) { throw new InvalidDataException("Invalid formatted text settings.", ex); }
        if (saved.Base.ValueKind != JsonValueKind.Object || saved.Channels is null || saved.Channels.Count is < 1 or > MaximumChannels) throw new InvalidDataException("Invalid formatted text settings.");
        var channels = saved.Channels.Select((settings, index) => TextChannel.Restore(settings, _variables, Changed, index + 1)).ToList();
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
    public override TreeItemNode Copy() { var copy = new FormattedTextViewModel(_variables); copy.LoadDocumentData(SaveDocumentData()); return Copy(copy); }
}

/// <summary>One text line or block with its own name, text, font, size, weight, color and slant.</summary>
public sealed class TextChannel : ObservableObject
{
    private readonly IVariableHandler _variables;
    private bool _isActive;
    private string _displayText = "", _textStatus = "";
    private IReadOnlyList<string> _templateNames = [];
    public static IReadOnlyList<string> WeightChoices { get; } = Array.AsReadOnly(new[] { "ExtraThin", "Thin", "Light", "Regular", "Medium", "SemiBold", "Bold", "ExtraBold" });
    private static readonly FontWeight[] Weights = [FontWeights.Thin, FontWeights.ExtraLight, FontWeights.Light, FontWeights.Normal, FontWeights.Medium, FontWeights.SemiBold, FontWeights.Bold, FontWeights.ExtraBold];

    internal TextChannel(IVariableHandler variables, Action changed, int number)
    {
        _variables = variables; Number = number;
        Name = MeterSource.String(variables, $"Text {number}", changed);
        Text = MeterSource.String(variables, "Value: {Name:F1}", changed);
        Font = MeterSource.String(variables, "Segoe UI", changed);
        FontSize = MeterSource.Number(variables, 16, 1, 200, false, changed);
        Weight = MeterSource.Choice(variables, "Regular", WeightChoices, changed);
        Color = MeterSource.ColorOrBrush(variables, "Black", changed);
        Italic = MeterSource.Boolean(variables, false, changed);
        WordWrap = MeterSource.Boolean(variables, true, changed);
        Refresh();
    }

    public int Number { get; }
    public MeterSource Name { get; }
    public MeterSource Text { get; }
    public MeterSource Font { get; }
    public MeterSource FontSize { get; }
    public MeterSource Weight { get; }
    public MeterSource Color { get; }
    public MeterSource Italic { get; }
    public MeterSource WordWrap { get; }
    public bool IsActive { get => _isActive; internal set => SetProperty(ref _isActive, value); }
    public string DisplayText { get => _displayText; private set => SetProperty(ref _displayText, value); }
    public string TextStatus { get => _textStatus; private set => SetProperty(ref _textStatus, value); }
    public double EffectiveFontSize => FontSize.NumberValue;
    public FontWeight FontWeight => Weights[Math.Max(0, WeightChoices.ToList().IndexOf(Weight.Effective))];
    public FontStyle FontStyle => Italic.BooleanValue ? FontStyles.Italic : FontStyles.Normal;
    public TextWrapping TextWrapping => WordWrap.BooleanValue ? TextWrapping.Wrap : TextWrapping.NoWrap;
    private MeterSource[] AllSources => [Name, Text, Font, FontSize, Weight, Color, Italic, WordWrap];
    internal IEnumerable<string> Sources => AllSources.Select(s => s.PropertyName);
    internal IEnumerable<string> TemplateSources => _templateNames;

    internal void Refresh()
    {
        foreach (var source in AllSources) source.Refresh();
        var result = TextTemplate.Expand(Text.Effective, _variables);
        _templateNames = result.Names;
        DisplayText = result.Text;
        TextStatus = string.Join(" ", result.Problems);
        OnPropertyChanged(nameof(EffectiveFontSize)); OnPropertyChanged(nameof(FontWeight)); OnPropertyChanged(nameof(FontStyle)); OnPropertyChanged(nameof(TextWrapping));
    }

    internal IEnumerable<VariabeleReference> References(int number) => VariabeleReference.From(
        (Name.PropertyName, $"Channel {number} name"), (Text.PropertyName, $"Channel {number} text"), (Font.PropertyName, $"Channel {number} font"), (FontSize.PropertyName, $"Channel {number} font size"),
        (Weight.PropertyName, $"Channel {number} weight"), (Color.PropertyName, $"Channel {number} color"), (Italic.PropertyName, $"Channel {number} italic"), (WordWrap.PropertyName, $"Channel {number} word wrap"))
        .Concat(_templateNames.Select(name => new VariabeleReference(name, $"Channel {number} text variable")));

    internal sealed record Settings(MeterSource.Settings Name, MeterSource.Settings Text, MeterSource.Settings Font, MeterSource.Settings FontSize, MeterSource.Settings Weight, MeterSource.Settings Color, MeterSource.Settings Italic, MeterSource.Settings? WordWrap = null);
    internal Settings Save() => new(Name.Save(), Text.Save(), Font.Save(), FontSize.Save(), Weight.Save(), Color.Save(), Italic.Save(), WordWrap.Save());
    internal static TextChannel Restore(Settings? settings, IVariableHandler variables, Action changed, int number)
    {
        if (settings is null) throw new InvalidDataException("Invalid formatted text channel settings.");
        var channel = new TextChannel(variables, changed, number);
        channel.Name.Restore(settings.Name); channel.Text.Restore(settings.Text); channel.Font.Restore(settings.Font); channel.FontSize.Restore(settings.FontSize);
        channel.Weight.Restore(settings.Weight); channel.Color.Restore(settings.Color); channel.Italic.Restore(settings.Italic);
        if (settings.WordWrap is not null) channel.WordWrap.Restore(settings.WordWrap);
        channel.Refresh(); return channel;
    }
}
