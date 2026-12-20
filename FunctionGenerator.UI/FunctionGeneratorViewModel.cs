using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FlexibleHMI.Interfaces;
using FunctionGenerator.ViewModels;
using VariabeleManager.Interfaces;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FunctionGenerator.UI;

/// <summary>
/// Represents a document item that generates configured waveforms into live properties and controls its output lifecycle.
/// </summary>
public partial class FunctionGeneratorViewModel : TreeItemNode, ITreeItemDocumentData, IRuntimeStartStopController, IDocumentItemDetached, IVariabeleUsageProvider, IDocumentDataChangeNotifier
{
    private readonly IVariableHandler _variableHandler;
    private readonly HashSet<FunctionOutputViewModel> _observedOutputs = [];
    private bool _isDetached = true;
    private int _subscriptionVersion;
    private int _nextOutputNumber = 1;

    /// <summary>Creates a function-generator item connected to the specified live-property handler.</summary>
    /// <param name="variableHandler">Provides the numeric inputs and output properties used by generated signals.</param>
    /// <exception cref="ArgumentNullException"><paramref name="variableHandler"/> is <see langword="null"/>.</exception>
    public FunctionGeneratorViewModel(IVariableHandler variableHandler)
    {
        _variableHandler = variableHandler ?? throw new ArgumentNullException(nameof(variableHandler));
        Name = "Function Generator";
        Image = FunctionGeneratorCreator.GetIcon();
        Outputs.CollectionChanged += OnOutputsChanged;
        RefreshAvailableProperties();
        Outputs.Add(CreateOutput());
    }

    /// <summary>Gets the waveform outputs configured for this item.</summary>
    public ObservableCollection<FunctionOutputViewModel> Outputs { get; } = [];

    /// <summary>Gets or sets the combined running state; null means that only some outputs are running.</summary>
    public bool? AllOutputsRunning
    {
        get => Outputs.Count == 0 || Outputs.All(output => !output.IsRunning) ? false :
            Outputs.All(output => output.IsRunning) ? true : null;
        set
        {
            if (value == true) Start();
            else if (value == false) Stop();
            OnPropertyChanged();
        }
    }

