"""Record the documentation GIFs and screenshots from the real Helix app.

Windows only. Publishes Helix under a separate company and title so its data
lives in %LOCALAPPDATA%\\HelixMedia rather than beside a real install, registers
a throwaway account, adds drives on RFC 5737 documentation addresses (they reach
nothing, on any network), and drives the window through UI Automation while
PrintWindow captures frames. The terminal interface is then recorded in a pseudo-terminal
(terminal.py) against the same throwaway data. Stop any running Helix first: the single-instance
mutex would hand the launch to it.

    python -m venv .venv && .venv\\Scripts\\pip install pywinauto pillow pywinpty pyte
    .venv\\Scripts\\python website\\scripts\\record-media.py

A few steps click with the real mouse (the drive rows' chips are tap targets
with no UI Automation pattern), so leave the machine alone while it runs.
"""

import ctypes
import ctypes.wintypes as wt
import os
import shutil
import subprocess
import sys
import tempfile
import threading
import time
import winreg
from pathlib import Path

import pywinauto.mouse as mouse
from PIL import Image, ImageStat
from pywinauto import Application

from terminal import Terminal

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "website" / "public" / "media"
APP_DIR = Path(tempfile.gettempdir()) / "helix-media-app"
TUI_DIR = Path(tempfile.gettempdir()) / "helix-media-tui"
SOURCE_DIR = Path(tempfile.gettempdir()) / "helix-media-source"
DATA_DIR = Path(os.environ["LOCALAPPDATA"]) / "HelixMedia"

USERNAME = "demo"
PASSWORD = "Demo-Helix-2026!"
DRIVES = [
    ("Media Vault", "192.0.2.20"),
    ("Backups", "192.0.2.20"),
    ("Photo Archive", "192.0.2.20"),
    ("Documents", "198.51.100.21"),
    ("Music Library", "198.51.100.21"),
    ("Downloads", "198.51.100.21"),
]

GIF_WIDTH = 1100
PNG_WIDTH = 1600

LINK_KEYS = (r"Software\Classes\helix\shell\open\command", r"Software\Classes\helix\DefaultIcon")

app = None

user32 = ctypes.windll.user32
gdi32 = ctypes.windll.gdi32
user32.SetProcessDPIAware()
user32.SetWindowPos.argtypes = [wt.HWND, wt.HWND] + [ctypes.c_int] * 4 + [wt.UINT]
SCALE = user32.GetDpiForSystem() / 96
TYPING = threading.Lock()


class BITMAPINFOHEADER(ctypes.Structure):
    _fields_ = [
        ("biSize", wt.DWORD), ("biWidth", wt.LONG), ("biHeight", wt.LONG),
        ("biPlanes", wt.WORD), ("biBitCount", wt.WORD), ("biCompression", wt.DWORD),
        ("biSizeImage", wt.DWORD), ("biXPelsPerMeter", wt.LONG), ("biYPelsPerMeter", wt.LONG),
        ("biClrUsed", wt.DWORD), ("biClrImportant", wt.DWORD),
    ]


def copy_source():
    """Copies what git would commit. An ignored Package.appxmanifest in the working tree
    overrides Company and AssemblyTitle, and the recording would land in a real data folder."""
    shutil.rmtree(SOURCE_DIR, ignore_errors=True)
    listed = subprocess.run(
        ["git", "ls-files", "-z", "-co", "--exclude-standard", "--", "src", "*.props", "*.targets", "global.json", "nuget.config"],
        cwd=ROOT, check=True, capture_output=True,
    ).stdout.decode("utf-8")
    for name in filter(None, listed.split("\0")):
        source = ROOT / name
        if source.is_file():
            target = SOURCE_DIR / name
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(source, target)


def publish():
    shutil.rmtree(APP_DIR, ignore_errors=True)
    shutil.rmtree(TUI_DIR, ignore_errors=True)
    copy_source()
    subprocess.run(
        [
            "dotnet", "publish", str(SOURCE_DIR / "src" / "Helix.App" / "Helix.App.csproj"),
            "-c", "Release", "-f", "net11.0-windows10.0.19041.0",
            "-p:RuntimeIdentifierOverride=win-x64",
            "-p:Company=HelixMedia", "-p:AssemblyTitle=HelixMedia",
            "-o", str(APP_DIR), "-v", "q", "-nologo", "-clp:ErrorsOnly",
        ],
        check=True,
    )
    subprocess.run(
        [
            "dotnet", "publish", str(SOURCE_DIR / "src" / "Helix.Tui" / "Helix.Tui.csproj"),
            "-c", "Release", "-p:Company=HelixMedia", "-p:AssemblyTitle=HelixMedia",
            "-o", str(TUI_DIR), "-v", "q", "-nologo", "-clp:ErrorsOnly",
        ],
        check=True,
    )
    shutil.rmtree(SOURCE_DIR, ignore_errors=True)


