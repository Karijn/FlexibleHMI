using FlexibleHMI.Interfaces;
using FlexibleHMI.Services;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using VariabeleManager.Interfaces;

namespace FlexibleHMI.ViewModels;

/// <summary>Document dimensions and their optional variable sources, in WPF device-independent pixels.</summary>
public sealed class DocumentSizeViewModel : TreeItemNode, IVariabeleUsageProvider
{
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private double _width, _height;
    private string _widthSource = "", _heightSource = "";

    public DocumentSizeViewModel(IVariableHandler? variables)
    {
        Variables = variables;
        Name = "Document properties";
        Reset();
        if (variables is not null) variables.VariableChanged += OnVariableChanged;
    }

    public override string Kind => "document-properties";
    public override int MaxChildren => 0;
    public override string ChildRule => "No children";
    public override TreeItemNode Copy()
    {
        var copy = new DocumentSizeViewModel(Variables);
        copy.Load(Save());
        return copy;
    }
    public IEnumerable<VariabeleReference> GetPropertyReferences() => VariabeleReference.WithRoots(
        VariabeleReference.From((WidthSource, "Width"), (HeightSource, "Height")),
        name => Variables is null ? null : VariabeleBinding.GetRootName(Variables, name));

    public IVariableHandler? Variables { get; }
    public event EventHandler? Changed;
    public double Width { get => _width; set => SetDimension(ref _width, value, nameof(Width)); }
    public double Height { get => _height; set => SetDimension(ref _height, value, nameof(Height)); }
    public string WidthSource { get => _widthSource; set => SetSource(ref _widthSource, value, nameof(WidthSource)); }
    public string HeightSource { get => _heightSource; set => SetSource(ref _heightSource, value, nameof(HeightSource)); }
    public double EffectiveWidth => Resolve(WidthSource, Width, out _);
    public double EffectiveHeight => Resolve(HeightSource, Height, out _);
    public string WidthStatus => Status(WidthSource, Width);
    public string HeightStatus => Status(HeightSource, Height);

    public DocumentSizeSettings Save() => new(Width, Height, WidthSource, HeightSource);

    public void Load(DocumentSizeSettings? settings)
    {
        if (settings is null) { Reset(); return; }
        Validate(settings.Width, nameof(settings.Width));
        Validate(settings.Height, nameof(settings.Height));
        Width = settings.Width;
        Height = settings.Height;
        WidthSource = settings.WidthSource ?? "";
        HeightSource = settings.HeightSource ?? "";
    }

    public void Reset() => Load(new DocumentSizeSettings(SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight, "", ""));

    private static void Validate(double value, string name)
    {
        if (!double.IsFinite(value) || value <= 0) throw new InvalidDataException($"Document {name} must be finite and greater than zero.");
    }

    private void SetDimension(ref double field, double value, string name)
    {
        Validate(value, name);
        if (!SetProperty(ref field, value, name)) return;
        NotifyEffective();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void SetSource(ref string field, string? value, string name)
    {
        if (!SetProperty(ref field, value?.Trim() ?? "", name)) return;
        NotifyEffective();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private double Resolve(string source, double fallback, out bool valid)
    {
        valid = false;
        if (Variables is null || source.Length == 0) return fallback;
        double value;
        if (VariabeleBinding.TryGet<double>(Variables, source, out var number)) value = number;
        else if (VariabeleBinding.TryGet<int>(Variables, source, out var integer)) value = integer;
        else return fallback;
        if (!double.IsFinite(value) || value <= 0) return fallback;
        valid = true;
        return value;
    }

    private string Status(string source, double fallback) => source.Length > 0 && !IsValid(source, fallback)
        ? $"Property '{source}' is unavailable or is not a positive finite number; using the direct value." : "";
    private bool IsValid(string source, double fallback) { Resolve(source, fallback, out bool valid); return valid; }
    private void NotifyEffective()
    {
        OnPropertyChanged(nameof(EffectiveWidth)); OnPropertyChanged(nameof(EffectiveHeight));
        OnPropertyChanged(nameof(WidthStatus)); OnPropertyChanged(nameof(HeightStatus));
    }
    private void OnVariableChanged(object? sender, VariableChanged change)
    {
        if (!VariabeleBinding.IsAffected(WidthSource, change.Name) && !VariabeleBinding.IsAffected(HeightSource, change.Name)) return;
        if (_dispatcher.CheckAccess()) NotifyEffective(); else _dispatcher.BeginInvoke(new Action(NotifyEffective));
    }
}
