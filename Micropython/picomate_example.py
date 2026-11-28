"""PicoMate OLED and rotary encoder example for FlexibleHMI."""

from machine import I2C, Pin, PWM
from neopixel import NeoPixel
from rotary_irq_rp2 import RotaryIRQ
from ssd1306 import SSD1306_I2C
from sht31 import SHT31
import os
import time

from flexiblehmi import FlexibleHMI, USBSerial
from picomate_outputs import BuzzerPlayer, parse_melody, parse_pixels
from picomate_sensors import (
    LSM6Gyroscope,
    LTR381RGB,
    MMC5603Magnetometer,
    PDMRMSMicrophone,
)


ENABLE_MICROPHONE = False

i2c = I2C(0, sda=Pin(16), scl=Pin(17), freq=400000)
display = SSD1306_I2C(128, 64, i2c)
i2c_sensor = I2C(1, sda=Pin(14), scl=Pin(15), freq=400000)
sensor = SHT31(i2c_sensor, addr=0x44)
gyroscope = LSM6Gyroscope(i2c_sensor)
magnetometer = MMC5603Magnetometer(i2c_sensor)
optical_sensor = LTR381RGB(i2c_sensor)
microphone = PDMRMSMicrophone(Pin(9), Pin(8)) if ENABLE_MICROPHONE else None
pir = Pin(28, Pin.IN, Pin.PULL_DOWN)
button = Pin(26, Pin.IN, Pin.PULL_DOWN)
pixel = NeoPixel(Pin(22), 1)
buzzer = BuzzerPlayer(PWM(Pin(27)))
encoder = RotaryIRQ(pin_num_clk=6, pin_num_dt=7, min_val=0, max_val=1023,
                    reverse=False, range_mode=RotaryIRQ.RANGE_WRAP)

SENSOR_INTERVAL_MS = 50
SENSOR_INTERVAL_FILE = "sensor_interval_speed.txt"
MICROPHONE_INTERVAL_MS = 100
TEMPERATURE_INTERVAL_MS = 10000

MESSAGE_HELP = {
    "help": "Send !help: for a list or !help:<message> for details.",
    "display": "Send !<name>:<value> to show the name and value on the OLED; help is reserved.",
    "Help": "Help response: text describing available messages, a message, or an unknown topic.",
    "Encoder": "Encoder position: integer from 0 to 1023, sent on change.",
    "Button": "Encoder button: raw GPIO level 0 or 1, sent at startup and on change.",
    "Temp": "Temperature: degrees Celsius, sent at startup and every 10 seconds.",
    "Humi": "Relative humidity: percent, sent at startup and every 10 seconds.",
    "Gyroscope": "Angular velocity: JSON array [x, y, z] in radians/second, at SensorIntervalSpeed.",
    "Accelerometer": "Acceleration including gravity: JSON array [x, y, z] in m/s^2, at SensorIntervalSpeed.",
    "Magnetometer": "Magnetic field: JSON array [x, y, z] in microtesla, at SensorIntervalSpeed.",
    "Optical": "JSON object: Lux in lux and Red, Green, Blue, Infrared raw readings, at SensorIntervalSpeed.",
    "SensorIntervalSpeed": "Send an integer 1-600000 ms to set, or an empty value to get. Saved across restarts.",
    "Microphone": "PDM RMS: normalized 0-32767, every 100 ms; disabled by default.",
    "PIR": "Motion sensor: raw GPIO level 0 or 1, sent at startup and on change.",
    "NeoPixels": "Send JSON array of objects: Index 0; Red, Green, Blue 0-255 (default 0); "
                 "Brightness 0-255 (default 255); Enabled true/false (default true).",
    "NeoPixelsStatus": "NeoPixel command status: updated.",
    "Buzzer": "Send JSON with notes [[note,duration_ms],...] (note 0-127 or null; duration 1-600000) "
              "or events [[delta_ms,status,note,velocity],...] (delta 0-600000 ms; status 128-159; "
              "note and velocity 0-127; note-on velocity 0 is note-off). One note at a time; "
              "note-offs must match. Send {\"stop\":true} to stop.",
    "BuzzerStatus": "Buzzer command status: playing, stopped, or finished.",
    "Error": "An invalid command or a failed settings save was reported.",
}


def parse_sensor_interval(value):
    value = value.strip()
    significant = value.lstrip("0")
    if (not value or any(char < "0" or char > "9" for char in value)
            or len(significant) > 6):
        raise ValueError("SensorIntervalSpeed must be an integer from 1 to 600000 ms")
    interval = int(significant or "0")
    if not 1 <= interval <= 600000:
        raise ValueError("SensorIntervalSpeed must be an integer from 1 to 600000 ms")
    return interval


