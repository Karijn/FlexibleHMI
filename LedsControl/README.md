# LEDs control

Add **LEDs** from the Controls group in the document tree. Its default size is 240 by 240; width and height are independently configurable. The optional grid-cell fit preserves the chosen aspect ratio.

In **Layout**, arrange channels horizontally or vertically, and choose one **LED position** and one **Text position** for all channels: TopLeft, TopCenter, TopRight, MiddleLeft, MiddleCenter, MiddleRight, BottomLeft, BottomCenter or BottomRight. Each channel's cell holds its LED and name at those positions, so choose different positions to avoid overlap. All three settings support direct dropdowns or string properties (including struct fields); property values are case-insensitive. Invalid values show a warning and use the direct selection. Existing documents default to horizontal with the LED at TopCenter and text at BottomCenter. The former four-way text placement setting is replaced by Text position and is not carried over.

**Text alignment** (Left, Center or Right; default Center) aligns wrapped channel names, and **Content alignment** (the same nine positions; default MiddleCenter) places each LED-and-text group within its grid cell. Both are control-wide and can be chosen directly or bound to string properties; invalid values fall back to the direct choice and older documents use the defaults.

Each channel also has a **Font** (family name, default Segoe UI) and **Font size** (1–200, default 12) for its name, both direct or bound to Variable Manager properties.

**LED diameter** sets the size of every LED in this control in device-independent units (1–1000, default 48), directly or from an Integer or Double property, including struct fields. Invalid values are reported and use the direct fallback. Indicators scale down if their cells are too small; grid-cell fit can also scale the entire control. Earlier documents use the default diameter, so their indicators may look smaller than before where they were automatically enlarged.

Configure 1–32 channels with the count or add/remove buttons. Each channel has a name, label color, 1–16 states, current state, and an LED color for each state. Every setting supports direct values or Variable Manager sources, including struct fields. State numbers start at zero. LEDs are display-only: they do not change or write the state when clicked. Integer, whole-number Double, and Boolean properties can drive the state; false maps to state 0 and true to state 1. Invalid property values report a warning and use the direct fallback. A state above the configured count displays the last state with a warning.

Label and state LED colors can bind to Color or Brush variables, including gradients. Direct colors retain the shaded LED lens; a bound brush is displayed directly.

Reducing a channel or state count hides excess entries but retains their configuration in documents and copies. Increasing the count restores them. Add/remove buttons are available when the channel count is a direct value.

**Horizontal reference and stretch.** *LED reference* (Control or Text) and *Text reference* (Control or LED) choose what the horizontal LED/text position is relative to: the control width (default) or the other element, which then sits beside it on the side its position names, so they do not overlap. If the two follow each other, both fall back to the control width and a status message is shown. *Stretch LED* and *Stretch text* make the element fill its available width. All four settings can be set directly or bound to Variable Manager properties (references case-insensitive, stretch Boolean); invalid values fall back to the direct choice and older documents use the defaults.
