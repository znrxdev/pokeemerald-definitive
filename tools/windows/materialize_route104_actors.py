"""Import the missing Route 104 actor sheets from the checkout's local history."""

import argparse
import hashlib
from io import BytesIO
import json
import re
from zipfile import ZipFile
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
DEWFORD_HOUSE_ACTORS = (
    ("WOMAN_3", "people/woman_3.png", 2, 32, None, 16),
    ("ZIGZAGOON_2", "pokemon_old/zigzagoon.png", 1, 16, (0, 1, 2, 0, 0, 1, 1, 2, 2), 16),
)


DEWFORD_CENTER_ACTOR = ("TEALA", "people/teala.png", 1, 32, None, 16)
RUSTBORO_INTERIOR_ACTORS = (
    ("OLD_MAN", "people/old_man.png", 4, 32, (0, 1, 2, 0, 0, 1, 1, 2, 2), 16),
    ("OLD_WOMAN", "people/old_woman.png", 3, 32, None, 16),
    ("WOMAN_1", "people/woman_1.png", 1, 32, None, 16),
    ("PIKACHU", "pokemon_old/pikachu.png", 2, 16, (0, 1, 2, 0, 0, 1, 1, 2, 2), 16),
    ("SKITTY", "pokemon_old/skitty.png", 1, 16, (0, 1, 2, 0, 0, 1, 1, 2, 2), 16),
)

BIKE_ACTORS = tuple(f"{avatar}_{bike}_BIKE" for avatar in ("BRENDAN", "MAY") for bike in ("MACH", "ACRO"))


def read_source(path):
    return subprocess.check_output(["git", "show", f"{REVISION}:{path}"], cwd=ROOT)


def sha256(data):
    return hashlib.sha256(data).hexdigest()


def island_sources(packages):
    """Use only verified entries from the owner's two supplemental packages."""
    source = {}
    for path in packages:
        with ZipFile(path) as archive:
            manifest = json.loads(archive.read("manifest.json"))
            if not manifest["complete"] or manifest["sourceRevision"] != REVISION:
                raise ValueError("Incomplete or incompatible actor package")
            for entry in manifest["files"]:
                name = entry["path"]
                if not name.startswith(("source/graphics/object_events/", "source/src/data/object_events/")):
                    continue
                data = archive.read(name)
                if len(data) != entry["bytes"] or sha256(data) != entry["sha256"]:
                    raise ValueError("Actor source hash mismatch: " + name)
                if source.setdefault(name[7:], data) != data:
                    raise ValueError("Conflicting actor inputs: " + name)
    return source


def supplemental_rows(source, selection):
    info = source["src/data/object_events/object_event_graphics_info.h"].decode()
    frames = source["src/data/object_events/object_event_pic_tables.h"].decode()
    names = ("HIKER", "STEVEN", "BLACK_BELT", "SAILOR", "BRAWLY", "MR_BRINEYS_BOAT")
    if f"{GRAPHICS}pics/misc/breakable_rock.png" in source:
        names += ("BREAKABLE_ROCK",)
    if f"{GRAPHICS}pics/people/psychic_m.png" in source:
        names += ("PSYCHIC_M",)
    for name in selection or names:
        label = name.title().replace("_", "")
        block = info.split("gObjectEventGraphicsInfo_" + label + " = {")[1].split("};")[0]
        palette = int(re.search(r"paletteTag = OBJ_EVENT_PAL_TAG_NPC_(\d+)", block)[1])
        width = int(re.search(r"width = (\d+)", block)[1])
        height = int(re.search(r"height = (\d+)", block)[1])
        image, = [k for k in source if k.startswith(GRAPHICS + "pics/") and k.endswith("/" + name.lower() + ".png")]
        order = tuple(map(int, re.findall(
            rf"overworld_frame\(gObjectEventPic_{label}, \d+, \d+, (\d+)\)", frames)))
        if not order and f"overworld_ascending_frames(gObjectEventPic_{label}," not in frames:
            raise ValueError("Missing directional frame table: " + label)
        yield name, image.split("pics/")[1], palette, height, order or None, width


