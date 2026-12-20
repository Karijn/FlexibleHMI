# Flexible HMI

Flexible HMI is a plugin-based application for building documents with live properties, calculations, signal generators, and visual controls. The Variable Manager, Calculator, and Function Generator are available on their respective tabs.

## Reusing platform-independent components

`VariabeleManager.Interfaces` and `VariabeleManager` provide the variable contracts, store, and struct registry without a WPF dependency. `FunctionGenerator` provides waveform generation, and `FunctionGenerator.ViewModels` provides the output and destination view models. `CommunicationManager` provides serial and MQTT runtime services; `CommunicationManager.ViewModels` provides communication log state and filtering, mapping and review models, and direct-message history. `FlexibleHMI.DocumentProperties` resolves numeric and Boolean document bindings. `PointViewers.Core` provides point data parsing and point-set settings; `Inputs` provides numeric input validation and variable-reading rules. These projects target .NET 10 and can be referenced by other UI frameworks, including .NET MAUI. Create and update UI-bound view models on their owning UI thread; serial ports and MQTT networking also depend on platform capabilities.

The application host, shared document/add-in contracts, document-property view models, Calculator, Variable Manager editor, input and point-viewer view models, and top-level Function Generator and Communication Manager view models still depend on WPF; they are not yet reusable as MAUI components. Function-output and destination types moved to `FunctionGenerator.ViewModels`; communication log, mapping, review, and history types moved to `CommunicationManager.ViewModels`. Point data and settings types moved to the `PointViewers.Core` assembly without changing their namespace. Dependent add-ins need to update imports where necessary and rebuild.

## .NET MAUI scaffold

`FlexibleHMI.Maui` is a separate MAUI host; `VariabeleManager.Maui`, `Calculator.Maui`, and `FunctionGenerator.Maui` are feature UI libraries. The host provides tabs and registers one shared `IVariableHandler` and `IStructTypeRegistry` in `MauiProgram.cs`. Feature pages receive the shared variable store through constructor injection; replace or extend those pages and register additional services there when implementing the UI. The function generator library also references the portable output view models.

`FlexibleHMI.DocumentModel` provides a read-only version 1 HMI tree and retains the original JSON, including unknown item kinds and fields, when writing it back. The MAUI Document tab loads document variables and struct definitions into the shared store after validating them. It rejects invalid or unsupported records, including WPF Brush variables, rather than partially replacing the current store. Opening another document replaces the current variables after confirmation. The Variables tab lists and filters variables and supports adding, editing and deleting values; structures, arrays and matrices are edited as JSON. All variable changes are **in memory only** and are not saved to the HMI file.

Selecting a Buttons item opens a limited interactive preview with saved configuration and variable bindings. Fonts depend on availability on the target device. Boolean, Integer and whole-number Double state bindings can be written; direct state changes are temporary. The inspector also previews saved attitude indicators, compasses and primary flight displays. Numeric inputs resolve from the shared store with direct fallbacks and update while the preview is open. They are illustrations only, not certified flight instruments.

Saved 2D and 3D point viewers can be previewed with their point sets, colors, connection modes, camera bindings and live Matrix or vector-array sources. This is a read-only preview: camera gestures, fit/reset commands, editing and saving are not implemented. The reusable `VuMeter.Maui` control displays saved multi-channel VU meters with live channel, gradient and full peak indicator behavior. Brush bindings, base styling and settings editing are not implemented.

Selecting a Cell gridSelecting a Cell grid opens a read-only 600 x 600 preview of saved tracks, cells and child assignments, including live grid bindings. VU meters, point viewers, flight instruments and simplified interactive Buttons are shown inside their cells; nested grids open separately and unsupported children are labeled. This preview does not reproduce base-control appearance, child sizing or fit-to-cell behavior, overlapping cell-border precedence, or WPF grid guides exactly. Brush bindings fall back to colors with a status message; grid configuration cannot yet be edited or saved.

