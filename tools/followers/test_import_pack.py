import hashlib
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from PIL import Image

from import_pack import DIRECTIONS, import_pack


class FollowerPackTests(unittest.TestCase):
    def setUp(self):
        directory = TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.root = Path(directory.name)
        self.manifest = self.root / "plan.json"
        self.output = self.root / "followers"
        self.colors = [(180, 0, 0, 255), (0, 180, 0, 255), (0, 0, 180, 255), (180, 0, 180, 255)]
        sheet = Image.new("RGBA", (8, 8))
        for frame, color in enumerate(self.colors):
            x, y = (frame % 2) * 4, (frame // 2) * 4
            sheet.paste(color, (x + 1, y + 1, x + 3, y + 3))
        sheet.save(self.root / "fixture.png")
        self.entry = {
            "Species": 42, "Id": "fixture", "Form": "base", "Variant": "default", "Gender": "Female",
            "Shiny": True, "Image": "fixture.png", "Width": 4, "Height": 4, "AnchorX": 2, "AnchorY": 3,
            "Provenance": "Synthetic geometric test fixture",
            "Animations": {
                f"ANIM_STD_FACE_{direction}": [{"Frame": index, "Ticks": 8, "FlipH": False}]
                for index, direction in enumerate(DIRECTIONS)
            }
        }

    def write_manifest(self, entries):
        self.manifest.write_text(json.dumps({"Schema": 1, "Entries": entries}), encoding="utf-8")

    def test_flattens_rows_preserving_frames_and_documenting_input_and_output(self):
        self.write_manifest([self.entry])
        self.assertEqual(import_pack(self.manifest, self.output), 1)
        output_image = self.output / "images/fixture.png"
        with Image.open(output_image) as atlas:
            self.assertEqual(atlas.size, (16, 4))
            for frame, color in enumerate(self.colors):
                self.assertEqual(atlas.getpixel((4 * frame + 1, 1)), color)
                self.assertEqual(atlas.getpixel((4 * frame, 0))[3], 0)
        catalog = json.loads((self.output / "catalog.json").read_text(encoding="utf-8"))["Entries"][0]
        actor = json.loads((self.output / "actors.json").read_text(encoding="utf-8"))["Actors"][0]
        self.assertEqual(catalog["ActorCatalog"], "user://followers/actors.json")
        self.assertEqual(catalog["Gender"], "Female")
        self.assertEqual(catalog["AnchorY"], 3)
        self.assertTrue(catalog["Shiny"])
        self.assertEqual(actor["Texture"], "user://followers/images/fixture.png")
        self.assertEqual(actor["FrameCount"], 4)
        self.assertEqual(actor["SourceSha256"], hashlib.sha256((self.root / "fixture.png").read_bytes()).hexdigest())
        self.assertEqual(actor["OutputSha256"], hashlib.sha256(output_image.read_bytes()).hexdigest())
        self.assertEqual(actor["Provenance"], "Synthetic geometric test fixture")
        with self.assertRaises(FileExistsError):
            import_pack(self.manifest, self.output)

    def test_rejects_ambiguous_appearance_before_creating_output(self):
        self.write_manifest([self.entry, {**self.entry, "Id": "another"}])
        with self.assertRaisesRegex(ValueError, "Duplicate"):
            import_pack(self.manifest, self.output)
        self.assertFalse(self.output.exists())

    def test_imports_normal_and_shiny_from_the_same_indexed_sheet_with_separate_palettes(self):
        shape = Image.new("P", (8, 8))
        shape.putpalette([0] * 48)
        for x, y in ((1, 1), (5, 1), (1, 5), (5, 5)):
            shape.putpixel((x, y), 1)
        shape.save(self.root / "indices.png", bits=4)
        normal = self.root / "normal.pal"
        shiny = self.root / "shiny.pal"
        for palette, color in ((normal, "245 37 9"), (shiny, "41 201 155")):
            palette.write_text("JASC-PAL\n0100\n16\n255 255 255\n" + color + "\n" + "0 0 0\n" * 14, encoding="ascii")
        self.write_manifest([
            {**self.entry, "Shiny": False, "Image": "indices.png", "Palette": normal.name},
            {**self.entry, "Id": "fixture-shiny", "Image": "indices.png", "Palette": shiny.name},
        ])

        self.assertEqual(import_pack(self.manifest, self.output), 2)
        for identifier, expected in (("fixture", (247, 33, 8, 255)), ("fixture-shiny", (41, 206, 156, 255))):
            with Image.open(self.output / "images" / (identifier + ".png")) as atlas:
                self.assertEqual(atlas.getpixel((1, 1)), expected)
                self.assertEqual(atlas.getpixel((0, 0))[3], 0)
        actors = json.loads((self.output / "actors.json").read_bytes())["Actors"]
        self.assertEqual(actors[0]["SourceSha256"], actors[1]["SourceSha256"])
        self.assertEqual(actors[1]["SourcePaletteSha256"], hashlib.sha256(shiny.read_bytes()).hexdigest())

    def test_separate_palettes_reject_unindexed_images(self):
        (self.root / "colors.pal").write_text("JASC-PAL\n0100\n16\n" + "0 0 0\n" * 16, encoding="ascii")
        self.write_manifest([{**self.entry, "Palette": "colors.pal"}])
        with self.assertRaisesRegex(ValueError, "indexed PNG"):
            import_pack(self.manifest, self.output)
        self.assertFalse(self.output.exists())

    def test_rejects_invalid_or_empty_animation_frames_without_partial_output(self):
        self.entry["Animations"]["ANIM_STD_FACE_NORTH"][0]["Frame"] = 4
        self.write_manifest([self.entry])
        with self.assertRaisesRegex(ValueError, "outside the source grid"):
            import_pack(self.manifest, self.output)
        self.assertFalse(self.output.exists())

        self.entry["Animations"]["ANIM_STD_FACE_NORTH"][0]["Frame"] = 1
        self.write_manifest([self.entry])
        with Image.open(self.root / "fixture.png") as source:
            blank_north = source.copy()
        blank_north.paste((0, 0, 0, 0), (4, 0, 8, 4))
        blank_north.save(self.root / "fixture.png")
        with self.assertRaisesRegex(ValueError, "transparent frame 1"):
            import_pack(self.manifest, self.output)
        self.assertFalse(self.output.exists())


if __name__ == "__main__":
    unittest.main()