    private void OnOutputsChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        foreach (var output in _observedOutputs) output.PropertyChanged -= OnOutputPropertyChanged;
        _observedOutputs.Clear();
        foreach (var output in Outputs)
            if (_observedOutputs.Add(output)) output.PropertyChanged += OnOutputPropertyChanged;
        OnPropertyChanged(nameof(AllOutputsRunning));
    }

    private void OnOutputPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FunctionOutputViewModel.IsRunning)) OnPropertyChanged(nameof(AllOutputsRunning));
    }

    /// <summary>Gets the variable store used by the input selectors.</summary>
    public IVariableHandler Variables => _variableHandler;

    /// <inheritdoc/>
    public event EventHandler? DocumentDataChanged;

    private void OnDestinationsChanged(FunctionOutputViewModel output)
    {
        if (!_isDetached && Outputs.Contains(output)) DocumentDataChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc/>
    public IEnumerable<VariabeleReference> GetPropertyReferences() => VariabeleReference.WithRoots(
        VariabeleReference.From((StartStopPropertyName, "Start/stop"))
            .Concat(Outputs.SelectMany((output, index) => VariabeleReference.From(
                (output.PropertyName, $"Output {index + 1}"), (output.FrequencyPropertyName, $"Output {index + 1} frequency"),
                (output.AmplitudePropertyName, $"Output {index + 1} amplitude"), (output.OffsetPropertyName, $"Output {index + 1} offset"),
                (output.UpdateIntervalPropertyName, $"Output {index + 1} interval"), (output.RunningPropertyName, $"Output {index + 1} running"))
                .Concat(output.AdditionalDestinations.SelectMany((destination, destinationIndex) => VariabeleReference.From(
                    (destination.PropertyName, $"Output {index + 1} destination {destinationIndex + 2}"),
                    (destination.AmplitudePropertyName, $"Output {index + 1} destination {destinationIndex + 2} amplitude"),
                    (destination.OffsetPropertyName, $"Output {index + 1} destination {destinationIndex + 2} offset")))))),
        name => VariabeleBinding.GetRootName(_variableHandler, name));

    /// <inheritdoc/>
    public void OnDocumentItemDetached()
    {
        _isDetached = true;
        Interlocked.Increment(ref _subscriptionVersion);
        _variableHandler.VariableChanged -= OnVariableChanged;
        Stop();
    }

    /// <inheritdoc/>
    public void OnDocumentItemReattached()
    {
        if (_isDetached)
        {
            _isDetached = false;
            Interlocked.Increment(ref _subscriptionVersion);
            _variableHandler.VariableChanged += OnVariableChanged;
            RefreshAvailableProperties();
            ApplyStartStopProperty();
            foreach (var output in Outputs) ApplyOutputControl(output);
        }
    }

    /// <summary>Gets the current integer and double property names available for numeric bindings.</summary>
    public ObservableCollection<string> AvailableProperties { get; } = [];

    /// <summary>Gets the current Boolean property names available for start/stop bindings.</summary>
    public ObservableCollection<string> BooleanProperties { get; } = [];

    /// <summary>Gets or sets the optional Boolean property that starts or stops all outputs.</summary>
    [ObservableProperty]
    private string _startStopPropertyName = string.Empty;

    /// <summary>Gets the status of the global start/stop property binding.</summary>
    [ObservableProperty]
    private string _controlStatus = string.Empty;

    /// <inheritdoc/>
    public override string Kind => FunctionGeneratorCreator.jsonkey;

    /// <inheritdoc/>
    public override int MaxChildren => -1;

    /// <inheritdoc/>
    public override string ChildRule => "Any number of children";

    /// <inheritdoc/>
    public override bool CanAcceptChildren => true;

    [RelayCommand]
    private void AddOutput()
    {
        var output = CreateOutput();
        Outputs.Add(output);
        if (!_isDetached && !string.IsNullOrWhiteSpace(StartStopPropertyName) &&
            VariabeleBinding.TryGet<bool>(_variableHandler, StartStopPropertyName.Trim(), out var shouldRun) && shouldRun)
            output.StartGeneration();
    }

    [RelayCommand]
    private void StartAll() => Start();

    [RelayCommand]
    private void StopAll() => Stop();

    partial void OnStartStopPropertyNameChanged(string value)
    {
        ApplyStartStopProperty();
        foreach (var output in Outputs) ApplyOutputControl(output);
    }

    [RelayCommand]
    private void RemoveOutput(FunctionOutputViewModel? output)
    {
        if (output is not null && Outputs.Remove(output))
        {
            output.StopGeneration();
        }
    }

    /// <summary>Requests generation to start for every configured output.</summary>
    public void Start()
    {
        foreach (var output in Outputs)
        {
            output.StartGeneration();
        }
    }

    /// <summary>Stops generation for every configured output.</summary>
    public void Stop()
    {
        foreach (var output in Outputs)
        {
            output.StopGeneration();
        }
    }

    /// <inheritdoc/>
    public override void StopRuntimeActivity() => Stop();

    /// <inheritdoc/>
    public override TreeItemNode Copy()
    {
        var copy = new FunctionGeneratorViewModel(_variableHandler);
        Copy(copy);
        copy.Outputs.Clear();
        copy.StartStopPropertyName = StartStopPropertyName;
        foreach (var output in Outputs)
        {
            copy.Outputs.Add(output.Copy(_variableHandler, copy.IsControlProperty, copy.ApplyOutputControl, copy.OnDestinationsChanged));
        }

        return copy;
    }

    /// <inheritdoc/>
    public JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(
        new FunctionGeneratorSettings(
            StartStopPropertyName,
            Outputs.Select(output => new FunctionOutputSettings(
                output.PropertyName,
                output.Waveform,
                output.Frequency,
                output.Amplitude,
                output.Offset,
                output.UpdateIntervalMilliseconds,
                output.FrequencyPropertyName,
                output.AmplitudePropertyName,
                output.OffsetPropertyName,
                output.UpdateIntervalPropertyName,
                output.RunningPropertyName,
                output.AdditionalDestinations.Select(destination => destination.PropertyName).ToList(),
                output.AdditionalDestinations.Select(destination => new FunctionDestinationSettings(
                    false, destination.Waveform, destination.Amplitude, destination.AmplitudePropertyName,
                    destination.Offset, destination.OffsetPropertyName)).ToList())).ToList()));

    /// <inheritdoc/>
    public void LoadDocumentData(JsonElement data)
    {
        List<FunctionOutputSettings> settings;
        if (data.ValueKind == JsonValueKind.Array)
        {
            settings = data.Deserialize<List<FunctionOutputSettings>>()
                ?? throw new InvalidDataException("Function generator data is invalid.");
            StartStopPropertyName = string.Empty;
        }
        else
        {
            var generatorSettings = data.Deserialize<FunctionGeneratorSettings>()
                ?? throw new InvalidDataException("Function generator data is invalid.");
            settings = generatorSettings.Outputs
                ?? throw new InvalidDataException("Function generator data is missing outputs.");
            StartStopPropertyName = generatorSettings.StartStopPropertyName ?? string.Empty;
        }

        foreach (var output in settings)
        {
            if (string.IsNullOrWhiteSpace(output.PropertyName) ||
                (output.AdditionalDestinations is not null && output.AdditionalDestinations.Any(destination => destination is null)) ||
                (output.DestinationSettings is not null && (output.AdditionalDestinations is null ||
                    output.DestinationSettings.Count != output.AdditionalDestinations.Count ||
                    output.DestinationSettings.Any(destination => destination is null || !Enum.IsDefined(destination.Waveform) || !double.IsFinite(destination.Amplitude) ||
                        (destination.Offset.HasValue && !double.IsFinite(destination.Offset.Value))))) ||
                !Enum.IsDefined(output.Waveform) ||
                !double.IsFinite(output.Frequency) || output.Frequency is <= 0 or > 1000 ||
                !double.IsFinite(output.Amplitude) || !double.IsFinite(output.Offset) ||
                output.UpdateIntervalMilliseconds is < 1 or > 10000)
            {
                throw new InvalidDataException("The document contains invalid function generator settings.");
            }
        }

        foreach (var output in Outputs)
        {
            output.StopGeneration();
        }

        Outputs.Clear();
        foreach (var output in settings)
        {
            var channel = new FunctionOutputViewModel(_variableHandler, output.PropertyName, IsControlProperty, ApplyOutputControl, OnDestinationsChanged)
            {
                Waveform = output.Waveform,
                Frequency = output.Frequency,
                Amplitude = output.Amplitude,
                Offset = output.Offset,
                UpdateIntervalMilliseconds = output.UpdateIntervalMilliseconds,
                FrequencyPropertyName = output.FrequencyPropertyName ?? string.Empty,
                AmplitudePropertyName = output.AmplitudePropertyName ?? string.Empty,
                OffsetPropertyName = output.OffsetPropertyName ?? string.Empty,
                UpdateIntervalPropertyName = output.UpdateIntervalPropertyName ?? string.Empty,
                RunningPropertyName = output.RunningPropertyName ?? string.Empty
            };
            if (output.AdditionalDestinations is not null)
            {
                for (int i = 0; i < output.AdditionalDestinations.Count; i++)
                {
                    var settingsForDestination = output.DestinationSettings?[i];
                    bool shared = settingsForDestination is null || settingsForDestination.UseChannelSettings;
                    var destination = new FunctionDestination(output.AdditionalDestinations[i])
                    {
                        Waveform = shared ? output.Waveform : settingsForDestination!.Waveform,
                        Amplitude = shared ? output.Amplitude : settingsForDestination!.Amplitude,
                        AmplitudePropertyName = shared ? output.AmplitudePropertyName ?? string.Empty : settingsForDestination!.AmplitudePropertyName ?? string.Empty,
                        Offset = settingsForDestination?.Offset ?? output.Offset,
                        OffsetPropertyName = settingsForDestination?.Offset is null ? output.OffsetPropertyName ?? string.Empty : settingsForDestination.OffsetPropertyName ?? string.Empty
                    };
                    channel.AdditionalDestinations.Add(destination);
                }
            }
            Outputs.Add(channel);
        }

        _nextOutputNumber = Outputs.Count + 1;
        ApplyStartStopProperty();
        foreach (var output in Outputs) ApplyOutputControl(output);
    }

    private FunctionOutputViewModel CreateOutput()
    {
        string name;
        do
        {
            name = $"Signal{_nextOutputNumber++}";
        }
        while (Outputs.Any(output => string.Equals(output.PropertyName, name, StringComparison.Ordinal) || output.AdditionalDestinations.Any(destination => string.Equals(destination.PropertyName, name, StringComparison.Ordinal))));

        return new FunctionOutputViewModel(_variableHandler, name, IsControlProperty, ApplyOutputControl, OnDestinationsChanged);
    }

    private void OnVariableChanged(object? sender, VariableChanged change)
    {
        var dispatcher = Application.Current?.Dispatcher;
        var version = Volatile.Read(ref _subscriptionVersion);
        void ApplyChange()
        {
            if (_isDetached || version != Volatile.Read(ref _subscriptionVersion))
            {
                return;
            }

            if (change.OldValue is null || change.NewValue is null || change.OldValue.GetType() != change.NewValue.GetType() || change.OldValue is StructValue || change.NewValue is StructValue)
                RefreshAvailableProperties();
            if (BooleanBindingChanged(StartStopPropertyName.Trim(), change))
            {
                ApplyStartStopProperty();
            }
            foreach (var output in Outputs)
                if (BooleanBindingChanged(output.RunningPropertyName.Trim(), change)) ApplyOutputControl(output);
        }

        if (dispatcher is null || dispatcher.CheckAccess())
        {
            ApplyChange();
            return;
        }

        dispatcher.BeginInvoke(new Action(ApplyChange));
    }

    private bool BooleanBindingChanged(string binding, VariableChanged change)
    {
        if (!VariabeleBinding.IsAffected(binding, change.Name)) return false;
        if (binding == change.Name) return true;
        if (_variableHandler.GetVariableNames().Contains(binding, StringComparer.Ordinal)) return false;
        var path = binding[(change.Name.Length + 1)..];
        if (change.OldValue is StructValue oldValue && change.NewValue is StructValue newValue &&
            VariabeleBinding.TryResolveField(oldValue, path, out var oldField) &&
            VariabeleBinding.TryResolveField(newValue, path, out var newField) &&
            oldField is bool oldBoolean && newField is bool newBoolean)
            return oldBoolean != newBoolean;
        return true;
    }

    private void RefreshAvailableProperties()
    {
        var numericNames = VariabeleBinding.GetNames<double>(_variableHandler).Concat(VariabeleBinding.GetNames<int>(_variableHandler))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
        var booleanNames = VariabeleBinding.GetNames<bool>(_variableHandler)
            .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
        foreach (var name in numericNames.Where(name => !AvailableProperties.Contains(name, StringComparer.Ordinal)))
        {
            AvailableProperties.Add(name);
        }

        foreach (var name in AvailableProperties.Where(name => !numericNames.Contains(name, StringComparer.Ordinal)).ToArray())
        {
            AvailableProperties.Remove(name);
        }

        foreach (var name in booleanNames.Where(name => !BooleanProperties.Contains(name, StringComparer.Ordinal)))
        {
            BooleanProperties.Add(name);
        }

        foreach (var name in BooleanProperties.Where(name => !booleanNames.Contains(name, StringComparer.Ordinal)).ToArray())
        {
            BooleanProperties.Remove(name);
        }
    }

    private void ApplyStartStopProperty()
    {
        var propertyName = StartStopPropertyName.Trim();
        if (propertyName.Length == 0)
        {
            ControlStatus = string.Empty;
            return;
        }

        if (_isDetached) return;
        if (Outputs.Any(output => output.ActiveOutputPropertyNames.Contains(propertyName, StringComparer.Ordinal)))
        {
            Stop();
            ControlStatus = "An output was writing to the start/stop property; outputs stopped.";
            return;
        }
        if (!VariabeleBinding.TryGet<bool>(_variableHandler, propertyName, out var shouldRun))
        {
            Stop();
            ControlStatus = $"Start/stop property '{propertyName}' was not found or is not Boolean; outputs stopped.";
            return;
        }

        ControlStatus = string.Empty;
        if (shouldRun)
        {
            foreach (var output in Outputs)
            {
                if (string.IsNullOrWhiteSpace(output.RunningPropertyName)) output.StartGeneration();
                else ApplyOutputControl(output);
            }
        }
        else
        {
            Stop();
        }
    }

    private bool IsControlProperty(string name) =>
        string.Equals(name, StartStopPropertyName.Trim(), StringComparison.Ordinal) ||
        Outputs.Any(output => string.Equals(name, output.RunningPropertyName.Trim(), StringComparison.Ordinal));

    private void ApplyOutputControl(FunctionOutputViewModel output)
    {
        if (_isDetached || !Outputs.Contains(output)) return;
        var name = output.RunningPropertyName.Trim();
        if (name.Length == 0) { output.RunningControlStatus = string.Empty; return; }
        foreach (var running in Outputs.Where(item => item.ActiveOutputPropertyNames.Contains(name, StringComparer.Ordinal)).ToArray())
        {
            running.StopGeneration();
            running.Status = "Stopped: an output cannot write to a start/stop property.";
        }
        if (!VariabeleBinding.TryGet<bool>(_variableHandler, name, out var shouldRun))
        {
            output.StopGeneration();
            output.RunningControlStatus = $"Running property '{name}' was not found or is not Boolean; output stopped.";
            return;
        }
        output.RunningControlStatus = string.Empty;
        var globalName = StartStopPropertyName.Trim();
        var globalAllowsRun = globalName.Length == 0 || (VariabeleBinding.TryGet<bool>(_variableHandler, globalName, out var globalRun) && globalRun);
        if (shouldRun && globalAllowsRun) output.StartGeneration();
        else output.StopGeneration();
    }

    private sealed record FunctionGeneratorSettings(
        string? StartStopPropertyName,
        List<FunctionOutputSettings>? Outputs);

    /// <summary>Stores the persisted settings for one waveform output.</summary>
    /// <param name="PropertyName">Destination property that receives generated samples.</param>
    /// <param name="Waveform">Waveform or noise distribution to generate.</param>
    /// <param name="Frequency">Fallback frequency in hertz.</param>
    /// <param name="Amplitude">Fallback waveform amplitude.</param>
    /// <param name="Offset">Fallback waveform offset.</param>
    /// <param name="UpdateIntervalMilliseconds">Fallback interval between samples in milliseconds.</param>
    /// <param name="FrequencyPropertyName">Optional numeric property bound to frequency.</param>
    /// <param name="AmplitudePropertyName">Optional numeric property bound to amplitude.</param>
    /// <param name="OffsetPropertyName">Optional numeric property bound to offset.</param>
    /// <param name="UpdateIntervalPropertyName">Optional numeric property bound to the sample interval.</param>
    /// <param name="RunningPropertyName">Optional Boolean property that controls this output.</param>
    /// <param name="AdditionalDestinations">Additional destination property names.</param>
    /// <param name="DestinationSettings">Optional per-destination waveform and amplitude settings.</param>
    public sealed record FunctionOutputSettings(
        string PropertyName,
        SignalWaveform Waveform,
        double Frequency,
        double Amplitude,
        double Offset,
        int UpdateIntervalMilliseconds,
        string? FrequencyPropertyName = null,
        string? AmplitudePropertyName = null,
        string? OffsetPropertyName = null,
        string? UpdateIntervalPropertyName = null,
        string? RunningPropertyName = null,
        List<string>? AdditionalDestinations = null,
        List<FunctionDestinationSettings>? DestinationSettings = null);

    /// <summary>Stores an additional output's waveform, amplitude, and offset.</summary>
    public sealed record FunctionDestinationSettings(bool UseChannelSettings, SignalWaveform Waveform, double Amplitude, string? AmplitudePropertyName,
        double? Offset = null, string? OffsetPropertyName = null);
}

/// <summary>Defines the function-generator option shown by the host when adding a document item.</summary>
public class FunctionGeneratorCreator : TreeItemOption
{
    /// <summary>Creates the function-generator option using the host's service provider.</summary>
    /// <param name="serviceProvider">Services used by the host when constructing the option.</param>
    public FunctionGeneratorCreator(IServiceProvider serviceProvider)
        : base(jsonkey, "FunctionGenerator", "Properties", "Generate waveforms into properties", 
            GetIcon(),
            serviceProvider)
    {
    }

    internal static string jsonkey = "functiongenerator";

    internal static ImageSource GetIcon()
    {
        var uri = new Uri("pack://application:,,,/FunctionGenerator.UI;component/Resources/FunctionGenerator.ico", UriKind.Absolute);

        return new BitmapImage(uri);
    }

}