The MAUI Communication tab supports one manual MQTT connection with a single exact-topic, whole-payload variable mapping and one manual serial connection on Windows. Serial mappings use one `external-name=variable-name` line per variable; the send switch applies to all serial mappings. The serial runtime also matches unmapped external names to existing variables, while unknown names require review (not yet available in MAUI). Both connections can update the shared variables; the serial panel also sends direct lines. Connections persist while switching tabs and must be disconnected before opening another document. Settings and passwords are not saved or loaded from HMI documents; connections never start automatically. Serial review, per-mapping send settings, structured MQTT selectors, multiple simultaneous connections of the same kind and WPF connection-control bindings are not implemented. MQTT uses unencrypted TCP; use it only on a trusted network.

This is not yet a port of the WPF application: the Buttons preview uses simplified LED rendering and does not support relative LED/text placement, stretch, Brush variables, other saved styling, base-control settings or configuration editing; no document changes are saved. Text and LED can overlap. Other visual controls, document editing, calculator expressions and signal-generator controls are **not implemented**. Flight previews do not apply saved base appearance or edit instrument settings. Opening a document does not start any runtime behavior; interacting with a bound button in the preview can change an existing shared variable.

Install a .NET SDK compatible with .NET 10 and the MAUI workload and platform prerequisites. For example, on Windows build the unpackaged Windows app with:

```powershell
dotnet build FlexibleHMI.Maui\FlexibleHMI.Maui.csproj -f net10.0-windows10.0.19041.0
```

The projects also target Android, iOS, and Mac Catalyst where supported by the host. Android requires the Android SDK and MAUI Android workload; Apple targets require the relevant MAUI workload and Apple tooling on a Mac (or a paired Mac build host where supported). Configure signing and application identifiers before distributing an app.

## Document size and zoom

The **Document properties** tab sets the document width and height in WPF device-independent pixels. New documents and older documents without saved dimensions default to the primary screen size. Each dimension can use a positive finite Integer or Double from Variable Manager; its direct value is retained as a fallback if the variable is missing or invalid. Dimensions and variable sources are saved with the document.

**Document border and spacing** configures uniform margin, padding, border width, corner radius, and border, inner, and outer colors. Every document property can be bound to a Variable Manager source: spacing and border dimensions accept nonnegative finite Integer or Double values, boundary visibility accepts Boolean, and colors accept Color or Brush (including gradients). Direct inputs are shown when **Direct value** is selected. Their values remain saved as fallbacks when a variable is selected; unavailable or invalid sources report a status and use that fallback. Source names and direct values are saved with the document. The margin is inside the document size, outside the border; padding is inside the border around all document controls. When spacing or a border is configured, controls are clipped to the inner area, including rounded corners. Defaults are zero spacing and border width with transparent inner and outer colors, preserving older document appearance.

The **Main document** tab clips content to these dimensions. Enable **Show size boundaries** in Document properties to display a non-interactive outline around the document, including in full-screen mode; the setting is saved with the document and is off by default. Use its zoom slider and scrollbars to inspect the document at different scales, or select **Zoom to fit** to fit the whole document in the available viewport. Fit updates when the window or document size changes; clear it to return to the manual zoom. The manual zoom and zoom-to-fit setting are remembered when the application closes. Zoom does not change the saved document size.

Choose **View > Full screen** or press **Ctrl+E** to show the document without window borders or application headers. Press **Ctrl+E** again to return to editing mode. The application remembers its window size, maximized state, and full-screen mode when closed; exiting full screen restores the prior window state.

## Selecting document objects

Click an object in **Main document** to select it in the document tree and show its settings in the right panel. For grids and objects inside them, double-click instead; the object under the pointer is selected, or double-click an exposed part of a grid to select the grid itself. Clicking does not suppress the object's normal interaction, so a button or slider can still operate. Selection also works outside edit mode; the tree reflects it when the editing panel is shown again.

The right panel remembers which settings headers are expanded or collapsed when switching selections and after closing the application. This is a user preference shared by headers with the same text, not a document setting.

## Message popups

Manual saves show a temporary confirmation. Developers can call `MainWindow.ShowMessage(message, borderColor, displayDuration)` on the UI thread to show other messages, for example:

```csharp
mainWindow.ShowMessage("Connection established", Colors.Green, TimeSpan.FromSeconds(3));
```

