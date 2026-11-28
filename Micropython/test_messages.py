from machine import Pin, UART
import neopixel
import time
import ujson
import sys
import select
from machine import Pin, I2C
from ssd1306 import SSD1306_I2C
import sht31


if sys.platform == 'esp8266' or sys.platform == 'esp32':
    from rotary_irq_esp import RotaryIRQ
elif sys.platform == 'pyboard':
    from rotary_irq_pyb import RotaryIRQ
elif sys.platform == 'rp2':
    from rotary_irq_rp2 import RotaryIRQ
else:
    print('Warning:  The Rotary module has not been tested on this platform')



i2c0=I2C(0, sda=Pin(16), scl=Pin(17), freq=400000)
i2c1=I2C(1, sda=Pin(14), scl=Pin(15), freq=400000)
oled = SSD1306_I2C(128, 64, i2c0)

oled.fill(0)             # Clear the display
oled.text("WELCOME!", 0, 0)
oled.text("This is a text", 0, 16)
oled.text("GOOD BYE", 0, 32)
oled.show()


# Hardware configuration
LED_PIN = 22
PIXEL_COUNT = 1

# UART_ID = 2
# UART_TX_PIN = 17
# UART_RX_PIN = 16
# UART_BAUD_RATE = 9600
# 
# 
# uart = UART(
#     UART_ID,
#     baudrate=UART_BAUD_RATE,
#     tx=Pin(UART_TX_PIN),
#     rx=Pin(UART_RX_PIN),
#     timeout=50,
# )

kbpoll = select.poll()
kbpoll.register(sys.stdin, select.POLLIN)

strip = neopixel.NeoPixel(
    Pin(LED_PIN),
    PIXEL_COUNT,
)


pixel_values = []


for index in range(PIXEL_COUNT):
    pixel_values.append(
        {
            "Index": index,
            "Red": 0,
            "Green": 0,
            "Blue": 0,
            "Brightness": 255,
            "Enabled": False,
        }
    )


receive_buffer = ""


def send_variable(name, value):
    message = "!{}:{}\n".format(name, value)
    #uart.write(message)
    sys.stdout.write(message)


def send_message(name, value):
    send_variable(name, value)


def send_error(message):
    send_variable("Error", message)


def clamp_byte(value):
    try:
        value = int(value)
    except (TypeError, ValueError):
        return 0

    if value < 0:
        return 0

    if value > 255:
        return 255

    return value


def scale_color(color, brightness):
    return int(int(color) * int(brightness) / 255)


def clear_pixels():
    for pixel in pixel_values:
        pixel["Red"] = 0
        pixel["Green"] = 0
        pixel["Blue"] = 0
        pixel["Enabled"] = False

    strip.fill((0, 0, 0))
    strip.write()


def apply_pixels():
    for pixel in pixel_values:
        index = pixel["Index"]

        if not pixel["Enabled"]:
            strip[index] = (0, 0, 0)
            continue

        red = scale_color(pixel["Red"], pixel["Brightness"])

        green = scale_color(pixel["Green"], pixel["Brightness"])

        blue = scale_color(pixel["Blue"], pixel["Brightness"])

        strip[index] = (red, green, blue)

    strip.write()


def send_pixel_values():
    payload = ujson.dumps(pixel_values)
    send_variable("NeoPixels", payload)


def apply_neopixel_values(payload):
    try:
        received_pixels = ujson.loads(payload)
    except ValueError:
        send_error("Invalid NeoPixels JSON")
        return

    if not isinstance(received_pixels, list):
        send_error("NeoPixels value must be an array")
        return

    for received_pixel in received_pixels:
        if not isinstance(received_pixel, dict):
            continue

        index = received_pixel.get("Index", -1)

        try:
            index = int(index)
        except (TypeError, ValueError):
            continue

        if index < 0 or index >= PIXEL_COUNT:
            continue

        pixel = pixel_values[index]

        pixel["Red"] = clamp_byte(received_pixel.get("Red", 0))

        pixel["Green"] = clamp_byte(received_pixel.get("Green", 0))

        pixel["Blue"] = clamp_byte(received_pixel.get("Blue", 0))

        pixel["Brightness"] = clamp_byte(received_pixel.get("Brightness", 255))

        pixel["Enabled"] = bool(received_pixel.get("Enabled", True))

    apply_pixels()
    send_message("NeoPixels", "updated")


def process_led_command(value):
    value = value.strip().upper()

    if value == "ON":
        for pixel in pixel_values:
            pixel["Enabled"] = True

        apply_pixels()
        send_variable("LED", "ON")
        return

    if value == "OFF":
        for pixel in pixel_values:
            pixel["Enabled"] = False

        apply_pixels()
        send_variable("LED", "OFF")
        return

    send_error("LED must be ON or OFF")


def run_test_pattern():
    colors = [
        (255, 0, 0),
        (0, 255, 0),
        (0, 0, 255),
    ]

    for color in colors:
        for index in range(PIXEL_COUNT):
            strip.fill((0, 0, 0))
            strip[index] = color
            strip.write()
            time.sleep_ms(100)

    apply_pixels()


