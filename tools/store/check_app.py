"""Opens an installed AirSend package, checks its basic behaviour and saves screenshots.

python tools/store/check_app.py <package family name> <output folder>
"""

import ctypes
import json
import os
import pathlib
import subprocess
import sys
import time

import psutil
from PIL import ImageGrab
from pywinauto import Desktop
from pywinauto.application import Application

FAMILY, OUTPUT = sys.argv[1], pathlib.Path(sys.argv[2])
SETTINGS = pathlib.Path(os.environ["APPDATA"], "com.pablodiaz.conexionairplay", "settings.json")
# Windows keeps what a package writes in its own folder, and removes it with the package.
PRIVATE = pathlib.Path(os.environ["LOCALAPPDATA"], "Packages", FAMILY, "LocalCache", "Roaming", *SETTINGS.parts[-2:])
SIZE = (1600, 940)
TEXT = {
    "en": {"empty": "No AirPlay speakers found", "speakers_found": {"Living room", "Bedroom", "Kitchen"}, "audio": "Audio",
           "diagnostics": "Diagnostics", "settings": "Settings", "speakers": "Speakers"},
    "es": {"empty": "No se han encontrado altavoces AirPlay", "speakers_found": {"Salón", "Dormitorio", "Cocina"}, "audio": "Audio",
           "diagnostics": "Diagnóstico", "settings": "Ajustes", "speakers": "Altavoces"},
}
user32 = ctypes.windll.user32


def wait(description, check, seconds=30):
    deadline = time.monotonic() + seconds
    while time.monotonic() < deadline:
        try:
            result = check()
        except Exception:  # The window may still be loading.
            result = None
        if result:
            print(f"ok: {description}", flush=True)
            return result
        time.sleep(0.5)
    ImageGrab.grab().save(OUTPUT / "failure.png")
    raise SystemExit(f"FAILED: {description}")


def processes():
    return [process for process in psutil.process_iter(["name"]) if process.info["name"] == "AirSend.exe"]


def launch():
    subprocess.run(["explorer.exe", f"shell:AppsFolder\\{FAMILY}!App"], check=False)


def window_handle():
    pid = processes()[0].pid
    found = []

    @ctypes.WINFUNCTYPE(ctypes.c_bool, ctypes.c_void_p, ctypes.c_void_p)
    def visit(handle, _):
        owner = ctypes.c_ulong()
        user32.GetWindowThreadProcessId(ctypes.c_void_p(handle), ctypes.byref(owner))
        title = ctypes.create_unicode_buffer(64)
        user32.GetWindowTextW(ctypes.c_void_p(handle), title, 64)
        if owner.value == pid and title.value == "AirSend":
            found.append(handle)
        return True

    user32.EnumWindows(visit, None)
    return found[0] if found else None


def visible():
    handle = window_handle()
    return handle and user32.IsWindowVisible(ctypes.c_void_p(handle))


def window():
    return Application(backend="uia").connect(handle=window_handle()).window(handle=window_handle())


def texts():
    return [item.window_text() for item in window().descendants(control_type="Text")]


def place():
    handle = ctypes.c_void_p(window_handle())
    user32.SetWindowPos(handle, ctypes.c_void_p(-1), 40, 20, *SIZE, 0x0040)
    time.sleep(1.5)


def capture(name):
    rectangle = window().rectangle()
    image = ImageGrab.grab(bbox=(rectangle.left + 8, rectangle.top, rectangle.right - 8, rectangle.bottom - 8))
    image.save(OUTPUT / f"{name}.png")
    print(f"saved: {name}.png {image.size}", flush=True)


def open_page(name):
    window().child_window(title=name, control_type="ListItem").click_input()
    time.sleep(1.5)


def stop():
    for process in processes():
        process.kill()
        process.wait(10)


def check_language(language):
    text = TEXT[language]
    settings = PRIVATE if PRIVATE.exists() else SETTINGS
    settings.parent.mkdir(parents=True, exist_ok=True)
    settings.write_text(json.dumps({"language": language, "theme": "light" if language == "en" else "dark"}), "utf-8")
    launch()
    wait(f"{language}: window opens", visible)
    place()
    wait(f"{language}: no speakers is explained", lambda: text["empty"] in texts())
    capture(f"{language}-0-empty")

    speakers = subprocess.Popen([sys.executable, str(pathlib.Path(__file__).with_name("fake_speakers.py")), language])
    try:
        wait(f"{language}: speakers appear", lambda: text["speakers_found"] <= set(texts()))
        time.sleep(2)
        capture(f"{language}-1-speakers")
        open_page(text["audio"])
        capture(f"{language}-2-audio")
        open_page(text["diagnostics"])
        capture(f"{language}-3-diagnostics")
        open_page(text["speakers"])
        window().child_window(title=text["settings"], control_type="ListItem").click_input()
        time.sleep(1.5)
        capture(f"{language}-4-settings")
        user32.keybd_event(0x1B, 0, 0, 0)
        user32.keybd_event(0x1B, 0, 2, 0)
        time.sleep(1)
        if language == "en":
            check_tray()
    finally:
        speakers.kill()


def check_tray():
    handle = ctypes.c_void_p(window_handle())
    pid = processes()[0].pid
    user32.PostMessageW(handle, 0x0010, 0, 0)
    wait("closing hides the window", lambda: processes() and not visible())
    time.sleep(2)
    ImageGrab.grab().save(OUTPUT / "tray-hint.png")
    launch()
    wait("a second launch shows the first window", visible)
    time.sleep(3)
    assert [process.pid for process in processes()] == [pid], "a second process is running"
    print("ok: only one process", flush=True)
    user32.SetCursorPos(700, 500)
    user32.PostMessageW(handle, 0x8001, 1, 0x0205)
    wait("the tray menu opens", lambda: Desktop(backend="win32").window(class_name="#32768").exists())
    time.sleep(1)
    ImageGrab.grab().save(OUTPUT / "tray-menu.png")
    user32.keybd_event(0x1B, 0, 0, 0)
    user32.keybd_event(0x1B, 0, 2, 0)
    time.sleep(1)
    assert processes(), "the app closed with the tray menu"


def main():
    OUTPUT.mkdir(parents=True, exist_ok=True)
    awareness = ctypes.c_int()
    for language in ("en", "es"):
        check_language(language)
        if language == "en":
            ctypes.windll.shcore.GetProcessDpiAwareness(
                ctypes.windll.kernel32.OpenProcess(0x1000, False, processes()[0].pid), ctypes.byref(awareness))
            print(f"DPI awareness: {awareness.value} (2 is per monitor)", flush=True)
        stop()


main()
