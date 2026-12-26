"""Generate the game's public version.json only from verified release assets."""
import json
from pathlib import Path
import re
import sys


def manifest(version, release, checksums):
    match = re.fullmatch(r"v[1-9][0-9]{3}\.(?:0[1-9]|1[0-2])\.(0|[1-9][0-9]{0,4})", version)
    if not match or int(match[1]) > 65535 or release["tag_name"] != version:
        raise ValueError("VERSION must match the latest published release")
    if release["draft"] is not False or release["prerelease"] is not False:
        raise ValueError("Only stable releases can be advertised")

    files = {a["name"]: a for a in release["assets"]}
    sums = {}
    for line in checksums.splitlines():
        digest, name = line.split("  ", 1)
        if not re.fullmatch("[0-9a-f]{64}", digest) or name in sums:
            raise ValueError(f"Invalid checksum entry for {name}")
        sums[name] = "sha256:" + digest

    def build(suffix):
        name = f"AfterHours-{version}-{suffix}"
        asset = files[name]
        if asset["state"] != "uploaded" or asset["size"] <= 0 or asset["digest"] != sums[name]:
            raise ValueError(f"Missing or unverified package: {name}")
        label = re.fullmatch(re.escape(name) + r" · build ([1-9][0-9]{0,9})", asset["label"] or "")
        if not label or int(label[1]) > 2147483647:
            raise ValueError(f"Invalid build label for {name}")
        return int(label[1])

    builds = {"windows": build("Setup-x64.exe")}
    if build("win-x64.zip") != builds["windows"]:
        raise ValueError("Windows installer and standalone builds differ")
    apk = f"AfterHours-{version}-android-arm64.apk"
    if apk in sums or apk in files:
        builds["android"] = build("android-arm64.apk")
    return {"version": version, "builds": builds}


if __name__ == "__main__":
    data = manifest(Path("VERSION").read_text().strip(), json.load(sys.stdin),
                    Path("out/SHA256SUMS.txt").read_text())
    Path("out/site/version.json").write_text(json.dumps(data, indent=2) + "\n")