def bike_anim_table(source, acro=False):
    """Read the ordinary directional sequences shared by both bicycles."""
    name = "sAnimTable_AcroBike" if acro else "sAnimTable_Standard"
    table = source.split(name + "[] = {", 1)[1].split("};", 1)[0]
    result = {}
    for identity, sequence in re.findall(r"\[(ANIM_(?:STD_(?:FACE|GO(?:_FAST|_FASTER|_FASTEST)?)|BUNNY_HOP_(?:BACK|FRONT)_WHEEL|STANDING_WHEELIE_(?:BACK|FRONT)_WHEEL|MOVING_WHEELIE)_\w+)\]\s*=\s*(\w+)", table):
        body = re.search(rf"\b{sequence}\[\]\s*=\s*\{{(.*?)\}};", source, re.S)[1]
        if not re.fullmatch(r"\s*(?:ANIMCMD_FRAME\(\d+,\s*\d+(?:,\s*\.hFlip = TRUE)?\),\s*)+(?:ANIMCMD_JUMP\(0\)|ANIMCMD_END),\s*", body):
            raise ValueError("Unreviewed bike animation grammar: " + sequence)
        result[identity] = [dict(Frame=int(frame), Ticks=int(ticks), FlipH=bool(flip))
                            for frame, ticks, flip in re.findall(r"ANIMCMD_FRAME\((\d+),\s*(\d+)(,\s*\.hFlip = TRUE)?\)", body)]
    if len(result) != (40 if acro else 20):
        raise ValueError("Expected the four source directions at all standard speeds")
    return result


def materialize_bicycles(sources, images, actors):
    anim_path = "src/data/object_events/object_event_anims.h"
    table_data = read_source(anim_path)
    sources[anim_path] = sha256(table_data)
    standard = bike_anim_table(table_data.decode())
    acro = bike_anim_table(table_data.decode(), acro=True)

    for identity in BIKE_ACTORS:
        avatar, variant, _ = identity.lower().split("_")
        animations = acro if variant == "acro" else standard
        image_path = f"{GRAPHICS}pics/people/{avatar}/{variant}_bike.png"
        palette_path = f"{GRAPHICS}palettes/{avatar}.pal"
        raw_image, raw_palette = read_source(image_path), read_source(palette_path)
        sources[image_path], sources[palette_path] = sha256(raw_image), sha256(raw_palette)
        with Image.open(BytesIO(raw_image)) as indexed:
            frames = 9 if variant == "mach" else 27
            if indexed.size != (32 * frames, 32):
                raise ValueError("Unexpected reviewed bicycle sheet geometry: " + identity)
            atlas = apply_palette(indexed, raw_palette)
        if max(frame["Frame"] for pose in animations.values() for frame in pose) >= frames:
            raise ValueError("Bicycle animation exceeds source sheet: " + identity)
        output = BytesIO()
        atlas.save(output, format="PNG")
        name = identity.lower() + ".png"
        images[name] = output.getvalue()
        actors.append(dict(GraphicsId="OBJ_EVENT_GFX_" + identity, Width=32, Height=32,
                           FrameCount=frames, Texture=name, Inanimate=False, Animations=animations,
                           OutputSha256=sha256(images[name])))


def materialize(output, *, packages=(), selection=(), base=None, dewford_house=False, dewford_center=False, rustboro_interiors=False, bicycles=False):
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
    rows = [] if base else [(*row, 16) for row in ACTORS]
    source = {}
    if packages:
        source = island_sources(packages)
        rows = list(supplemental_rows(source, selection))
        sources.update({k: sha256(v) for k, v in source.items() if k.startswith("src/")})
    if dewford_house:
        rows.extend(DEWFORD_HOUSE_ACTORS)
    if dewford_center:
        rows.append(DEWFORD_CENTER_ACTOR)
    if rustboro_interiors:
        rows.extend(RUSTBORO_INTERIOR_ACTORS)
    historical_actors = {row[0] for row in (*DEWFORD_HOUSE_ACTORS, DEWFORD_CENTER_ACTOR, *RUSTBORO_INTERIOR_ACTORS)}
    if base:
        original = json.loads((base / "catalog.json").read_text())
        if original["Revision"] != REVISION:
            raise ValueError("Base actor revision mismatch")
        sources.update(original["Sources"])
        for actor in original["Actors"]:
            filename = actor["Texture"]
            if Path(filename).name != filename or not filename.endswith(".png"):
                raise ValueError("Invalid base actor path")
            image_bytes = (base / filename).read_bytes()
            if sha256(image_bytes) != actor["OutputSha256"].lower():
                raise ValueError("Base actor hash mismatch")
            replaced = {row[0].lower() + ".png" for row in rows}
            if bicycles:
                replaced.update(name.lower() + ".png" for name in BIKE_ACTORS)
            if filename not in replaced:
                images[filename] = image_bytes
                actors.append(actor)
    for name, image, palette, height, frame_order, width in rows:
        image_path = f"{GRAPHICS}pics/{image}"
        palette_path = f"{GRAPHICS}palettes/npc_{palette}.pal"
        read = source.__getitem__ if packages and name not in historical_actors else read_source
        raw_image = read(image_path)
        raw_palette = read(palette_path)
        sources[image_path] = sha256(raw_image)
        sources[palette_path] = sha256(raw_palette)
        with Image.open(BytesIO(raw_image)) as indexed:
            if indexed.height != height or indexed.width % width:
                raise ValueError(f"Unexpected actor geometry for {name}.")
            source_frames = indexed.width // width
            color = apply_palette(indexed, raw_palette)
        inanimate = name in ("CUTTABLE_TREE", "BREAKABLE_ROCK")
        order = tuple(range(source_frames)) if frame_order is None else frame_order
        if max(order) >= source_frames or not inanimate and len(order) != frames_needed:
            raise ValueError(f"Invalid source frame table for {name}.")
        atlas = Image.new("RGBA", (width * len(order), height))
        for index, source_frame in enumerate(order):
            atlas.paste(color.crop((width * source_frame, 0, width * (source_frame + 1), height)), (width * index, 0))
        buffer = BytesIO()
        atlas.save(buffer, format="PNG")
        file_name = name.lower() + ".png"
        images[file_name] = buffer.getvalue()
        actors.append({
            "GraphicsId": "OBJ_EVENT_GFX_" + name, "Width": width, "Height": height,
            "FrameCount": len(order), "Texture": file_name, "Inanimate": inanimate,
            "Animations": {} if inanimate else standard, "OutputSha256": sha256(images[file_name]),
        })

    if bicycles:
        materialize_bicycles(sources, images, actors)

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


