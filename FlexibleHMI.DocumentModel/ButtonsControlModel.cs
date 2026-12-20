using System.Globalization;
using System.Text.Json;
using VariabeleManager.Interfaces;

namespace FlexibleHMI.DocumentModel;

/// <summary>Runtime state for a saved WPF Buttons control. Configuration is not modified.</summary>
public sealed class ButtonsControlModel
{
    private static readonly string[] Directions = ["Horizontal", "Vertical"];
    internal static readonly string[] Positions = ["TopLeft", "TopCenter", "TopRight", "MiddleLeft", "MiddleCenter", "MiddleRight", "BottomLeft", "BottomCenter", "BottomRight"];
    private static readonly string[] Alignments = ["Left", "Center", "Right"];
    private readonly IVariableHandler _variables;
    private readonly HmiValueSource _channelCount;
    private readonly HmiValueSource _columnCount;
    private readonly HmiValueSource _direction;
    private readonly HmiValueSource _ledSize, _ledPosition, _textAlignment;
    private readonly List<ButtonChannelModel> _channels;

    private ButtonsControlModel(IVariableHandler variables, HmiValueSource channelCount, HmiValueSource columnCount, HmiValueSource direction, HmiValueSource ledSize, HmiValueSource ledPosition, HmiValueSource textAlignment, List<ButtonChannelModel> channels)
    {
        _variables = variables;
        _channelCount = channelCount;
        _columnCount = columnCount;
        _direction = direction;
        _ledSize = ledSize;
        _ledPosition = ledPosition;
        _textAlignment = textAlignment;
        _channels = channels;
    }

    public static ButtonsControlModel Load(JsonElement data, IVariableHandler variables)
    {
        ArgumentNullException.ThrowIfNull(variables);
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("Base", out var baseData) || baseData.ValueKind != JsonValueKind.Object ||
            !data.TryGetProperty("Channels", out var channels) || channels.ValueKind != JsonValueKind.Array || channels.GetArrayLength() is < 1 or > 32)
            throw new InvalidDataException("Invalid Buttons control settings.");
        var result = new ButtonsControlModel(variables, Required(data, "ChannelCount"), Optional(data, "ColumnCount", "1"), Optional(data, "FillDirection", "Horizontal"), Optional(data, "LedSize", "14"),
            Optional(data, "LedPosition", "MiddleRight"), Optional(data, "TextAlignment", "Left"),
            channels.EnumerateArray().Select((channel, index) => ButtonChannelModel.Load(channel, variables, index + 1)).ToList());
        foreach (var channel in result._channels) channel.Read();
        result.Refresh();
        return result;
    }

    internal static HmiValueSource Required(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) ? HmiValueSource.Read(value) : throw new InvalidDataException($"Missing Buttons setting '{name}'.");

    internal static HmiValueSource Optional(JsonElement parent, string name, string fallback) =>
        parent.TryGetProperty(name, out var value) ? HmiValueSource.Read(value) : new HmiValueSource(fallback, "");

    /// <summary>Resolves the current channel layout and all active channel values.</summary>
    public ButtonsSnapshot Refresh()
    {
        var count = _channelCount.ResolveNumber(_variables, 1, 32, true);
        var columns = _columnCount.ResolveNumber(_variables, 1, 32, true);
        var direction = _direction.ResolveChoice(_variables, Directions);
        var ledSize = _ledSize.ResolveNumber(_variables, 1, 1000);
        var ledPosition = _ledPosition.ResolveChoice(_variables, Positions);
        var textAlignment = _textAlignment.ResolveChoice(_variables, Alignments);
        while (_channels.Count < (int)count.Value) _channels.Add(ButtonChannelModel.CreateDefault(_variables, _channels.Count + 1));
        return new ButtonsSnapshot((int)columns.Value, direction.Value, ledSize.Value, ledPosition.Value, textAlignment.Value, _channels.Take((int)count.Value).Select(channel => channel.Read()).ToArray(),
            new[] { count.Status, columns.Status, direction.Status, ledSize.Status, ledPosition.Status, textAlignment.Status }.Where(status => status is not null).Select(status => status!).ToArray());
    }

    public string? Press(int index)
    {
        var snapshot = Refresh();
        if (index < 0 || index >= snapshot.Channels.Count) throw new ArgumentOutOfRangeException(nameof(index));
        return _channels[index].Press();
    }
}

public sealed record ButtonsSnapshot(int Columns, string Direction, double LedSize, string LedPosition, string TextAlignment, IReadOnlyList<ButtonChannelSnapshot> Channels, IReadOnlyList<string> Status);
public sealed record ButtonChannelSnapshot(string Name, int State, int StateCount, bool ShowLed, System.Drawing.Color Color, System.Drawing.Color LedColor, System.Drawing.Color? TextColor, string FontFamily, double FontSize, string TextPosition, IReadOnlyList<string> Status);

internal sealed class ButtonChannelModel
{
    private readonly IVariableHandler _variables;
    private readonly HmiValueSource _name, _stateCount, _showLed, _color, _selectedColor, _unselectedColor, _fontFamily, _fontSize, _textPosition;
    private readonly List<HmiValueSource> _stateColors;
    private readonly bool _useStateTextColors;
    private HmiValueSource _state;

