using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.Input;
using Controls.UI;
using FlexibleHMI.Interfaces;
using VariabeleManager.Interfaces;

namespace PointViewers;

public abstract partial class PointViewerViewModel : BaseControlViewModel
{
    private readonly IVariableHandler _variables;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private bool _detached = true;
    private int _version;
    private bool _loading;
    private string _status = string.Empty;
    private double _zoom = 1, _viewX, _viewY, _viewZ, _rotation, _yaw = -35, _pitch = -25, _roll;
    private bool _showAxes = true, _showFitButton, _showResetButton;
    private readonly HashSet<PointSetViewModel> _observedSets = [];

    protected PointViewerViewModel(IVariableHandler variables, int dimensions, string title) : base(variables ?? throw new ArgumentNullException(nameof(variables)), true)
    {
        _variables = variables;
        Dimensions = dimensions;
        Name = title;
        Title = title;
        Description = dimensions == 2 ? "Pan, rotate and zoom a 2D point collection." : "Orbit, pan and zoom a 3D point collection.";
        Image = TreeItemOption.CreateDiamondImage(dimensions == 2 ? Colors.Cyan : Colors.DodgerBlue);
        Bindings[nameof(Width)].PropertyName = "";
        Bindings[nameof(Height)].PropertyName = "";
        SetSizeDirect(420, 320);
        AddBinding(nameof(Zoom), BaseControlVariabeleKind.Number, () => Zoom);
        AddBinding(nameof(ViewX), BaseControlVariabeleKind.Signed, () => ViewX);
        AddBinding(nameof(ViewY), BaseControlVariabeleKind.Signed, () => ViewY);
        AddBinding(nameof(ViewZ), BaseControlVariabeleKind.Signed, () => ViewZ);
        AddBinding(nameof(Rotation), BaseControlVariabeleKind.Signed, () => Rotation);
        AddBinding(nameof(Yaw), BaseControlVariabeleKind.Signed, () => Yaw);
        AddBinding(nameof(Pitch), BaseControlVariabeleKind.Signed, () => Pitch);
        AddBinding(nameof(Roll), BaseControlVariabeleKind.Signed, () => Roll);
        AddBinding(nameof(ShowAxes), BaseControlVariabeleKind.Boolean, () => ShowAxes);
        AddBinding(nameof(ShowFitButton), BaseControlVariabeleKind.Boolean, () => ShowFitButton);
        AddBinding(nameof(ShowResetButton), BaseControlVariabeleKind.Boolean, () => ShowResetButton);
        Sets.CollectionChanged += (_, _) => ObserveSets();
        AddSet();
        Sets[0].DirectJson = PointData.SampleJson(dimensions);
        RefreshStatus();
    }

    public int Dimensions { get; }
    public ObservableCollection<string> SourceNames { get; } = [];
    public ObservableCollection<PointSetViewModel> Sets { get; } = [];
    public string Status { get => _status; private set => SetProperty(ref _status, value); }
    public double Zoom { get => _zoom; set => SetCameraValue(ref _zoom, value, .000001, 1_000_000); }
    public double ViewX { get => _viewX; set => SetCameraValue(ref _viewX, value); }
    public double ViewY { get => _viewY; set => SetCameraValue(ref _viewY, value); }
    public double ViewZ { get => _viewZ; set => SetCameraValue(ref _viewZ, value); }
    public double Rotation { get => _rotation; set => SetCameraValue(ref _rotation, value); }
    public double Yaw { get => _yaw; set => SetCameraValue(ref _yaw, value); }
    public double Pitch { get => _pitch; set => SetCameraValue(ref _pitch, value, -89, 89); }
    public double Roll { get => _roll; set => SetCameraValue(ref _roll, value); }
    public bool ShowAxes { get => _showAxes; set => SetProperty(ref _showAxes, value); }
    public bool ShowFitButton { get => _showFitButton; set => SetProperty(ref _showFitButton, value); }
    public bool ShowResetButton { get => _showResetButton; set => SetProperty(ref _showResetButton, value); }
    public double EffectiveZoom => BoundNumber(nameof(Zoom), .000001, 1_000_000, Zoom);
    public double EffectiveViewX => BoundNumber(nameof(ViewX), double.MinValue, double.MaxValue, ViewX);
    public double EffectiveViewY => BoundNumber(nameof(ViewY), double.MinValue, double.MaxValue, ViewY);
    public double EffectiveViewZ => BoundNumber(nameof(ViewZ), double.MinValue, double.MaxValue, ViewZ);
    public double EffectiveRotation => BoundNumber(nameof(Rotation), double.MinValue, double.MaxValue, Rotation);
    public double EffectiveYaw => BoundNumber(nameof(Yaw), double.MinValue, double.MaxValue, Yaw);
    public double EffectivePitch => BoundNumber(nameof(Pitch), -89, 89, Pitch);
    public double EffectiveRoll => BoundNumber(nameof(Roll), double.MinValue, double.MaxValue, Roll);
    public bool EffectiveShowAxes => Bindings[nameof(ShowAxes)].Effective is bool show ? show : ShowAxes;
    public event EventHandler? PlotChanged;

