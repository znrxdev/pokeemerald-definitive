"""Synthetic packaging tests, using the actual .NET CLIs for the partial import."""
import hashlib
import json
import os
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
import zipfile

from package_local_maps import MIB, package
from test_prepare_local_maps import fixture


class HandoffTests(unittest.TestCase):
    def setUp(self):
        work = TemporaryDirectory()
        self.addCleanup(work.cleanup)
        self.root = Path(work.name)
        self.source = self.root / "private input"
        fixture(self.source)
        self.out = self.root / "private output"
        self.inventory = self.root / "local.md"
        self.inventory.write_text("| Park | 6 × 6 | Park | A / B | — | — | — |\n"
                                  "| A | primary/base | — |\n| B | secondary/park | — |\n", encoding="utf-8")

    def build(self, sources=True, generated=False, extras=()):
        return package(self.source, self.out, self.inventory, ["Park"], sources, generated, extras, 1, "test-v1")

    def contents(self):
        files = {}
        for line in (self.out / "SHA256SUMS").read_text().splitlines():
            expected, name = line.split()
            path = self.out / "zip" / name
            self.assertLessEqual(path.stat().st_size, MIB)
            self.assertEqual(expected, hashlib.sha256(path.read_bytes()).hexdigest())
            with zipfile.ZipFile(path) as archive:
                for item in archive.namelist():
                    self.assertNotIn(item, files)
                    files[item] = (name, archive.read(item))
        manifest = files.pop("manifest.json")[1]
        self.assertEqual(manifest, (self.out / "manifest.json").read_bytes())
        index = json.loads(manifest)
        self.assertEqual(index["sourceRevision"], "test-v1")
        self.assertEqual(index["inventorySha256"], hashlib.sha256(self.inventory.read_bytes()).hexdigest())
        result = {}
        for entry in index["files"]:
            chunks = []
            for part in entry["parts"]:
                name, data = files.pop(part["member"])
                self.assertEqual(name, part["zip"])
                self.assertEqual(len(data), part["bytes"])
                self.assertEqual(hashlib.sha256(data).hexdigest(), part["sha256"])
                chunks.append(data)
            data = b"".join(chunks)
            self.assertEqual(hashlib.sha256(data).hexdigest(), entry["sha256"])
            self.assertEqual(len(data), entry["bytes"])
            result[entry["path"]] = data
        self.assertFalse(files)
        return index, result

    def test_split_and_reassemble(self):
        assets = self.source / "effects"
        assets.mkdir()
        data = os.urandom(2 * MIB + 1000)
        (assets / "café.wav").write_bytes(data)
        (assets / "test.exe").write_bytes(b"skip")
        (assets / ".secret.json").write_text("private")
        (self.source / "personal.json").write_text("private")
        self.assertEqual(0, self.build(extras=["effects"]))
        index, result = self.contents()
        self.assertTrue(index["complete"])
        self.assertEqual(data, result["source/effects/café.wav"])
        self.assertFalse(any(k.endswith(("test.exe", "secret.json", "personal.json")) for k in result))
        self.assertGreaterEqual(len(list((self.out / "zip").glob("*.zip"))), 3)
        with self.assertRaises(ValueError):
            self.build()

    def test_selected_tileset_animation_sources(self):
        paths = ("data/tilesets/primary/base/anim/sample/0.png",
                 "data/tilesets/secondary/unused/anim/sample/0.png")
        for relative in paths:
            frame = self.source / relative
            frame.parent.mkdir(parents=True)
            frame.write_bytes(b"frame")
        self.assertEqual(0, self.build())
        _, result = self.contents()
        self.assertEqual(b"frame", result["source/" + paths[0]])
        self.assertNotIn("source/" + paths[1], result)

    def test_missing_extra_records_relative_error_and_retains_valid_sources(self):
        self.assertEqual(1, self.build(extras=["effects/absent.wav"]))
        index, result = self.contents()
        self.assertFalse(index["complete"])
        self.assertIn("extra/effects/absent.wav", json.loads(result["report.json"])["errors"])
        self.assertNotIn(str(self.root), result["report.json"].decode())
        self.assertIn("source/data/maps/Park/map.json", result)

    def test_reject_outside_or_hidden_inputs(self):
        for extra in ("../local.md", str(self.inventory), ".git/config"):
            with self.assertRaises(ValueError):
                self.build(extras=[extra])
        (self.root / ".git").mkdir()
        with self.assertRaises(ValueError):
            self.build()
        self.assertFalse(self.out.exists())

    def test_partial_preserves_project_and_errors_without_sources(self):
        (self.source / "data/maps/Park/scripts.inc").write_text("Park_MapScripts::\n unsupported\n")
        self.assertEqual(1, self.build(False, True))
        index, result = self.contents()
        self.assertFalse(index["complete"])
        self.assertIn("Park/callbacks", json.loads(result["report.json"])["errors"])
        self.assertIn("generated/projects/combined/project.json", result)
        self.assertIn("generated/packages/combined/forge-package.json", result)
        self.assertIn("generated/events/Park/events.json", result)
        self.assertFalse(any(k.startswith("source/") for k in result))

    def test_complete_package(self):
        self.assertEqual(0, self.build(True, True))
        index, result = self.contents()
        self.assertTrue(index["complete"])
        self.assertIn("source/data/maps/Park/scripts.inc", result)
        self.assertIn("generated/events/Park/callbacks.json", result)
        self.assertIn("generated/catalogue/Imported/Park/atlas.png", result)
        self.assertEqual(1, len(list((self.out / "zip").glob("*.zip"))))


if __name__ == "__main__":
    unittest.main()
