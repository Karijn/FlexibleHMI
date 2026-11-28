"""NeoPixel command validation and non-blocking monophonic buzzer playback."""

import json
import time


def _integer(value, minimum, maximum):
    return type(value) is int and minimum <= value <= maximum


def parse_pixels(value):
    try:
        pixels = json.loads(value)
    except ValueError:
        raise ValueError("NeoPixels must be a JSON array")
    if not isinstance(pixels, list):
        raise ValueError("NeoPixels must be a JSON array")

    color = None
    for pixel in pixels:
        if not isinstance(pixel, dict) or pixel.get("Index") != 0:
            raise ValueError("NeoPixels requires Index 0")
        if type(pixel["Index"]) is not int:
            raise ValueError("NeoPixels requires Index 0")
        channels = [pixel.get(name, 0) for name in ("Red", "Green", "Blue")]
        brightness = pixel.get("Brightness", 255)
        enabled = pixel.get("Enabled", True)
        if (not all(_integer(channel, 0, 255) for channel in channels)
                or not _integer(brightness, 0, 255)
                or type(enabled) is not bool):
            raise ValueError("Invalid NeoPixels color, brightness, or enabled value")
        color = tuple(channel * brightness // 255 if enabled else 0
                      for channel in channels)
    return color


def parse_melody(value):
    try:
        command = json.loads(value)
    except ValueError:
        raise ValueError("Buzzer requires a JSON object")
    if not isinstance(command, dict) or len(command) != 1:
        raise ValueError("Buzzer requires one of notes, events, or stop")
    if command.get("stop") is True:
        return None

    if "notes" in command:
        notes = command["notes"]
        if not isinstance(notes, list) or not notes:
            raise ValueError("Buzzer notes must be a nonempty array")
        events = []
        delay = 0
        for item in notes:
            if (not isinstance(item, list) or len(item) != 2
                    or (item[0] is not None and not _integer(item[0], 0, 127))
                    or not _integer(item[1], 1, 600000)):
                raise ValueError("Each note requires MIDI note 0-127 or null and duration 1-600000 ms")
            events.append((delay, item[0]))
            delay = item[1]
        events.append((delay, None))
        return events

    if "events" in command:
        source = command["events"]
        if not isinstance(source, list) or not source:
            raise ValueError("Buzzer events must be a nonempty array")
        events = []
        active = None
        for item in source:
            if (not isinstance(item, list) or len(item) != 4
                    or not _integer(item[0], 0, 600000)
                    or not _integer(item[1], 128, 159)
                    or not _integer(item[2], 0, 127)
                    or not _integer(item[3], 0, 127)):
                raise ValueError("Each event requires delta_ms, status 128-159, note, velocity")
            delay, status, note, velocity = item
            channel = status & 15
            note_on = status >= 144 and velocity != 0
            if note_on:
                if active is not None:
                    raise ValueError("Buzzer cannot play overlapping notes")
                active = (channel, note)
                events.append((delay, note))
            else:
                if active != (channel, note):
                    raise ValueError("Buzzer note-off has no matching note-on")
                active = None
                events.append((delay, None))
        if active is not None:
            raise ValueError("Buzzer melody must end with note-off")
        return events

    raise ValueError("Buzzer requires one of notes, events, or stop")


class BuzzerPlayer:
    def __init__(self, pwm):
        self.pwm = pwm
        self.events = []
        self.index = 0
        self.deadline = 0
        self.pwm.duty_u16(0)

    def stop(self):
        self.events = []
        self.pwm.duty_u16(0)

    def play(self, events):
        self.stop()
        self.events = events
        self.index = 0
        self.deadline = time.ticks_add(time.ticks_ms(), events[0][0])

    def update(self):
        now = time.ticks_ms()
        while self.events and time.ticks_diff(now, self.deadline) >= 0:
            note = self.events[self.index][1]
            if note is None:
                self.pwm.duty_u16(0)
            else:
                self.pwm.freq(round(440 * 2 ** ((note - 69) / 12)))
                self.pwm.duty_u16(32768)
            self.index += 1
            if self.index == len(self.events):
                self.events = []
                return True
            self.deadline = time.ticks_add(self.deadline, self.events[self.index][0])
        return False