    public string SourceProperty { get => Sets.First().SourceProperty; set => Sets.First().SourceProperty = value; }
    public string DirectJson { get => Sets.First().DirectJson; set => Sets.First().DirectJson = value; }
    public IReadOnlyList<PointSample> Points => Sets.First().Points;
    public double PointSize { get => Sets.First().PointSize; set => Sets.First().PointSize = value; }
    public Color PointColor { get => Sets.First().Color; set => Sets.First().Color = value; }

    public override IEnumerable<VariabeleReference> GetPropertyReferences() => VariabeleReference.WithRoots(
        GetBindingReferences().Concat(Sets.SelectMany((set, index) =>
            VariabeleReference.From((set.SourceProperty, $"Point set {index + 1}: {set.Name}")))),
        name => VariabeleBinding.GetRootName(_variables, name));

    protected override void BindingResolved(string name)
    {
        base.BindingResolved(name);
        if (name is nameof(Zoom) or nameof(ViewX) or nameof(ViewY) or nameof(ViewZ) or nameof(Rotation) or nameof(Yaw) or nameof(Pitch) or nameof(Roll))
            OnPropertyChanged("Effective" + name);
        else if (name == nameof(ShowAxes)) OnPropertyChanged(nameof(EffectiveShowAxes));
        PlotChanged?.Invoke(this, EventArgs.Empty);
    }

    private double BoundNumber(string name, double minimum, double maximum, double fallback)
    {
        return Bindings[name].Effective is double value && double.IsFinite(value) && value >= minimum && value <= maximum ? value : fallback;
    }
    private void SetCameraValue(ref double field, double value, double minimum = double.MinValue, double maximum = double.MaxValue, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
    {
        if (!double.IsFinite(value) || value < minimum || value > maximum) throw new ArgumentOutOfRangeException(name);
        if (SetProperty(ref field, value, name)) { if (!_loading) RaiseDocumentDataChanged(); PlotChanged?.Invoke(this, EventArgs.Empty); }
    }
    [RelayCommand]
    public void AddSet() { Sets.Add(new PointSetViewModel(_variables, Dimensions, SetChanged) { Name = $"Set {Sets.Count + 1}", DirectJson = "[]" }); }
    [RelayCommand]
    public void RemoveSet(PointSetViewModel? set) { if (set is not null && Sets.Count > 1) Sets.Remove(set); }
    private void ObserveSets()
    {
        foreach (var set in _observedSets) set.PropertyChanged -= SetPropertyChanged;
        _observedSets.Clear();
        foreach (var set in Sets) if (_observedSets.Add(set)) set.PropertyChanged += SetPropertyChanged;
        RefreshStatus();
        if (!_loading) RaiseDocumentDataChanged();
    }
    private void SetPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        RefreshStatus();
        PlotChanged?.Invoke(this, EventArgs.Empty);
        if (!_loading && e.PropertyName is not (nameof(PointSetViewModel.Points) or nameof(PointSetViewModel.Status))) RaiseDocumentDataChanged();
    }
    private void SetChanged() { RefreshStatus(); PlotChanged?.Invoke(this, EventArgs.Empty); if (!_loading) RaiseDocumentDataChanged(); }
    private void RefreshStatus() => Status = string.Join(" ", Sets.Select((set, index) => set.Status.Length == 0 ? "" : $"Set {index + 1}: {set.Status}").Where(text => text.Length > 0));

    private void RefreshSourceNames()
    {
        var names = _variables.GetVariableNames().Where(name =>
            (_variables.TryGet<ArrayValue>(name, out var array) && PointData.IsCompatible(array, Dimensions)) ||
            (_variables.TryGet<MatrixValue>(name, out var matrix) && PointData.IsCompatible(matrix, Dimensions)))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ThenBy(name => name, StringComparer.Ordinal).ToArray();
        foreach (var existing in SourceNames.Where(name => !names.Contains(name, StringComparer.Ordinal)).ToArray()) SourceNames.Remove(existing);
        for (var index = 0; index < names.Length; index++)
            if (index >= SourceNames.Count || SourceNames[index] != names[index]) SourceNames.Insert(index, names[index]);
    }

    public override void OnDocumentItemReattached()
    {
        base.OnDocumentItemReattached();
        if (!_detached) return;
        _detached = false;
        Interlocked.Increment(ref _version);
        _variables.VariableChanged += OnVariableChanged;
        RefreshSourceNames();
        foreach (var set in Sets) set.Refresh();
        RefreshStatus();
    }

    public override void OnDocumentItemDetached()
    {
        base.OnDocumentItemDetached();
        if (_detached) return;
        _detached = true;
        Interlocked.Increment(ref _version);
        _variables.VariableChanged -= OnVariableChanged;
    }

