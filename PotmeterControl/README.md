# PotMeter

`PotmeterControl.PotMeter` is a WPF potentiometer derived from `Controls.UI.BaseControl`. It uses the base control's captions, background, border and state appearance; `Content` is reserved for its dial. Add a reference to `PotmeterControl` and use, for example:

```xml
<pot:PotMeter xmlns:pot="clr-namespace:PotmeterControl;assembly=PotmeterControl"
			  Width="160" Height="180" Title="Level"
			  Minimum="0" Maximum="100" Value="{Binding Level, Mode=TwoWay}"
			  Step="1" ShowScale="True" ScaleSteps="10" />
```

The dial supports mouse dragging and arrow keys; Home and End select the minimum and maximum. `Value` binds two-way by default and is coerced to the range. `Minimum` and `Maximum` must be finite; `Maximum` is coerced to at least `Minimum`. `Step` must be positive and finite, and `ScaleSteps` must be between 1 and 50. `NeedleColor`, `ScaleColor` and `ClockfaceColor` (the fill of the dial face, transparent by default) control the dial graphics; `NeedleBrush`, `ScaleBrush` and `ClockfaceBrush` replace them when set. In the document tree each of the three colors can be a color or a brush (including gradients) from the Variabele Manager. The dial uses a fixed -135 to 135 degree sweep. As with `BaseControl`, `KeepAspectRatio` is available for hosts that implement aspect-preserving sizing.

The `potmeter` add-in registers a PotMeter item in the Controls group of the document tree. Its details include base appearance settings and optional two-way binding to a numeric Variable Manager property or struct field. When no property is selected, the value is stored in the document. Settings and bindings are saved with the item. The existing potentiometer input remains separate.
