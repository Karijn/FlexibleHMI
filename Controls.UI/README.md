# Controls.UI

## BaseControl

`BaseControl` is a WPF `UserControl` that hosts arbitrary `Content` and can be subclassed. It leaves `DataContext` untouched. Its appearance and state properties are dependency properties; `BaseControlViewModel` exposes matching notifying properties. The view model and `CaptionPlacement` are in the `Controls` project (assembly `Controls`) and retain the `Controls.UI` namespace for source compatibility; the `Controls` project targets Windows because they use WPF types. Bind the properties you need explicitly, for example:

```xml
<controls:BaseControl Title="{Binding Title}" TitlePlacement="{Binding TitlePlacement}"
                      IsEnabled="{Binding IsEnabled}" HasError="{Binding HasError}">
    <Button Content="Action" />
</controls:BaseControl>
```

Title and SubTitle use `FontFamily`, `double` font sizes, WPF `Color`, and `CaptionPlacement` (AboveLeft, AboveCenter, AboveRight, BelowLeft, BelowCenter, BelowRight). Empty captions are hidden. Background and border colors are WPF `Color`; each color also has an optional brush override (`TitleBrush`, `SubTitleBrush`, `BackgroundBrush`, `DisabledBackgroundBrush`, `BorderBrushOverride`, `SelectedBorderBrush`, and `ErrorBorderBrush`). A non-null brush takes precedence over its corresponding color. Border widths and corner radius are uniform nonnegative finite device-independent units. Font sizes must be positive and finite. The disabled background follows WPF's effective `IsEnabled`, including an ancestor disabling the control. Error border color and width take precedence over selected, which takes precedence over normal. These state properties only affect appearance; applications set selection and error state themselves. The default style is supplied by the Controls.UI theme; derived controls that override the style key must supply a compatible template or style.

`Width` and `Height` are inherited WPF dependency properties; the view model defaults both to `NaN` (automatic), accepts nonnegative finite sizes or `NaN`, and defaults `KeepAspectRatio` to false. When enabled, changing either view-model dimension scales the other if both previous dimensions and the new dimension are finite and positive. Zero or automatic dimensions do not define a ratio. The control's bindable `KeepAspectRatio` flag does not change dimensions on its own: bind both dimensions to the model, or implement equivalent behavior in the host's resize logic. WPF layout constraints can still limit the rendered size.

## BaseControlDetails

The VU meter, the oscilloscope and the XY control (`VUMeter.UI`) derive from `BaseControlViewModel`, embed `BaseControlDetails`, and bind their base settings to the `Global_*` defaults. Their document data nests the base settings under `Base`; documents saved in the earlier format no longer load.

In Variable Manager, string properties whose names end in `Font` use an editable installed-font list by default; names ending in `Placement` use an editable list of caption placements. For other string properties, select **Edit as font family** or **Edit as placement** to use these editors. The values remain strings, and existing or custom text can still be entered.

Embed `BaseControlDetails` in a control-specific Details view to edit a `BaseControlViewModel` or a compatible object. It inherits the host's data context, or can bind to a composed model:

```xml
<StackPanel>
    <controls:BaseControlDetails DataContext="{Binding BaseSettings}" />
    <!-- Control-specific editors -->
</StackPanel>
```

The host supplies scrolling and connects the same model to the `BaseControl` properties. A `PropertyValueSelector` below each editor selects a typed Variable Manager source for that setting. The direct editors retain their values as fallbacks; unavailable, wrongly typed or invalid property values show a message and use that fallback. Strings provide text, font names and placements (for example `Above left`); numeric properties supply dimensions and widths, Boolean properties supply state and the aspect lock, and Color or Brush variables supply the seven base appearance colors. Nested struct fields are supported for compatible types. Render property-backed values with paths such as `Bindings[Title].Effective`, and bind `AppearanceBindings` to `Bindings` to connect brush overrides, as in `BaseControlDocumentView`. Direct color settings and existing Color variables remain supported. Brushes supplied by add-ins must be frozen or accessible and freezable on the UI thread; replace a variable to publish changes. Source names are saved and copied with document items; runtime property changes do not mark the document dirty. Numeric values and font names are committed on focus loss, with validation errors shown below the editor. A base control created with a Variable Manager adds missing `Global_<Setting>` default variables (without overwriting existing ones) and binds the font, size, placement, color, border, Width, Height and aspect-ratio settings to them; see `BaseControlDefaults`. Title, SubTitle and the state flags stay direct values. Documents saved earlier keep their own saved sources. The collapsed State group edits the model's enabled, selected and error flags; these may instead be managed by the application.

