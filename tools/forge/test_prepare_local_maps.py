"""Run with python -B tools/forge/test_prepare_local_maps.py. No game assets required."""
from pathlib import Path
from tempfile import TemporaryDirectory
import json
import unittest

from PIL import Image
import prepare_local_maps as pipeline


def fixture(root):
    def put(name, value):
        path = root / name
        path.parent.mkdir(exist_ok=True, parents=True)
        path.write_bytes(value if isinstance(value, bytes) else value.encode())

    for path in pipeline.COMMON:
        put(path, "// fixture\n")
    put("include/fieldmap.h", "#define NUM_TILES_IN_PRIMARY 512\n#define NUM_METATILES_IN_PRIMARY 512\n"
        "#define NUM_PALS_IN_PRIMARY 6\n#define NUM_PALS_TOTAL 13\n")
    put("include/global.fieldmap.h", "#define MAPGRID_METATILE_ID_MASK 0x3ff\n#define MAPGRID_COLLISION_MASK 0xc00\n"
        "#define MAPGRID_ELEVATION_MASK 0xf000\n#define METATILE_ATTR_LAYER_MASK 0xf000\n")
    put("data/maps/Park/map.json", json.dumps(dict(id="MAP_PARK", name="Park", layout="LAYOUT_PARK",
        connections=[], object_events=[], warp_events=[], coord_events=[], bg_events=[])))
    put("data/maps/Park/scripts.inc", "Park_MapScripts::\n .byte 0\n")
    put("data/layouts/layouts.json", json.dumps(dict(layouts=[dict(id="LAYOUT_PARK", layout_version="emerald",
        width=6, height=6, primary_tileset="gTileset_A", secondary_tileset="gTileset_B",
        blockdata_filepath="data/layouts/Park/map.bin", border_filepath="data/layouts/Park/border.bin")])))
    put("data/layouts/Park/map.bin", b"\x00\x30" * 36)
    put("data/layouts/Park/border.bin", bytes(8))
    tiles = {"A": "primary/base", "B": "secondary/park"}
    headers = graphics = metas = ""
    for symbol, folder in tiles.items():
        base = "data/tilesets/" + folder
        put(base + "/metatiles.bin", bytes(16))
        put(base + "/metatile_attributes.bin", bytes(2))
        image = Image.new("P", (128, 256), 1)
        image.putpalette([0, 0, 0, 42, 106, 55])
        image.save(root / base / "tiles.png")
        headers += f"gTileset_{symbol} = {{.tiles=t{symbol},.palettes=p{symbol},.callback=NULL," \
                   f".metatiles=m{symbol},.metatileAttributes=a{symbol},.isSecondary={str(symbol == 'B').upper()}}};\n"
        metas += f'm{symbol}[] = INCBIN_U16("{base}/metatiles.bin");\na{symbol}[] = INCBIN_U16("{base}/metatile_attributes.bin");\n'
        graphics += f't{symbol}[] = INCGFX_U32("{base}/tiles.png");\np{symbol}[][16] = {{\n'
        for i in range(13):
            path = f"{base}/palettes/{i:02}.pal"
            put(path, "JASC-PAL\n0100\n16\n" + "42 106 55\n" * 16)
            graphics += f'INCGFX_U16("{path}", 0),\n'
        graphics += "};\n"
    put("src/data/tilesets/graphics.h", graphics)
    put("src/data/tilesets/headers.h", headers)
    put("src/data/tilesets/metatiles.h", metas)
    return {"Park": ((6, 6), "Park", ["A", "B"])}, tiles


class ImportTests(unittest.TestCase):
    def test_private_build(self):
        with TemporaryDirectory() as folder:
            source, output = Path(folder) / "source", Path(folder) / "build"
            maps, tiles = fixture(source)
            with self.assertRaises(ValueError):
                pipeline.prepare(source, source / "unsafe", maps, tiles, False)
            result = pipeline.prepare(source, output, maps, tiles, False)
            report = pipeline.read(output / "report.json")
            self.assertEqual(0, result, report["errors"])
            self.assertTrue((output / report["projects"]["combined"]["project"]).is_file())
            with self.assertRaises(ValueError):
                pipeline.prepare(source, output, maps, tiles, False)
            (source / "data/maps/Park/scripts.inc").write_text("Park_MapScripts::\n unsupported\n", encoding="utf-8")
            partial = Path(folder) / "partial"
            self.assertEqual(1, pipeline.prepare(source, partial, maps, tiles, False))
            incomplete = pipeline.read(partial / "report.json")
            self.assertIn("Park/callbacks", incomplete["errors"])
            self.assertFalse(incomplete["complete"])
            self.assertIn("combined", incomplete["projects"])
            (source / "data/layouts/Park/map.bin").write_bytes(b"")
            with self.assertRaisesRegex(ValueError, "map.bin"):
                pipeline.validate(source, maps, tiles)


if __name__ == "__main__":
    unittest.main()
