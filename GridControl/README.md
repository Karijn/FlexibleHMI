# GridControl

A `BaseControl`-based container (kind `grid-control`, name "Cell grid", group "Containers") that lays child controls out in a grid of cells.

## Features
- Square by default (240 x 240); Width and Height can be changed for any aspect ratio.
- Row and column counts (1-100), each row height and column width, and options to force equal heights/widths (equal options override individual sizes).
- A track size is blank (content-sized), a pixel value, `Auto`, or a star size such as `2*`.
- Option to show the grid lines.
- Cells are defined by row, column, row span and column span, and are always sorted by row, then column. A new grid starts with 2 x 2 cells.
- Each cell is a horizontal or vertical `StackPanel` or `WrapPanel` holding zero or more controls, with padding, margin, horizontal and vertical alignment (including Stretch, the default) within the grid area, border width, border color, outer color and background color (brushes, including gradients, are supported).
- Each child control is assigned to a cell in the details view ("Controls in cells"). Drop a control onto an existing cell or an uncovered grid position; a cell is created automatically at an uncovered position. New controls added through the tree join the first cell; removing a cell moves its controls to the first remaining cell.
- A child's **Fit to grid cell** scales it uniformly to its available space without changing its saved dimensions. In a stack, fitting children share the space left after non-fitting children; in a wrap panel each fitting child occupies a full cell-sized slot, so other children may wrap outside the cell. Cell borders, padding, margin and alignment reduce the available space.
- Every setting (counts, flags, track sizes, all cell fields) can be bound to a variable in the Variabele Manager and is reported in property usages.
- Settings, cell assignments and variable bindings are saved with the document and kept by Copy.

## Limitations
- Padding and margin are uniform single values.
- Cells outside the effective grid are hidden, not rejected.
- A control without a cell (no cells defined) is not shown.
- If the row/column count is bound to a variable above the literal count, the extra tracks use default sizing.