    private ButtonChannelModel(IVariableHandler variables, HmiValueSource name, HmiValueSource stateCount, HmiValueSource state, HmiValueSource showLed,
        HmiValueSource color, HmiValueSource selectedColor, HmiValueSource unselectedColor, HmiValueSource fontFamily, HmiValueSource fontSize, HmiValueSource textPosition, bool useStateTextColors, List<HmiValueSource> stateColors)
    {
        _variables = variables;
        _name = name;
        _stateCount = stateCount;
        _state = state;
        _showLed = showLed;
        _color = color;
        _selectedColor = selectedColor;
        _unselectedColor = unselectedColor;
        _fontFamily = fontFamily;
        _fontSize = fontSize;
        _textPosition = textPosition;
        _useStateTextColors = useStateTextColors;
        _stateColors = stateColors;
    }

    internal static ButtonChannelModel CreateDefault(IVariableHandler variables, int number) => new(variables,
        new($"Button {number}", ""), new("2", ""), new("0", ""), new("True", ""), new("LightGray", ""),
        new("Black", ""), new("Black", ""), new("Segoe UI", ""), new("12", ""), new("MiddleLeft", ""), false, [new("Gray", ""), new("LimeGreen", "")]);

    internal static ButtonChannelModel Load(JsonElement data, IVariableHandler variables, int number)
    {
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("States", out var states) || states.ValueKind != JsonValueKind.Array || states.GetArrayLength() is < 1 or > 16)
            throw new InvalidDataException($"Invalid settings for button {number}.");
        bool useStateTextColors = false;
        if (data.TryGetProperty("UseStateTextColors", out var useColors))
        {
            if (useColors.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) throw new InvalidDataException($"Invalid text color setting for button {number}.");
            useStateTextColors = useColors.GetBoolean();
        }
        var colors = states.EnumerateArray().Select(HmiValueSource.Read).ToList();
        foreach (var color in colors) color.ResolveColor(variables);
        return new ButtonChannelModel(variables, ButtonsControlModel.Required(data, "Name"), ButtonsControlModel.Required(data, "StateCount"),
            ButtonsControlModel.Required(data, "State"), ButtonsControlModel.Required(data, "ShowLed"), ButtonsControlModel.Required(data, "Color"),
            ButtonsControlModel.Optional(data, "SelectedTextColor", "Black"), ButtonsControlModel.Optional(data, "UnselectedTextColor", "Black"),
            ButtonsControlModel.Optional(data, "FontFamily", "Segoe UI"), ButtonsControlModel.Optional(data, "FontSize", "12"), ButtonsControlModel.Optional(data, "TextPosition", "MiddleLeft"), useStateTextColors, colors);
    }

    internal ButtonChannelSnapshot Read()
    {
        var name = _name.ResolveString(_variables);
        var count = _stateCount.ResolveNumber(_variables, 1, 16, true);
        var state = _state.ResolveNumber(_variables, 0, 15, true, true);
        var led = _showLed.ResolveBoolean(_variables);
        var color = _color.ResolveColor(_variables);
        var selected = _selectedColor.ResolveColor(_variables);
        var unselected = _unselectedColor.ResolveColor(_variables);
        var fontFamily = _fontFamily.ResolveString(_variables);
        var fontSize = _fontSize.ResolveNumber(_variables, 1, 200);
        var textPosition = _textPosition.ResolveChoice(_variables, ButtonsControlModel.Positions);
        int effectiveState = Math.Min((int)state.Value, (int)count.Value - 1);
        while (_stateColors.Count < (int)count.Value) _stateColors.Add(new HmiValueSource(_stateColors.Count == 0 ? "Gray" : "LimeGreen", ""));
        var ledColor = _stateColors[effectiveState].ResolveColor(_variables);
        var statuses = new[] { name.Status, count.Status, state.Status, led.Status, color.Status, selected.Status, unselected.Status, ledColor.Status, fontFamily.Status, fontSize.Status, textPosition.Status }.Where(status => status is not null).Select(status => status!).ToList();
        if (state.Value >= count.Value) statuses.Add("State exceeds the configured state count; showing the last state.");
        return new(name.Value, effectiveState, (int)count.Value, led.Value, color.Value, ledColor.Value,
            _useStateTextColors ? (effectiveState == 0 ? unselected.Value : selected.Value) : null, fontFamily.Value, fontSize.Value, textPosition.Value, statuses);
    }

    internal string? Press()
    {
        var current = Read();
        var next = (current.State + 1) % current.StateCount;
        var name = _state.PropertyName;
        if (name.Length == 0)
        {
            _state = _state with { Text = next.ToString(CultureInfo.InvariantCulture) };
            return null;
        }
        if (VariabeleBinding.TryGet<bool>(_variables, name, out var boolean))
        {
            if (current.StateCount < 2) return "A Boolean state requires at least two states; state was not changed.";
            return VariabeleBinding.TrySet(_variables, name, !boolean) ? null : $"Property '{name}' could not be written.";
        }
        var resolved = _state.ResolveNumber(_variables, 0, 15, true, true);
        var written = resolved.Status is null &&
            (VariabeleBinding.TryGet<int>(_variables, name, out _) ? VariabeleBinding.TrySet(_variables, name, next) :
             VariabeleBinding.TryGet<double>(_variables, name, out _) && VariabeleBinding.TrySet(_variables, name, (double)next));
        return written ? null : $"Property '{name}' must be an existing writable Boolean or whole-number numeric state; state was not changed.";
    }
}
