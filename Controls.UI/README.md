# Controls.UI

## PropertyValueSelector

`PropertyValueSelector` lets a user choose a property or enter a direct scalar value. Set `Variables` to the shared `IVariableHandler` and `Kind` to a `PropertyValueKind`. Bind `PropertyName` and `LiteralValue` two-way to separate persisted string settings. An empty or null `PropertyName` means the literal is active and its editor appears to the right of the source selector; selecting a property retains the literal for later use and gives the source selector the full width. Text edits normally update as the user types. Set `CommitTextOnLostFocus` to `True` to commit and validate text on focus loss or when selecting another source, useful when a typed binding reformats partial input. Set `HideDirectEditor` to `True` when supplying a separate direct-value editor; the consumer must enable or hide that editor according to `PropertyName`. The selector does not write to the property store or resolve the selected property into a runtime value; consumers remain responsible for parsing the literal and resolving the property, including live changes and any additional domain-specific validation.

```xml
<controls:PropertyValueSelector Variables="{Binding Variables}"
								Kind="Number"
								PropertyName="{Binding LimitProperty, Mode=TwoWay}"
								LiteralValue="{Binding LimitText, Mode=TwoWay}" />
```

The `controls` XML namespace is `clr-namespace:Controls.UI;assembly=Controls.UI`. `Number` offers Integer and Double properties; the other kinds match the named scalar type. Unambiguous struct fields are included. Names are case-sensitive. If a selected property is removed or changes type, its name remains selected and an error is displayed; it becomes available again if restored. The list refreshes when the store changes while the control is loaded.

`IsValid` and `Status` describe the active selection. A property is valid when it exists with the requested type; the control does not validate its current value or domain constraints. Direct numbers, dates and durations use the current culture, and floating-point values must be finite. Boolean direct values use a checkbox, and colors use a `SingleColorPicker`. The string binding accepts existing Boolean aliases (true/false, on/off, yes/no) and property-manager color names or RGB/ARGB hex; edits produce true/false and #AARRGGBB respectively. Invalid incoming values remain invalid and are reported until the user chooses a valid value. Empty strings are valid only for the String kind. `Status` is also displayed below the editor.
