import unittest
from unittest.mock import patch
import os
import runpy
import sys
import tempfile
import types

from flexiblehmi import FlexibleHMI, USBSerial
from picomate_outputs import BuzzerPlayer, parse_melody, parse_pixels
from picomate_sensors import (
    LSM6Gyroscope,
    LTR381RGB,
    MMC5603Magnetometer,
    PDMRMSMicrophone,
)


class Transport:
    def __init__(self):
        self.incoming = bytearray()
        self.outgoing = []

    def read(self, size):
        data = bytes(self.incoming[:size])
        del self.incoming[:size]
        return data

    def write(self, data):
        self.outgoing.append(data)


class FlexibleHMITests(unittest.TestCase):
    def setUp(self):
        self.transport = Transport()
        self.messages = []
        self.errors = []
        self.link = FlexibleHMI(self.transport, lambda n, v: self.messages.append((n, v)),
                                self.errors.append)

    def receive(self, data):
        self.transport.incoming.extend(data)
        while self.transport.incoming:
            self.link.poll()

    def test_partial_multiple_crlf_utf8_and_colon(self):
        self.receive(b"!Display:caf\xc3")
        self.assertEqual(self.messages, [])
        self.receive(b"\xa9:ok\r\n!Second:\n")
        self.assertEqual(self.messages, [("Display", "caf\u00e9:ok"), ("Second", "")])

    def test_invalid_messages_report_errors_and_recover(self):
        self.receive(b"bad\n!bad!:value\n!x:\xff\n!valid:yes\n")
        self.assertEqual(len(self.errors), 3)
        self.assertEqual(self.messages, [("valid", "yes")])

    def test_invalid_utf8_sequences_are_rejected(self):
        for value in (b"\xc0\x80", b"\xed\xa0\x80", b"\xf4\x90\x80\x80",
                      b"\xe2\x82", b"\xe2A\x80"):
            self.receive(b"!x:" + value + b"\n")
        self.receive(b"!x:\xf0\x9f\x98\x80\n")
        self.assertEqual(len(self.errors), 5)
        self.assertEqual(self.messages, [("x", "\U0001f600")])

    def test_oversized_line_is_discarded_and_next_line_processed(self):
        self.receive(b"!x:" + b"a" * 4094 + b"\n!x:ok\n")
        self.assertEqual(len(self.errors), 1)
        self.assertEqual(self.messages, [("x", "ok")])

    def test_exact_limit_is_accepted(self):
        self.receive(b"!x:" + b"a" * 4093 + b"\n")
        self.assertEqual(len(self.messages[0][1]), 4093)
        self.assertEqual(self.errors, [])

    def test_send_values_and_reject_line_injection(self):
        self.link.send("Encoder", 12)
        self.link.send("Data", [1, 2])
        self.assertEqual(self.transport.outgoing[0], b"!Encoder:12\n")
        self.assertEqual(self.transport.outgoing[1], b"!Data:[1, 2]\n")
        for name, value in [("", 1), (" bad", 1), ("a:b", 1), ("a!", 1),
                            ("ok", "line\ninjection"), ("ok", "x" * 4094)]:
            with self.assertRaises(ValueError):
                self.link.send(name, value)
        self.assertEqual(len(self.transport.outgoing), 2)

    def test_usb_transport_handles_partial_writes_without_flush(self):
        class Output:
            def __init__(self):
                self.data = b""

            def write(self, data):
                self.data += data[:2]
                return min(2, len(data))

        serial = USBSerial.__new__(USBSerial)
        serial._output = Output()
        serial.write(b"hello")
        self.assertEqual(serial._output.data, b"hello")

    def test_picomate_example_sends_sensor_readings_and_encoder(self):
        class Display:
            def __init__(self, *args):
                self.lines = []
                self.frames = []
                displays.append(self)

            def fill(self, value):
                self.lines = []

            def text(self, value, x, y):
                self.lines.append(value)

            def show(self):
                self.frames.append(self.lines[:])

        class Encoder:
            RANGE_WRAP = 1

            def __init__(self, **kwargs):
                self.values = iter((0, 1, 1, 1))

            def value(self):
                return next(self.values)

        class Pin:
            IN = 1
            PULL_DOWN = 2

            def __init__(self, number, *args, **kwargs):
                if number == 28:
                    self.values = iter((0, 1, 1, 1))
                elif number == 26:
                    self.assert_button_config(args)
                    self.values = iter((0, 1, 1, 0))
                else:
                    self.values = iter(())

            @staticmethod
            def assert_button_config(args):
                if args != (Pin.IN, Pin.PULL_DOWN):
                    raise AssertionError(args)

            def value(self):
                return next(self.values)

        class TempHumiditySensor:
            def get_temp_humi(self):
                return 23.5, 48.0

        class Gyroscope:
            def read(self):
                return 0.1, 0.2, 0.3

            def read_acceleration(self):
                return 1.0, -2.0, 9.8

        class Magnetometer:
            def read(self):
                return 1, 2, 3

        class OpticalSensor:
            def read(self):
                return {
                    "Lux": 22.0,
                    "Red": 7,
                    "Green": 5,
                    "Blue": 8,
                    "Infrared": 4,
                }

        class PWM:
            def __init__(self, pin):
                pass

            def duty_u16(self, value):
                pass

            def freq(self, value):
                pass

        class Pixel:
            def __init__(self, pin, count):
                self.color = None
                pixels.append(self)

            def __setitem__(self, index, color):
                self.color = color

            def write(self):
                pass

        displays = []
        pixels = []
        transport = Transport()
        transport.incoming.extend(
            b'!SensorIntervalSpeed:\n!SensorIntervalSpeed:1\n!SensorIntervalSpeed:600000\n'
            b'!SensorIntervalSpeed:200\n!SensorIntervalSpeed:200\n!SensorIntervalSpeed:0\n'
            b'!SensorIntervalSpeed:600001\n!SensorIntervalSpeed:not-a-number\n'
            b'!SensorIntervalSpeed:300\n!SensorIntervalSpeed:\n'
            b'!help:\n!help:Optical\n!help:Accelerometer\n!help:missing\n'
            b'!NeoPixels:[{"Index":0,"Red":200,"Brightness":128}]\n'
            b'!Buzzer:{"notes":[[69,100]]}\n!Buzzer:{"stop":true}\n'
            b'!NeoPixels:[{"Index":1}]\n!Display:hello\n'
        )
        env_sensor = TempHumiditySensor()
        optical_sensor = OpticalSensor()
        modules = {
            "machine": types.SimpleNamespace(Pin=Pin, PWM=PWM, I2C=lambda *a, **k: None),
            "neopixel": types.SimpleNamespace(NeoPixel=Pixel),
            "ssd1306": types.SimpleNamespace(SSD1306_I2C=Display),
            "sht31": types.SimpleNamespace(SHT31=lambda *a, **k: env_sensor),
            "picomate_sensors": types.SimpleNamespace(
                LSM6Gyroscope=lambda *a, **k: Gyroscope(),
                LTR381RGB=lambda *a, **k: optical_sensor,
                MMC5603Magnetometer=lambda *a, **k: Magnetometer(),
                PDMRMSMicrophone=lambda *a, **k: self.fail("Microphone should be disabled"),
            ),
            "rotary_irq_rp2": types.SimpleNamespace(RotaryIRQ=Encoder),
        }
        real_open = open
        real_replace = os.replace
        settings_dir = tempfile.TemporaryDirectory()
        self.addCleanup(settings_dir.cleanup)

        def redirected_open(path, *args, **kwargs):
            if path in ("sensor_interval_speed.txt", "sensor_interval_speed.txt.tmp"):
                path = os.path.join(settings_dir.name, path)
            return real_open(path, *args, **kwargs)

        def redirected_rename(source, target):
            source = os.path.join(settings_dir.name, source)
            target = os.path.join(settings_dir.name, target)
            with real_open(source) as saved:
                if saved.read() == "300":
                    raise OSError("storage failure")
            real_replace(source, target)

        with patch.dict(sys.modules, modules), \
                patch("builtins.open", side_effect=redirected_open), \
                patch("os.rename", side_effect=redirected_rename) as rename, \
                patch("flexiblehmi.USBSerial",
                      side_effect=(OSError("startup failed"), transport)) as serial, \
                patch("time.ticks_ms", side_effect=(0, 250, 250, 250, 350, 350,
                                                     400, 400), create=True) as clock, \
                patch("time.ticks_add", side_effect=lambda now, delta: now + delta,
                      create=True), \
                patch("time.ticks_diff", side_effect=lambda now, old: now - old,
                      create=True), \
                patch("time.sleep_ms",
                      side_effect=(None, None, None, KeyboardInterrupt()), create=True) as sleep:
            with self.assertRaises(KeyboardInterrupt):
                runpy.run_path("picomate_example.py")
            first_outgoing = transport.outgoing[:]
            self.assertEqual(rename.call_count, 4)
            transport.outgoing.clear()
            serial.side_effect = None
            serial.return_value = transport
            clock.side_effect = (0, 0, 0)
            sleep.side_effect = KeyboardInterrupt()
            with self.assertRaises(KeyboardInterrupt):
                runpy.run_path("picomate_example.py")
            self.assertIn(b"!SensorIntervalSpeed:200\n", transport.outgoing)
        self.assertTrue(any(
            "".join(frame).startswith("Error:Restarting: startup failed")
            for frame in displays[0].frames
        ))
        self.assertEqual(displays[0].lines[0], "Display:hello")
        self.assertEqual(pixels[0].color, (100, 0, 0))
        with real_open(os.path.join(settings_dir.name, "sensor_interval_speed.txt")) as saved:
            self.assertEqual(saved.read(), "200")
        self.assertEqual(first_outgoing, [
            b"!Temp:23.5\n",
            b"!Humi:48.0\n",
            b"!Gyroscope:[0.1, 0.2, 0.3]\n",
            b"!Accelerometer:[1.0, -2.0, 9.8]\n",
            b"!Magnetometer:[1, 2, 3]\n",
            b'!Optical:{"Lux": 22.0, "Red": 7, "Green": 5, "Blue": 8, "Infrared": 4}\n',
            b"!PIR:0\n",
            b"!Button:0\n",
            b"!SensorIntervalSpeed:50\n",
            b"!SensorIntervalSpeed:50\n",
            b"!SensorIntervalSpeed:1\n",
            b"!SensorIntervalSpeed:600000\n",
            b"!SensorIntervalSpeed:200\n",
            b"!SensorIntervalSpeed:200\n",
            b"!Error:SensorIntervalSpeed must be an integer from 1 to 600000 ms\n",
            b"!Error:SensorIntervalSpeed must be an integer from 1 to 600000 ms\n",
            b"!Error:SensorIntervalSpeed must be an integer from 1 to 600000 ms\n",
            b"!Error:storage failure\n",
            b"!SensorIntervalSpeed:200\n",
            b"!Encoder:1\n",
            b"!Gyroscope:[0.1, 0.2, 0.3]\n",
            b"!Accelerometer:[1.0, -2.0, 9.8]\n",
            b"!Magnetometer:[1, 2, 3]\n",
            b'!Optical:{"Lux": 22.0, "Red": 7, "Green": 5, "Blue": 8, "Infrared": 4}\n',
            b"!PIR:1\n",
            b"!Button:1\n",
            b"!Help:Available topics: help, display, Help, Encoder, Button, Temp, Humi, "
            b"Gyroscope, Accelerometer, Magnetometer, Optical, SensorIntervalSpeed, Microphone, PIR, "
            b"NeoPixels, NeoPixelsStatus, "
            b"Buzzer, BuzzerStatus, Error\n",
            b"!Help:JSON object: Lux in lux and Red, Green, Blue, Infrared raw readings, "
            b"at SensorIntervalSpeed.\n",
            b"!Help:Acceleration including gravity: JSON array [x, y, z] in m/s^2, "
            b"at SensorIntervalSpeed.\n",
            b"!Help:Unknown topic. Send !help: for available topics.\n",
            b"!NeoPixelsStatus:updated\n",
            b"!BuzzerStatus:playing\n",
            b"!BuzzerStatus:stopped\n",
            b"!Error:NeoPixels requires Index 0\n",
            b"!Button:0\n",
        ])