def load_sensor_interval():
    try:
        with open(SENSOR_INTERVAL_FILE, "r") as saved:
            value = saved.read()
    except OSError as error:
        if error.args and error.args[0] == 2:
            return SENSOR_INTERVAL_MS
        raise
    return parse_sensor_interval(value)


def save_sensor_interval(interval):
    temporary = SENSOR_INTERVAL_FILE + ".tmp"
    with open(temporary, "w") as saved:
        saved.write(str(interval))
    os.rename(temporary, SENSOR_INTERVAL_FILE)


def show_message(name, value):
    display.fill(0)
    lines = (name + ":" + value)
    for row in range(8):
        display.text(lines[row * 16:(row + 1) * 16], 0, row * 8)
    display.show()


def show_error(message):
    show_message("Error", message)


def send_temperature_humidity(link):
    temperature, humidity = sensor.get_temp_humi()
    link.send("Temp", temperature)
    link.send("Humi", humidity)


def send_motion_and_optical_readings(link):
    link.send("Gyroscope", list(gyroscope.read()))
    link.send("Accelerometer", list(gyroscope.read_acceleration()))
    link.send("Magnetometer", list(magnetometer.read()))
    link.send("Optical", optical_sensor.read())


def main():
    sensor_interval_ms = load_sensor_interval()

    def received(name, value):
        nonlocal sensor_interval_ms
        show_message(name, value)
        if name == "help":
            topic = value.strip()
            if not topic:
                link.send("Help", "Available topics: " + ", ".join(MESSAGE_HELP))
            elif topic in MESSAGE_HELP:
                link.send("Help", MESSAGE_HELP[topic])
            else:
                link.send("Help", "Unknown topic. Send !help: for available topics.")
        elif name == "SensorIntervalSpeed":
            if value.strip():
                try:
                    interval = parse_sensor_interval(value)
                    if interval != sensor_interval_ms:
                        save_sensor_interval(interval)
                        sensor_interval_ms = interval
                except (ValueError, OSError) as error:
                    show_error(str(error))
                    link.send("Error", str(error))
                    return
            link.send("SensorIntervalSpeed", sensor_interval_ms)
        elif name == "NeoPixels":
            try:
                color = parse_pixels(value)
            except ValueError as error:
                show_error(str(error))
                link.send("Error", str(error))
                return
            if color is not None:
                pixel[0] = color
                pixel.write()
            link.send("NeoPixelsStatus", "updated")
        elif name == "Buzzer":
            try:
                melody = parse_melody(value)
            except ValueError as error:
                show_error(str(error))
                link.send("Error", str(error))
                return
            if melody is None:
                buzzer.stop()
                link.send("BuzzerStatus", "stopped")
            else:
                buzzer.play(melody)
                link.send("BuzzerStatus", "playing")

    link = FlexibleHMI(USBSerial(), received, show_error)
    show_message("FlexibleHMI", "ready")
    send_temperature_humidity(link)
    send_motion_and_optical_readings(link)
    if microphone is not None:
        link.send("Microphone", microphone.read_rms())
    pir_state = pir.value()
    link.send("PIR", pir_state)
    button_state = button.value()
    link.send("Button", button_state)
    link.send("SensorIntervalSpeed", sensor_interval_ms)

    last_sensor_time = time.ticks_ms()
    last_microphone_time = last_sensor_time
    last_temperature_time = last_sensor_time
    previous = encoder.value()
    while True:
        link.poll()
        if buzzer.update():
            link.send("BuzzerStatus", "finished")
        current = encoder.value()
        if current != previous:
            link.send("Encoder", current)
            previous = current
        now = time.ticks_ms()
        if time.ticks_diff(now, last_sensor_time) >= sensor_interval_ms:
            send_motion_and_optical_readings(link)
            last_sensor_time = now
        if (microphone is not None
                and time.ticks_diff(now, last_microphone_time) >= MICROPHONE_INTERVAL_MS):
            link.send("Microphone", microphone.read_rms())
            last_microphone_time = now
        if time.ticks_diff(now, last_temperature_time) >= TEMPERATURE_INTERVAL_MS:
            send_temperature_humidity(link)
            last_temperature_time = now
        current_pir_state = pir.value()
        if current_pir_state != pir_state:
            pir_state = current_pir_state
            link.send("PIR", pir_state)
        current_button_state = button.value()
        if current_button_state != button_state:
            button_state = current_button_state
            link.send("Button", button_state)
        #time.sleep_ms(10)


def run_forever():
    while True:
        try:
            try:
                main()
            finally:
                buzzer.stop()
        except Exception as error:
            show_error("Restarting: " + str(error))
            time.sleep_ms(1000)


run_forever()
