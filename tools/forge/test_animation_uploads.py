"""Exercise the importer with independent, generated artwork."""
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from PIL import Image
import prepare_local_maps as pipeline
from test_prepare_local_maps import fixture


class AnimationUploadTests(unittest.TestCase):
    def test_transfers(self):
        with TemporaryDirectory() as folder:
            root = Path(folder)
            source = root / "source"
            fixture(source)
            headers = source / "src/data/tilesets/headers.h"
            headers.write_text(headers.read_text().replace(".callback=NULL", ".callback=Setup", 1))
            frame = Image.new("P", (8, 8), 1)
            frame.putpalette([0, 0, 0, 40, 70, 80])
            frame.save(source / "frame.png")
            tool = pipeline.build_tools()["map"]

            def load(key, declaration, index, offset):
                (source / "src/tileset_anims.c").write_text(f"""
                    Frame[] = INCGFX_U16("frame.png", 0);
                    Frames[] = {{Frame}};
                    void Setup() {{ sPrimaryTilesetAnimCallback = TilesetAnim_Test; }}
                    void TilesetAnim_Test(u16 timer) {{ if (timer % 4 == 0) QueueAnimTiles_Test(timer / 4); }}
                    void QueueAnimTiles_Test(u16 timer) {{
                        {declaration}
                        AppendTilesetAnimToBuffer(Frames[{index}],
                            (u16 *)(BG_VRAM + TILE_OFFSET_4BPP({offset})), 1 * TILE_SIZE_4BPP);
                    }}
                """)
                pipeline.run("dotnet", tool, source, "Park", root / key, "--timed-source-animations")
                return pipeline.read(root / key / "map.json")

            local = load("local", "u16 i = timer % ARRAY_COUNT(Frames);", "i", "NUM_TILES_IN_PRIMARY + 8")
            self.assertEqual(520, local["Animations"][0]["DestinationTile"])
            inline = load("inline", "", "timer % ARRAY_COUNT(Frames)", "8")
            self.assertEqual(8, inline["Animations"][0]["DestinationTile"])
            (source / "frame.png").unlink()
            with self.assertRaisesRegex(ValueError, "Missing animation frames: frame.png"):
                load("missing", "", "timer % ARRAY_COUNT(Frames)", "8")
            pipeline.run("dotnet", tool, source, "Park", root / "base", "--base-tiles-only")
            self.assertEqual([], pipeline.read(root / "base/map.json")["Animations"])
            for key, index, offset in [("wrong", "timer % ARRAY_COUNT(Other)", "1"),
                                       ("overflow", "timer % ARRAY_COUNT(Frames)", "1024")]:
                with self.assertRaisesRegex(ValueError, "Unsupported animation transfer"):
                    load(key, "", index, offset)


if __name__ == "__main__":
    unittest.main()
