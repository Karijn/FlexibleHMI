# Analog VU meter

Add **Analog VU Meter** from the Controls group in the document tree. The control defaults to 240 × 240 and can be resized to any aspect ratio using the BaseControl size settings. BaseControl settings, including grid-cell fitting, captions and appearance, remain available.

Each active channel has its own shaded analog dial with a color-matched needle hub and an optional peak marker on the scale. Configure 1–32 channels directly or through Variable Manager. The add and remove buttons work when the count is direct. Inactive channels are retained while editing, but only channels active at save time are saved; increasing the count after reopening creates new default channels. This also applies when the count is property-driven. Copies retain the current inactive channel settings. Each channel has a signal, name (empty hides it), color, offset, positive amplitude, peak visibility, hold time and fall speed. The displayed value is `(signal + offset) / amplitude`, clamped to 0–1. Peak markers rise immediately, hold for the specified seconds, then fall at the specified full scales per second.

Each channel color can bind to a Color or Brush variable, including gradients. Brushes paint the scale, needle, peak, hub, and label; direct colors retain the shaded hub.

Every channel setting and the channel count can use a direct value or a Variable Manager property. Invalid or unavailable property values show a message and use the saved direct fallback. Settings and bindings are saved with the document; live levels and peaks are not. The meter reuses the VU meter channel model, timing and persistence from the VuMeterControl project.
