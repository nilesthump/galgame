"""Build one offline, aligned and signed APK from a clean staging project."""
import argparse
import hashlib
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
from zipfile import ZipFile, ZipInfo, ZIP_STORED

root = Path(__file__).resolve().parents[2]
version = (root / "VERSION").read_text().strip()


def bundle(project):
    bootstrap = project / "bootstrap"
    bootstrap.mkdir()
    target = bootstrap / "base.zip"
    with ZipFile(target, "w") as archive:
        # Fixed ZIP timestamps keep the digest stable across fresh checkouts.
        for folder in ("assets", "content", "expansions/relay", "credits"):
            for path in sorted((root / folder).rglob("*")):
                if not path.is_file() or path.name.startswith(".") or path.suffix == ".import":
                    continue
                entry = ZipInfo(path.relative_to(root).as_posix())
                entry.compress_type = ZIP_STORED
                archive.writestr(entry, path.read_bytes())
    digest = hashlib.sha256(target.read_bytes()).hexdigest()
    (bootstrap / "base.sha256").write_text(digest, encoding="ascii")
    return digest


def run(*args, cwd=None):
    subprocess.run(args, check=True, cwd=cwd)


def build(args):
    tools = Path(args.build_tools).resolve()
    align = tools / ("zipalign.exe" if os.name == "nt" else "zipalign")
    signer = tools / ("apksigner.bat" if os.name == "nt" else "apksigner")
    engine = args.godot
    if not subprocess.check_output([engine, "--version"], text=True).startswith("4.8.stable.mono."):
        raise SystemExit("Expected Godot 4.8 .NET")
    if args.test:
        if args.key:
            raise SystemExit("Never use the release keystore for a test package")
    elif not args.key or not os.environ.get("AFTERHOURS_STORE_PASS"):
        raise SystemExit("Set --key and AFTERHOURS_STORE_PASS, or pass --test for a disposable test build.")
    if not 0 < args.code <= 2100000000:
        raise SystemExit("Invalid Android version code")
    with tempfile.TemporaryDirectory(prefix="afterhours-") as temp:
        work = Path(temp)
        project = work / "game"
        project.mkdir()
        shutil.copytree(root / "src", project / "src")
        for f in ["AfterHours.csproj", "AfterHours.sln", "Main.tscn",
                  "icon.png", "icon.png.import", "icon-android.png", "icon-android.png.import"]:
            shutil.copyfile(root / f, project / f)
        # The in-game same-version update check uses the APK's versionCode.
        settings = (root / "project.godot").read_text(encoding="utf-8")
        settings = settings.replace("[application]", f"[application]\nconfig/build_number={args.code}", 1)
        (project / "project.godot").write_text(settings, encoding="utf-8")
        preset = (root / "export_presets.cfg").read_text(encoding="utf-8")
        preset = re.sub(r"(?m)^version/code=.*$", f"version/code={args.code}", preset)
        preset = re.sub(r'(?m)^version/name=.*$', f'version/name="{version}"', preset)
        if args.test:
            preset = preset.replace("io.github.nilesthump.afterhours", "io.github.nilesthump.afterhours.test")
        if args.x64:
            preset = preset.replace("arm64-v8a=true", "arm64-v8a=false").replace("x86_64=false", "x86_64=true")
        (project / "export_presets.cfg").write_text(preset, encoding="utf-8")
        digest = bundle(project)
        run("dotnet", "build", "AfterHours.csproj", cwd=project)
        run(engine, "--headless", "--import", cwd=project)
        run(engine, "--headless", "--export-release", "Android", str(work / "raw.apk"), cwd=project)
        run(align, "-P", "16", "-f", "4", work / "raw.apk", work / "aligned.apk")
        abi, managed = ("x86_64", "x86_64") if args.x64 else ("arm64-v8a", "arm64")
        with ZipFile(work / "aligned.apk") as apk:
            for item in [f"lib/{abi}/libgodot_android.so", f"lib/{abi}/libmonosgen-2.0.so",
                         f"assets/.godot/mono/publish/{managed}/AfterHours.dll", "assets/project.binary"]:
                if not apk.getinfo(item).file_size:
                    raise ValueError(item)
            if (apk.read("assets/bootstrap/base.sha256").decode() != digest or
                    hashlib.sha256(apk.read("assets/bootstrap/base.zip")).hexdigest() != digest):
                raise ValueError("Offline data was not packaged intact")
        key = args.key
        if args.test:
            import secrets
            key = work / "test.p12"
            os.environ["AFTERHOURS_STORE_PASS"] = secrets.token_hex(24)
            run("keytool", "-genkeypair", "-alias", args.alias, "-keystore", key, "-storepass:env",
                "AFTERHOURS_STORE_PASS", "-keyalg", "RSA", "-keysize", "3072", "-validity", "30",
                "-dname", "CN=AfterHours Test Only")
        run(signer, "sign", "--ks", key, "--ks-key-alias", args.alias,
            "--ks-pass", "env:AFTERHOURS_STORE_PASS", "--out", work / "signed.apk", work / "aligned.apk")
        run(signer, "verify", "--verbose", "--print-certs", work / "signed.apk")
        run(align, "-c", "-P", "16", "4", work / "signed.apk")
        dest = root / "dist" / (f"AfterHours-{version}-android-{managed}" + ("-test" if args.test else "") + ".apk")
        dest.parent.mkdir(exist_ok=True)
        shutil.copyfile(work / "signed.apk", dest)
        print(dest, hashlib.sha256(dest.read_bytes()).hexdigest())


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--godot", default=os.environ.get("GODOT", "godot"))
    parser.add_argument("--build-tools", default=Path(os.environ.get("ANDROID_HOME", ".")) / "build-tools/36.1.0")
    parser.add_argument("--code", type=int, required=True)
    parser.add_argument("--test", action="store_true")
    parser.add_argument("--x64", action="store_true", help="Android Studio x86_64 emulator")
    parser.add_argument("--key")
    parser.add_argument("--alias", default="afterhours")
    build(parser.parse_args())
