using System.IO;
using VariabeleManager.Interfaces;

namespace VuMeterControl;

/// <summary>A color at a normalized position in a channel's LED gradient.</summary>
public sealed class VuMeterGradientStop
{
    internal VuMeterGradientStop(IVariableHandler variables, Action changed, double level, string color)
    {
        Level = MeterSource.Number(variables, level, 0, 1, false, changed);
        Color = MeterSource.Color(variables, color, changed);
        Level.Refresh(); Color.Refresh();
    }

    public MeterSource Level { get; }
    public MeterSource Color { get; }
    internal sealed record Settings(MeterSource.Settings Level, MeterSource.Settings Color);
    internal Settings Save() => new(Level.Save(), Color.Save());
    internal static VuMeterGradientStop Restore(Settings? settings, IVariableHandler variables, Action changed)
    {
        if (settings is null) throw new InvalidDataException("Invalid VU meter gradient stop.");
        var stop = new VuMeterGradientStop(variables, changed, 0, "LimeGreen");
        stop.Level.Restore(settings.Level); stop.Color.Restore(settings.Color);
        return stop;
    }
}
