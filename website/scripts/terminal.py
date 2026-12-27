"""Runs a console program in a pseudo-terminal and draws its screen as an image."""

import threading
import time

import pyte
from PIL import Image, ImageDraw, ImageFont
from winpty import PtyProcess

FONT = r"C:\Windows\Fonts\CascadiaMono.ttf"
FONT_SIZE = 20
PADDING = 14
BAR = 40

BACKGROUND = "#0E1116"
FOREGROUND = "#F0F3F7"
CHROME = "#151A21"
EDGE = "#262E39"
TITLE = "#A7B1BF"

NAMED = {
    "black": "#0E1116", "red": "#F27E7A", "green": "#46BE86", "brown": "#E3A63B",
    "blue": "#2F6BE8", "magenta": "#B48CF2", "cyan": "#5CC8D7", "white": "#F0F3F7",
}

KEYS = {"enter": "\r", "esc": "\x1b", "tab": "\t", "down": "\x1b[B", "up": "\x1b[A", "delete": "\x1b[3~"}


def colour(value, fallback):
    if value == "default":
        return fallback
    return NAMED.get(value, f"#{value}" if len(value) == 6 else fallback)


class Terminal:
    def __init__(self, command, columns=110, rows=28, title="helix-tui"):
        self.title = title
        self.screen = pyte.Screen(columns, rows)
        self.stream = pyte.Stream(self.screen)
        self.lock = threading.Lock()
        self.process = PtyProcess.spawn(command, dimensions=(rows, columns))
        self.font = ImageFont.truetype(FONT, FONT_SIZE)
        self.cell = round(self.font.getlength("M"))
        ascent, descent = self.font.getmetrics()
        self.line = ascent + descent
        threading.Thread(target=self._read, daemon=True).start()

    def _read(self):
        while True:
            try:
                text = self.process.read(65536)
            except (EOFError, ConnectionError, OSError):
                return
            # A real terminal answers these; without a reply the driver waits for its timeout.
            if "\x1b[c" in text:
                self.process.write("\x1b[?64;4;22c")
            if "\x1b[6n" in text:
                self.process.write("\x1b[1;1R")
            with self.lock:
                self.stream.feed(text)

    def text(self):
        with self.lock:
            return "\n".join(self.screen.display)

    def wait_for(self, text, timeout=30):
        end = time.time() + timeout
        while text not in self.text():
            if time.time() > end:
                raise LookupError(f"{text!r} is not on the screen:\n{self.text()}")
            time.sleep(0.1)

    def press(self, *keys, delay=0.3):
        for key in keys:
            self.process.write(KEYS.get(key, key))
            time.sleep(delay)

    def type(self, text, delay=0.05):
        for character in text:
            self.process.write(character)
            time.sleep(delay)

    def close(self):
        if self.process.isalive():
            self.process.terminate(force=True)

    def grab(self):
        columns, rows = self.screen.columns, self.screen.lines
        width = columns * self.cell + 2 * PADDING
        height = rows * self.line + 2 * PADDING + BAR
        image = Image.new("RGB", (width, height), BACKGROUND)
        draw = ImageDraw.Draw(image)

        draw.rectangle((0, 0, width, BAR), fill=CHROME)
        draw.line((0, BAR, width, BAR), fill=EDGE)
        for index in range(3):
            x = 18 + index * 20
            draw.ellipse((x, BAR // 2 - 5, x + 10, BAR // 2 + 5), fill="#3B4656")
        draw.text((width // 2, BAR // 2), self.title, font=self.font, fill=TITLE, anchor="mm")

        with self.lock:
            for y in range(rows):
                line = self.screen.buffer[y]
                for x in range(columns):
                    char = line[x]
                    fore, back = colour(char.fg, FOREGROUND), colour(char.bg, BACKGROUND)
                    if char.reverse:
                        fore, back = back, fore
                    left, top = PADDING + x * self.cell, BAR + PADDING + y * self.line
                    if back != BACKGROUND:
                        draw.rectangle((left, top, left + self.cell - 1, top + self.line - 1), fill=back)
                    if char.data.strip():
                        draw.text((left, top), char.data, font=self.font, fill=fore)
        return image
