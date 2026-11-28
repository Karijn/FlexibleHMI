import math
import time


_BYTE_POPCOUNT = tuple(bin(value).count("1") for value in range(256))


def _count_ones(word):
    return (
        _BYTE_POPCOUNT[word & 0xFF]
        + _BYTE_POPCOUNT[(word >> 8) & 0xFF]
        + _BYTE_POPCOUNT[(word >> 16) & 0xFF]
        + _BYTE_POPCOUNT[(word >> 24) & 0xFF]
    )


class LSM6Gyroscope:
    ADDRESS = 0x6A
    WHO_AM_I = 0x0F
    CTRL1_XL = 0x10
    CTRL2_G = 0x11
    CTRL3_C = 0x12
    OUTX_L_G = 0x22
    OUTX_L_XL = 0x28

    def __init__(self, i2c):
        self.i2c = i2c
        device_id = i2c.readfrom_mem(self.ADDRESS, self.WHO_AM_I, 1)[0]
        if device_id != 0x6A:
            raise OSError("LSM6DS3TR-C not found")

        i2c.writeto_mem(self.ADDRESS, self.CTRL3_C, b"\x44")
        i2c.writeto_mem(self.ADDRESS, self.CTRL2_G, b"\x40")
        i2c.writeto_mem(self.ADDRESS, self.CTRL1_XL, b"\x40")

    def read(self):
        return self._read_axes(self.OUTX_L_G, 0.00875 * math.pi / 180)

    def read_acceleration(self):
        return self._read_axes(self.OUTX_L_XL, 0.000061 * 9.80665)

    def _read_axes(self, register, scale):
        data = self.i2c.readfrom_mem(self.ADDRESS, register, 6)
        values = []
        for offset in (0, 2, 4):
            value = data[offset] | (data[offset + 1] << 8)
            if value & 0x8000:
                value -= 0x10000
            values.append(value * scale)
        return tuple(values)


class MMC5603Magnetometer:
    ADDRESS = 0x30
    PRODUCT_ID = 0x39
    STATUS = 0x18
    CTRL0 = 0x1B
    CTRL1 = 0x1C
    DATA = 0x00

    def __init__(self, i2c):
        self.i2c = i2c
        product_id = i2c.readfrom_mem(self.ADDRESS, self.PRODUCT_ID, 1)[0]
        if product_id != 0x10:
            raise OSError("MMC5603 not found")

        i2c.writeto_mem(self.ADDRESS, self.CTRL1, b"\x80")
        time.sleep_ms(20)
        i2c.writeto_mem(self.ADDRESS, self.CTRL1, b"\x00")
        i2c.writeto_mem(self.ADDRESS, self.CTRL0, b"\x08")
        time.sleep_ms(1)
        i2c.writeto_mem(self.ADDRESS, self.CTRL0, b"\x10")
        time.sleep_ms(1)

    def read(self):
        self.i2c.writeto_mem(self.ADDRESS, self.CTRL0, b"\x21")
        started = time.ticks_ms()
        while not self.i2c.readfrom_mem(self.ADDRESS, self.STATUS, 1)[0] & 0x40:
            if time.ticks_diff(time.ticks_ms(), started) >= 50:
                raise OSError("MMC5603 measurement timed out")
            time.sleep_ms(1)

        data = self.i2c.readfrom_mem(self.ADDRESS, self.DATA, 9)
        raw_values = (
            (data[0] << 12) | (data[1] << 4) | (data[6] >> 4),
            (data[2] << 12) | (data[3] << 4) | (data[7] >> 4),
            (data[4] << 12) | (data[5] << 4) | (data[8] >> 4),
        )
        return tuple((value - 524288) / 163.84 for value in raw_values)


class LTR381RGB:
    ADDRESS = 0x53
    PART_ID = 0x06
    STATUS = 0x07
    MEASUREMENT_RATE = 0x04
    GAIN = 0x05
    MAIN_CONTROL = 0x00
    CHANNELS = (0x0A, 0x0D, 0x10, 0x13)

    def __init__(self, i2c):
        self.i2c = i2c
        part_id = i2c.readfrom_mem(self.ADDRESS, self.PART_ID, 1)[0]
        if part_id >> 4 != 0x0C:
            raise OSError("LTR-381RGB sensor not found")

        i2c.writeto_mem(self.ADDRESS, self.MEASUREMENT_RATE, b"\x22")
        i2c.writeto_mem(self.ADDRESS, self.GAIN, b"\x00")
        i2c.writeto_mem(self.ADDRESS, self.MAIN_CONTROL, b"\x06")

    def read(self):
        started = time.ticks_ms()
        while not self.i2c.readfrom_mem(self.ADDRESS, self.STATUS, 1)[0] & 0x08:
            if time.ticks_diff(time.ticks_ms(), started) >= 500:
                raise OSError("LTR-381RGB measurement timed out")
            time.sleep_ms(5)

        channels = []
        for register in self.CHANNELS:
            data = self.i2c.readfrom_mem(self.ADDRESS, register, 3)
            channels.append(
                ((data[2] & 0x0F) << 16) | (data[1] << 8) | data[0]
            )

        infrared, green, red, blue = channels
        lux = 0.8 * max(0, green - 0.033 * infrared)
        return {
            "Lux": lux,
            "Red": red,
            "Green": green,
            "Blue": blue,
            "Infrared": infrared,
        }


class PDMRMSMicrophone:
    SAMPLE_COUNT = 160
    PDM_WORDS_PER_SAMPLE = 6
    PDM_CLOCK_HZ = 3072000

    def __init__(self, clock_pin, data_pin):
        import rp2

        @rp2.asm_pio(
            in_shiftdir=rp2.PIO.SHIFT_RIGHT,
            fifo_join=rp2.PIO.JOIN_RX,
            sideset_init=rp2.PIO.OUT_LOW,
        )
        def capture_pdm():
            wrap_target()
            set(x, 31)
            label("bitloop")
            nop().side(1)[2]
            nop().side(1)
            in_(pins, 1).side(0)
            nop().side(0)[1]
            jmp(x_dec, "bitloop")
            # Drop full-FIFO samples rather than stalling the microphone clock.
            push(noblock).side(0)
            wrap()

        self._state_machine = rp2.StateMachine(
            0,
            capture_pdm,
            # Eight clock cycles per bit plus set/push overhead per 32-bit word.
            freq=self.PDM_CLOCK_HZ * 8 + self.PDM_CLOCK_HZ // 16,
            in_base=data_pin,
            sideset_base=clock_pin,
        )
        self._state_machine.active(1)

    def read_rms(self):
        samples = []
        midpoint = self.PDM_WORDS_PER_SAMPLE * 16
        for _ in range(self.SAMPLE_COUNT):
            ones = 0
            for _ in range(self.PDM_WORDS_PER_SAMPLE):
                ones += _count_ones(self._state_machine.get())
            samples.append(ones - midpoint)

        mean = sum(samples) / len(samples)
        squared_sum = sum((sample - mean) ** 2 for sample in samples)
        return math.sqrt(squared_sum / len(samples)) * (32767 / midpoint)
