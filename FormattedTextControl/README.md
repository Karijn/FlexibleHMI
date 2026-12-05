# Formatted text control

A multi-channel text display based on BaseControl. The default size is square; any other aspect ratio is possible through the control's Width and Height. Channels are stacked top to bottom.

The number of channels (1-16) and, per channel, the name, text, font, font size (1-200), weight, color, italic, and word wrap can use direct values or Variable Manager bindings. Weights: `ExtraThin`, `Thin`, `Light`, `Regular`, `Medium`, `SemiBold`, `Bold`, `ExtraBold` (bound strings are case-insensitive). Word wrap is on by default; when off, long text is trimmed with an ellipsis. The channel name identifies the channel in the editor and the property references; it is not drawn. Invalid bindings report a status and use the direct value.

Channel text colors can bind to Color or Brush variables, including gradients.

## Formatted variables

The text can contain `{variable}` or `{variable:format}`. The variable may be a top-level property or a struct field (for example `Motor.Speed`). The format is a standard or custom .NET format string for numbers, dates, and times (for example `{Speed:F1}`, `{Level:P0}`, `{Started:HH:mm:ss}`); it is ignored for strings and Booleans. Values use the current culture. Use `{{` and `}}` for literal braces. An unavailable variable, an invalid format, or an unclosed `{` is reported in the editor, and an unavailable or invalid placeholder shows `?`. The text itself can be bound to a string variable, and any placeholders in the resulting text are expanded. The display updates when any referenced variable changes, and the referenced variables appear in the property references.
