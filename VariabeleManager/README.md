# Variable Manager

The Variable Manager maintains the named values shared by a Flexible HMI document. Calculators, function generators, communication channels, and controls can read or update these properties. Open it using the **Variable Manager** tab.

## Create, edit, and delete properties

1. In **Properties**, select **New property**.
2. Enter a name, choose a type, and enter a value. For a Boolean, use the **True** checkbox.
3. Select **Save property**. The property appears in the list with its type and current value.
4. To change a property, select it in the list, edit its fields, and select **Save property**. To remove it, select **Delete selected**.

Names are case-sensitive, must not be blank, and must be unique. Leading and trailing whitespace is removed when saving. Renaming a property removes its old name; update any controls, calculations, and other bindings that referenced it. Changing or deleting a property can also invalidate existing bindings. Errors are displayed in the editor.

The list groups properties by the prefix before the last underscore: `Machine_Motor_Speed` appears as `Speed` in the `Machine_Motor` group. Groups can be expanded or collapsed. Names without an underscore, or with an empty prefix or suffix, appear unchanged under **Ungrouped**. Group names are case-sensitive. The full name remains in the editor and is used in bindings and documents. Groups update automatically when properties are added, removed, or renamed. Variable-selection combo boxes use the same grouped labels while keeping their existing type filters and editable or direct-value options.

Values can change outside the editor: for example, an input control, calculator, communication channel, or function generator can update a property. The list shows incoming updates. Saving a document stores supported property values and struct definitions; opening a document replaces the current document's properties and definitions.

## Find property usages

Select a property and choose **Find usages** to list configured references in the current document, including the item path and binding or calculation. For a struct, this includes bindings to its resolved fields in built-in inputs, displays, and generators. Select a result to reveal and select its item in the tree. Normally hidden manager items appear in the tree while selected. Names are matched case-sensitively. Run the search again after changing the document configuration. Search includes built-in inputs, displays, calculators, generators, and communication mappings. Results only include add-ins that implement the usage-provider contract, so an empty result does not guarantee that an unsupported add-in does not use the property. Finding usages does not rename them.

## Property types

| Type | Editor input | Example |
| --- | --- | --- |
| Integer | 32-bit signed integer | `42` |
| Double | Finite floating-point number | `3.14` |
| Boolean | **True** checkbox | checked or unchecked |
| String | Text | `Pump 1` |
| DateTime | Date and time | `2026-11-23T17:49:32` |
| TimeSpan | Duration | `01:30:00` |
| Color | Non-system color name or hex | `Red`, `#FF0000`, `#80FF0000` |
| Brush | Solid, linear, or radial brush editor | Gradient with multiple color stops |
| Struct | JSON object matching a named struct type | `{"X": 1.5, "Y": 2.0}` |
| Array | JSON array with a selected element type | `[1, 2, 3]` |
| Matrix | JSON object with dimensions and flat row-major numeric values | `{"Rows":2,"Columns":2,"Values":[1,2,3,4]}` |

For a Brush, choose Solid, Linear, or Radial. Gradients have editable colors and offsets (normally 0 to 1); add or remove stops and inspect the preview before saving. Linear gradients have start and end X/Y positions and a direction angle from 0 to 360 degrees inclusive, clockwise from right (90 is down; 0 and 360 are equivalent). Enter an angle and choose **Apply direction** to rotate the start and end around their midpoint without changing their distance. Changing positions updates the displayed direction; coincident points must be separated before applying an angle. Relative-mode angles are measured in percentage coordinates, so the visual angle depends on the painted area's aspect ratio. Radial gradients have center, origin, and X/Y radii. Select **Relative (%)** for percentages of the painted area (0 to 100 spans its bounds) or **Absolute (DIP)** for device-independent pixels. Changing modes reinterprets the entered numbers rather than converting them, since the painted area's size is not known in the editor. Positions may lie outside the bounds; radii must be nonnegative. Values use the current culture. New linear gradients run left to right, and new radial gradients are centered. Brushes are top-level WPF `Brush` values; struct fields and array elements do not support them. Document persistence supports solid, linear, and radial brushes; other brush types are not supported. BaseControl title, subtitle, background, disabled background, and normal, selected, and error border colors accept Color or Brush variables. Other color-only bindings do not accept gradients.