Main-window document and settings errors, and file-dialog errors and validation failures, also show a red-bordered popup for six seconds while retaining their existing status text. Add-in errors remain in their respective inline status displays.

Messages stack vertically and fade in and out independently. The duration specifies the time fully visible; each fade takes an additional 250 ms. The duration must be nonnegative.

## Properties

Properties are named values shared by the calculator, function generator, communication manager, and controls. In **Variable Manager**, select **New variabele**, enter a name, choose a type and value, and select **Save variabele**. Select an existing variabele to edit or delete it. Variabele names are case-sensitive and must be unique. Values and struct definitions are saved with the document. For detailed instructions and add-in integration, see the [Variable Manager README](VariabeleManager/README.md).

| Type | Value and example |
| --- | --- |
| Integer | 32-bit integer, for example `42`. |
| Double | Finite floating-point number, for example `3.14`. |
| Boolean | Select or clear the **True** checkbox. |
| String | Text entered in the value field. |
| DateTime | Date and time, for example `2026-11-23T17:49:32`. |
| TimeSpan | Duration, for example `01:30:00`. |
| Color | A color name such as `Red`, or hex such as `#FF0000` or `#80FF0000` (alpha, red, green, blue). Colors are displayed as `#AARRGGBB`. |
| Brush | A solid, linear, or radial brush with editable gradient stops. |
| Struct | A value of a named struct type, entered as a JSON object. |
| Array | A typed array entered as a JSON array, for example `[1, 2, 3]`. |
| Matrix | Positive dimensions and a flat row-major array of finite Double values. |

The variabele editor parses scalar numeric and date/time input using the current culture. Color values inside JSON objects or arrays are JSON strings, for example `["Red", "#80FF0000"]`.

### Color picker control

Add a **Color picker** from the Controls list to select a color in the document. Its value can be direct or bound to a Color or solid Brush variable, including compatible struct fields. Changes flow in both directions. A solid brush retains its other settings when its color changes. Gradient and other non-solid brushes are not edited as colors; the control reports the unsupported value without replacing it. Configure gradients in Variable Manager instead.

Variable Manager includes built-in `Vector2` (`X`, `Y`) and `Vector3` (`X`, `Y`, `Z`) struct types. Their fields are Double values; these definitions cannot be edited or removed. It also supports top-level Matrix properties using `{"Rows":2,"Columns":2,"Values":[1,2,3,4]}`; dimensions are positive, values are finite and row-major, and a matrix is limited to 1,000,000 elements. Matrices are not struct fields or array elements.

The **Point viewers** controls display multiple live collections as 2D or 3D points. Bind each set to `Vector2[]`/`Vector3[]` or a two-/three-column Matrix, or enter direct JSON. Sets can render as points, polylines, or closed filled planes and have independent names, colors, point sizes, and line widths. Wheel zooms; left/middle drag pans and right drag rotates in 2D; left/right drag orbits and middle drag pans in 3D. Zoom, view point, rotation/yaw/pitch/roll, and axis visibility can be bound to variables. Double-click or use **Fit** to center all sets. **Reset** restores the direct camera values.

### Structs and arrays

Use the **Struct types** tab to create a named type and add fields. Fields can use primitive types, other struct types, or typed arrays. In the **Properties** tab, choose **Struct** and the type, then enter a matching JSON object. For example, a type `Point` with Double fields `X` and `Y` can contain `{"X": 1.5, "Y": 2.0}`. For an array of points, choose **Array**, enter `Point` as the element type, and supply `[{"X": 1.5, "Y": 2.0}]`. Array element types can themselves be arrays, such as `Integer[]`.

## Calculator

Select **Add calculation**, enter an expression and an output variabele name, and choose its output type. Enabled calculations recalculate when properties change; **Calculate** also recalculates explicitly. Disable a calculation to stop its updates. The result and any error appear on the calculation card. Calculations may create or replace scalar output properties. Avoid using the output as an input to its own calculation, or creating cycles between calculations.

