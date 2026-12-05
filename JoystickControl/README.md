# JoystickControl

A two-axis joystick pad built on `BaseControl` (kind key `joystick`, group "Controls"). It loads as an add-in from the `Addins` folder.

## Behaviour
- Default size is square (200 x 200). Width and height are no longer bound to the global defaults, so any aspect ratio can be set.
- Drag the knob with the mouse. Arrow keys move by the keyboard step, Home returns to the center. Y grows upward.
- With return-to-center enabled, the knob moves back to the center at the return speed (units/sec) after release.
- The optional scale shows X/Y lines or circles around the center, with the given number of scale steps.

## Settings (all bindable to Variable Manager variables)
| Setting | Default |
|---|---|
| Value X / Value Y (variable names) | none |
| Minimum / Maximum X, Minimum / Maximum Y | -100 / 100 |
| Keyboard step | 1 |
| Center X / Center Y | 0 |
| Return to center / Return speed | off / 100 |
| Show scale / Scale style (Lines, Circles) / Scale steps (1-50) | off / Lines / 4 |
| Knob color / Scale color | DarkOrange / Gray |

Knob and scale colors can bind to Color or Brush variables, including gradients. Direct colors keep the original shading; brush opacity is preserved when the scale and connector are dimmed. Invalid bound values fall back to the stored literal. Older documents load with defaults.
