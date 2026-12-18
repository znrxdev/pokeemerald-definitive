"""Regression for transparent PNG row padding. Requires Pillow and the .NET SDK."""
from pathlib import Path
import struct
from tempfile import TemporaryDirectory
import unittest

from PIL import Image
from test_prepare_local_maps import fixture
import prepare_local_maps as pipeline


class TilePaddingTests(unittest.TestCase):
    def test_strict_import_reads_only_verified_final_row_padding(self):
        with TemporaryDirectory() as tmp:
            root = Path(tmp)
            source = root / "input"
            fixture(source)
            project = "Emerald.MapImport.Cli"
            pipeline.run("dotnet", "build", pipeline.ROOT / "tools" / project,
                         "--artifacts-path", root / "build", "-c", "Release")
            cli = root / "build/bin" / project / "release" / (project + ".dll")
            graphics = source / "src/data/tilesets/graphics.h"
            original = graphics.read_text()
            bank = source / "data/tilesets/secondary/park/tiles.png"
            metatiles = source / "data/tilesets/primary/base/metatiles.bin"

            def load(case, local, palette=8, count=278):
                graphics.write_text(original.replace('park/tiles.png");',
                                    f'park/tiles.png", "-num_tiles {count}");'))
                tile = (palette << 12) | (512 + local)
                metatiles.write_bytes(bytes(8) + struct.pack("<4H", tile, tile | 0x400, 0, 0))
                pipeline.run("dotnet", cli, source, "Park", root / case, "--timed-source-animations")

            image = Image.new("P", (128, 144), 0)
            image.putpalette([0, 0, 0, 42, 106, 55])
            image.putpixel((47, 143), 1)  # Last declared tile, index 277.
            image.save(bank)
            load("valid", 279)
            result = pipeline.read(root / "valid/map.json")
            self.assertEqual(278, result["Tilesets"][1]["TileCount"])
            self.assertEqual([], result["SourceGaps"])
            entry = next(a for a in result["Atlas"] if a["TileId"] == 791)
            self.assertEqual(279, entry["LocalTile"])
            x, y = entry["Index"] % 32 * 8, entry["Index"] // 32 * 8
            with Image.open(root / "valid/atlas.png") as atlas:
                self.assertEqual((0, 0), atlas.crop((x, y, x + 8, y + 8)).getchannel("A").getextrema())

            image.putpixel((47, 143), 0)
            image.save(bank)
            for case, args in [("outside", (288,)), ("palette", (279, 15)), ("whole-row", (279, 8, 272))]:
                with self.subTest(case=case), self.assertRaisesRegex(ValueError, "SOURCE_REFERENCE_UNSUPPORTED"):
                    load(case, *args)
            image.putpixel((63, 143), 1)
            image.save(bank)
            with self.assertRaisesRegex(ValueError, "missingTile=True"):
                load("opaque", 279)


if __name__ == "__main__":
    unittest.main()
