using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using Controls.UI;
using FlexibleHMI.Interfaces;
using VariabeleManager.Interfaces;
using System.Windows.Media;

namespace PlaneControls;

/// <summary>One signed numeric input, with a saved direct fallback and optional variable source.</summary>
public sealed class FlightValue : ObservableObject
{
    private readonly Action<double> _set;
    private readonly Func<double> _get;
    private string _text;
    private string _directStatus = "";
    internal FlightValue(string name, BaseControlVariabeleBinding source, Func<double> get, Action<double> set)
    {
        Name = name; Source = source; _get = get; _set = set;
        _text = get().ToString("R", CultureInfo.CurrentCulture);
    }
    public string Name { get; }
    public BaseControlVariabeleBinding Source { get; }
    public double Direct { get => _get(); set => _set(value); }
    public double Effective => (double)Source.Effective;
    public string DirectStatus { get => _directStatus; private set => SetProperty(ref _directStatus, value); }
    public string DirectText
    {
        get => _text;
        set
        {
            if (!SetProperty(ref _text, value ?? "")) return;
            if (double.TryParse(_text, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var number) && double.IsFinite(number))
            { DirectStatus = ""; _set(number); }
            else DirectStatus = "Enter a finite number.";
        }
    }
    internal void UpdateDirect() { _text = Direct.ToString("R", CultureInfo.CurrentCulture); DirectStatus = ""; OnPropertyChanged(nameof(DirectText)); OnPropertyChanged(nameof(Direct)); }
    internal void UpdateEffective() => OnPropertyChanged(nameof(Effective));
}

/// <summary>Common document model for the flight instruments. Angles are in degrees.</summary>
public abstract class FlightInstrumentViewModel : BaseControlViewModel
{
    private double _pitch, _roll, _heading, _airspeed, _altitude, _verticalSpeed;
    private readonly Dictionary<string, FlightValue> _fields = new(StringComparer.Ordinal);
    protected FlightInstrumentViewModel(IVariableHandler variables, string title, params string[] fields) : base(variables ?? throw new ArgumentNullException(nameof(variables)), true)
    {
        Name = title; Title = title; Description = title; Image = TreeItemOption.CreateDiamondImage(Colors.SteelBlue);
        Bindings[nameof(Width)].PropertyName = ""; Bindings[nameof(Height)].PropertyName = "";
        SetSizeDirect(300, 300);
        foreach (var name in fields)
        {
            Func<double> getter = () => GetDirect(name);
            var binding = AddBinding(name, BaseControlVariabeleKind.Signed, () => getter());
            var field = new FlightValue(name, binding, getter, value => SetDirect(name, value));
            _fields.Add(name, field);
            binding.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(BaseControlVariabeleBinding.Status)) OnPropertyChanged(nameof(FlightStatus)); };
        }
        Values = new ReadOnlyCollection<FlightValue>(_fields.Values.ToList());
    }
    public IReadOnlyList<FlightValue> Values { get; }
    public string FlightStatus => string.Join(" ", Values.Select(f => f.Source.Status.Length == 0 ? "" : f.Name + ": " + f.Source.Status).Where(s => s.Length > 0));
    public double Pitch { get => _pitch; set => SetNumber(ref _pitch, value); }
    public double Roll { get => _roll; set => SetNumber(ref _roll, value); }
    public double Heading { get => _heading; set => SetNumber(ref _heading, value); }
    public double Airspeed { get => _airspeed; set => SetNumber(ref _airspeed, value); }
    public double Altitude { get => _altitude; set => SetNumber(ref _altitude, value); }
    public double VerticalSpeed { get => _verticalSpeed; set => SetNumber(ref _verticalSpeed, value); }
    public double Effective(string name) => _fields.TryGetValue(name, out var field) ? field.Effective : 0;
    public FlightValue Value(string name) => _fields[name];
    private void SetNumber(ref double field, double value, [System.Runtime.CompilerServices.CallerMemberName] string name = "")
    {
        if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(name, "Value must be finite.");
        if (SetProperty(ref field, value, name))
        {
            if (_fields.TryGetValue(name, out var item)) item.UpdateDirect();
        }
    }
    protected override void BindingResolved(string name)
    {
        base.BindingResolved(name);
        if (_fields is not null && _fields.TryGetValue(name, out var field)) field.UpdateEffective();
    }
    private double GetDirect(string name) => name switch { nameof(Pitch) => Pitch, nameof(Roll) => Roll, nameof(Heading) => Heading, nameof(Airspeed) => Airspeed, nameof(Altitude) => Altitude, nameof(VerticalSpeed) => VerticalSpeed, _ => throw new ArgumentException("Unknown flight value.", nameof(name)) };
    private void SetDirect(string name, double value)
    {
        switch (name) { case nameof(Pitch): Pitch = value; break; case nameof(Roll): Roll = value; break; case nameof(Heading): Heading = value; break; case nameof(Airspeed): Airspeed = value; break; case nameof(Altitude): Altitude = value; break; case nameof(VerticalSpeed): VerticalSpeed = value; break; default: throw new ArgumentException("Unknown flight value.", nameof(name)); }
    }
    private sealed record Settings(JsonElement Base, Dictionary<string, double> DirectValues);
    public override JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(new Settings(base.SaveDocumentData(), _fields.ToDictionary(pair => pair.Key, pair => pair.Value.Direct)));
    public override void LoadDocumentData(JsonElement data)
    {
        Settings saved;
        try
        {
            saved = data.Deserialize<Settings>() ?? throw new InvalidDataException("Invalid flight instrument settings.");
            if (saved.Base.ValueKind != JsonValueKind.Object || saved.DirectValues is null || saved.DirectValues.Count != _fields.Count || _fields.Keys.Any(k => !saved.DirectValues.TryGetValue(k, out var n) || !double.IsFinite(n))) throw new InvalidDataException("Invalid flight instrument values.");
        }
        catch (JsonException ex) { throw new InvalidDataException("Invalid flight instrument settings.", ex); }
        base.LoadDocumentData(saved.Base);
        foreach (var pair in saved.DirectValues) SetDirect(pair.Key, pair.Value);
        foreach (var item in Values) { item.UpdateDirect(); item.Source.NotifyResolved(); }
    }
}

public sealed class AttitudeViewModel : FlightInstrumentViewModel
{
    public AttitudeViewModel(IVariableHandler variables) : base(variables, "Attitude indicator", nameof(Pitch), nameof(Roll)) { }
    public override string Kind => "attitude-indicator";
    public override TreeItemNode Copy() { var copy = new AttitudeViewModel(Variables!); copy.LoadDocumentData(SaveDocumentData()); return Copy(copy); }
}
public sealed class CompassViewModel : FlightInstrumentViewModel
{
    public CompassViewModel(IVariableHandler variables) : base(variables, "Compass", nameof(Heading)) { }
    public override string Kind => "compass";
    public override TreeItemNode Copy() { var copy = new CompassViewModel(Variables!); copy.LoadDocumentData(SaveDocumentData()); return Copy(copy); }
}
public sealed class PfdViewModel : FlightInstrumentViewModel
{
    public PfdViewModel(IVariableHandler variables) : base(variables, "Primary flight display", nameof(Pitch), nameof(Roll), nameof(Heading), nameof(Airspeed), nameof(Altitude), nameof(VerticalSpeed)) { }
    public override string Kind => "pfd";
    public override TreeItemNode Copy() { var copy = new PfdViewModel(Variables!); copy.LoadDocumentData(SaveDocumentData()); return Copy(copy); }
}
