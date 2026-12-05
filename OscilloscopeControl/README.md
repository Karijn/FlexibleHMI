# Scope controls

## Scope

Channel colors accept Color or Brush variables, including gradients, for traces and legends. An invalid color or brush binding reports a status and uses the direct color.

The **Scope** appears under Controls in the document tree. Its initial dimensions are 240 by 240 and can be changed independently. Each channel's signal, name, color, offset and amplitude, and the timebase speed and grid divisions, use the Property Value Selector: choose a direct value or a Variable Manager source. The direct value is retained when a source is selected. Grid properties accept integer-valued Integer or Double values from 1 to 100. Invalid grid or speed sources are reported and fall back to their direct settings; an invalid signal source produces no sample. Newly added channels default to a direct signal of zero. Older documents without a direct signal retain an unset signal until a value is entered.

