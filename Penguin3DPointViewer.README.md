# IMU 3D penguin demo

Open `Penguin3DPointViewer.hmi` in Flexible HMI to see a colored 3D point-cloud penguin. The points form a volume, so the penguin can be viewed from different angles. The separate `penguin.svg` is the original flat illustration; the point cloud is a 3D interpretation, not a textured copy.

This document is based on `IMU3DPointViewer.hmi` and retains its serial and camera bindings. See `IMU3DPointViewer.README.md` for the serial payload format, COM port, and orientation limitations. Its `CameraZoom` variable initially fits the penguin; change that variable to zoom while the binding is active. The original IMU document is unchanged. The saved `SensorPointCloud` helix variable is retained but is not displayed; the penguin uses four direct point sets that can be edited in the viewer details.