def process_message(message):
    message = message.strip()

    oled.fill(0)             # Clear the display

    if not message:
        return

    if not message.startswith("!"):
        send_error("Message must start with !")
        oled.text("Message must start with !", 0, 0)
        oled.show()
        return

    separator_index = message.find(":")

    if separator_index <= 1:
        send_error("Invalid message format")
        oled.text("Invalid message format", 0, 0)
        oled.show()
        return


    variable_name = message[1:separator_index]
    variable_value = message[separator_index + 1:]
    oled.text(variable_name, 0, 0)
    oled.text(variable_value, 0, 16)
    oled.show()

    if variable_name == "NeoPixels":
        apply_neopixel_values(variable_value)
        return

    if variable_name == "GET_NeoPixels":
        send_pixel_values()
        return

    if variable_name == "CLEAR_NeoPixels":
        clear_pixels()
        send_pixel_values()
        return

    if variable_name == "TEST_NeoPixels":
        run_test_pattern()
        return

    if variable_name == "LED":
        process_led_command(variable_value)
        return

    send_error("Unknown variable: " + variable_name)


def read_serial_messages():
    global receive_buffer
    data = None
    #data = uart.read()
    available = kbpoll.poll(0)
    if available:
        data = sys.stdin.readline()
        
    if data is None:
        return

    try:
        receive_buffer += data #.decode("utf-8")
    except UnicodeError:
        send_error("Invalid UTF-8 data")
        receive_buffer = ""
        return

    while "\n" in receive_buffer:
        line_end = receive_buffer.find("\n")
        message = receive_buffer[:line_end]
        receive_buffer = receive_buffer[line_end + 1:]

        process_message(message)


encoder = RotaryIRQ(pin_num_clk=6,
              pin_num_dt=7,
              min_val=0,
              max_val=1023,
              reverse=False,
              range_mode=RotaryIRQ.RANGE_WRAP)

button_last_state = False # initial state of encoder's button 
button_current_state = "" # empty string ---> current state of button

def button(pin):
    # get global variable
    global button_last_state
    global button_current_state
    
    button_current_state = pin.value()
    
    if button_current_state != button_last_state:
       
       # write some code here for button press
 
        send_variable("Button", button_current_state)

        #print("Button is Pressed ")
                       
        button_last_state = button_current_state

# define encoder pins
switch = Pin(26, mode=Pin.IN, pull = Pin.PULL_DOWN) # inbuilt switch on the rotary encoder, ACTIVE LOW

# attach interrupt to the switch pin ( SW pin of encoder module )
#switch.irq(trigger = Pin.IRQ_FALLING, handler = button)




def initialize():
    clear_pixels()

    time.sleep_ms(500)

    oled.fill(0)             # Clear the display
    oled.text("Arduino is ready", 0, 16)
    oled.show()

    #Basic functions:

#     oled.poweroff()     # power off the display, pixels persist in memory
#     oled.poweron()      # power on the display, pixels redrawn
#     oled.contrast(0)    # dim
#     oled.contrast(255)  # bright
#     oled.invert(1)      # display inverted
#     oled.invert(0)      # display normal
#     oled.rotate(True)   # rotate 180 degrees
#     oled.rotate(False)  # rotate 0 degrees
#     oled.show()         # write the contents of the FrameBuffer to display memory

#     oled.fill(0)                         # fill entire screen with colour=0
#     oled.pixel(0, 10)                    # get pixel at x=0, y=10
#     oled.pixel(0, 10, 1)                 # set pixel at x=0, y=10 to colour=1
#     oled.hline(0, 8, 4, 1)               # draw horizontal line x=0, y=8, width=4, colour=1
#     oled.vline(0, 8, 4, 1)               # draw vertical line x=0, y=8, height=4, colour=1
#     oled.line(0, 0, 127, 63, 1)          # draw a line from 0,0 to 127,63
#     oled.rect(10, 10, 107, 43, 1)        # draw a rectangle outline 10,10 to 117,53, colour=1
#     oled.fill_rect(10, 10, 107, 43, 1)   # draw a solid rectangle 10,10 to 117,53, colour=1
#     oled.text('Hello World', 0, 0, 1)    # draw some text at x=0, y=0, colour=1
#     oled.scroll(20, 0)                   # scroll 20 pixels to the right
#     oled.show()

#     import framebuf
#     fbuf = framebuf.FrameBuffer(bytearray(8 * 8 * 1), 8, 8, framebuf.MONO_VLSB)
#     fbuf.line(0, 0, 7, 7, 1)
#     oled.blit(fbuf, 10, 10, 0)           # draw on top at x=10, y=10, key=0
#     oled.show()

    # Draw the MicroPython logo and print some text:
    oled.fill(0)
    oled.fill_rect(0, 0, 32, 32, 1)
    oled.fill_rect(2, 2, 28, 28, 0)
    oled.vline(9, 8, 22, 1)
    oled.vline(16, 2, 22, 1)
    oled.vline(23, 8, 22, 1)
    oled.fill_rect(26, 24, 2, 4, 1)
    oled.text('MicroPython', 40, 0, 1)
    oled.text('SSD1306', 40, 12, 1)
    oled.text('OLED 128x64', 40, 24, 1)
    oled.show()
    
    send_message("Arduino", "ready")
    send_pixel_values()


initialize()

sensor = sht31.SHT31(i2c1, addr=0x44)
print(sensor.get_temp_humi())

old_temp = -1000
old_humi = -1000

encoder_old = encoder.value()
        
last_time = 0

while True:
    read_serial_messages()

    encoder_new = encoder.value()
    if encoder_old != encoder_new:
        encoder_old = encoder_new
        send_variable("Encoder", encoder_new)
      
    current_time = time.ticks_ms()
    if current_time - last_time > 10000:
        last_time = current_time
        (temp, humi) = sensor.get_temp_humi()
        old_temp = temp
        send_variable("Temp", temp)
        old_humi = humi
        send_variable("Humi", humi)


    button(switch)
    time.sleep_ms(10)
    