Double-click an available property to insert its expression reference at the cursor or replace the selection in the last expression you edited. If no expression has been selected, it is inserted in the first calculation. Available properties are sorted and can be filtered by name, ignoring case. Collapse the property pane or drag its divider to resize it; the calculation list and properties scroll independently. Expand **Expression help** at the bottom for syntax and function summaries and drag its divider to resize it.

For **Struct** and **Array** outputs, first create a destination variabele with the desired struct or element type. The expression must produce a matching JSON object or array; the calculator validates it against that destination type. Integer results are rounded to the nearest integer, with midpoint values rounded to even. Numeric outputs must be finite.

### Expression syntax

- Refer to properties directly: `Temperature`, `MyStruct.Settings.Limit`, `Samples[0]`, or `Devices[1].Temperature`. Use braces for names or paths containing spaces, for example `{Outside Temperature}`. Variabele and field names are case-sensitive.
- Numeric literals use a decimal point and may use scientific notation. String literals use single or double quotes; a backslash escapes the next character. Boolean literals include `true` and `false`; numeric constants include `pi` and `e`.
- Arithmetic operators: `+`, `-`, `*`, `/`, `%`, and `^`; comparisons: `==`, `!=`, `<`, `<=`, `>`, `>=`; Boolean operators: `&&`, `||`, `!`. Parentheses group expressions. A String on the left of `+` concatenates the string representation of the right operand.
- DateTime plus or minus TimeSpan yields a DateTime; subtracting two DateTimes yields a TimeSpan. TimeSpans can be added or subtracted.
- Function names are case-insensitive. Arguments are separated by commas. String searches and comparisons are ordinal and case-sensitive unless a case-conversion function is used.

### Numeric functions

Trigonometric functions use radians. `round` uses midpoint-to-even rounding; `log` and `log10` are base 10, and `ln` is the natural logarithm.

| Function | Description |
| --- | --- |
| `abs(x)`, `sqrt(x)`, `exp(x)`, `ln(x)`, `log(x)`, `log10(x)` | Absolute value, square root, exponential, and logarithms. |
| `sin(x)`, `cos(x)`, `tan(x)`, `asin(x)`, `acos(x)`, `atan(x)` | Trigonometric and inverse trigonometric functions. |
| `floor(x)`, `ceil(x)`, `round(x)` | Round a number. |
| `min(a,b)`, `max(a,b)`, `pow(a,b)`, `clamp(x,min,max)` | Minimum, maximum, power, and range limiting. |

Example: `clamp(Temperature * 1.8 + 32, -40, 212)`.

### String functions

| Function | Description |
| --- | --- |
| `string(value)` | Convert a value to text. |
| `len(text)`, `length(text)` | String length. |
| `lower(text)`, `lowercase(text)`, `upper(text)`, `toupper(text)` | Invariant case conversion. |
| `trim(text)`, `trimstart(text)`, `trimend(text)` | Remove whitespace. |
| `substring(text,start)` or `substring(text,start,length)` | Extract text using a zero-based start index. |
| `replace(text,old,new)`, `concat(value,...)` | Replace text or concatenate one or more values. |
| `contains(text,search)`, `startswith(text,search)`, `endswith(text,search)` | Return a Boolean match. |
| `indexof(text,search)` | Zero-based index, or `-1` if not found. |

Example: `concat('Temperature: ', string(Temperature))` with String output.

### Vector functions

Use `vec2(x,y)` and `vec3(x,y,z)` to create vectors. `vadd(a,b)` and `vsub(a,b)` perform component-wise arithmetic; `vscale(v,s)` scales a vector; `vdot(a,b)`, `vmagnitude(v)`, and `vdistance(a,b)` return numbers; `vcross(a,b)` works with 3D vectors; and `vnormalize(v)` returns a unit vector. Inputs can be `Vector2`/`Vector3` properties, JSON arrays, or JSON objects with `X`/`Y` and optionally `Z`. Store vector JSON in a pre-created `Vector2` or `Vector3` Struct output.

### Matrix functions