class PicoMateOutputTests(unittest.TestCase):
    def test_pixel_validation_and_brightness(self):
        self.assertEqual(parse_pixels('[{"Index":0,"Red":255,"Green":10,"Brightness":128}]'),
                         (128, 5, 0))
        self.assertEqual(parse_pixels('[{"Index":0,"Red":255,"Enabled":false}]'), (0, 0, 0))
        for value in ('{}', '[{"Index":1}]', '[{"Index":0,"Red":256}]',
                      '[{"Index":0,"Enabled":1}]', '[{"Index":false}]'):
            with self.subTest(value=value), self.assertRaises(ValueError):
                parse_pixels(value)

    def test_melody_formats_and_validation(self):
        self.assertEqual(parse_melody('{"notes":[[60,500],[null,100],[62,250]]}'),
                         [(0, 60), (500, None), (100, 62), (250, None)])
        self.assertEqual(parse_melody('{"events":[[10,144,60,100],[250,144,60,0]]}'),
                         [(10, 60), (250, None)])
        self.assertIsNone(parse_melody('{"stop":true}'))
        for value in ('{"notes":[[128,10]]}', '{"notes":[[60,0]]}',
                      '{"events":[[0,144,60,100],[0,144,61,100]]}',
                      '{"events":[[0,144,60,100]]}',
                      '{"events":[[0,128,60,0]]}', '{"stop":false}', 'not json'):
            with self.subTest(value=value), self.assertRaises(ValueError):
                parse_melody(value)

    def test_playback_advances_and_can_be_replaced_or_stopped(self):
        class PWM:
            def __init__(self):
                self.frequency = None
                self.duty = None

            def freq(self, value):
                self.frequency = value

            def duty_u16(self, value):
                self.duty = value

        pwm = PWM()
        with patch("time.ticks_ms", side_effect=(1000, 1000, 1499, 1500, 1600,
                                                  1600, 1600), create=True), \
                patch("time.ticks_add", side_effect=lambda now, delta: now + delta,
                      create=True), \
                patch("time.ticks_diff", side_effect=lambda now, old: now - old,
                      create=True):
            player = BuzzerPlayer(pwm)
            player.play(parse_melody('{"notes":[[69,500],[null,100],[72,200]]}'))
            self.assertFalse(player.update())
            self.assertEqual((pwm.frequency, pwm.duty), (440, 32768))
            self.assertFalse(player.update())
            self.assertEqual(pwm.duty, 32768)
            self.assertFalse(player.update())
            self.assertEqual(pwm.duty, 0)
            self.assertFalse(player.update())
            self.assertEqual((pwm.frequency, pwm.duty), (523, 32768))
            player.play(parse_melody('{"notes":[[60,20]]}'))
            self.assertEqual(pwm.duty, 0)
            self.assertFalse(player.update())
            self.assertEqual((pwm.frequency, pwm.duty), (262, 32768))
            player.stop()
            self.assertEqual(pwm.duty, 0)

    def test_timed_midi_events_finish_after_note_off(self):
        class PWM:
            def __init__(self):
                self.duty = None

            def freq(self, value):
                self.frequency = value

            def duty_u16(self, value):
                self.duty = value

        pwm = PWM()
        with patch("time.ticks_ms", side_effect=(100, 109, 110, 359, 360),
                   create=True), \
                patch("time.ticks_add", side_effect=lambda now, delta: now + delta,
                      create=True), \
                patch("time.ticks_diff", side_effect=lambda now, old: now - old,
                      create=True):
            player = BuzzerPlayer(pwm)
            player.play(parse_melody('{"events":[[10,144,69,100],[250,128,69,0]]}'))
            self.assertFalse(player.update())
            self.assertEqual(pwm.duty, 0)
            self.assertFalse(player.update())
            self.assertEqual((pwm.frequency, pwm.duty), (440, 32768))
            self.assertFalse(player.update())
            self.assertTrue(player.update())
            self.assertEqual(pwm.duty, 0)


