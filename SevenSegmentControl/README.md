# 7-segment control

A multi-channel 7-segment display based on BaseControl. The default size is square; any other aspect ratio is possible through the control's Width and Height. Channels share the height equally, each showing its name followed by its value.

The number of channels (1-16) and, per channel, the name, value, number of digits (1-16), decimals, weight, color, and italic can use direct values or Variable Manager bindings. Weights: `ExtraThin`, `Thin`, `Light`, `Regular`, `Medium`, `SemiBold`, `Bold`, `ExtraBold` (bound strings are case-insensitive). Italic leans the digits to the right. Invalid bindings report a status and use the direct value. Unlit segments are drawn faintly.

Channel colors can bind to Color or Brush variables, including gradients, for both the name and digits. Faint unlit segments retain the supplied brush's opacity.

The value is right-aligned in the digit cells; the decimal point does not use a cell, and a minus sign uses one. A value that does not fit, or that is not finite, shows dashes. Inactive channels are retained and saved.
