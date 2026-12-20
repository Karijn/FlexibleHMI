using System.Text.Json;
using FlexibleHMI.DocumentModel;
using VariabeleManager;
using VariabeleManager.Interfaces;

internal static class ButtonsPortableChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static object Source(string text, string property = "") => new { Text = text, PropertyName = property };
    private static object Channel(string state, string property = "", string count = "3") => new
    {
        Name = Source("Button"), Color = Source("LightGray"), StateCount = Source(count), State = Source(state, property),
        ShowLed = Source("True"), States = new[] { Source("Gray"), Source("LimeGreen") }
    };

    public static void Run()
    {
        var variables = new VariableHandler();
        variables.Set("i", 1);
        variables.Set("d", 2.0);
        variables.Set("b", true);
        variables.Set("count", 5);
        variables.Set("direction", "vertical");
        variables.Set("obj", new StructValue("T", new Dictionary<string, object?> { ["number"] = 1 }));
        var data = JsonSerializer.SerializeToElement(new
        {
            Base = new { }, ChannelCount = Source("6", "count"), ColumnCount = Source("2"), FillDirection = Source("Horizontal", "direction"),
            Channels = new[] { Channel("0"), Channel("0", "i"), Channel("0", "d"), Channel("0", "b"), Channel("0", "obj.number"), Channel("0", "missing") }
        });
        var original = data.GetRawText();
        var model = ButtonsControlModel.Load(data, variables);
        var snapshot = model.Refresh();
        Check(snapshot.Columns == 2 && snapshot.Direction == "Vertical" && snapshot.Channels.Count == 5, "layout and live channel count");
        Check(snapshot.Channels.Select(c => c.State).SequenceEqual(new[] { 0, 1, 2, 1, 1 }), "direct and bound values");
        Check(model.Press(0) is null && model.Refresh().Channels[0].State == 1, "direct state advances");
        Check(model.Press(1) is null && variables.Get<int>("i") == 2, "integer state preserves type");
        Check(model.Press(2) is null && variables.Get<double>("d") == 0, "double state wraps and preserves type");
        Check(model.Press(3) is null && !variables.Get<bool>("b"), "Boolean state toggles");
        Check(model.Press(4) is null && VariabeleBinding.TryGet<int>(variables, "obj.number", out var field) && field == 2, "structure field writes");
        variables.Set("count", 6);
        Check(model.Press(5) is not null && !variables.GetVariableNames().Contains("missing"), "missing bound state is not created");
        variables.Set("d", 0.5);
        Check(model.Press(2) is not null && variables.Get<double>("d") == 0.5, "fractional state cannot be written");
        variables.Set("count", 1);
        Check(model.Refresh().Channels.Count == 1, "channel count shrinks");
        variables.Set("count", 6);
        Check(model.Refresh().Channels[0].State == 1, "inactive channel state retained");
        variables.Set("count", 7);
        Check(model.Refresh().Channels[6].Name == "Button 7", "additional channels use defaults");
        Check(data.GetRawText() == original, "preview does not modify document JSON");

        var oneState = JsonSerializer.SerializeToElement(new { Base = new { }, ChannelCount = Source("1"), Channels = new[] { Channel("0", "b", "1") } });
        var boolean = ButtonsControlModel.Load(oneState, variables);
        Check(boolean.Press(0) is not null && !variables.Get<bool>("b"), "single-state Boolean is not changed");
        var invalidHidden = JsonSerializer.SerializeToElement(new { Base = new { }, ChannelCount = Source("1"), Channels = new[] { Channel("0"), Channel("bad") } });
        try { ButtonsControlModel.Load(invalidHidden, variables); throw new Exception("invalid hidden channel accepted"); }
        catch (InvalidDataException) { }

        variables.Set("face", System.Drawing.Color.Red);
        variables.Set("led", System.Drawing.Color.Blue);
        variables.Set("size", 20);
        variables.Set("ledPosition", " topcenter ");
        variables.Set("textPosition", "bottomright");
        variables.Set("font", "Arial");
        variables.Set("fontSize", 18);
        var styled = JsonSerializer.SerializeToElement(new
        {
            Base = new { }, ChannelCount = Source("1"), LedSize = Source("14", "size"),
            LedPosition = Source("MiddleRight", "ledPosition"), TextAlignment = Source("Center"),
            Channels = new[] { new
            {
                Name = Source("Styled"), Color = Source("LightGray", "face"), StateCount = Source("3"), State = Source("0"),
                ShowLed = Source("True"), States = new[] { Source("Gray"), Source("LimeGreen", "led") },
                FontFamily = Source("Segoe UI", "font"), FontSize = Source("12", "fontSize"), TextPosition = Source("MiddleLeft", "textPosition"),
                UseStateTextColors = true, SelectedTextColor = Source("White"), UnselectedTextColor = Source("Black")
            } }
        });
        var styledModel = ButtonsControlModel.Load(styled, variables);
        var first = styledModel.Refresh();
        Check(first.LedSize == 20 && first.Channels[0].Color.ToArgb() == System.Drawing.Color.Red.ToArgb() &&
            first.Channels[0].LedColor.ToArgb() == System.Drawing.Color.Gray.ToArgb() && first.Channels[0].TextColor?.ToArgb() == System.Drawing.Color.Black.ToArgb(), "direct and bound colors and size");
        Check(first.LedPosition == "TopCenter" && first.TextAlignment == "Center" && first.Channels[0].TextPosition == "BottomRight" &&
            first.Channels[0].FontFamily == "Arial" && first.Channels[0].FontSize == 18, "saved and bound placement and font");
        styledModel.Press(0);
        var second = styledModel.Refresh().Channels[0];
        Check(second.LedColor.ToArgb() == System.Drawing.Color.Blue.ToArgb() && second.TextColor?.ToArgb() == System.Drawing.Color.White.ToArgb(), "selected LED and text colors");
        variables.Set("led", "not a color");
        var fallbackColor = styledModel.Refresh().Channels[0];
        Check(fallbackColor.LedColor.ToArgb() == System.Drawing.Color.LimeGreen.ToArgb() && fallbackColor.Status.Any(s => s.Contains("led")), "invalid LED binding reports direct fallback");
        styledModel.Press(0);
        Check(styledModel.Refresh().Channels[0].LedColor.ToArgb() == System.Drawing.Color.LimeGreen.ToArgb(), "missing saved state color uses default");
        variables.Set("size", 0);
        var fallbackSize = styledModel.Refresh();
        Check(fallbackSize.LedSize == 14 && fallbackSize.Status.Any(s => s.Contains("size")), "invalid LED size reports fallback");
        variables.Set("ledPosition", "outside");
        variables.Set("fontSize", 201);
        variables.Set("textPosition", "outside");
        var fallbackLayout = styledModel.Refresh();
        Check(fallbackLayout.LedPosition == "MiddleRight" && fallbackLayout.Status.Any(s => s.Contains("ledPosition")) &&
            fallbackLayout.Channels[0].FontSize == 12 && fallbackLayout.Channels[0].TextPosition == "MiddleLeft" &&
            fallbackLayout.Channels[0].Status.Any(s => s.Contains("fontSize")) && fallbackLayout.Channels[0].Status.Any(s => s.Contains("textPosition")), "invalid layout bindings report direct fallbacks");
        var defaults = model.Refresh();
        Check(defaults.LedPosition == "MiddleRight" && defaults.TextAlignment == "Left" && defaults.Channels[0].FontSize == 12 &&
            defaults.Channels[0].FontFamily == "Segoe UI" && defaults.Channels[0].TextPosition == "MiddleLeft", "legacy layout defaults");
    }
}