The aspect lock applies when both dimensions use direct values. A property-backed dimension is independent: changing either property does not write to the variable manager or adjust the other dimension or its direct fallback.

**Fit to grid cell** is a separate, initially disabled setting, available as a direct Boolean or Variable Manager source. It resizes the control's layout to the available cell or document slot without scaling fonts or borders. With **Keep aspect ratio** enabled and both effective dimensions positive and finite, their ratio limits the fitted size; otherwise the available space is filled. Saved dimensions and their variable sources are unchanged. Space used by the grid's move handle is excluded. At the document root, multiple fitting controls share the space left by other root controls; document margin, border and padding reduce the available area. Document zoom remains separate from fitting.

For a model hosted outside the document tree, pass the shared `IVariableHandler` to its constructor and call `OnDocumentItemReattached` when it becomes active and `OnDocumentItemDetached` when it is no longer needed. This enables live notifications and releases the subscription afterwards.

For interactive testing, open **View > Base control test** in Flexible HMI. The Details view edits a live preview in a separate dialog; its settings are temporary and do not modify the current document. To add a persistent instance, drag **Base control** from the **Controls** group into the document tree. It is a leaf node; its settings are saved with the document and copied with the item.

## PropertyValueSelector

`PropertyValueSelector` lets a user choose a property or enter a direct scalar value. Set `Variables` to the shared `IVariableHandler` and `Kind` to a `PropertyValueKind`. Bind `PropertyName` and `LiteralValue` two-way to separate persisted string settings. An empty or null `PropertyName` means the literal is active and its editor appears to the right of the source selector; selecting a property retains the literal for later use and gives the source selector the full width. Text edits normally update as the user types. Set `CommitTextOnLostFocus` to `True` to commit and validate text on focus loss or when selecting another source, useful when a typed binding reformats partial input. Set `HideDirectEditor` to `True` when supplying a separate direct-value editor; the consumer must enable or hide that editor according to `PropertyName`. The selector does not write to the property store or resolve the selected property into a runtime value; consumers remain responsible for parsing the literal and resolving the property, including live changes and any additional domain-specific validation.

```xml
<controls:PropertyValueSelector Variables="{Binding Variables}"
								Kind="Number"
								PropertyName="{Binding LimitProperty, Mode=TwoWay}"
								LiteralValue="{Binding LimitText, Mode=TwoWay}" />
```

The `controls` XML namespace is `clr-namespace:Controls.UI;assembly=Controls.UI`. `Number` offers Integer and Double properties; `NumberOrBoolean` also offers Boolean properties while retaining a numeric direct editor. The other kinds match the named scalar type. Unambiguous struct fields are included. Names are case-sensitive. If a selected property is removed or changes type, its name remains selected and an error is displayed; it becomes available again if restored. The list refreshes when the store changes while the control is loaded. Variable choices are grouped by their prefix before the last underscore, and the dropdown shows only the remaining name; the full selected name remains unchanged. For editable combo boxes containing variable-name strings, bind `controls:VariableGrouping.Source` instead of `ItemsSource` to apply the same grouping without changing the selected value.

`IsValid` and `Status` describe the active selection. A property is valid when it exists with the requested type; the control does not validate its current value or domain constraints. Direct numbers, dates and durations use the current culture, and floating-point values must be finite. Boolean direct values use a checkbox, and colors use a `SingleColorPicker`. The string binding accepts existing Boolean aliases (true/false, on/off, yes/no) and property-manager color names or RGB/ARGB hex; edits produce true/false and #AARRGGBB respectively. Invalid incoming values remain invalid and are reported until the user chooses a valid value. Empty strings are valid only for the String kind. `Status` is also displayed below the editor.

**Margins and padding** are eight nonnegative numbers (MarginLeft/Top/Right/Bottom and PaddingLeft/Top/Right/Bottom, default 0) found in the *Margins and padding* section of the details. Margin is the space outside the control and padding the space between the border and the content. Each can be set directly or bound to a numeric Variable Manager property (an invalid value falls back to the direct value with a status message), is saved with the document, and older documents load with 0. Document views pass EffectiveMargin and EffectivePadding to the control.
