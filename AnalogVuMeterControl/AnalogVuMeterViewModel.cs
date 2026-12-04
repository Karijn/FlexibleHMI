using System.Text.Json;
using System.Windows.Media;
using FlexibleHMI.Interfaces;
using VariabeleManager.Interfaces;
using VuMeterControl;

namespace AnalogVuMeterControl;

/// <summary>Document settings and channel levels for an analog VU meter.</summary>
public sealed class AnalogVuMeterViewModel : VuMeterViewModel
{
    public AnalogVuMeterViewModel(IVariableHandler variables) : base(variables)
    {
        Name = "Analog VU Meter";
        Title = "Analog VU Meter";
        Description = "Multi-channel analog VU meter with peak indicators";
        Image = TreeItemOption.CreateDiamondImage(Colors.Goldenrod);
    }

    public override string Kind => "analog-vu-meter-control";

    public override JsonElement SaveDocumentData() => SaveDocumentData(includeInactiveChannels: false);

    public override TreeItemNode Copy()
    {
        var copy = new AnalogVuMeterViewModel(Variables!);
        copy.LoadDocumentData(SaveDocumentData(includeInactiveChannels: true));
        return Copy(copy);
    }
}