Use `matrix(rows,columns,values...)` or `matrix(rows,columns,jsonarray(...))` to construct a row-major matrix, and `matrixfromjson(text)` to parse its canonical object. `midentity(n)` creates an identity matrix; `madd(a,b)`, `msub(a,b)`, and `mscale(matrix,scalar)` perform arithmetic; `mmul(a,b)` multiplies matrices; `mtranspose(matrix)` transposes one; `mdeterminant(matrix)` (or `mdet`) returns its determinant; and `minverse(matrix)` returns its inverse. `mtransform(matrix,vector)` accepts a numeric array or an `X`/`Y`[/`Z`] object. `mrows(matrix)` and `mcols(matrix)` return dimensions. Matrix arguments can be Matrix properties or canonical matrix JSON. Select **Matrix** output to store the result as a Matrix variable.

### DateTime and TimeSpan functions

| Function | Description |
| --- | --- |
| `now()`, `utcnow()`, `today()` | Current local date/time, UTC date/time, or local date at midnight. These are evaluated when the calculation runs; they do not themselves schedule updates. |
| `datetime(text)`, `datetime(year,month,day)`, `datetime(year,month,day,hour,minute,second)` | Parse or construct a DateTime. |
| `date(value)` | Date portion of a DateTime. |
| `year(value)`, `month(value)`, `day(value)`, `hour(value)`, `minute(value)`, `second(value)`, `millisecond(value)`, `dayofweek(value)` | DateTime components; day of week is Sunday = 0 through Saturday = 6. |
| `adddays(date,n)`, `addhours(date,n)`, `addminutes(date,n)`, `addseconds(date,n)`, `addmilliseconds(date,n)` | Add an amount to a DateTime. |
| `formatdatetime(date)` or `formatdatetime(date,format)` | Format using an invariant .NET date/time format; default is round-trip `O`. |
| `timespan(text)`, `timespan(hours,minutes,seconds)`, `timespan(days,hours,minutes,seconds[,milliseconds])` | Parse or construct a TimeSpan. |
| `days(span)`, `hours(span)`, `minutes(span)`, `seconds(span)`, `milliseconds(span)` | Individual TimeSpan components. |
| `totaldays(span)`, `totalhours(span)`, `totalminutes(span)`, `totalseconds(span)`, `totalmilliseconds(span)` | Total duration in the requested unit. |
| `addtimespan(a,b)`, `subtracttimespan(a,b)` | Add or subtract durations. |

Examples: `adddays(datetime('2026-11-23T12:00:00'), 1)` and `totalminutes(timespan('01:30:00'))`.

### JSON functions

| Function | Description |
| --- | --- |
| `json(value)` | Convert a value to a JSON value. |
| `jsonobject(key,value,...)`, `jsoncreate(key,value,...)` | Create an object from one or more key/value pairs; keys must be nonempty and unique. |
| `jsonarray(value,...)`, `arrayjson(value,...)` | Create an array; zero arguments creates an empty array. |
| `jsonparse(text)`, `parsejson(text)` | Parse JSON text. |
| `jsonget(json[,path])`, `jsonextract(json[,path])`, `jsonvalue(json[,path])` | Return the root or the value at a path. Missing paths report an error. |
| `jsonstring(json)`, `jsonserialize(json)` | Serialize JSON as a String. |
| `jsonhas(json,path)` | Test whether a path exists. |
| `jsonlength(json)` | Number of array elements, object fields, or characters in a JSON string. |
| `jsonvalid(text)` | Test whether text is valid JSON. |

JSON inputs can be parsed JSON values or JSON text. Paths use names and zero-based indexes, such as `items[0].name`; an empty path identifies the root. `jsonget` returns scalar values as calculator values and objects or arrays as JSON values. A JSON null extracts as an empty String.

Examples:

```text
jsonstring(jsonobject('name', 'Pump', 'values', jsonarray(1, 2, 3)))
jsonget('{"items":[{"value":42}]}', 'items[0].value')
```

The first example uses String output; the second uses Double or Integer output. To extract an object into a struct variabele, create the destination struct variabele first, select **Struct** as the output type, and use an expression such as `jsonget(JsonText, 'point')`.

### Color functions

