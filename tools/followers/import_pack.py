"""Build a local follower pack from a manifest and the owner's directional PNG sheets."""

import argparse
import hashlib
import io
import json
from pathlib import Path
import re
from tempfile import TemporaryDirectory

from PIL import Image


LOCAL_ROOT = "user://followers/"
DIRECTIONS = ("SOUTH", "NORTH", "WEST", "EAST")
APPEARANCE_FIELDS = ("Species", "Form", "Variant", "Gender", "Shiny")
TOKEN = re.compile(r"[a-z0-9-]+")
MAX_ATLAS_WIDTH = 16384


def validate_entry(entry):
    if not isinstance(entry, dict):
        raise ValueError("Every follower entry must be an object.")
    if type(entry.get("Species")) is not int or not 0 < entry["Species"] <= 65535:
        raise ValueError("Expected a native species ID between 1 and 65535.")
    for field in ("Id", "Form", "Variant"):
        value = entry.get(field)
        if not isinstance(value, str) or not TOKEN.fullmatch(value):
            raise ValueError(f"{field} must use lowercase letters, digits or hyphens.")
    if entry.get("Gender") not in (None, "Male", "Female", "Genderless"):
        raise ValueError("Invalid gender selector.")
    if "Shiny" not in entry or (entry["Shiny"] is not None and type(entry["Shiny"]) is not bool):
        raise ValueError("Shiny must be true, false or null for unknown legacy appearance.")
    if not isinstance(entry.get("Provenance"), str) or not entry["Provenance"].strip():
        raise ValueError("Record the origin and usage terms of each source in Provenance.")
    for dimension, anchor in (("Width", "AnchorX"), ("Height", "AnchorY")):
        size = entry.get(dimension)
        point = entry.get(anchor)
        if type(size) is not int or not 0 < size <= MAX_ATLAS_WIDTH:
            raise ValueError(f"Invalid {dimension}.")
        if type(point) is not int or not 0 <= point <= size:
            raise ValueError(f"{anchor} must lie inside the frame.")
    return tuple(entry.get(field) for field in APPEARANCE_FIELDS)


def referenced_frames(animations, frame_count):
    if not isinstance(animations, dict) or any(f"ANIM_STD_FACE_{d}" not in animations for d in DIRECTIONS):
        raise ValueError("All four facing animations are required.")
    referenced = set()
    for name, sequence in animations.items():
        if not re.fullmatch(r"ANIM_[A-Z0-9_]+", name) or not isinstance(sequence, list) or not sequence:
            raise ValueError(f"Invalid animation {name}.")
        ticks = 0
        for step in sequence:
            if not isinstance(step, dict) or step.keys() != {"Frame", "Ticks", "FlipH"}:
                raise ValueError(f"Expected Frame, Ticks and FlipH in {name}.")
            frame, duration = step["Frame"], step["Ticks"]
            if type(frame) is not int or not 0 <= frame < frame_count:
                raise ValueError(f"Frame outside the source grid in {name}.")
            if type(duration) is not int or duration < 1 or type(step["FlipH"]) is not bool:
                raise ValueError(f"Invalid frame timing or mirroring in {name}.")
            referenced.add(frame)
            ticks += duration
        if ticks > 2**31 - 1:
            raise ValueError(f"Animation duration is too long in {name}.")
    return referenced


def source_path(entry, key, suffix, root):
    value = entry[key]
    path = (root / value).resolve()
    if not path.is_relative_to(root) or path.suffix.lower() != suffix:
        raise ValueError(f"{key} must refer to a {suffix} file inside the source folder.")
    return path


def apply_palette(png, data):
    if png.mode != "P" or png.getextrema()[1] >= 16:
        raise ValueError("A separate palette needs an indexed PNG with pixel indices from 0 to 15.")
    lines = data.decode("ascii").splitlines()
    if lines[:3] != ["JASC-PAL", "0100", "16"] or len(lines) != 19:
        raise ValueError("Palette must be a 16-color JASC-PAL file.")
    colors = [tuple(map(int, line.split())) for line in lines[3:]]
    if any(len(row) != 3 or any(channel < 0 or channel > 255 for channel in row) for row in colors):
        raise ValueError("Palette channels must be RGB bytes.")

    def expand_rgb5(channel):
        quantized = channel >> 3
        return (quantized << 3) | (quantized >> 2)

    png.putpalette([expand_rgb5(channel) for row in colors for channel in row])
    png.info["transparency"] = 0
    return png.convert("RGBA")