def launch():
    shutil.rmtree(DATA_DIR, ignore_errors=True)
    exe = APP_DIR / "Helix.App.exe"
    global app
    app = subprocess.Popen([str(exe)], cwd=str(APP_DIR))
    time.sleep(8)
    if app.poll() is not None:
        raise SystemExit("Helix exited at once. Quit any running Helix first.")
    if not DATA_DIR.exists():
        raise SystemExit(f"Helix did not use {DATA_DIR}: stopping before it writes to a real data folder.")


def quit_app():
    if app is not None and app.poll() is None:
        app.kill()
        app.wait()
    time.sleep(2)


def stop():
    quit_app()
    shutil.rmtree(DATA_DIR, ignore_errors=True)


def link_values():
    values = {}
    for key in LINK_KEYS:
        try:
            values[key] = winreg.QueryValue(winreg.HKEY_CURRENT_USER, key)
        except OSError:
            pass
    return values


def win():
    return Application(backend="uia").connect(process=app.pid, timeout=20).top_window()


def grab(hwnd):
    r = wt.RECT()
    user32.GetWindowRect(hwnd, ctypes.byref(r))
    w, h = r.right - r.left, r.bottom - r.top
    hdc = user32.GetWindowDC(hwnd)
    mdc = gdi32.CreateCompatibleDC(hdc)
    bmp = gdi32.CreateCompatibleBitmap(hdc, w, h)
    gdi32.SelectObject(mdc, bmp)
    user32.PrintWindow(hwnd, mdc, 2)
    bi = BITMAPINFOHEADER(biSize=ctypes.sizeof(BITMAPINFOHEADER), biWidth=w, biHeight=-h, biPlanes=1, biBitCount=32)
    buf = ctypes.create_string_buffer(w * h * 4)
    gdi32.GetDIBits(mdc, bmp, 0, h, buf, ctypes.byref(bi), 0)
    gdi32.DeleteObject(bmp)
    gdi32.DeleteDC(mdc)
    user32.ReleaseDC(hwnd, hdc)
    frame = Image.frombuffer("RGB", (w, h), buf, "raw", "BGRX", 0, 1)
    # Drop the resize border and the title bar.
    side, top = round(7.5 * SCALE), round(32 * SCALE)
    return frame.crop((side, top, frame.width - side, frame.height - side))


def find(name=None, ctype=None, idx=0, timeout=10):
    end = time.time() + timeout
    while True:
        hits = [
            c for c in win().descendants()
            if (ctype is None or c.element_info.control_type == ctype)
            and (name is None or c.element_info.name.casefold() == name.casefold())
            and c.element_info.rectangle.width()
        ]
        if len(hits) > idx:
            return hits[idx]
        if time.time() > end:
            raise LookupError(f"{ctype} {name!r}")
        time.sleep(0.3)


