using System.Text.Json;
using VariabeleManager.Interfaces;

namespace FlexibleHMI.DocumentModel;

/// <summary>Resolves the saved settings of a multi-channel VU meter.</summary>
public sealed class VuMeterModel
{
    private static readonly string[] Palette = ["LimeGreen", "Cyan", "Orange", "Magenta", "Yellow", "Red"];
    private readonly IVariableHandler _variables;
    private readonly HmiValueSource _count, _segments;
    private readonly List<Channel> _channels;

    private VuMeterModel(IVariableHandler variables, HmiValueSource count, HmiValueSource segments, List<Channel> channels)
    { _variables = variables; _count = count; _segments = segments; _channels = channels; }

    public static VuMeterModel Load(JsonElement data, IVariableHandler variables)
    {
        ArgumentNullException.ThrowIfNull(variables);
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("Base", out var baseData) || baseData.ValueKind != JsonValueKind.Object ||
            !data.TryGetProperty("Channels", out var channels) || channels.ValueKind != JsonValueKind.Array || channels.GetArrayLength() is < 1 or > 32)
            throw new InvalidDataException("Invalid VU meter settings.");
        var model = new VuMeterModel(variables, Required(data, "ChannelCount"), Optional(data, "Segments", "20"),
            channels.EnumerateArray().Select(Channel.Load).ToList());
        foreach (var channel in model._channels) channel.Read(variables);
        _ = model.Read();
        return model;
    }

    private static HmiValueSource Required(JsonElement data, string name) =>
        data.TryGetProperty(name, out var value) ? HmiValueSource.Read(value) : throw new InvalidDataException($"Missing VU meter setting '{name}'.");
    private static HmiValueSource Optional(JsonElement data, string name, string fallback) =>
        !data.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null ? new HmiValueSource(fallback, "") : HmiValueSource.Read(value);

    public VuMeterSnapshot Read()
    {
        var count = _count.ResolveNumber(_variables, 1, 32, true);
        var segments = _segments.ResolveNumber(_variables, 1, 200, true);
        var messages = new List<string>();
        if (count.Status is not null) messages.Add($"Channel count: {count.Status}");
        if (segments.Status is not null) messages.Add($"Segments: {segments.Status}");
        while (_channels.Count < (int)count.Value) _channels.Add(Channel.Default(_channels.Count));
        var result = _channels.Take((int)count.Value).Select(channel => channel.Read(_variables)).ToArray();
        return new VuMeterSnapshot((int)segments.Value, result, messages);
    }

    private sealed record Stop(HmiValueSource Level, HmiValueSource Color);
    private sealed record Channel(HmiValueSource Name, HmiValueSource Color, HmiValueSource Signal, HmiValueSource Offset, HmiValueSource Amplitude,
        HmiValueSource UseGradient, HmiValueSource ShowPeak, HmiValueSource PeakHold, HmiValueSource PeakFallSpeed,
        HmiValueSource PeakFallSpeedIncrement, HmiValueSource PeakLedSpeedIncrement, HmiValueSource PeakCount,
        HmiValueSource PeakThickness, HmiValueSource PeakFallRows, IReadOnlyList<Stop> Stops)
    {
        public static Channel Default(int index) => new(new($"Channel {index + 1}", ""), new(Palette[index % Palette.Length], ""), new("0", ""), new("0", ""), new("1", ""), new("False", ""), new("True", ""), new("1", ""), new("0.5", ""), new("0.1", ""), new("0.1", ""), new("1", ""), new("1", ""), new("1", ""), DefaultStops());
        private static Stop[] DefaultStops() => [new(new("0", ""), new("LimeGreen", "")), new(new("0.5", ""), new("Yellow", "")), new(new("1", ""), new("Red", ""))];
        public static Channel Load(JsonElement data)
        {
            if (data.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Invalid VU meter channel.");
            IReadOnlyList<Stop> stops = DefaultStops();
            if (data.TryGetProperty("GradientStops", out var saved) && saved.ValueKind != JsonValueKind.Null)
            {
                if (saved.ValueKind != JsonValueKind.Array || saved.GetArrayLength() is < 2 or > 16) throw new InvalidDataException("Invalid VU meter gradient stops.");
                stops = saved.EnumerateArray().Select(stop => stop.ValueKind == JsonValueKind.Object
                    ? new Stop(Required(stop, "Level"), Required(stop, "Color")) : throw new InvalidDataException("Invalid VU meter gradient stop.")).ToArray();
            }
            return new(Required(data, "Name"), Required(data, "Color"), Required(data, "Signal"), Required(data, "Offset"), Required(data, "Amplitude"),
                Optional(data, "UseGradient", "False"), Optional(data, "ShowPeak", "True"), Optional(data, "PeakHold", "1"), Optional(data, "PeakFallSpeed", "0.5"),
                Optional(data, "PeakFallSpeedIncrement", "0"), Optional(data, "PeakLedSpeedIncrement", "0.1"), Optional(data, "PeakCount", "1"),
                Optional(data, "PeakThickness", "1"), Optional(data, "PeakFallRows", "1"), stops);
        }
        public VuMeterChannelSnapshot Read(IVariableHandler variables)
        {
            var messages = new List<string>();
            T Value<T>(string label, HmiSourceResult<T> result) { if (result.Status is not null) messages.Add($"{label}: {result.Status}"); return result.Value; }
            var name = Value("Name", Name.ResolveString(variables));
            var color = Value("Color", Color.ResolveColor(variables));
            double signal = Value("Signal", Signal.ResolveNumber(variables, -1e12, 1e12));
            double offset = Value("Offset", Offset.ResolveNumber(variables, -1e12, 1e12));
            double amplitude = Value("Amplitude", Amplitude.ResolveNumber(variables, 1e-9, 1e12));
            bool useGradient = Value("Gradient", UseGradient.ResolveBoolean(variables));
            bool showPeak = Value("Peak visibility", ShowPeak.ResolveBoolean(variables));
            double peakHold = Value("Peak hold", PeakHold.ResolveNumber(variables, 0, 3600));
            double peakFallSpeed = Value("Peak fall speed", PeakFallSpeed.ResolveNumber(variables, 0.001, 1000));
            double peakFallSpeedIncrement = Value("Extra peak speed increment", PeakFallSpeedIncrement.ResolveNumber(variables, 0, 1000));
            double peakLedSpeedIncrement = Value("Peak LED separation speed", PeakLedSpeedIncrement.ResolveNumber(variables, 0, 1000));
            int peakCount = (int)Value("Peak count", PeakCount.ResolveNumber(variables, 1, 16, true));
            int peakThickness = (int)Value("Peak thickness", PeakThickness.ResolveNumber(variables, 1, 200, true));
            int peakFallRows = (int)Value("Peak fall rows", PeakFallRows.ResolveNumber(variables, 1, 200, true));
            var stops = Stops.Select((stop, index) => new VuMeterStop(
                Value($"Gradient {index + 1} level", stop.Level.ResolveNumber(variables, 0, 1)),
                Value($"Gradient {index + 1} color", stop.Color.ResolveColor(variables)))).OrderBy(stop => stop.Level).ToArray();
            return new VuMeterChannelSnapshot(name, color, Math.Clamp((signal + offset) / amplitude, 0, 1), useGradient ? stops : [], messages,
                showPeak, peakHold, peakFallSpeed, PeakFallSpeedIncrement: peakFallSpeedIncrement, PeakLedSpeedIncrement: peakLedSpeedIncrement,
                PeakCount: peakCount, PeakThickness: peakThickness, PeakFallRows: peakFallRows);
        }
    }
}

public sealed record VuMeterStop(double Level, System.Drawing.Color Color);
public sealed record VuMeterChannelSnapshot(string Name, System.Drawing.Color Color, double Level, IReadOnlyList<VuMeterStop> Gradient, IReadOnlyList<string> Status,
    bool ShowPeak = true, double PeakHoldSeconds = 1, double PeakFallSpeed = 0.5, double PeakFallSpeedIncrement = 0,
    double PeakLedSpeedIncrement = 0.1, int PeakCount = 1, int PeakThickness = 1, int PeakFallRows = 1, double PeakLevel = 0)
{
    public IReadOnlyList<int> PeakRows { get; init; } = Array.Empty<int>();
}
public sealed record VuMeterSnapshot(int Segments, IReadOnlyList<VuMeterChannelSnapshot> Channels, IReadOnlyList<string> Status);
