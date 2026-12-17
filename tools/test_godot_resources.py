"""Check Godot's text resource references before running the editor or exporting."""
from pathlib import Path
import re
import unittest


PROJECT = Path(__file__).resolve().parents[1] / "src" / "Emerald.Godot"


class GodotResources(unittest.TestCase):
    def check_resource(self, relative):
        # A Windows checkout can hide case mistakes that fail inside a PCK.
        path = PROJECT
        for part in relative.split("/"):
            self.assertIn(part, {entry.name for entry in path.iterdir()}, relative)
            path /= part
        self.assertTrue(path.is_file(), relative)
        if path.suffix == ".cs":
            uid = path.with_suffix(".cs.uid").read_text(encoding="utf-8").strip()
            self.assertRegex(uid, r"^uid://[a-z0-9]+$")
            source = path.read_text(encoding="utf-8-sig")
            self.assertRegex(source, rf"\bpartial\s+class\s+{re.escape(path.stem)}\b")

    def test_boot_and_autoloads(self):
        settings = (PROJECT / "project.godot").read_text(encoding="utf-8")
        self.assertIn('run/main_scene="res://BootHost.tscn"', settings)
        for target in re.findall(r'"\*?res://([^"]+)"', settings):
            with self.subTest(target=target):
                self.check_resource(target)

    def test_scenes_and_tilesets(self):
        for folder in (PROJECT, PROJECT / "Imported"):
            for pattern in ("*.tscn", "*.tres"):
                resources = folder.glob(pattern) if folder == PROJECT else folder.rglob(pattern)
                for resource in resources:
                    text = resource.read_text(encoding="utf-8")
                    for target in re.findall(r'"res://([^"]+)"', text):
                        with self.subTest(resource=resource.name, target=target):
                            self.check_resource(target)


if __name__ == "__main__":
    unittest.main()