def write_atlas(entry, source_root, destination):
    image_path = source_path(entry, "Image", ".png", source_root)
    source = image_path.read_bytes()
    external_palette = source_path(entry, "Palette", ".pal", source_root).read_bytes() if "Palette" in entry else None
    width, height = entry["Width"], entry["Height"]
    with Image.open(io.BytesIO(source)) as png:
        if png.format != "PNG" or png.is_animated or png.width % width or png.height % height:
            raise ValueError(f"{image_path.name} must be a PNG with a complete grid of {width}×{height} frames.")
        columns = png.width // width
        count = columns * (png.height // height)
        if width * count > MAX_ATLAS_WIDTH:
            raise ValueError("The horizontal atlas exceeds the texture size limit.")
        used = referenced_frames(entry.get("Animations"), count)
        sheet = apply_palette(png, external_palette) if external_palette is not None else png.convert("RGBA")
        atlas = Image.new("RGBA", (width * count, height))
        for frame in range(count):
            x = (frame % columns) * width
            y = (frame // columns) * height
            cell = sheet.crop((x, y, x + width, y + height))
            if frame in used and cell.getchannel("A").getbbox() is None:
                raise ValueError(f"Animation uses transparent frame {frame} in {image_path.name}.")
            atlas.paste(cell, (frame * width, 0))
        atlas.save(destination, format="PNG")
    palette_hash = {"SourcePaletteSha256": hashlib.sha256(external_palette).hexdigest()} if external_palette is not None else {}
    return count, hashlib.sha256(source).hexdigest(), palette_hash


def import_pack(manifest, output):
    manifest = Path(manifest).resolve(strict=True)
    output = Path(output).resolve()
    project = Path(__file__).resolve().parents[2] / "src/Emerald.Godot"
    if output.is_relative_to(project.resolve()):
        raise ValueError("Local follower packs belong outside the exported Godot project.")
    if output.exists():
        raise FileExistsError(f"Output already exists: {output}")
    raw = manifest.read_bytes()
    plan = json.loads(raw)
    if not isinstance(plan, dict) or plan.get("Schema") != 1 or not isinstance(plan.get("Entries"), list) or not plan["Entries"]:
        raise ValueError("Expected a schema 1 manifest with at least one follower entry.")

    appearances, ids = set(), set()
    for entry in plan["Entries"]:
        appearance = validate_entry(entry)
        if appearance in appearances or entry["Id"] in ids:
            raise ValueError(f"Duplicate follower appearance or ID: {entry['Id']}")
        appearances.add(appearance)
        ids.add(entry["Id"])

    output.parent.mkdir(parents=True, exist_ok=True)
    with TemporaryDirectory(prefix="followers-", dir=output.parent) as temporary:
        staged = Path(temporary) / "pack"
        image_directory = staged / "images"
        image_directory.mkdir(parents=True)
        entries, actors = [], []
        for entry in plan["Entries"]:
            image_file = entry["Id"] + ".png"
            destination = image_directory / image_file
            frame_count, source_sha, palette_hash = write_atlas(entry, manifest.parent, destination)
            actors.append({
                "GraphicsId": entry["Id"], "Width": entry["Width"], "Height": entry["Height"],
                "FrameCount": frame_count, "Texture": LOCAL_ROOT + "images/" + image_file,
                "Animations": entry["Animations"], "Inanimate": False,
                "OutputSha256": hashlib.sha256(destination.read_bytes()).hexdigest(),
                "SourceSha256": source_sha, "Provenance": entry["Provenance"], **palette_hash
            })
            entries.append({
                **{field: entry.get(field) for field in APPEARANCE_FIELDS},
                "ActorCatalog": LOCAL_ROOT + "actors.json", "GraphicsId": entry["Id"],
                "AnchorX": entry["AnchorX"], "AnchorY": entry["AnchorY"]
            })
        for filename, data in (
            ("catalog.json", {"Schema": 1, "Entries": entries}),
            ("actors.json", {"Schema": 1, "Actors": actors, "PlanSha256": hashlib.sha256(raw).hexdigest()})
        ):
            (staged / filename).write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
        staged.rename(output)
    return len(entries)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("manifest", type=Path)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    try:
        count = import_pack(args.manifest, args.out)
    except (ValueError, OSError, TypeError, KeyError, Image.DecompressionBombError) as error:
        parser.exit(1, f"Follower import failed: {error}\n")
    print(f"Imported {count} follower appearance(s) into {args.out}")


if __name__ == "__main__":
    main()
