using CommunityToolkit.Mvvm.ComponentModel;

namespace FunctionGenerator.ViewModels;

/// <summary>A property receiving samples from a waveform channel.</summary>
public partial class FunctionDestination : ObservableObject
{
    /// <summary>Creates a destination with the given property name.</summary>
    public FunctionDestination(string propertyName = "") => PropertyName = propertyName;

    /// <summary>Gets or sets the destination property name.</summary>
    [ObservableProperty]
    private string _propertyName = string.Empty;

    /// <summary>Gets or sets the independent waveform.</summary>
    [ObservableProperty]
    private SignalWaveform _waveform = SignalWaveform.Sinus;

    /// <summary>Gets or sets the independent amplitude fallback.</summary>
    [ObservableProperty]
    private double _amplitude = 1;

    /// <summary>Gets or sets the optional property supplying the independent amplitude.</summary>
    [ObservableProperty]
    private string _amplitudePropertyName = string.Empty;

    /// <summary>Gets or sets the output offset fallback.</summary>
    [ObservableProperty]
    private double _offset;

    /// <summary>Gets or sets the optional property supplying the output offset.</summary>
    [ObservableProperty]
    private string _offsetPropertyName = string.Empty;

    /// <summary>Gets the available waveform shapes.</summary>
    public IReadOnlyList<SignalWaveform> Waveforms { get; } = Enum.GetValues<SignalWaveform>();
}
