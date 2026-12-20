using System.Text.Json;
using FlexibleHMI.DocumentModel;
using VariabeleManager;
using VariabeleManager.Interfaces;

internal static class VuMeterPortableChecks
{
    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    public static void Run()
    {
        object Source(string text, string property = "") => new { Text = text, PropertyName = property };
        var variables = new VariableHandler();
        variables.Set("signal", 0.25d); variables.Set("channels", 2); variables.Set("segments", 10);
        variables.Set("gradient", true); variables.Set("color", System.Drawing.Color.Blue);
        var data = JsonSerializer.SerializeToElement(new
        {
            Base = new { }, ChannelCount = Source("1", "channels"), Segments = Source("20", "segments"),
            Channels = new[] { new { Name = Source("Left"), Color = Source("Red", "color"), Signal = Source("0", "signal"), Offset = Source("0.25"), Amplitude = Source("1"), UseGradient = Source("False", "gradient"), ShowPeak = Source("False"), PeakHold = Source("2.5"), PeakFallSpeed = Source("0.25"), PeakFallSpeedIncrement = Source("0.3"), PeakLedSpeedIncrement = Source("0.4"), PeakCount = Source("3"), PeakThickness = Source("4"), PeakFallRows = Source("2"),
                GradientStops = new[] { new { Level = Source("1"), Color = Source("Red") }, new { Level = Source("0"), Color = Source("Green") } } } }
        });
        var model = VuMeterModel.Load(data, variables);
        var snapshot = model.Read();
        Check(snapshot.Segments == 10 && snapshot.Channels.Count == 2, "bound counts and dynamically created channel");
        Check(snapshot.Channels[0].Name == "Left" && snapshot.Channels[0].Level == 0.5 && snapshot.Channels[0].Color.ToArgb() == System.Drawing.Color.Blue.ToArgb(), "signal calibration and color binding");
        Check(!snapshot.Channels[0].ShowPeak && snapshot.Channels[0].PeakHoldSeconds == 2.5 && snapshot.Channels[0].PeakFallSpeed == 0.25, "peak display and timing settings");
        Check(snapshot.Channels[0].PeakFallSpeedIncrement == 0.3 && snapshot.Channels[0].PeakLedSpeedIncrement == 0.4 && snapshot.Channels[0].PeakCount == 3 && snapshot.Channels[0].PeakThickness == 4 && snapshot.Channels[0].PeakFallRows == 2, "extended peak settings");
        Check(snapshot.Channels[0].Gradient.Count == 2 && snapshot.Channels[0].Gradient[0].Level == 0 && snapshot.Channels[1].Name == "Channel 2", "sorted gradient and default channel");
        variables.Set("signal", 100d); Check(model.Read().Channels[0].Level == 1, "level clamped to full scale");
        variables.Set("signal", "bad"); variables.Set("segments", 201);
        snapshot = model.Read();
        Check(snapshot.Channels[0].Level == .25 && snapshot.Segments == 20 && snapshot.Status.Count == 1 && snapshot.Channels[0].Status.Count == 1, "invalid bindings report and use direct values");
        var legacy = JsonSerializer.SerializeToElement(new { Base = new { }, ChannelCount = Source("1"), Channels = new[] { new { Name = Source("A"), Color = Source("Red"), Signal = Source("0"), Offset = Source("0"), Amplitude = Source("1") } } });
        var legacySnapshot = VuMeterModel.Load(legacy, variables).Read();
        Check(legacySnapshot is { Segments: 20, Channels.Count: 1 } && legacySnapshot.Channels[0].ShowPeak && legacySnapshot.Channels[0].PeakHoldSeconds == 1 && legacySnapshot.Channels[0].PeakFallSpeed == 0.5, "legacy default segments, gradient and peak behavior");
        Check(legacySnapshot.Channels[0].PeakFallSpeedIncrement == 0 && legacySnapshot.Channels[0].PeakLedSpeedIncrement == 0.1 && legacySnapshot.Channels[0].PeakCount == 1 && legacySnapshot.Channels[0].PeakThickness == 1 && legacySnapshot.Channels[0].PeakFallRows == 1, "legacy extended peak defaults");
        var invalid = JsonSerializer.SerializeToElement(new { Base = new { }, ChannelCount = Source("1"), Channels = new[] { new { Name = Source("A"), Color = Source("Red"), Signal = Source("0"), Offset = Source("0"), Amplitude = Source("0") } } });
        try { VuMeterModel.Load(invalid, variables); throw new Exception("invalid amplitude accepted"); } catch (InvalidDataException) { }
        var structure = new StructValue("T", new Dictionary<string, object?> { ["value"] = 0.6d });
        variables.Set("sensor", structure);
        var nested = JsonSerializer.SerializeToElement(new { Base = new { }, ChannelCount = Source("1"), Channels = new[] { new { Name = Source("A"), Color = Source("Red"), Signal = Source("0", "sensor.value"), Offset = Source("0"), Amplitude = Source("1") } } });
        Check(VuMeterModel.Load(nested, variables).Read().Channels[0].Level == .6, "struct field binding");
    }
}