Scalar numeric, DateTime, and TimeSpan values use the current culture when entered in the editor. JSON uses standard JSON number syntax; DateTime and TimeSpan values in JSON are strings parsed using the invariant culture. Boolean fields and array elements also accept JSON `0` and `1` (false and true), or the strings `"0"` and `"1"`. Colors accept `#RGB`, `#ARGB`, `#RRGGBB`, and `#AARRGGBB`, or a non-system color name. They are displayed and saved in `#AARRGGBB` form; the first component is alpha. Within JSON, use a string such as `"#80FF0000"`.

A Matrix is a top-level property with positive integer dimensions and at most 1,000,000 finite values. Values are ordered row by row. New matrices default to a 2 x 2 zero matrix. Matrices are not supported as struct fields or array elements; `Matrix` is reserved as a struct type name.

## Struct types

A struct type defines named, typed fields that can be reused across properties.

1. Open **Struct types** and select **New struct type**.
2. Enter a type name, add fields, and specify a type for each field.
3. Select **Save struct type**. In **Properties**, choose **Struct**, select the new type, and enter a JSON object with its fields.

For example, define `Point` with `X` and `Y` fields of type `Double`, then create a `Point` property with:

```json
{"X": 1.5, "Y": 2.0}
```

A struct value must contain every defined field, with matching case and compatible values; unknown fields are rejected. Fields can be primitive types, other defined struct types, or typed arrays such as `Integer[]` or `Point[]`. Cycles of non-array struct fields are rejected; an array field can reference a struct type, including its containing type.

Property-bound inputs, displays, and function generators can select compatible struct fields, including nested fields such as `Device.Position.X`. Field writes preserve the other fields. An exact top-level property name takes precedence over a field path with the same name. Generator output to an Integer field is rounded to the nearest integer (ties to even); values outside the Integer range stop the output with an error. Array elements are not available in these selectors.

Type and field names must not be blank; field names must be unique within the type. Primitive type names (`Integer`, `Double`, `Boolean`, `String`, `DateTime`, `TimeSpan`, and `Color`) are reserved for struct definitions. Type names cannot contain `[` or `]`. Editing a definition migrates existing struct and array values: compatible fields are retained and added or incompatible fields receive default values. Renaming a type also updates references. A type cannot be deleted while another type or property uses it.

## Arrays

Choose **Array**, select or enter its element type, and enter a JSON array. For example, an `Integer` array is `[1, 2, 3]`; an array with element type `Point` can be `[{"X": 1.5, "Y": 2.0}]`. Use an element type such as `Integer[]` for nested arrays, for example `[[1, 2], [3, 4]]`. All elements must match the selected type. Empty arrays are written as `[]`.

## Using properties in calculations

In the Calculator, use a name such as `Temperature`, a struct field such as `Position.X`, or an array element such as `Samples[0]`. Names or paths containing spaces can be enclosed in braces, for example `{Outside Temperature}`. For the expression syntax, output types, and function reference, see the [main README](../README.md#calculator).

## Integration for add-ins

`VariabeleManager.Interfaces` exposes `IVariableHandler` for typed `Set`, atomic `TryAdd`, `TryGet`, `Get`, `Remove`, and change notifications. Its `VariableChanged` event reports the name and old and new values when a variable changes; consumers that update WPF controls from background notifications must marshal to the UI dispatcher. Names are case-sensitive. `IStructTypeRegistry` provides struct definitions and typed JSON parsing and serialization.

Document tree items that use properties should implement `FlexibleHMI.Interfaces.IPropertyUsageProvider` and report each configured property name with a descriptive location. The host traverses the current tree and queries providers when a search is requested.

Document-backed matrices are represented by immutable `MatrixValue`; use its constructor, indexer, `Parse`, and `ToJson` for row-major data. Document-backed arrays are represented by `ArrayValue` and struct values by `StructValue`; use the registry's typed parsing and serialization for these values. The generic `SetArray<T>` and `GetArray<T>` helpers work with native CLR arrays, which are separate from document-backed `ArrayValue` properties and are not among the property types supported by document persistence.
