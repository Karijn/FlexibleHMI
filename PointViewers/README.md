# Point viewers

The **2D point viewer** accepts a `Vector2[]` property or a Matrix with two columns. The **3D point viewer** accepts `Vector3[]` or a Matrix with three columns. Leave the source blank and edit direct JSON instead. Direct JSON accepts objects with `X`/`Y`/`Z` fields or numeric arrays. Both viewers support finite values only.

For other UI frameworks, `PointViewers.Core` targets .NET 10 without WPF and provides point parsing, formatting, source conversion, and point-set settings. The viewer controls and view models remain WPF-specific. Existing consumers of these public point data types must rebuild against the new assembly.

The MAUI document inspector previews saved 2D and 3D viewers, including point sets, connection modes, saved camera settings and live Matrix or vector-array sources. They can also appear within a cell-grid preview. Camera interaction, fit/reset commands, editing, saving, base-control styling and full WPF rendering parity are not yet supported.

Add as many point sets as needed. Each set has its own source or direct JSON, name, color, point size, line width, and connection mode: **Points**, **Lines** (polyline), or **Plane** (closed filled polygon). In 3D, plane connections are projected as polygons; the source points remain visible. In point-only 3D scenes, points from all sets are drawn in depth order.

Use the mouse wheel to zoom. The 2D viewer uses left/middle drag to pan and right drag to rotate. The 3D viewer uses left/right drag to orbit and middle drag to pan. Double-click or use **Fit** to center and fit all point sets; **Reset** restores the default camera. Each command button can be shown or hidden independently from Details, directly or through a Boolean variable; both are hidden by default. Double-click fitting remains available when the Fit command is hidden. A 3D axis triad identifies X (red), Y (green), and Z (blue).

Zoom, view point (`ViewX/Y/Z`), 2D rotation, 3D yaw/pitch/roll, and axis visibility can be bound to numeric/Boolean variables. Mouse interaction updates their direct values and stops overriding a bound source. Camera values are saved with the document. Compatible point sources are refreshed while attached. Missing, wrong-type, malformed, or over-limit data reports a status for that set without replacing saved configuration.