def install_opponent_frames(directory, species_ids=(66, 296, 307)):
    """Add verified original front frames to a private installation, never to back slots."""
    root = ROOT / "src/Emerald.Godot/PokedexOriginal002"
    manifest = json.loads((root / "manifest-source.json").read_text())
    path = directory / "catalog.json"
    catalog = json.loads(path.read_text())
    for species in species_ids:
        key = f"species/{species}.png"
        origin = manifest["Sprites"][str(species)]["Front"]
        frame = (root / key).read_bytes()
        digest = sha256(frame)
        if not origin.endswith("/anim_front.png") or digest != manifest["Assets"][key]["Sha256"]:
            raise ValueError("Unexpected front frame: " + key)
        if any(row["Species"] == species and row["Direction"] == "front" and
               not row.get("Gender") and not row["Shiny"] for row in catalog["Sprites"]):
            continue
        filename = f"gym-{species}-front.png"
        with (directory / filename).open("xb") as target:
            target.write(frame)
        catalog["Sprites"].append(dict(Species=species, Direction="front", Shiny=False, Image=filename,
                                       Provenance=f"{origin} first frame, SHA-256 {digest}"))
    path.write_text(json.dumps(catalog, indent=2) + "\n", encoding="utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    parser.add_argument("--supplement", action="append", type=Path)
    parser.add_argument("--base", type=Path)
    parser.add_argument("--actor", action="append", metavar="SYMBOL",
                        help="Select an actor from the verified supplement by its ID without OBJ_EVENT_GFX_")
    parser.add_argument("--dewford-house", action="store_true", help="Include the two reviewed actors from local history")
    parser.add_argument("--dewford-center", action="store_true", help="Include the offline Center attendants")
    parser.add_argument("--rustboro-interiors", action="store_true", help="Include actors for the verified Rustboro interiors")
    parser.add_argument("--bicycles", action="store_true", help="Include the four original directional bicycle sheets from local history")
    parser.add_argument("--battle-sprites", type=Path, help="Private staged battle-sprites directory")
    parser.add_argument("--opponent-front", type=int, action="append", help="Species ID for a verified front frame")
    args = parser.parse_args()
    if args.opponent_front and not args.battle_sprites:
        parser.error("--opponent-front requires --battle-sprites")
    if args.actor and (not args.supplement or any(not re.fullmatch(r"[A-Z0-9_]+", name) for name in args.actor)):
        parser.error("Use --actor with --supplement and an uppercase graphics ID")
    if (args.supplement and not args.base) or (args.base and not (args.supplement or args.dewford_house or args.dewford_center or args.rustboro_interiors or args.bicycles)):
        parser.error("Use --base with a supplementary actor selection")
    materialize(args.output.resolve(), packages=args.supplement, selection=tuple(dict.fromkeys(args.actor or ())), base=args.base, dewford_house=args.dewford_house, dewford_center=args.dewford_center,
                rustboro_interiors=args.rustboro_interiors, bicycles=args.bicycles)
    if args.battle_sprites:
        if args.opponent_front:
            install_opponent_frames(args.battle_sprites, dict.fromkeys(args.opponent_front))
        else:
            install_opponent_frames(args.battle_sprites)


if __name__ == "__main__":
    main()