    private void OnVariableChanged(object? sender, VariableChanged change)
    {
        var version = Volatile.Read(ref _version);
        void Apply()
        {
            if (_detached || version != Volatile.Read(ref _version)) return;
            RefreshSourceNames();
            foreach (var set in Sets.Where(item => item.SourceProperty.Length > 0 && string.Equals(change.Name, item.SourceProperty, StringComparison.Ordinal))) set.Refresh();
        }
        if (_dispatcher.CheckAccess()) Apply(); else _dispatcher.BeginInvoke(new Action(Apply));
    }

    private sealed record Settings(JsonElement Base, List<PointSetSettings>? Sets = null,
        string? SourceProperty = null, string? DirectJson = null, double? PointSize = null, string? PointColor = null,
        bool? ShowAxes = null, double? Zoom = null, double? ViewX = null, double? ViewY = null, double? ViewZ = null,
        double? Rotation = null, double? Yaw = null, double? Pitch = null, double? Roll = null,
        bool? ShowFitButton = null, bool? ShowResetButton = null);
    public override JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(new Settings(base.SaveDocumentData(), Sets.Select(set => set.Save()).ToList(),
        ShowAxes: ShowAxes, Zoom: Zoom, ViewX: ViewX, ViewY: ViewY, ViewZ: ViewZ, Rotation: Rotation, Yaw: Yaw, Pitch: Pitch, Roll: Roll,
        ShowFitButton: ShowFitButton, ShowResetButton: ShowResetButton));
    public override void LoadDocumentData(JsonElement data)
    {
        var saved = data.Deserialize<Settings>() ?? throw new InvalidDataException("Invalid point viewer settings.");
        if (saved.Base.ValueKind != JsonValueKind.Object ||
            new[] { saved.Zoom, saved.ViewX, saved.ViewY, saved.ViewZ, saved.Rotation, saved.Yaw, saved.Pitch, saved.Roll }.Any(value => value.HasValue && !double.IsFinite(value.Value)) ||
            saved.Zoom is < .000001 or > 1_000_000 || saved.Pitch is < -89 or > 89)
            throw new InvalidDataException("Invalid point viewer camera settings.");
        List<PointSetSettings> setSettings;
        if (saved.Sets is { Count: > 0 }) setSettings = saved.Sets;
        else
        {
            if (saved.SourceProperty is null || saved.DirectJson is null || saved.PointSize is null || string.IsNullOrWhiteSpace(saved.PointColor) ||
                !PointData.TryParseJson(saved.DirectJson, Dimensions, out _, out _)) throw new InvalidDataException("Invalid legacy point viewer settings.");
            setSettings = [new("Set 1", saved.SourceProperty, saved.DirectJson, PointConnectionMode.Points, saved.PointColor, saved.PointSize.Value, 2)];
        }
        List<PointSetViewModel> sets;
        try { sets = setSettings.Select(setting => PointSetViewModel.Load(setting, _variables, Dimensions, SetChanged)).ToList(); }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentOutOfRangeException) { throw new InvalidDataException("Invalid point viewer settings.", ex); }
        base.LoadDocumentData(saved.Base);
        _loading = true;
        try
        {
            Sets.Clear(); foreach (var set in sets) Sets.Add(set);
            _showAxes = saved.ShowAxes ?? true;
            _showFitButton = saved.ShowFitButton ?? false; _showResetButton = saved.ShowResetButton ?? false;
            _zoom = saved.Zoom ?? 1; _viewX = saved.ViewX ?? 0; _viewY = saved.ViewY ?? 0; _viewZ = saved.ViewZ ?? 0;
            _rotation = saved.Rotation ?? 0; _yaw = saved.Yaw ?? -35; _pitch = saved.Pitch ?? -25; _roll = saved.Roll ?? 0;
        }
        finally { _loading = false; }
        OnPropertyChanged(nameof(ShowAxes)); OnPropertyChanged(nameof(ShowFitButton)); OnPropertyChanged(nameof(ShowResetButton));
        OnPropertyChanged(nameof(Zoom)); OnPropertyChanged(nameof(ViewX)); OnPropertyChanged(nameof(ViewY)); OnPropertyChanged(nameof(ViewZ));
        OnPropertyChanged(nameof(Rotation)); OnPropertyChanged(nameof(Yaw)); OnPropertyChanged(nameof(Pitch)); OnPropertyChanged(nameof(Roll));
        RefreshStatus(); PlotChanged?.Invoke(this, EventArgs.Empty);
    }
}

public sealed class Points2DViewModel : PointViewerViewModel
{
    public Points2DViewModel(IVariableHandler variables) : base(variables, 2, "2D point viewer") { }
    public override string Kind => "points-2d";
    public override TreeItemNode Copy() { var copy = new Points2DViewModel(Variables!); copy.LoadDocumentData(SaveDocumentData()); return Copy(copy); }
}

public sealed class Points3DViewModel : PointViewerViewModel
{
    public Points3DViewModel(IVariableHandler variables) : base(variables, 3, "3D point viewer") { }
    public override string Kind => "points-3d";
    public override TreeItemNode Copy() { var copy = new Points3DViewModel(Variables!); copy.LoadDocumentData(SaveDocumentData()); return Copy(copy); }
}