class PicoMateSensorTests(unittest.TestCase):
    class I2C:
        def __init__(self):
            self.writes = []
            self.magnetometer_data = self._encode_magnetometer(
                524288, 524288 + 1024, 524288 - 512
            )

        @staticmethod
        def _encode_magnetometer(x, y, z):
            values = []
            low_bits = []
            for value in (x, y, z):
                values.extend(((value >> 12) & 0xFF, (value >> 4) & 0xFF))
                low_bits.append((value & 0x0F) << 4)
            return bytes(values + low_bits)

        def readfrom_mem(self, address, register, length):
            if address == 0x6A and register == 0x0F:
                return b"\x6a"
            if address == 0x6A and register == 0x22:
                return bytes((0x00, 0x10, 0x00, 0xF0, 0xFF, 0x7F))
            if address == 0x6A and register == 0x28:
                return bytes((0x00, 0x40, 0x00, 0x80, 0xFF, 0x7F))
            if address == 0x30 and register == 0x39:
                return b"\x10"
            if address == 0x30 and register == 0x18:
                return b"\x40"
            if address == 0x30 and register == 0x00:
                return self.magnetometer_data[:length]
            if address == 0x53 and register == 0x06:
                return b"\xC2"
            if address == 0x53 and register == 0x07:
                return b"\x28"
            if address == 0x53 and register in (0x0A, 0x0D, 0x10, 0x13):
                values = {0x0A: 1000, 0x0D: 2000, 0x10: 3000, 0x13: 4000}
                value = values[register]
                return bytes((value & 0xFF, (value >> 8) & 0xFF,
                              (value >> 16) & 0x0F))[:length]
            raise AssertionError((address, register, length))

        def writeto_mem(self, address, register, data):
            self.writes.append((address, register, data))

    def test_gyroscope_configures_and_converts_axes_to_radians_per_second(self):
        i2c = self.I2C()
        gyro = LSM6Gyroscope(i2c)

        x, y, z = gyro.read()

        self.assertAlmostEqual(x, 4096 * 0.00875 * 3.141592653589793 / 180)
        self.assertAlmostEqual(y, -4096 * 0.00875 * 3.141592653589793 / 180)
        self.assertAlmostEqual(z, 32767 * 0.00875 * 3.141592653589793 / 180)
        self.assertEqual(i2c.writes, [(0x6A, 0x12, b"\x44"), (0x6A, 0x11, b"\x40"),
                                      (0x6A, 0x10, b"\x40")])

    def test_accelerometer_converts_signed_axes_to_meters_per_second_squared(self):
        sensor = LSM6Gyroscope(self.I2C())

        x, y, z = sensor.read_acceleration()

        self.assertAlmostEqual(x, 16384 * 0.000061 * 9.80665)
        self.assertAlmostEqual(y, -32768 * 0.000061 * 9.80665)
        self.assertAlmostEqual(z, 32767 * 0.000061 * 9.80665)

    def test_magnetometer_decodes_signed_20_bit_axes_in_microtesla(self):
        with patch("time.ticks_ms", return_value=0, create=True), \
                patch("time.sleep_ms", return_value=None, create=True):
            magnetometer = MMC5603Magnetometer(self.I2C())
            values = magnetometer.read()

        self.assertAlmostEqual(values[0], 0)
        self.assertAlmostEqual(values[1], 6.25)
        self.assertAlmostEqual(values[2], -3.125)
        self.assertIn((0x30, 0x1B, b"\x21"), magnetometer.i2c.writes)

    def test_optical_sensor_reads_rgb_ir_and_calculates_lux(self):
        i2c = self.I2C()
        optical = LTR381RGB(i2c)

        with patch("time.ticks_ms", return_value=0, create=True):
            readings = optical.read()

        self.assertAlmostEqual(readings["Lux"], 0.8 * (2000 - 0.033 * 1000))
        self.assertEqual(
            (readings["Red"], readings["Green"], readings["Blue"], readings["Infrared"]),
            (3000, 2000, 4000, 1000),
        )

    def test_pdm_microphone_reports_centered_rms(self):
        words = []
        for sample in (88, 104) * 80:
            word_ones, remainder = divmod(sample, 6)
            for index in range(6):
                ones = word_ones + (index < remainder)
                words.append((1 << ones) - 1)

        class FakePIO:
            SHIFT_RIGHT = 0
            JOIN_RX = 1
            OUT_LOW = 2

        class StateMachine:
            def __init__(self, *args, **kwargs):
                self.words = iter(words)

            def active(self, value):
                pass

            def get(self):
                return next(self.words)

        rp2 = types.SimpleNamespace(
            PIO=FakePIO,
            StateMachine=StateMachine,
            asm_pio=lambda **kwargs: lambda program: program,
        )
        with patch.dict(sys.modules, {"rp2": rp2}):
            microphone = PDMRMSMicrophone(9, 8)

        self.assertAlmostEqual(microphone.read_rms(), 8 * 32767 / 96)


if __name__ == "__main__":
    unittest.main()
