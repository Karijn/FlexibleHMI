using System.Text.Json;
using FlexibleHMI.DocumentModel;
using VariabeleManager;
using VariabeleManager.Interfaces;

internal static class FlightInstrumentPortableChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static void Run()
    {
        var variables = new VariableHandler();
        variables.Set("pitch", 15);
        variables.Set("telemetry", new StructValue("T", new Dictionary<string, object?> { ["roll"] = -12.5d }));
        var settings = JsonSerializer.SerializeToElement(new
        {
            Base = new { PropertySources = new { Pitch = "pitch", Roll = "telemetry.roll", Heading = "missing" } },
            DirectValues = new { Pitch = 2.0, Roll = 3.0, Heading = 45.0, Airspeed = 100.0, Altitude = 1200.0, VerticalSpeed = -5.0 }
        });
        var model = FlightInstrumentModel.Load("pfd", settings, variables);
        var snapshot = model.Read();
        Check(snapshot.Kind == "pfd" && snapshot.Values.Count == 6, "all PFD fields loaded");
        Check(snapshot.Value("Pitch") == 15 && snapshot.Value("Roll") == -12.5 && snapshot.Value("Heading") == 45, "numeric and struct bindings with fallback");
        Check(snapshot.Value("Airspeed") == 100 && snapshot.Value("Altitude") == 1200 && snapshot.Value("VerticalSpeed") == -5, "direct PFD inputs");
        Check(snapshot.Status.Count == 1 && snapshot.Status[0].Contains("Heading") && snapshot.Status[0].Contains("missing"), "missing binding reported");
        variables.Set("pitch", double.NaN);
        variables.Set("missing", -90d);
        snapshot = model.Read();
        Check(snapshot.Value("Pitch") == 2 && snapshot.Value("Heading") == -90 && snapshot.Status.Count == 1 && snapshot.Status[0].Contains("Pitch"), "live update and nonfinite fallback");
        variables.Set("pitch", "invalid");
        Check(model.Read().Value("Pitch") == 2, "wrong type falls back");
        var compass = JsonSerializer.SerializeToElement(new { Base = new { }, DirectValues = new { Heading = -725.5 } });
        Check(FlightInstrumentModel.Load("compass", compass, variables).Read().Value("Heading") == -725.5, "compass direct heading retained");
        var attitude = JsonSerializer.SerializeToElement(new { Base = new { PropertySources = new { } }, DirectValues = new { Pitch = 110d, Roll = -22d } });
        var attitudeSnapshot = FlightInstrumentModel.Load("attitude-indicator", attitude, variables).Read();
        Check(attitudeSnapshot.Value("Pitch") == 110 && attitudeSnapshot.Value("Roll") == -22 && attitudeSnapshot.Status.Count == 0, "attitude direct values retained");
        var invalid = JsonSerializer.SerializeToElement(new { Base = new { }, DirectValues = new { Pitch = 1 } });
        try { FlightInstrumentModel.Load("attitude-indicator", invalid, variables); throw new Exception("missing roll accepted"); }
        catch (InvalidDataException) { }
        var invalidSource = JsonSerializer.SerializeToElement(new { Base = new { PropertySources = new { Heading = 1 } }, DirectValues = new { Heading = 0 } });
        try { FlightInstrumentModel.Load("compass", invalidSource, variables); throw new Exception("invalid source accepted"); }
        catch (InvalidDataException) { }
        Check(FlightInstrumentModel.Supports("pfd") && FlightInstrumentModel.Supports("compass") && FlightInstrumentModel.Supports("attitude-indicator") && !FlightInstrumentModel.Supports("unknown"), "instrument kind selection");
    }
}
