# GridControl

A `BaseControl`-based container (kind `grid-control`, name "Cell grid", group "Containers") that lays child controls out in a grid of cells.

## Features
- Square by default (240 x 240); Width and Height can be changed for any aspect ratio.
- Row and column counts (1-100), each row height and column width, and options to force equal heights/widths (equal options override individual sizes).
- A track size is blank (content-sized), a pixel value, `Auto`, or a star size such as `2*`.
- In **Document edit mode**, drag the paired edge handles to resize a row or column. The resized track becomes a pixel size (minimum 1); other tracks retain their settings. If equal sizing is enabled, resizing turns it off and sets the other tracks to equal star sizes. Variable-bound tracks cannot be dragged, and equal sizing cannot be converted while its option or any visible track is bound. Handles explain restrictions in their tooltips; bindings are never removed. Extra tracks supplied by a bound count cannot be resized until they exist in the direct count.
- **Show grid** displays WPF's dashed track guides. **Show cell borders** independently shows or hides all configured cell borders; it defaults to on for new and existing documents, and may be bound to a Boolean property. Hiding borders removes their layout thickness without changing their individual widths or colors. Outlines follow the full row and column span, independently of cell content alignment and margin. When cells overlap, larger spans take precedence for outlines; equally sized spans use the later cell. Covered cell contents remain unchanged.
- Cells are defined by row, column, row span and column span, and are always sorted by row, then column. A new grid starts with 2 x 2 cells.
- Each cell is a horizontal or vertical `StackPanel` or `WrapPanel` holding zero or more controls, with padding, margin, horizontal and vertical alignment (including Stretch, the default) within the grid area, border width, border color, outer color and background color (brushes, including gradients, are supported).
- Each cell in the details view lists its controls in tree order. Use the selector beside a control to move it to another cell. Controls without a cell are listed separately and can be assigned to an existing cell or placed by adding one. Drop a control onto an existing cell or an uncovered grid position; a cell is created automatically at an uncovered position. New controls added through the tree join the first cell; removing a cell moves its controls to the first remaining cell.
- A child's **Fit to grid cell** resizes its layout to the available space without changing its saved dimensions or scaling text and borders. When **Keep aspect ratio** is enabled, positive finite effective dimensions limit the fitted size to their ratio. In a stack, fitting children share the space left after non-fitting children; in a wrap panel each fitting child occupies a full cell-sized slot, so other children may wrap outside the cell. Cell borders, padding, margin and alignment reduce the available space.
- Every setting (counts, flags, track sizes, all cell fields) can be bound to a variable in the Variabele Manager and is reported in property usages.
- Settings, cell assignments and variable bindings are saved with the document and kept by Copy.

## MAUI preview
The MAUI document inspector can preview an existing `grid-control` with its tracks, cells, child assignments and live bindings. Point viewers, buttons and flight instruments appear in cells; nested grids open separately and unsupported children are labeled. The preview has a fixed 600 x 600 viewport and simplified button, border and guide rendering. It does not implement base appearance, child fit-to-cell sizing, overlap border precedence, grid editing or saving. Brush bindings fall back to the saved color with a status message.

## Limitations
- Padding and margin are uniform single values.
- Cells outside the effective grid are hidden, not rejected.
- A control without a cell (no cells defined) is not shown.
- If the row/column count is bound to a variable above the literal count, the extra tracks use default sizing.
