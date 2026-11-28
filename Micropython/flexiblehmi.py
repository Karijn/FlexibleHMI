"""Line-oriented communication with FlexibleHMI over a byte stream."""

import json


def _valid_utf8(data):
    index = 0
    while index < len(data):
        first = data[index]
        if first < 0x80:
            index += 1
            continue
        if 0xC2 <= first <= 0xDF:
            count, low, high = 1, 0x80, 0xBF
        elif 0xE0 <= first <= 0xEF:
            count = 2
            low = 0xA0 if first == 0xE0 else 0x80
            high = 0x9F if first == 0xED else 0xBF
        elif 0xF0 <= first <= 0xF4:
            count = 3
            low = 0x90 if first == 0xF0 else 0x80
            high = 0x8F if first == 0xF4 else 0xBF
        else:
            return False
        if index + count >= len(data) or not low <= data[index + 1] <= high:
            return False
        for offset in range(2, count + 1):
            if not 0x80 <= data[index + offset] <= 0xBF:
                return False
        index += count + 1
    return True


class USBSerial:
    """Non-blocking USB serial input and USB serial output."""

    def __init__(self):
        import select
        import sys

        self._input = sys.stdin.buffer
        self._output = sys.stdout.buffer
        self._poll = select.poll()
        self._poll.register(self._input, select.POLLIN)

    def read(self, size):
        data = bytearray()
        while len(data) < size and self._poll.poll(0):
            char = self._input.read(1)
            if not char:
                break
            data.extend(char)
        return data

    def write(self, data):
        while data:
            written = self._output.write(data)
            if not written:
                raise OSError("USB serial write failed")
            data = data[written:]


class FlexibleHMI:
    """Send and receive !name:value messages using a byte-stream transport."""

    MAX_LINE_BYTES = 4096

    def __init__(self, transport, on_message, on_error):
        self.transport = transport
        self.on_message = on_message
        self.on_error = on_error
        self._buffer = bytearray()
        self._discarding = False

    def send(self, name, value):
        if (not isinstance(name, str) or not name or name != name.strip()
                or any(char in name for char in "!:\r\n")):
            raise ValueError("Invalid external name")
        if isinstance(value, (dict, list)):
            value = json.dumps(value)
        else:
            value = str(value)
        if "\r" in value or "\n" in value:
            raise ValueError("A value must not contain a line break")
        line = "!{}:{}".format(name, value).encode("utf-8")
        if len(line) > self.MAX_LINE_BYTES:
            raise ValueError("Message exceeds the line limit")
        self.transport.write(line + b"\n")

    def poll(self):
        """Process up to 256 available bytes without waiting for a full line."""
        data = self.transport.read(256)
        if not data:
            return
        for byte in data:
            if byte == 10:
                if not self._discarding:
                    line = bytes(self._buffer)
                    self._buffer = bytearray()
                    self._process_line(line.rstrip(b"\r"))
                else:
                    self._buffer = bytearray()
                    self._discarding = False
            elif not self._discarding:
                if len(self._buffer) == self.MAX_LINE_BYTES:
                    self._buffer = bytearray()
                    self._discarding = True
                    self.on_error("Serial message exceeds the line limit")
                else:
                    self._buffer.append(byte)

    def _process_line(self, line):
        if not _valid_utf8(line):
            self.on_error("Invalid UTF-8 message")
            return
        text = line.decode("utf-8")
        separator = text.find(":")
        if not text.startswith("!") or separator <= 1:
            self.on_error("Invalid message format")
            return
        name = text[1:separator]
        if name != name.strip() or "!" in name or "\r" in name:
            self.on_error("Invalid external name")
            return
        self.on_message(name, text[separator + 1:])
