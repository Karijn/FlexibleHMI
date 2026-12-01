namespace VUMeter.UI;

internal sealed partial class LedBarViewModel
{
    public CaptionPlacementSource TitlePlacement { get; private set; } = null!;
    public CaptionPlacementSource SubtitlePlacement { get; private set; } = null!;
    private void InitializePlacement() { TitlePlacement = new(_variables, () => DocumentDataChanged?.Invoke(this, EventArgs.Empty)); SubtitlePlacement = new(_variables, () => DocumentDataChanged?.Invoke(this, EventArgs.Empty)); }
}
