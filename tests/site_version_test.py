"""Check Pages output without network access. Run from the repository root."""
import unittest
from tools.site_version import manifest


class PublishedVersion(unittest.TestCase):
    def setUp(self):
        self.tag = "v2026.12.1"
        self.release = {"draft": False, "prerelease": False, "tag_name": self.tag, "assets": []}
        self.sums = ""
        for suffix, number in [("Setup-x64.exe", 23), ("win-x64.zip", 23), ("android-arm64.apk", 3)]:
            name = f"AfterHours-{self.tag}-{suffix}"
            digest = "a" * 64
            self.release["assets"].append({"name": name, "label": f"{name} · build {number}",
                                           "digest": "sha256:" + digest, "state": "uploaded", "size": 99})
            self.sums += f"{digest}  {name}\n"

    def generate(self):
        return manifest(self.tag, self.release, self.sums)

    def test_platform_builds(self):
        self.assertEqual(self.generate(), {"version": self.tag, "builds": {"windows": 23, "android": 3}})
        self.release["assets"].pop()
        with self.assertRaises(KeyError):
            self.generate()  # Checksum exists but the APK has not been uploaded.
        self.sums = "".join(self.sums.splitlines(keepends=True)[:2])
        self.assertEqual(self.generate()["builds"], {"windows": 23})

    def test_unpublished_or_stale(self):
        for field, value in [("draft", True), ("prerelease", True), ("tag_name", "v2027.01.0")]:
            with self.subTest(field=field), self.assertRaises(ValueError):
                manifest(self.tag, {**self.release, field: value}, self.sums)

    def test_mismatched_package(self):
        file = self.release["assets"][1]
        for key, value in [("digest", "sha256:" + "b" * 64), ("state", "starter"), ("size", 0),
                           ("label", None), ("label", file["name"] + " · build 24")]:
            with self.subTest(key=key, value=value), self.assertRaises(ValueError):
                self.release["assets"][1] = {**file, key: value}
                self.generate()
