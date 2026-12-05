# Buttons control

The column count (1–32) can be entered directly or bound to a numeric Variable Manager property. Fill direction is `Horizontal` (across rows) or `Vertical` (down columns), and can be bound to a string variable (case-insensitive). The grid has equal-size cells and uses enough rows for the active buttons; unused cells remain at the end. Invalid bindings report a status and use the direct value. New and existing documents default to one column and horizontal fill.

Add **Buttons** from the Controls group in the document tree. Its default size is 240 by 240; width and height can be changed independently using the Base Control settings. The optional grid-cell fit preserves the chosen aspect ratio.

Buttons retain their configured color and show hover, pressed, keyboard-focus and disabled feedback. Label color is chosen for contrast against the button color, with translucent colors displayed over the system control background.

**LED diameter** applies to all channels in the control. Set it directly or bind it to a numeric Variable Manager property or struct field. It accepts values from 1 to 1000 device-independent units and defaults to 14 for new and existing documents. LEDs scale down when button space is insufficient; grid-cell fit may also scale the entire control. Invalid values report an error and use the direct fallback.

**LED position** is one control-wide setting: TopLeft, TopCenter, TopRight, MiddleLeft, MiddleCenter, MiddleRight (default), BottomLeft, BottomCenter or BottomRight. It can be chosen directly or bound to a string property holding one of those names (case-insensitive); invalid values fall back to the direct choice.

Each channel also has **Font** (family name, default Segoe UI), **Font size** (1–200, default 12) and **Text position** (the same nine positions, default MiddleLeft). All three accept direct values or Variable Manager sources, and older documents load with the defaults. The LED and text share the button area, so choose different positions to avoid overlap.

**Text alignment** (Left, Center or Right; default Left) is one control-wide setting that aligns wrapped button text. It can be chosen directly or bound to a string property (case-insensitive); invalid values fall back to the direct choice.

Configure 1–32 channels using the count or the add/remove buttons. Each channel has a name, button color, 1–16 states, current state, and an optional LED with an individual color for every state. All settings accept direct values or Variable Manager sources, including struct fields. State numbers start at zero. Numeric states advance and wrap on each press. A bound state can be a writable Integer, whole-number Double, or Boolean; writes preserve the property's type. Boolean false and true correspond to states 0 and 1, and pressing toggles between them even if more states are configured. A Boolean button requires at least two states; a press with only one state reports an error and does not change the property. Failed or invalid writes are reported in the channel settings and the button tooltip. Other invalid sources report their fallback in the settings.

Reducing a channel or state count hides the excess entries but retains their configuration in the document and in copies. Increasing the count restores them. Add/remove buttons are available when the channel count is a direct value. State values outside the configured state count display the last state with a warning; the next press wraps to zero.

**Horizontal reference and stretch.** *LED reference* (Control or Text) and *Text reference* (Control or LED) choose what the horizontal LED/text position is relative to: the control width (default) or the other element, which then sits beside it on the side its position names, so they do not overlap. If the two follow each other, both fall back to the control width and a status message is shown. *Stretch LED* and *Stretch text* make the element fill its available width. All four settings can be set directly or bound to Variable Manager properties (references case-insensitive, stretch Boolean); invalid values fall back to the direct choice and older documents use the defaults.
