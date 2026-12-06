"""Import the missing Route 104 actor sheets from the checkout's local history."""

import argparse
import hashlib
from io import BytesIO
import json
from pathlib import Path
import subprocess

from PIL import Image

from tools.followers.import_pack import apply_palette


ROOT = Path(__file__).resolve().parents[2]
REVISION = "e3ecd96adac04644015918cc891cd3261617b74e"
GRAPHICS = "graphics/object_events/"
ACTORS = (
    ("BOY_3", "people/boy_3.png", 4, 32, None),
    ("CUTTABLE_TREE", "misc/cuttable_tree.png", 3, 16, (0,)),
    ("EXPERT_F", "people/expert_f.png", 4, 32, None),
    ("FISHERMAN", "people/fisherman.png", 2, 32, None),
    ("GIRL_2", "people/girl_2.png", 3, 32, None),
    ("RICH_BOY", "people/rich_boy.png", 3, 32, None),
    ("WINGULL", "pokemon_old/wingull.png", 1, 16, (0, 2, 4, 1, 1, 3, 3, 5, 5)),
)


def read_source(path):
    return subprocess.check_output(["git", "show", f"{REVISION}:{path}"], cwd=ROOT)


def sha256(data):
    return hashlib.sha256(data).hexdigest()


def materialize(output):
    catalog_path = ROOT / "src/Emerald.Godot/ActorsRustboro005/catalog.json"
    catalog = json.loads(catalog_path.read_text(encoding="utf-8"))
    # The Devon employee uses the source sAnimTable_Standard, as do the new
    # directional actors. Wingull remaps the same animation's frame indices.
    standard = next(actor["Animations"] for actor in catalog["Actors"]
                    if actor["GraphicsId"] == "OBJ_EVENT_GFX_MAN_2")
    frames_needed = max(step["Frame"] for steps in standard.values() for step in steps) + 1
    sources = {}
    actors = []
    images = {}
    for name, image, palette, height, frame_order in ACTORS:
        image_path = f"{GRAPHICS}pics/{image}"
        palette_path = f"{GRAPHICS}palettes/npc_{palette}.pal"
        raw_image = read_source(image_path)
        raw_palette = read_source(palette_path)
        sources[image_path] = sha256(raw_image)
        sources[palette_path] = sha256(raw_palette)
        with Image.open(BytesIO(raw_image)) as indexed:
            if indexed.height != height or indexed.width % 16:
                raise ValueError(f"Unexpected actor geometry for {name}.")
            source_frames = indexed.width // 16
            color = apply_palette(indexed, raw_palette)
        inanimate = name == "CUTTABLE_TREE"
        order = tuple(range(source_frames)) if frame_order is None else frame_order
        if max(order) >= source_frames or not inanimate and len(order) != frames_needed:
            raise ValueError(f"Invalid source frame table for {name}.")
        atlas = Image.new("RGBA", (16 * len(order), height))
        for index, source in enumerate(order):
            atlas.paste(color.crop((16 * source, 0, 16 * (source + 1), height)), (16 * index, 0))
        buffer = BytesIO()
        atlas.save(buffer, format="PNG")
        file_name = name.lower() + ".png"
        images[file_name] = buffer.getvalue()
        actors.append({
            "GraphicsId": "OBJ_EVENT_GFX_" + name, "Width": 16, "Height": height,
            "FrameCount": len(order), "Texture": file_name, "Inanimate": inanimate,
            "Animations": {} if inanimate else standard, "OutputSha256": sha256(images[file_name]),
        })

    plan = {"Revision": REVISION, "Sources": sources, "Actors": actors}
    manifest = {"Schema": 1, "PlanSha256": sha256(json.dumps(plan, sort_keys=True).encode()), **plan}
    if output.exists() and any(output.iterdir()):
        raise FileExistsError("Select a new or empty campaign-actors directory.")
    output.mkdir(parents=True, exist_ok=True)
    for name, data in images.items():
        with (output / name).open("xb") as target:
            target.write(data)
    with (output / "catalog.json").open("x", encoding="utf-8") as target:
        json.dump(manifest, target, indent=2)
        target.write("\n")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    materialize(parser.parse_args().output.resolve())


if __name__ == "__main__":
    main()
