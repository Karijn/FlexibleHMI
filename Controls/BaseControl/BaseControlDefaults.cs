using System.Windows;
using Controls.Interfaces;
using VariabeleManager.Interfaces;

namespace Controls.UI;

/// <summary>Default Variable Manager variables that new base controls bind their settings to.</summary>
public static class BaseControlDefaults
{
    public const string Prefix = "Global_";

    private static readonly string DefaultFont = SystemFonts.MessageFontFamily.Source;

    private static readonly (string Setting, object Value)[] Definitions =
    [
        (nameof(BaseControlViewModel.TitleFont), DefaultFont),
        (nameof(BaseControlViewModel.TitleFontSize), 16d),
        (nameof(BaseControlViewModel.TitlePlacement), nameof(CaptionPlacement.AboveLeft)),
        (nameof(BaseControlViewModel.TitleColor), System.Drawing.Color.Black),
        (nameof(BaseControlViewModel.SubTitleFont), DefaultFont),
        (nameof(BaseControlViewModel.SubTitleFontSize), 12d),
        (nameof(BaseControlViewModel.SubTitlePlacement), nameof(CaptionPlacement.AboveLeft)),
        (nameof(BaseControlViewModel.SubTitleColor), System.Drawing.Color.Black),
        (nameof(BaseControlViewModel.BackgroundColor), System.Drawing.Color.Transparent),
        (nameof(BaseControlViewModel.DisabledBackgroundColor), System.Drawing.Color.LightGray),
        (nameof(BaseControlViewModel.BorderColor), System.Drawing.Color.Black),
        (nameof(BaseControlViewModel.BorderWidth), 1d),
        (nameof(BaseControlViewModel.BorderCornerRadius), 0d),
        (nameof(BaseControlViewModel.SelectedBorderColor), System.Drawing.Color.DodgerBlue),
        (nameof(BaseControlViewModel.ErrorBorderColor), System.Drawing.Color.Red),
        (nameof(BaseControlViewModel.SelectedBorderWidth), 2d),
        (nameof(BaseControlViewModel.ErrorBorderWidth), 2d),
        (nameof(BaseControlViewModel.Width), 200d),
        (nameof(BaseControlViewModel.Height), 100d),
        (nameof(BaseControlViewModel.KeepAspectRatio), false)
    ];

    /// <summary>Settings that have a default Variable Manager variable.</summary>
    public static IEnumerable<string> Settings => Definitions.Select(item => item.Setting);

    public static string GetPropertyName(string setting) => Prefix + setting;

    /// <summary>Adds any missing default variables without overwriting existing ones.</summary>
    public static void EnsureDefaults(IVariableHandler variables)
    {
        ArgumentNullException.ThrowIfNull(variables);
        foreach (var (setting, value) in Definitions)
        {
            var name = GetPropertyName(setting);
            switch (value)
            {
                case string text: variables.TryAdd(name, text); break;
                case double number: variables.TryAdd(name, number); break;
                case bool flag: variables.TryAdd(name, flag); break;
                case System.Drawing.Color color: variables.TryAdd(name, color); break;
            }
        }
    }
}
