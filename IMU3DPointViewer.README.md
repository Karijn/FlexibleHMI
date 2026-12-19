# IMU 3D Point Viewer demo

Open `IMU3DPointViewer.hmi` in Flexible HMI. The saved serial connection uses `COM13` at 115200 baud. Select **Direct value** and toggle **Connected** in the Communication Manager to connect.

Send the current sensor payload shapes with these exact external names. Magnetometer and gyroscope are JSON objects; accelerometer is a three-number array:

```text
!Magnetometer:{"X":1,"Y":0,"Z":0}
!Gyroscope:{"X":0,"Y":0,"Z":0}
!Accelerometer:[0,0,1]
```

The accelerometer array maps indexes 0, 1, and 2 to `X`, `Y`, and `Z`. Magnetometer heading and accelerometer tilt determine camera yaw/pitch/roll; gyroscope X/Y/Z provide a small direct correction (`0.01 x rate`). The `SensorPointCloud` Matrix is a 3-column, 96-point helix displayed as connected lines. Replace it with live `Vector3[]` or Matrix data as needed.

The attitude indicator and primary flight display use `CameraPitch` and `CameraRoll`; the compass and primary flight display use `CameraYaw` for heading. The PFD's airspeed, altitude, and vertical speed are unbound direct values initially set to zero, not sensor measurements. The orientation calculations are illustrative: heading uses `atan` rather than quadrant-aware `atan2`, and gyroscope rates are not integrated. These displays are not certified flight instruments.
