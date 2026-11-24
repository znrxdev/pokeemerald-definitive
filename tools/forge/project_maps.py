"""Compile project-authored routes and validate their published connections with Emerald Forge."""
from __future__ import annotations

import argparse
from collections import deque
import json
from pathlib import Path
import re

from PIL import Image
from emerald_forge.core import ForgeError, read_json, safe_relative, sha256, trusted_workspace, validate_manifest
from emerald_forge.publication import publish_directory, publish_json, write_complete
from emerald_forge.source_assets import asset_plan, bundle_assets

GODOT = Path("src/Emerald.Godot")
MAPS = Path("content/authored/maps")
EXTENSIONS = GODOT / "WorldExtensions.json"
OPPOSITE = {"up": "down", "down": "up", "left": "right", "right": "left"}
CELL_SIZE = 16
ATLAS_COLUMNS = 32


def write_json(data, path):
    write_complete(path, (json.dumps(data, ensure_ascii=False, indent=2) + "\n").encode("utf-8"))


def read_spec(bundle, name):
    directory = MAPS / name
    spec_path = directory / "map.json"
    spec = read_json(safe_relative(bundle, spec_path))
    return spec, spec_path, directory / spec["art"]


def compile_map(bundle, name, expected_id):
    spec, spec_path, art_path = read_spec(bundle, name)
    if spec["schema"] != 1 or spec["name"] != name or spec["id"] != expected_id:
        raise ForgeError("Map registration does not match authored metadata: " + name)
    rows, tiles = spec["rows"], spec["tiles"]
    if not rows or not rows[0] or any(len(row) != len(rows[0]) for row in rows):
        raise ForgeError("Terrain must be a rectangular matrix: " + name)
    if any(symbol not in tiles for row in rows for symbol in row) or spec["border"] not in tiles:
        raise ForgeError("Unknown terrain symbol or border: " + name)
    width, height = len(rows[0]), len(rows)
    infos = sorted(tiles.values(), key=lambda tile: tile["index"])
    if len(infos) > 128 or [tile["index"] for tile in infos] != list(range(len(infos))):
        raise ForgeError("The 8-pixel atlas needs unique, consecutive terrain indices: " + name)
    if any(tile["collision"] not in (0, 1) for tile in infos) or tiles[spec["border"]]["collision"] != 1:
        raise ForgeError("Terrain needs an explicit floor or wall; the outside border must block travel.")
    with Image.open(safe_relative(bundle, art_path)) as opened:
        sheet = opened.convert("RGBA")
    if sheet.width % CELL_SIZE or sheet.height % CELL_SIZE or sheet.width == 0:
        raise ForgeError("Atlas source needs complete sixteen-pixel terrain tiles: " + name)
    columns = sheet.width // CELL_SIZE
    if columns * (sheet.height // CELL_SIZE) < len(infos):
        raise ForgeError("Authored PNG is shorter than its terrain catalog: " + name)

    atlas_rows = (len(infos) * 4 + 1 + ATLAS_COLUMNS - 1) // ATLAS_COLUMNS
    atlas = Image.new("RGBA", (ATLAS_COLUMNS * 8, atlas_rows * 8))
    transparent = dict(Raw=0, TileId=0, Palette=0, FlipH=False, FlipV=False)
    entries = [dict(Index=0, TileId=0, Palette=0, Source=art_path.as_posix(), LocalTile=0)]
    metatiles = []
    for tile in infos:
        index = tile["index"]
        x, y = (index % columns) * CELL_SIZE, (index // columns) * CELL_SIZE
        metatile_art = sheet.crop((x, y, x + CELL_SIZE, y + CELL_SIZE))
        if metatile_art.getchannel("A").getextrema() != (255, 255):
            raise ForgeError("Author floor tiles must be opaque: " + name)
        refs = []
        for q in range(4):
            micro = index * 4 + q + 1
            mx, my = (q % 2) * 8, (q // 2) * 8
            atlas.paste(metatile_art.crop((mx, my, mx + 8, my + 8)),
                        ((micro % ATLAS_COLUMNS) * 8, (micro // ATLAS_COLUMNS) * 8))
            refs.append(dict(Raw=micro, TileId=micro, Palette=0, FlipH=False, FlipV=False))
            entries.append(dict(Index=micro, TileId=micro, Palette=0, Source=art_path.as_posix(), LocalTile=micro))
        # Publish the same eight-slot shape and transparent filler used by
        # the existing border renderer when the camera sees outside this map.
        metatiles.append(dict(Id=index, Tileset="ProjectTerrain", RawAttributes=0x1000, Behavior=0,
                              LayerType=1, Tiles=refs + [transparent] * 4))

    cells, draw = [], []
    for y, row in enumerate(rows):
        for x, symbol in enumerate(row):
            tile = tiles[symbol]
            index, collision = tile["index"], tile["collision"]
            elevation = 0 if collision else 3
            cells.append(dict(X=x, Y=y, Raw=index | collision << 10 | elevation << 12,
                              MetatileId=index, Collision=collision, Elevation=elevation))
            for q in range(4):
                micro = index * 4 + q + 1
                draw.append(dict(X=x * 2 + q % 2, Y=y * 2 + q // 2, Background=3, RawTile=micro,
                                 AtlasIndex=micro, FlipH=False, FlipV=False))

    map_hash = sha256(safe_relative(bundle, spec_path))
    signs, scripts, dialogues = [], [], []
    positions = set()
    for number, sign in enumerate(spec.get("signs", []), 1):
        x, y, lines = sign["x"], sign["y"], sign["lines"]
        if (x, y) in positions or not (0 <= x < width and 0 <= y < height):
            raise ForgeError("Invalid or repeated sign coordinate: " + name)
        positions.add((x, y))
        if cells[y * width + x]["Collision"] != 1 or not lines or any(not line.strip() for line in lines):
            raise ForgeError("A sign needs a blocking sign tile and actual text: " + name)
        if not any(0 <= px < width and 0 <= py < height and cells[py * width + px]["Collision"] == 0
                   for px, py in ((x-1,y),(x+1,y),(x,y-1),(x,y+1))):
            raise ForgeError("Unreachable sign: " + name)
        label = f"{name}_EventScript_Sign{number}"
        text_id = f"{name}_Text_Sign{number}"
        signs.append(dict(x=x, y=y, elevation=3, type="sign", player_facing_dir="BG_EVENT_PLAYER_FACING_ANY",
                          script=label))
        provenance = dict(schemaVersion=1, sourcePath=spec_path.as_posix(), sourceLine=0, sourceSha256=map_hash)
        operations = [dict(code=code, argument=arg, target="PLAYER")
                      for code,arg in (("lockAll",""),("message",text_id),("closeMessage",""),("releaseAll",""),("end",""))]
        scripts.append(dict(id=label, program=dict(provenance, label=label, backend="linear-event",
                                                    unsupportedCommands=[], operations=operations), blockReason=None))
        dialogues.append(dict(provenance, id=text_id, rawText=r"\n".join(lines),
                              displayText="\n".join(lines), controls=[]))

    sources = [dict(Path=path.as_posix(), Sha256=sha256(safe_relative(bundle, path)),
                    Bytes=safe_relative(bundle, path).stat().st_size) for path in [spec_path, art_path]]
    header = dict(id=expected_id, name=name, display_name=spec["title"], layout="LAYOUT_" + expected_id[4:],
                  music=spec["music"], map_type="MAP_TYPE_ROUTE", battle_scene="MAP_BATTLE_SCENE_NORMAL",
                  show_map_name=True, allow_running=True, allow_cycling=False, allow_escaping=False,
                  connections=[], object_events=[], warp_events=[], coord_events=[], bg_events=signs)
    data = dict(ContractVersion=1, Name=name, Width=width, Height=height, LayoutVersion="authored",
                PrimaryTileOffset=512, PrimaryMetatileCount=512, PrimaryPaletteCount=1, Header=header,
                Layout=dict(id=header["layout"], width=width, height=height, layout_version="authored"),
                Border=[tiles[spec["border"]]["index"]]*4, Tilesets=[], Cells=cells, Metatiles=metatiles,
                DrawCells=draw, Atlas=entries, PaletteBgr555=[], Animations=[], Sources=sources, SourceGaps=[],
                AnimationPolicy="Static authored terrain", ColorPolicy="Authored RGBA pixel artwork")
    return data, atlas, scripts, dialogues


def edge(map_data, direction):
    width, height = map_data["Width"], map_data["Height"]
    if direction in ("left", "right"):
        x = 0 if direction == "left" else width - 1
        return [map_data["Cells"][y * width + x] for y in range(height)]
    y = 0 if direction == "up" else height - 1
    return map_data["Cells"][y * width:y * width + width]


def reachable(map_data, starts):
    width, height = map_data["Width"], map_data["Height"]
    visited = set(starts)
    pending = deque(starts)
    while pending:
        x, y = pending.popleft()
        for px, py in ((x-1,y),(x+1,y),(x,y-1),(x,y+1)):
            if (px,py) in visited or not (0 <= px < width and 0 <= py < height):
                continue
            if map_data["Cells"][py * width + px]["Collision"] == 0:
                visited.add((px,py))
                pending.append((px,py))
    return visited


def validate_connections(manifest, maps, authored):
    links, ports = {}, {}
    for link in manifest["Links"]:
        key = (link["Source"], link["Direction"])
        if key in links or link["Direction"] not in OPPOSITE:
            raise ForgeError("Ambiguous map link: " + str(key))
        links[key] = link
    for (source_id, direction), link in links.items():
        source, dest = maps[source_id], maps[link["Destination"]]
        if source["Name"] != link["SourceName"] or source_id == link["Destination"]:
            raise ForgeError("Invalid source for an authored connection: " + source_id)
        previous = [c["map"] for c in source["Header"]["connections"] if c["direction"] == direction]
        if previous != ([] if link["Replaces"] is None else [link["Replaces"]]):
            raise ForgeError("The declared previous edge changed: " + source_id + "/" + direction)
        reverse_direction = OPPOSITE[direction]
        reverse = links.get((link["Destination"], reverse_direction))
        if reverse is None or reverse["Destination"] != source_id or reverse["Offset"] != -link["Offset"]:
            raise ForgeError("Map links must be reciprocal: " + source_id + "/" + direction)
        other_side = edge(dest, reverse_direction)
        matched = []
        for lane, cell in enumerate(edge(source, direction)):
            neighbor_lane = lane - link["Offset"]
            if cell["Collision"] == 0 and 0 <= neighbor_lane < len(other_side):
                neighbor = other_side[neighbor_lane]
                if neighbor["Collision"] == 0 and neighbor["Elevation"] == cell["Elevation"] == 3:
                    matched.append((cell["X"], cell["Y"]))
        if not matched:
            raise ForgeError("Map connection has no walkable overlap: " + source_id + "/" + direction)
        ports[(source_id,direction)] = matched
    for map_id in authored:
        locations = [pos for (source,_),cells in ports.items() if source == map_id for pos in cells]
        if not locations or not set(locations) <= reachable(maps[map_id], [locations[0]]):
            raise ForgeError("The authored entrances have no path between them: " + map_id)
    return [dict(Map=mid, Direction=d, Cells=pts) for (mid,d),pts in ports.items()]


def select_inputs(project, plan_path):
    manifest = read_json(safe_relative(project, plan_path))
    if manifest["Schema"] != 1 or not manifest["Maps"] or not manifest["Links"]:
        raise ForgeError("Empty or unsupported authored region contract.")
    base_path = GODOT / "WorldMaps.json"
    originals = set(read_json(safe_relative(project, base_path)))
    authored = {entry["Name"] for entry in manifest["Maps"]}
    if len(authored) != len(manifest["Maps"]) or authored & originals:
        raise ForgeError("Authored map names must be unique.")
    files = [plan_path, base_path, Path("tools/forge/project_maps.py")]
    for name in sorted(authored):
        if not re.fullmatch(r"[A-Z][A-Za-z0-9]*", name):
            raise ForgeError("An authored map needs a named map folder.")
        _, spec, art = read_spec(project, name)
        files.extend((spec, art))
    for link in manifest["Links"]:
        name = link["SourceName"]
        if name in authored:
            continue
        if name not in originals:
            raise ForgeError("Unknown existing map: " + name)
        files.append(GODOT / "Imported" / name / "map.json")
    return sorted({file.as_posix() for file in files})


def publish(project, label):
    if not re.fullmatch(r"[a-z][a-z0-9-]*", label):
        raise ForgeError("Provide a simple candidate label.")
    workspace = trusted_workspace()
    candidate = workspace / label
    inputs = select_inputs(project, EXTENSIONS)
    plan = asset_plan(project, [], [], inputs)
    plan_path = candidate / "plan.json"
    publish_json(plan, plan_path)
    bundle = candidate / "source"
    bundle_assets(plan_path, project, bundle)
    if validate_manifest(bundle / "manifest.json"):
        raise ForgeError("Forge rejected the source bundle.")
    manifest = read_json(safe_relative(bundle, EXTENSIONS))
    authored, maps = {}, {}
    events, dialogues = [], []
    for entry in manifest["Maps"]:
        name, map_id = entry["Name"], entry["Id"]
        if map_id in maps:
            raise ForgeError("Map identifier is already registered: " + map_id)
        data, atlas, scripts, text = compile_map(bundle, name, map_id)
        maps[map_id] = data
        authored[map_id] = atlas
        events.extend(scripts)
        dialogues.extend(text)
    for link in manifest["Links"]:
        name, map_id = link["SourceName"], link["Source"]
        if map_id in maps:
            continue
        data = read_json(safe_relative(bundle, GODOT / "Imported" / name / "map.json"))
        if data["Header"]["id"] != map_id:
            raise ForgeError("Existing map does not match its declared identity: " + name)
        maps[map_id] = data
    if any(link["Destination"] not in maps for link in manifest["Links"]):
        raise ForgeError("An authored connection points to an unregistered destination.")
    ports = validate_connections(manifest, maps, authored)

    def emit(payload):
        for map_id, atlas in authored.items():
            data = maps[map_id]
            folder = payload / "Imported" / data["Name"]
            folder.mkdir(parents=True)
            write_json(data, folder / "map.json")
            with (folder / "atlas.png").open("xb") as out:
                atlas.save(out, format="PNG")
            files = [dict(path=f,sha256=sha256(folder/f).upper()) for f in ("map.json","atlas.png")]
            write_json(dict(schema=1, map=data["Name"], files=files), folder / "manifest.json")
        output_events = payload / "Events"
        output_events.mkdir()
        write_json(dict(schemaVersion=1, events=events, dialogues=dialogues,
                        macroSourceSha256=plan["plan_sha256"]), output_events / "project-world.json")
        write_json(dict(SourcePlan=plan["plan_sha256"], AuthoredMaps=sorted(authored), Ports=ports),
                   payload / "connections.json")
        output_files = [dict(path=f.relative_to(payload).as_posix(),sha256=sha256(f),bytes=f.stat().st_size)
                        for f in sorted(payload.rglob("*")) if f.is_file()]
        write_json(dict(schema=2, files=output_files), payload / "manifest.json")
        if validate_manifest(payload / "manifest.json"):
            raise ForgeError("Forge rejected the compiled map resources.")

    result = candidate / "compiled"
    publish_directory(result, emit)
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("project", type=Path)
    parser.add_argument("candidate")
    args = parser.parse_args()
    print(publish(args.project.resolve(strict=True), args.candidate))
