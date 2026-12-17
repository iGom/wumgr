"""Small synthetic files only. No WuMgr binary, host or Windows provider."""
import json
import tempfile
import unittest
from pathlib import Path
from zipfile import BadZipFile, ZipFile

from package import COMPONENTS, RUNTIME, make_archive, validate_publish, verify_archive


class PackageTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.kit = Path(temp.name) / "kit"
        self.app = self.kit / "app"
        (self.app / "Notices").mkdir(parents=True)
        for name in (*COMPONENTS, "Terminal.Gui.dll", "Spectre.Console.dll", "Notices/Sluice-LICENSE.txt"):
            (self.app / name).write_bytes(b"fixture")
        deps = {"runtimeTarget": {"name": ".NETCoreApp,Version=v11.0/win-x64"}, "libraries": {}}
        (self.app / "wumgr.deps.json").write_text(json.dumps(deps))
        self.framework = {"name": "Microsoft.NETCore.App", "version": "11.0.0"}
        self.config = self.app / "wumgr.runtimeconfig.json"
        self.config.write_text(json.dumps({"runtimeOptions": {"framework": self.framework}}))
        self.zip = self.kit.parent / "release.zip"

    def archive(self):
        manifest, _ = make_archive(self.kit, self.zip, "a" * 40, "11.0.101", "framework-dependent")
        return manifest

    def test_runtime_layouts(self):
        validate_publish(self.app, "framework-dependent")
        self.config.write_text(json.dumps({"runtimeOptions": {"includedFrameworks": [self.framework]}}))
        for name in RUNTIME:
            (self.app / name).touch()
        validate_publish(self.app, "self-contained")
        (self.app / "coreclr.dll").unlink()
        with self.assertRaisesRegex(ValueError, "coreclr.dll"):
            validate_publish(self.app, "self-contained")

    def test_reject_diagnostic_host(self):
        (self.app / "WuMgr.Tests.exe").touch()
        with self.assertRaisesRegex(ValueError, "Unexpected production"):
            validate_publish(self.app, "framework-dependent")

    def test_missing_scheduled_host(self):
        (self.app / "wumgr-jobs.exe").unlink()
        with self.assertRaisesRegex(ValueError, "wumgr-jobs"):
            validate_publish(self.app, "framework-dependent")

    def test_reject_mislabeled_archive(self):
        manifest = self.archive()
        with self.assertRaisesRegex(ValueError, "build manifest"):
            verify_archive(self.zip, {**manifest, "source": "b" * 40})

    def test_reject_windows_name_collision(self):
        manifest = self.archive()
        with ZipFile(self.zip, "a") as archive:
            archive.writestr("app/WUMGR.exe", b"other")
        with self.assertRaisesRegex(ValueError, "file set"):
            verify_archive(self.zip, manifest)

    def test_reject_changed_payload_even_with_correct_crc(self):
        manifest = self.archive()
        with ZipFile(self.zip, "w") as archive:
            archive.writestr("build.json", json.dumps(manifest))
            for name in manifest["files"]:
                archive.writestr(name, b"different")
        with self.assertRaisesRegex(ValueError, "SHA-256"):
            verify_archive(self.zip, manifest)

    def test_reject_bad_crc(self):
        manifest = self.archive()
        raw = self.zip.read_bytes()
        # build.json is stored uncompressed. Change one byte without updating the CRC.
        self.assertIn(b"win-x64", raw)
        self.zip.write_bytes(raw.replace(b"win-x64", b"win-x86"))
        with self.assertRaises(BadZipFile):
            verify_archive(self.zip, manifest)


if __name__ == "__main__":
    unittest.main()
