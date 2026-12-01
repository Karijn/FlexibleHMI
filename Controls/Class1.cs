using System.Windows.Media;

namespace Controls;

public class Class1
{

}

public class GlobalConstants
{
    private static readonly string[] InstalledFonts = Fonts.SystemFontFamilies.Select(font => font.Source).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(font => font, StringComparer.CurrentCultureIgnoreCase).ToArray();
    private static readonly string[] Placements = ["Above left", "Above center", "Above right", "Below left", "Below center", "Below right"];

    //public IEnumerable<string> FontChoices => InstalledFonts.Append(Font).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(font => font, StringComparer.CurrentCultureIgnoreCase);
    //public IEnumerable<string> PlacementChoices => Placements;

}
