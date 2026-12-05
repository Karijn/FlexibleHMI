using System.Windows.Media;

namespace OscilloscopeControl;

/// <summary>One drawn channel: display settings plus the recent samples, accessed on the UI thread only.</summary>
public sealed class ScopeTrace
{
    private const int MaxSamples = 20000;
    private readonly List<(double Time, double Value)> _samples = [];

    public string Name { get; set; } = "";
    public Color Color { get; set; } = Colors.Lime;
    public Brush? Brush { get; set; }
    /// <summary>Added to the signal before scaling, in signal units.</summary>
    public double Offset { get; set; }
    /// <summary>Signal units per vertical division; always greater than zero.</summary>
    public double Amplitude { get; set; } = 1;
    public IReadOnlyList<(double Time, double Value)> Samples => _samples;

    public void Add(double time, double value)
    {
        _samples.Add((time, value));
        if (_samples.Count > MaxSamples) _samples.RemoveRange(0, _samples.Count - MaxSamples);
    }

    public void TrimBefore(double time)
    {
        int count = 0;
        while (count < _samples.Count - 1 && _samples[count + 1].Time < time) count++;
        if (count > 0) _samples.RemoveRange(0, count);
    }

    public void Clear() => _samples.Clear();
}
