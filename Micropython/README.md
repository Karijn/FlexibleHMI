# MicroPython serial communication

`flexiblehmi.py` implements FlexibleHMI's UTF-8 `!name:value\n` protocol.
It accepts partial and multiple messages, CRLF endings, and values containing
colons. Messages are limited to 4096 UTF-8 bytes (including the name and
separator, excluding LF; any preceding CR counts toward the limit). Invalid and oversized incoming messages
are reported through the error callback; oversized lines are discarded through
their newline.

The transport passed to `FlexibleHMI` provides `read(size)` (non-blocking bytes)
and `write(data)` (write the entire byte string or raise an error).
`USBSerial` uses the Pico's USB serial console:

```python
from flexiblehmi import FlexibleHMI, USBSerial

def received(name, value):
    # Values are strings; convert them to the types your application needs.
    pass

def error(message):
    # Report errors somewhere other than the protocol's serial output.
    pass

link = FlexibleHMI(USBSerial(), received, error)
link.send("Encoder", 42)
link.send("Data", [1, 2])
while True:
    link.poll()
```

`send` converts ordinary values to strings and lists/dictionaries to JSON.
Names must be nonempty, have no surrounding whitespace or `!`, `:`, CR or LF;
values must not contain CR or LF. Exceptions from the transport or callbacks
are propagated. Call `poll` frequently; it processes up to 256 bytes per call.
Do not print diagnostics to the USB console while exchanging messages. The
MicroPython REPL shares this port; Ctrl-C interrupts the running program.

## PicoMate example

`picomate_example.py` displays each received name and value on the 128x64 OLED
(truncated to 128 characters) and sends:

- `Encoder`: encoder position on change.
- `Button`: the encoder button's raw GPIO level (`0` or `1`) at startup and on change.
- `Temp` and `Humi`: SHT31 readings at startup and every 10 seconds.
- `Gyroscope`: XYZ angular velocity in radians/second.
- `Accelerometer`: XYZ acceleration including gravity in m/s².
- `Magnetometer`: XYZ magnetic field in microtesla.
- `Optical`: lux and raw red, green, blue, and infrared readings.
- `PIR`: `0` or `1` at startup and whenever motion state changes.
- `SensorIntervalSpeed`: the configured motion/optical interval in milliseconds.

The four motion/optical messages are sent at startup and at the configured
interval, initially 50 ms. Send `!SensorIntervalSpeed:200\n` to set the
interval or `!SensorIntervalSpeed:\n` to request it. Both reply with
`!SensorIntervalSpeed:<milliseconds>\n`; the current value is also sent at
startup. Values must be integers from 1 to 600000 ms. Invalid values or
save errors are reported as `!Error:<text>` and leave the interval unchanged.
The setting is saved in `sensor_interval_speed.txt` on the Pico and survives
restarts. The interval is a minimum: sensor reads can take longer. Temperature,
humidity, microphone, encoder, and button timing is unaffected.

Send `!help:\n` to request the available help topics or, for example,
`!help:Optical\n` for a message's value format and timing. Replies are sent
as `!Help:<text>\n`. Topics are case-sensitive; an unknown topic returns an
error in the `Help` response. The `display` topic describes arbitrary messages
sent to the OLED. The list also includes `Microphone`, even when disabled.

The Pico also accepts these commands (each terminated by a newline):

```text
!NeoPixels:[{"Index":0,"Red":255,"Green":40,"Blue":0,"Brightness":128,"Enabled":true}]
!Buzzer:{"notes":[[60,500],[null,100],[64,500]]}
!Buzzer:{"events":[[0,144,60,100],[500,128,60,0]]}
!Buzzer:{"stop":true}
```

`NeoPixels` uses the existing JSON array format. PicoMate has one LED, at index
0. RGB and brightness are integers from 0 to 255; omitted RGB channels default
to 0, brightness to 255, and enabled to true. An empty array changes nothing.
Successful commands return `!NeoPixelsStatus:updated`.

For `Buzzer`, `notes` contains MIDI note numbers 0-127 and durations in
milliseconds (1-600000); `null` represents a rest. `events` contains
`[delta_ms, status, note, velocity]`, with each delay (0-600000 ms) relative
to the previous event. Status bytes 128-159 represent MIDI note-off and
note-on on channels 0-15; note-on with velocity 0 is note-off. Velocity does
not control volume. The buzzer is monophonic: overlapping notes, unmatched
note-offs, and melodies ending with a note still on are rejected. Playback is
non-blocking and timing is best-effort while sensors are read. A new melody
replaces the current one; `stop` silences it. The Pico sends `BuzzerStatus`
values `playing`, `finished`, and `stopped`, and reports malformed commands
as `!Error:<text>`.

Microphone capture is temporarily disabled (`ENABLE_MICROPHONE = False`):
on the tested Pico, starting it caused I2C timeouts. Enabling it sends
`Microphone`, a normalized 16-bit PDM RMS level (0-32767, not calibrated dB),
every 100 ms, but may interrupt other sensor readings until that issue is fixed.

If the main loop raises an exception, the error is shown on the OLED and the
loop retries after one second.

The display uses I2C0 SDA GP16/SCL GP17. The SHT31, LSM6DS3TR-C IMU,
MMC5603 magnetometer, and LTR-381RGB optical sensor share I2C1 SDA GP14/SCL
GP15 at addresses `0x44`, `0x6A`, `0x30`, and `0x53`, respectively. The
microphone uses PDM clock GP9/data GP8, the PIR output is GP28, the NeoPixel
uses GP22, and the buzzer uses GP27. The encoder uses GP6/GP7 and wraps from
0 to 1023; its button uses GP26 with a pull-down.

Install MicroPython for Raspberry Pi Pico, plus the
[SSD1306 driver](https://github.com/micropython/micropython-lib/tree/master/micropython/drivers/display/ssd1306)
and [rotary encoder driver](https://github.com/miketeachman/micropython-rotary),
and the `sht31` driver on the Pico. The rotary driver needs both `rotary.py`
and `rotary_irq_rp2.py`. The `picomate_sensors.py` helper contains the
MicroPython drivers for the IMU, magnetometer, optical sensor, and
PDM microphone. `picomate_outputs.py` contains the NeoPixel and buzzer command
handling. The existing `test_messages.py` uses these display and rotary
drivers. With `mpremote` installed, close any program using COM13, then copy
the library, sensor helper, and example:

```powershell
mpremote connect COM13 fs cp flexiblehmi.py :flexiblehmi.py
mpremote connect COM13 fs cp picomate_sensors.py :picomate_sensors.py
mpremote connect COM13 fs cp picomate_outputs.py :picomate_outputs.py
mpremote connect COM13 fs cp picomate_example.py :main.py
```

The final command **overwrites the Pico's existing `main.py`**; back it up
first if needed. Reset or reconnect the Pico, then disconnect `mpremote` before
opening COM13 in FlexibleHMI. The example runs at startup. USB CDC does not
require a matching physical UART baud rate; select 115200 in FlexibleHMI.

In the Communication Manager, select COM13 and add an `Encoder` mapping to an
integer property. To display a property, add another mapping with **Send
updates** enabled; its external name and value appear on the OLED. A new
connection sends the current mapped value. The encoder sends its position on
movement, so turn it after connecting to update the property.

Run the host-side protocol tests with `python -m unittest test_flexiblehmi`.
They do not require a connected board.