| Function | Description |
| --- | --- |
| `color(text)`, `colorfromstring(text)` | Parse a color name or hex string. `color` also accepts an existing Color. |
| `rgb(r,g,b)`, `argb(a,r,g,b)` | Construct a Color from integer components in the range 0-255. |
| `colortostring(color)`, `colortojson(color)` | Produce `#AARRGGBB` text or a JSON-encoded color string. |
| `colortoarray(color)`, `colortostruct(color)` | Produce JSON values `[A,R,G,B]` or `{"A":...,"R":...,"G":...,"B":...}`. |
| `colorfromarray(value)`, `colorfromstruct(value)`, `colorfromjson(value)` | Convert JSON or JSON text to a Color. Arrays accept `[R,G,B]` or `[A,R,G,B]`; objects require R, G, B and accept optional A. Alpha defaults to 255. `colorfromjson` also accepts color strings. |

Example: `colortostring(argb(128, 255, 0, 0))` produces `#80FF0000`. To store `colortoarray` as an Array output, create an Integer array destination first. For `colortostruct`, create a struct destination with Integer fields `A`, `R`, `G`, and `B`.

### Brush and gradient functions

Select **Brush** output to create a brush variabele or copy an existing Brush expression. Color arguments can be Color values, color names, or hex strings. Each gradient requires at least two color/offset pairs; offsets are finite numbers, with 0 and 1 representing the ends of the gradient. Additional pairs add stops.

| Function | Description |
| --- | --- |
| `solidbrush(color)` | Create a solid brush. |
| `lineargradient(mode,startX,startY,endX,endY,color,offset,color,offset,...)` | Create a linear gradient between two points. |
| `lineargradientangle(mode,angle,centerX,centerY,length,color,offset,color,offset,...)` | Create a linear gradient centered at the given point with the specified length and direction. |
| `radialgradient(mode,centerX,centerY,originX,originY,radiusX,radiusY,color,offset,color,offset,...)` | Create a radial gradient; radii must be nonnegative. |

Use `'relative'` for percentage coordinates and lengths (100 spans the bounding box), or `'absolute'` for device-independent pixels. Direction is 0-360 degrees clockwise from the positive X axis; length must be positive. Relative angles are measured in percentage coordinates and can appear different on non-square controls. Stops use the same normalized offsets in both modes. Brush results are frozen and only solid, linear and radial brushes can be stored. Brush values cannot be compared or converted to text, Boolean, or JSON.

Example: `lineargradientangle('relative', 90, 50, 50, 100, 'Red', 0, rgb(0,0,255), 1)` creates a top-to-bottom gradient.

## Function generator

The Function Generator writes sampled Double values to named output properties. Use **Add waveform output** to configure multiple outputs, each with its own start and stop buttons. **Start all outputs** and **Stop all outputs** operate on every output. Available waveforms are Sawtooth, Sinus, Cosinus, Block, Triangle, WhiteNoise, GaussianNoise, PinkNoise, and BrownNoise.

For each output, set the output variabele name, waveform, frequency, amplitude, offset, and update interval. Frequency must be greater than 0 and at most 1000 Hz; amplitude and offset must be finite; the update interval is 1-10000 ms. The generated value is `offset + amplitude * waveform`. Timing is software-based, not a real-time guarantee.

Use **Add output property** to add destinations to a channel. Each destination has its own waveform, amplitude, and offset; destinations share the channel's frequency, update interval, and phase. New rows initially copy the first output's settings.

The optional selectors beneath frequency, amplitude, offset, and interval bind those settings to existing Integer or Double properties. A blank selector uses the manual value; bound values are read while running. An invalid bound value stops the output and displays an error. Stop and restart to apply changes to the waveform, output variabele, or binding names; values of already-bound properties update live.

The optional global **Start/stop Boolean variabele** starts all outputs when true and stops them when false. Each output also has an optional **Running Boolean variabele** for independent control. If both are configured, both must be true for an automatic start. A missing or non-Boolean control variabele stops the affected outputs and reports an error. Manual start/stop buttons still act immediately; the next control-variabele change reapplies its value. An output cannot write to a configured start/stop variabele. Bindings and settings are saved with the document.

Example: create Boolean properties `RunSignals` and `RunMotor`, bind them as the global and per-output running properties, respectively, and use an on-off input bound to either property to control generation. Both must be true for that output to start automatically.