def scroll_to(name, ctype=None, steps=12):
    """Scrolls the page under the window's centre until the control is on screen."""
    r = win().rectangle()
    centre = ((r.left + r.right) // 2, (r.top + r.bottom) // 2)
    for _ in range(steps):
        try:
            box = find(name, ctype, timeout=1).rectangle()
            if box.top >= r.top and box.bottom <= r.bottom - 40:
                break
        except LookupError:
            pass
        mouse.scroll(coords=centre, wheel_dist=-3)
        time.sleep(0.4)
    return find(name, ctype)


def invoke(control):
    try:
        control.invoke()
    except Exception:
        control.click_input()


def type_into(control, text, delay=0.06):
    control.set_focus()
    for i in range(1, len(text) + 1):
        # A password shows as plain text until Helix has painted the dots over it.
        with TYPING:
            control.iface_value.SetValue(text[:i])
            time.sleep(0.05 if delay else 0)
        if delay:
            time.sleep(delay)


class Recorder:
    def __init__(self, fps=8, source=None):
        self.fps = fps
        self.source = source
        self.frames = []
        self._stop = False

    def __enter__(self):
        if self.source is None:
            hwnd = win().handle
            self.source = lambda: grab(hwnd)
        self.thread = threading.Thread(target=self._run, daemon=True)
        self.thread.start()
        return self

    def _run(self):
        while not self._stop:
            started = time.time()
            with TYPING:
                self.frames.append(self.source())
            time.sleep(max(0, 1 / self.fps - (time.time() - started)))

    def __exit__(self, *exc):
        self._stop = True
        self.thread.join()


def deblank(frames, box):
    """Replaces frames whose list area is empty mid-relayout with the one before."""
    out = []
    for f in frames:
        if out and ImageStat.Stat(f.crop(box).convert("L")).stddev[0] < 6:
            out.append(out[-1])
        else:
            out.append(f)
    return out


def save_gif(frames, name, fps=8, hold_last=1.5):
    scaled = [f.resize((GIF_WIDTH, round(f.height * GIF_WIDTH / f.width)), Image.LANCZOS) for f in frames]
    step = int(1000 / fps)
    seq, durations = [], []
    for f in scaled:
        if seq and f.tobytes() == seq[-1].tobytes():
            durations[-1] += step
        else:
            seq.append(f)
            durations.append(step)
    durations[-1] += int(hold_last * 1000)
    pal = [f.convert("P", palette=Image.ADAPTIVE, colors=255, dither=Image.NONE) for f in seq]
    pal[0].save(OUT / name, save_all=True, append_images=pal[1:], duration=durations, loop=0, optimize=True, disposal=1)


def save_png(frame, name):
    width = min(PNG_WIDTH, frame.width)
    frame.resize((width, round(frame.height * width / frame.width)), Image.LANCZOS).save(OUT / name, optimize=True)


def snap(name):
    save_png(grab(win().handle), name)


def add_drive(name, host, delay=0.0):
    invoke(find("Add Drive", "Button"))
    time.sleep(1.5)
    fields = [
        ("Add your drive's name", name),
        ("IP address or hostname", host),
        ("Add your NAS' username", "admin"),
        ("Add your NAS' password", "demo-password"),
    ]
    for label, value in fields:
        type_into(find(label, "Edit"), value, delay)
        time.sleep(0.4 if delay else 0.2)
    time.sleep(1.0 if delay else 0.5)
    invoke(find("Save", "Button"))
    time.sleep(2.5)


def register():
    invoke(find("Don't have an account?", "Button"))
    time.sleep(1.5)
    find("Username", "Edit").iface_value.SetValue(USERNAME)
    find("Password", "Edit").iface_value.SetValue(PASSWORD)
    find("Confirm Password", "Edit").iface_value.SetValue(PASSWORD)
    invoke(find("Register", "Button"))
    time.sleep(4)
    invoke(find("I've saved it", "Button"))
    time.sleep(5)


def create_group(name, indexes):
    type_into(find("Home, Office, Backup run…", "Edit"), name, 0.03)
    boxes = [c for c in win().descendants() if c.element_info.control_type == "CheckBox"
             and c.element_info.rectangle.width()
             and c.element_info.name not in ("Select drive", "Select all")]
    for i in indexes:
        boxes[i].click_input()
        time.sleep(0.3)
    invoke(find("Save", "Button"))
    time.sleep(2)


def show_tab(name, proof):
    for _ in range(5):
        win().set_focus()
        find(name, "RadioButton").click_input()
        try:
            return find(proof, "Edit" if proof == "Search drives" else None, timeout=3)
        except LookupError:
            time.sleep(1)
    raise LookupError(f"tab {name!r}")


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    if "--no-publish" not in sys.argv:
        publish()
    previous_link = link_values()
    try:
        record()
        quit_app()
        record_terminal()
    finally:
        stop()
        for key, value in previous_link.items():
            winreg.SetValue(winreg.HKEY_CURRENT_USER, key, winreg.REG_SZ, value)


def record():
    launch()
    win().set_focus()
    # The mouse clicks land on whatever is on top.
    user32.SetWindowPos(win().handle, -1, 0, 0, 0, 0, 0x0003)

    register()
    for name, host in DRIVES:
        add_drive(name, host)
    show_tab("Drives", "Search drives")
    time.sleep(1.5)

    with Recorder() as r:
        time.sleep(1)
        add_drive("Projects", "203.0.113.10", delay=0.07)
        time.sleep(2)
    save_gif(r.frames, "add-drive.gif")

    with Recorder() as r:
        time.sleep(1)
        invoke(find("Diagnose", "Button"))
        time.sleep(9)
    save_gif(r.frames, "diagnose.gif", hold_last=2.5)
    save_png(r.frames[-1], "diagnose.png")
    invoke(find("Close", "Button", idx=1))
    time.sleep(1.5)

    search = show_tab("Drives", "Search drives")
    time.sleep(1.5)
    search.click_input()
    with Recorder() as r:
        time.sleep(1)
        for ch in "doc":
            search.type_keys(ch)
            time.sleep(0.5)
        time.sleep(1.5)
        for _ in "doc":
            search.type_keys("{BACKSPACE}")
            time.sleep(0.15)
        time.sleep(1.2)
        for header in ("Name", "Name", "Letter"):
            find(header, "Text").click_input()
            time.sleep(1.5)
    w, h = r.frames[0].size
    save_gif(deblank(r.frames, (int(w * 0.21), int(h * 0.35), int(w * 0.6), int(h * 0.5))), "search.gif")

    with Recorder() as r:
        time.sleep(1)
        for row in range(3):
            find("Select drive", idx=row).click_input()
            time.sleep(1.3)
        time.sleep(2)
    save_gif(r.frames, "selection.gif")
    find("Clear", "Text").click_input()
    time.sleep(1)

    snap("drives.png")

    find("Groups", "Button").click_input()
    time.sleep(1.5)
    create_group("Office", [3, 4, 5])
    create_group("Media", [0, 1, 2])
    snap("groups.png")
    invoke(find("Close", "Button", idx=1))
    time.sleep(1)

    for page, name in (("Files", "files.png"), ("Insights", "insights.png"), ("Audit log", "audit-log.png")):
        find(page, "RadioButton").click_input()
        time.sleep(3)
        snap(name)

    find("Settings", "RadioButton").click_input()
    time.sleep(3)
    find("Preferences", "RadioButton").click_input()
    time.sleep(2)
    snap("settings.png")
    scroll_to("Glacier", "RadioButton")
    time.sleep(1.5)
    with Recorder() as rec:
        time.sleep(1.2)
        for theme in ("Light", "Midnight", "Amethyst", "Sand", "Glacier", "Crimson", "Dark"):
            find(theme, "RadioButton").click_input()
            time.sleep(1.6)
        time.sleep(0.5)
    save_gif(rec.frames, "themes.gif", hold_last=1.0)

    find("Dashboard", "RadioButton").click_input()
    time.sleep(2)
    show_tab("Dashboard", "Recent events")
    time.sleep(3)
    snap("dashboard.png")
    find("Logout").click_input()
    time.sleep(3)
    snap("sign-in.png")

    with Recorder() as r:
        time.sleep(1.2)
        type_into(find("Username", "Edit"), USERNAME, 0.12)
        time.sleep(0.3)
        type_into(find("Password", "Edit"), PASSWORD, 0.05)
        time.sleep(0.6)
        invoke(find("Login", "Button"))
        time.sleep(5)
        for page, wait in (("Drives", 2.8), ("Files", 2.5), ("Audit log", 2.8), ("Settings", 2.5), ("Dashboard", 2.5)):
            find(page, "RadioButton").click_input()
            time.sleep(wait)
    save_gif(r.frames, "overview.gif", hold_last=1.0)



def record_terminal():
    terminal = Terminal([str(TUI_DIR / "helix-tui.exe")])
    try:
        terminal.wait_for("Password")
        time.sleep(1)
        with Recorder(source=terminal.grab) as r:
            time.sleep(1)
            terminal.type(USERNAME, 0.12)
            terminal.press("enter")
            terminal.type(PASSWORD, 0.05)
            terminal.press("enter")
            terminal.wait_for("Media Vault")
            time.sleep(1.5)
            save_png(terminal.grab(), "tui.png")
            terminal.press("down", "down", "down", delay=0.5)
            time.sleep(0.6)
            terminal.press("?")
            time.sleep(2.5)
            terminal.press("esc")
            time.sleep(0.8)
            terminal.press("i")
            terminal.wait_for("√")
            time.sleep(3)
            save_png(terminal.grab(), "tui-diagnose.png")
            terminal.press("enter")
            time.sleep(0.8)
            terminal.press("g")
            time.sleep(2)
            terminal.press("esc")
            time.sleep(1)
        save_gif(r.frames, "tui.gif")
    finally:
        terminal.close()


if __name__ == "__main__":
    main()
