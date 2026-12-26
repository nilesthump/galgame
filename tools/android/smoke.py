"""Run against a disposable Android Studio AVD with the test APK installed."""
from pathlib import Path
import re
import subprocess
import time
import xml.etree.ElementTree as ET

out = Path("out/android")
out.mkdir(exist_ok=True, parents=True)
package = "io.github.nilesthump.afterhours.test"


def adb(*args):
    return subprocess.check_output(["adb", *map(str, args)], timeout=25)


def capture(name):
    data = adb("exec-out", "screencap", "-p")
    (out / (name + ".png")).write_bytes(data)
    if not adb("shell", "pidof", package).strip():
        raise RuntimeError("Application exited during " + name)
    return int.from_bytes(data[16:20], 'big'), int.from_bytes(data[20:24], 'big')


def tap(x, y):
    adb("shell", "input", "tap", round(x), round(y))
    time.sleep(1.4)


def document(name):
    for _ in range(3):
        try:
            adb("shell", "rm", "-f", "/sdcard/view.xml")
            adb("shell", "uiautomator", "dump", "--compressed", "/sdcard/view.xml")
            xml = adb("exec-out", "cat", "/sdcard/view.xml")
            tree = ET.fromstring(xml)
        except (subprocess.SubprocessError, ET.ParseError):
            # DocumentsUI replaces its accessibility tree after rotation.
            time.sleep(1)
            continue
        (out / (name + ".xml")).write_bytes(xml)
        for node in tree.iter("node"):
            # In landscape, the file name can be below the visible grid. Its
            # preview button still identifies the tile, but opens a preview.
            tile = node.get("resource-id", "").endswith(":id/item_root") and any(
                n.get("content-desc") == "Preview the file " + name for n in node.iter("node"))
            if tile or name in (node.get("text", ""), node.get("content-desc", "")):
                left, top, right, bottom = map(int, re.findall(r"\d+", node.get("bounds")))
                tap((left + right) / 2, (top + bottom) / 2)
                return True
        if name not in ("orbit.zip", "Download", "Downloads"): return False
        time.sleep(1)
    return False


adb("shell", "settings", "put", "secure", "immersive_mode_confirmations", "confirmed")
# Finish the AVD's initial rotation before creating the Godot rendering surface.
adb("shell", "wm", "user-rotation", "lock", 1)
time.sleep(4)
adb("shell", "am", "start", "-W", "-n", package + "/com.godot.game.GodotAppLauncher")
time.sleep(16)
w, h = capture("home")
assert w > h, "Expected landscape"
scale = min(w / 1600, h / 900)


def game(x, y):
    tap(w / 2 + (x - 800) * scale, h / 2 + (y - 450) * scale)


# Exercise the explicit network check. A rate limit or offline runner must
# still let the player leave settings and play the arcade.
game(161, 645)
capture("settings")
game(1194, 578)
time.sleep(10)
capture("updates")
game(1411, 85)
game(223, 418)
game(1065, 804)
capture("dialogue-2x")
game(1213, 804)
capture("skip-warning")
game(622, 537)
game(1477, 69)
game(800, 786)
game(161, 571)
capture("arcade")
game(318, 587)
time.sleep(7)
capture("picker")
if document("Download"):
    assert document("orbit.zip")
elif not document("orbit.zip"):
    assert document("Show roots") or document("Show navigation drawer")
    assert document("Downloads")
    assert document("orbit.zip")
time.sleep(7)
capture("installed")
game(318, 587)
capture("trust")
game(634, 522)
time.sleep(2)
capture("plugin")
logs = adb("logcat", "-d").decode(errors="replace")
assert "AFTERHOURS_PLUGIN_STARTED orbit" in logs, "Orbit did not start"
adb("shell", "input", "keyevent", "KEYCODE_HOME")
time.sleep(2)
adb("shell", "am", "start", "-W", "-n", package + "/com.godot.game.GodotAppLauncher")
time.sleep(2)
capture("resumed")
print("ANDROID_ARCADE_OK")

# Keep the launcher mask and scale visible for review alongside the game captures.
adb("shell", "settings", "put", "system", "user_rotation", 0)
adb("shell", "input", "keyevent", "KEYCODE_HOME")
time.sleep(3)
adb("shell", "input", "swipe", min(w, h) // 2, round(max(w, h) * .8),
    min(w, h) // 2, round(max(w, h) * .1), 350)
time.sleep(2)
(out / "launcher.png").write_bytes(adb("exec-out", "screencap", "-p"))
