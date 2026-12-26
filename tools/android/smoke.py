"""Run against a disposable Android Studio AVD with the test APK installed."""
from pathlib import Path
import hashlib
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


def landscape(name, expected=package):
    # DocumentsUI and Godot can finish rotating at different times.
    for _ in range(15):
        windows = adb("shell", "dumpsys", "window").decode(errors="replace")
        focus = next((line for line in windows.splitlines() if "mCurrentFocus=" in line), "")
        if expected in focus.lower():
            width, height = capture(name)
            if width > height:
                return width, height, min(width / 1600, height / 900)
        time.sleep(1)
    size = capture(name)
    raise AssertionError(f"Expected {expected} in landscape for {name}, got {focus} {size}")


def launch():
    adb("shell", "am", "start", "-W", "-n", package + "/com.godot.game.GodotAppLauncher")
    time.sleep(16)


def tap(x, y):
    adb("shell", "input", "tap", round(x), round(y))
    time.sleep(1.4)


def tap_node(node):
    left, top, right, bottom = map(int, re.findall(r"\d+", node.get("bounds")))
    tap((left + right) / 2, (top + bottom) / 2)


def ui_tree(name):
    for _ in range(3):
        try:
            adb("shell", "rm", "-f", "/sdcard/view.xml")
            adb("shell", "uiautomator", "dump", "--compressed", "/sdcard/view.xml")
            xml = adb("exec-out", "cat", "/sdcard/view.xml")
            tree = ET.fromstring(xml)
        except (subprocess.SubprocessError, ET.ParseError):
            # Android replaces its accessibility tree after rotation.
            time.sleep(1)
            continue
        (out / (name + ".xml")).write_bytes(xml)
        return tree
    raise AssertionError("Cannot inspect " + name)


def document(name):
    for _ in range(3):
        for node in ui_tree(name).iter("node"):
            # In landscape, the file name can be below the visible grid. Its
            # preview button still identifies the tile, but opens a preview.
            tile = node.get("resource-id", "").endswith(":id/item_root") and any(
                n.get("content-desc") == "Preview the file " + name for n in node.iter("node"))
            if tile or name in (node.get("text", ""), node.get("content-desc", "")):
                tap_node(node)
                return True
        if name not in ("orbit.zip", "Download", "Downloads"): return False
        time.sleep(1)
    return False


def pick_download(name, screenshot):
    time.sleep(5)
    landscape(screenshot, "documentsui")
    if document("Download"):
        assert document(name), name
    elif not document(name):
        assert document("Show roots") or document("Show navigation drawer")
        assert document("Downloads")
        assert document(name), name


download = "/sdcard/Download/"
version = Path("VERSION").read_text().strip()
apk = Path("dist") / f"AfterHours-{version}-android-x86_64-test.apk"
installer = f"AfterHours-{version}-android-arm64.apk"
expected_hash = hashlib.sha256(apk.read_bytes()).hexdigest()


def downloads():
    return set(adb("shell", "ls", "-1", download).decode().splitlines())


before = downloads()
assert not before.intersection({"wrong.apk", installer}), "Use a clean test AVD"
assert "orbit.zip" in before
adb("shell", "echo invalid > /sdcard/Download/wrong.apk")
subprocess.run(["adb", "push", str(apk), download + installer], timeout=90, check=True)
fixtures = before | {"wrong.apk", installer}


def check_downloads():
    assert downloads() == fixtures, "Game changed the Download directory"
    assert adb("shell", "cat", download + "wrong.apk").strip() == b"invalid"
    actual = adb("shell", "sha256sum", download + installer).decode().split()[0]
    assert actual == expected_hash, "Game modified the downloaded APK"


check_downloads()
adb("shell", "settings", "put", "secure", "immersive_mode_confirmations", "confirmed")
# Finish the AVD's initial rotation before creating the Godot rendering surface.
adb("shell", "wm", "user-rotation", "lock", 1)
time.sleep(4)


def game(x, y):
    tap(w / 2 + (x - 800) * scale, h / 2 + (y - 450) * scale)


# Neither a fresh install nor a cold start may require storage permission
# or a document picker. Leave the screen untouched until the game is in focus.
launch()
w, h, scale = landscape("home")
check_downloads()
adb("shell", "am", "force-stop", package)
launch()
w, h, scale = landscape("home-restarted")
check_downloads()
print("ANDROID_DOWNLOADS_UNCHANGED")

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
for name, x in (("cable", 318), ("dash", 800), ("tide", 1284)):
    game(x, 300)
    capture(name + "-stages")
    game(318, 365)
    game(1297, 610)
    capture(name)
    game(1400, 88)
    game(1297, 610)
    capture(name + "-new")
    game(1407, 743)
    game(1411, 85)
# Remove only the fixtures created above so Orbit stays visible in DocumentsUI.
check_downloads()
adb("shell", "rm", download + "wrong.apk", download + installer)
assert downloads() == before
game(318, 587)
pick_download("orbit.zip", "picker")
time.sleep(7)
w, h, scale = landscape("installed")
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
