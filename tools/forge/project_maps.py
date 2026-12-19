"""Compile project-authored routes and interiors, validating their connections with Emerald Forge."""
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
SHOP_CATALOG = Path("data/generated/campaign-shop-catalog.json")
TRAINERS = Path("content/authored/trainers/project-trainers.json")
ACTOR_CATALOGS = tuple(GODOT / name / "catalog.json" for name in (
    "Actors066", "ActorsCampaign001", "ActorsCampaign002", "ActorsNorman002", "ActorsWalda005",
    "ActorsRustboro005", "ActorsRivalMom008", "ActorsTruck008", "ActorsBerryWatering002"))
FACING = {"up": "UP", "down": "DOWN", "left": "LEFT", "right": "RIGHT"}
OPPOSITE = {"up": "down", "down": "up", "left": "right", "right": "left"}
CELL_SIZE = 16
ATLAS_COLUMNS = 32
# Tiled stores transform flags in the high four bits of a 32-bit GID.
TILED_GID_LIMIT = 1 << 28


def write_json(data, path):
    write_complete(path, (json.dumps(data, ensure_ascii=False, indent=2) + "\n").encode("utf-8"))


def read_spec(bundle, name):
    directory = MAPS / name
    spec_path = directory / "map.json"
    spec = read_json(safe_relative(bundle, spec_path))
    if ("reuse_atlas" in spec) == ("art" in spec):
        raise ForgeError("Select exactly one authored or integrated atlas: " + name)
    if "reuse_atlas" in spec:
        host = spec["reuse_atlas"]
        if not re.fullmatch(r"[A-Z][A-Za-z0-9_]*", host):
            raise ForgeError("Invalid integrated atlas folder: " + host)
        return spec, spec_path, GODOT / "Imported" / host / "atlas.png"
    return spec, spec_path, directory / spec["art"]


def tiled_source(spec, spec_path):
    if ("rows" in spec) == ("tiled_map" in spec):
        raise ForgeError(f"Choose rows or tiled_map in {spec_path}.")
    if "tiled_map" not in spec:
        return None
    filename = spec["tiled_map"]
    if (not isinstance(filename, str) or not re.fullmatch(r"[A-Za-z0-9_-]+\.(tmj|json)", filename)
            or filename.lower() == spec_path.name.lower()):
        raise ForgeError(f"Use a separate Tiled .tmj or .json file beside {spec_path}.")
    return spec_path.with_name(filename)


def read_tiled_rows(bundle, path, tiles):
    document = read_json(safe_relative(bundle, path))
    if (not isinstance(document, dict) or document.get("orientation") != "orthogonal"
            or document.get("infinite") is not False
            or (document.get("tilewidth"), document.get("tileheight")) != (CELL_SIZE, CELL_SIZE)):
        raise ForgeError(f"{path}: expected a finite, orthogonal 16×16 Tiled map.")
    width, height = document.get("width"), document.get("height")
    if any(type(size) is not int or not 1 <= size <= 1024 for size in (width, height)):
        raise ForgeError(f"{path}: map dimensions must be integers from 1 to 1024.")

    tilesets = document.get("tilesets")
    if (not isinstance(tilesets, list) or len(tilesets) != 1 or not isinstance(tilesets[0], dict)
            or type(tilesets[0].get("firstgid")) is not int or not 1 <= tilesets[0]["firstgid"] < TILED_GID_LIMIT):
        raise ForgeError(f"{path}: expected one tileset with a valid firstgid.")
    layers = document.get("layers")
    if not isinstance(layers, list) or len(layers) != 1 or not isinstance(layers[0], dict):
        raise ForgeError(f"{path}: expected one Terrain tile layer.")
    layer = layers[0]
    data = layer.get("data")
    if (layer.get("name") != "Terrain" or layer.get("type") != "tilelayer"
            or any(layer.get(key, 0) != 0 for key in ("x", "y", "offsetx", "offsety"))
            or (layer.get("width"), layer.get("height")) != (width, height)
            or not isinstance(data, list) or len(data) != width * height):
        raise ForgeError(f"{path}: Terrain must cover the map and store uncompressed numeric tile data.")

    first_gid = tilesets[0]["firstgid"]
    symbols = {tile["index"] + first_gid: symbol for symbol, tile in tiles.items()}
    rows = [[] for _ in range(height)]
    for index, gid in enumerate(data):
        y, x = divmod(index, width)
        if type(gid) is not int or not 1 <= gid < TILED_GID_LIMIT or gid not in symbols:
            raise ForgeError(f"{path}: empty, transformed or unmapped tile {gid!r} at ({x},{y}).")
        rows[y].append(symbols[gid])
    return rows


def compile_shop(bundle, spec, cells, width, height, provenance):
    shop = spec["shop"]
    x, y = shop["x"], shop["y"]
    if not (0 <= x < width and 0 <= y < height - 2) or cells[y * width + x]["Collision"] != 0:
        raise ForgeError("The clerk must stand on an interior floor.")
    if spec["tiles"][spec["rows"][y+1][x]].get("behavior") != 0x80 or cells[(y+2) * width + x]["Collision"] != 0:
        raise ForgeError("The clerk needs a counter and a clear place for the player.")
    if not re.fullmatch(r"OBJ_EVENT_GFX_[A-Z0-9_]+", shop["graphics"]):
        raise ForgeError("Bad clerk graphics identifier.")
    matches = [entry for entry in read_json(safe_relative(bundle, SHOP_CATALOG))["Shops"] if entry["Map"] == spec["id"]]
    if len(matches) != 1 or not matches[0]["Stock"] or matches[0]["Stock"][-1]["RequiredFlag"] is not None:
        raise ForgeError("An authored shop needs a registered default stock.")

    script = spec["name"] + "_EventScript_Clerk"
    text_rows = []
    for key in ("greeting", "farewell"):
        lines = shop[key]
        if not lines or not all(isinstance(line, str) and line.strip() for line in lines):
            raise ForgeError("The clerk needs dialogue for " + key)
        text_rows.append(dict(provenance, id=script+"_"+key, rawText=r"\n".join(lines),
                              displayText="\n".join(lines), controls=[r"\n"] if len(lines) > 1 else []))
    operations = [dict(code="lockAll"), dict(code="facePlayer", target="SELECTED"),
                  dict(code="message", argument=text_rows[0]["id"])]
    conditions = matches[0]["Stock"][:-1]
    blocks_start = len(operations) + len(conditions)
    for index, condition in enumerate(conditions):
        if not condition["RequiredFlag"]:
            raise ForgeError("Conditional stock needs an explicit flag.")
        operations.append(dict(code="branchIfFlagSet", argument=condition["RequiredFlag"],
                               target=str(blocks_start+4*(1+index))))
    for stock in (matches[0]["Stock"][-1], *conditions):
        operations += [dict(code="special", argument="Pokemart:"+stock["Label"], argument2=json.dumps(stock["Items"])),
                       dict(code="message", argument=text_rows[1]["id"]),
                       dict(code="releaseAll"), dict(code="end")]
    actor = dict(local_id="LOCALID_PROJECT_SHOP_CLERK", graphics_id=shop["graphics"], x=x, y=y, elevation=3,
                 movement_type="MOVEMENT_TYPE_FACE_DOWN", movement_range_x=0, movement_range_y=0,
                 trainer_type="TRAINER_TYPE_NONE", trainer_sight_or_berry_tree_id="0", script=script, flag="0")
    event = dict(id=script, program=dict(provenance, label=script, backend="control-flow",
                                        unsupportedCommands=[], operations=operations), blockReason=None)
    return actor, event, text_rows


def actor_catalog(root):
    actors = {}
    for catalog in ACTOR_CATALOGS:
        for actor in read_json(safe_relative(root, catalog))["Actors"]:
            actors.setdefault(actor["GraphicsId"], actor)
    return actors


def actor_texture(actor):
    prefix = "res://"
    texture = actor["Texture"]
    if not texture.startswith(prefix):
        raise ForgeError("The actor does not have a local integrated texture.")
    return GODOT / texture[len(prefix):]


def trainers_for(root):
    data = read_json(safe_relative(root, TRAINERS))
    if data["Schema"] != 1:
        raise ForgeError("Unreviewed authored trainer catalog.")
    trainers = {profile["Symbol"]: profile for profile in data["Trainers"]}
    if len(trainers) != len(data["Trainers"]):
        raise ForgeError("Duplicate authored trainer.")
    return trainers


def trainer_flag(symbol, trainers):
    if symbol not in trainers or not re.fullmatch(r"TRAINER_PROJECT_[A-Z0-9_]+", symbol):
        raise ForgeError("Invalid authored trainer: " + symbol)
    return "FLAG_PROJECT_TRAINER_" + symbol.removeprefix("TRAINER_PROJECT_")


def compile_trainer(binding, trainers, dialogue, start):
    symbol = binding["profile"]
    defeated = trainer_flag(symbol, trainers)
    award = binding.get("award")
    # The profile owns normal trainer payout and its defeat flag. This event owns
    # the progress badge, so the badge runs only after that same battle returns won.
    check = defeated
    if award:
        if not re.fullmatch(r"FLAG_BADGE0[1-8]_GET", award["badge_flag"]) or not re.fullmatch(
                r"FLAG_DEFEATED_[A-Z0-9_]+_GYM", award["gym_flag"]):
            raise ForgeError("Gym awards must identify the campaign's badge and gym completion flags.")
        check = award["badge_flag"]
    program = [dict(code="branchIfFlagSet", argument=check)]
    requirement = binding.get("requires")
    if requirement:
        if requirement == symbol:
            raise ForgeError("A trainer cannot require its own defeat.")
        flag = trainer_flag(requirement, trainers)
        branch = dict(code="branchIfFlagSet", argument=flag)
        program += [branch,
                    dict(code="message", argument=dialogue("before", binding["before"])),
                    dict(code="releaseAll"), dict(code="end")]
        branch["target"] = str(start + len(program))
    battle = dict(code="startTrainerBattle", argument=symbol,
                  target=dialogue("intro", binding["intro"]), argument2=dialogue("defeat", binding["defeat"]))
    program.append(battle)
    rematch = binding.get("rematch")
    if rematch:
        next_profile = rematch["profile"]
        if next_profile == symbol:
            raise ForgeError("A rematch needs its own team and defeat flag: " + symbol)
        program[0]["target"] = str(start + len(program))
        already_won = dict(code="branchIfFlagSet", argument=trainer_flag(next_profile, trainers))
        decline = dict(code="branchIfNot", argument="VAR_RESULT", value=1)
        finished = dict(code="jump")
        program += [
            already_won,
            dict(code="message", value=1, argument=dialogue("rematch_prompt", rematch["prompt"])),
            dict(code="choice", argument="VAR_RESULT"),
            dict(code="closeMessage"),
            decline,
            dict(code="startTrainerBattle", argument=next_profile, target=dialogue("rematch_intro", rematch["intro"]),
                 argument2=dialogue("rematch_defeat", rematch["defeat"])),
        ]
        already_won["target"] = str(start + len(program))
        program += [dict(code="message", argument=dialogue("rematch_after", rematch["after"])), finished]
        battle.update(value=2, value2=start + len(program))
    if award:
        program += [dict(code="setFlag", argument=award["badge_flag"]),
                    dict(code="setFlag", argument=award["gym_flag"])]
        if "set_variable" in award:
            update = award["set_variable"]
            if (not isinstance(update, dict) or not isinstance(update.get("name"), str)
                    or not re.fullmatch(r"VAR_[A-Z][A-Z0-9_]*", update["name"])
                    or type(update.get("value")) is not int or not 0 <= update["value"] <= 65535):
                raise ForgeError("Gym progression requires a named variable and an unsigned 16-bit value.")
            program.append(dict(code="setVar", argument=update["name"], value=update["value"]))
        program += [dict(code="playFanfare", argument="MUS_OBTAIN_ITEM"), dict(code="waitFanfare"),
                    dict(code="message", argument=dialogue("award", award["text"]))]
    if rematch:
        decline["target"] = str(start + len(program))
        finished["argument"] = str(start + len(program) + 1)
    else:
        program[0]["target"] = str(start + len(program))
    program.append(dict(code="message", argument=dialogue("after", binding["after"])))
    return program


def compile_actors(bundle, spec, cells, width, height, occupied, provenance):
    records, events, dialogues = [], [], []
    source = actor_catalog(bundle)
    definitions = spec["actors"]
    trainers = trainers_for(bundle) if any("trainer" in actor for actor in definitions) else {}
    if len({actor["id"] for actor in definitions}) != len(definitions):
        raise ForgeError("Duplicate authored actor: " + spec["name"])
    for actor in definitions:
        x, y = actor["x"], actor["y"]
        identity, graphics = actor["id"], actor["graphics"]
        facing = FACING.get(actor.get("facing", "down"))
        if ((x,y) in occupied or not (0 <= x < width and 0 <= y < height) or
                cells[y*width+x]["Collision"] != 0 or not facing or
                not re.fullmatch(r"[A-Z][A-Z0-9_]+", identity)):
            raise ForgeError("Invalid authored actor tile or identifier: " + identity)
        original = source.get(graphics)
        if original is None or original["Inanimate"] or (
                sha256(safe_relative(bundle, actor_texture(original))).lower() != original["OutputSha256"].lower()):
            raise ForgeError("The actor needs a verified original animation sheet: " + graphics)
        occupied.add((x,y))
        label = f'{spec["name"]}_EventScript_{identity}'

        def dialogue(key, lines):
            if not isinstance(lines, list) or not lines or not all(
                    isinstance(line, str) and line.strip() and len(line) <= 34 for line in lines):
                raise ForgeError("The actor needs printable dialogue: " + label + "/" + key)
            text_id = label + "_" + key
            dialogues.append(dict(provenance, id=text_id, rawText=r"\n".join(lines),
                                  displayText="\n".join(lines), controls=[r"\n"] if len(lines) > 1 else []))
            return text_id

        operations = [dict(code="lockAll"), dict(code="facePlayer", target="SELECTED")]
        if "trainer" in actor:
            operations += compile_trainer(actor["trainer"], trainers, dialogue, len(operations))
        else:
            operations.append(dict(code="message", argument=dialogue("speak", actor["text"])))
        operations += [dict(code="closeMessage"), dict(code="releaseAll"), dict(code="end")]
        records.append(dict(local_id="LOCALID_PROJECT_" + identity, graphics_id=graphics, x=x, y=y, elevation=3,
                            movement_type="MOVEMENT_TYPE_FACE_" + facing, movement_range_x=0, movement_range_y=0,
                            trainer_type="TRAINER_TYPE_NONE", trainer_sight_or_berry_tree_id="0", script=label, flag="0"))
        events.append(dict(id=label, program=dict(provenance, label=label, backend="control-flow",
                                                   unsupportedCommands=[], operations=operations), blockReason=None))
    return records, events, dialogues


def integrated_tiles(bundle, art_path, infos, name):
    manifest_path = art_path.with_name("manifest.json")
    map_path = art_path.with_name("map.json")
    manifest = read_json(safe_relative(bundle, manifest_path))
    actual = {path.name: sha256(safe_relative(bundle, path)).lower() for path in (art_path, map_path)}
    hashes = {entry["path"]: entry["sha256"].lower() for entry in manifest["files"]}
    if manifest["map"] != name or any(hashes.get(path) != digest for path, digest in actual.items()):
        raise ForgeError("The integrated atlas failed its manifest check: " + name)
    data = read_json(safe_relative(bundle, map_path))
    if (data["Name"] != name or data["ContractVersion"] != 1
            or "project_atlas_map" in data["Header"] or data["SourceGaps"]):
        raise ForgeError("The integrated atlas must be a complete original provider: " + name)
    original = {tile["Id"]: tile for tile in data["Metatiles"]}
    indices = {(entry["TileId"], entry["Palette"]) for entry in data["Atlas"]}
    projected = []
    for tile in infos:
        parent = original.get(tile.get("source"))
        if parent is None or parent["LayerType"] not in (0, 1, 2) or len(parent["Tiles"]) != 8:
            raise ForgeError("The slot has no valid integrated metatile: " + str(tile.get("source")))
        keys = {(ref["TileId"], ref["Palette"]) for ref in parent["Tiles"]}
        keys.add((0x14,3) if parent["LayerType"] == 0 else (0,0))
        if not keys <= indices:
            raise ForgeError("The shared atlas lacks one of the metatile's tiles: " + str(parent["Id"]))
        behavior = tile.get("behavior", 0)
        projected.append(dict(parent, Id=tile["index"], Behavior=behavior,
                              RawAttributes=(parent["RawAttributes"] & 0xff00) | behavior))
    return data, projected, data["Atlas"]


def compose_metatile(x, y, meta, atlas_index):
    layer = meta["LayerType"]
    unused = (3,1,2)[layer]
    layers = ((2,1),(3,2),(3,1))[layer]
    filler = dict(Raw=0x3014, TileId=0x14, Palette=3, FlipH=False, FlipV=False) if layer == 0 else (
        dict(Raw=0, TileId=0, Palette=0, FlipH=False, FlipV=False))
    parts = [(unused, filler)]*4 + [(layers[slot//4], tile) for slot,tile in enumerate(meta["Tiles"])]
    return [dict(X=x*2+q%2,Y=y*2+(q%4)//2,Background=bg,RawTile=ref["Raw"],
                 AtlasIndex=atlas_index[(ref["TileId"],ref["Palette"])],FlipH=ref["FlipH"],FlipV=ref["FlipV"])
            for q,(bg,ref) in enumerate(parts)]


def authored_tiles(bundle, art_path, infos, name):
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
        behavior = tile.get("behavior", 0)
        metatiles.append(dict(Id=index, Tileset="ProjectTerrain", RawAttributes=0x1000 | behavior, Behavior=behavior,
                              LayerType=1, Tiles=refs + [transparent] * 4))

    return atlas, metatiles, entries


def compile_map(bundle, name, expected_id):
    spec, spec_path, art_path = read_spec(bundle, name)
    if spec["schema"] != 1 or spec["name"] != name or spec["id"] != expected_id:
        raise ForgeError("Map registration does not match authored metadata: " + name)
    kind = spec.get("kind", "route")
    if kind not in ("route", "interior") or ("shop" in spec and kind != "interior"):
        raise ForgeError("Unknown authored map kind or invalid indoor service: " + name)
    tiles = spec["tiles"]
    infos = sorted(tiles.values(), key=lambda tile: tile["index"])
    if len(infos) > 128 or [tile["index"] for tile in infos] != list(range(len(infos))):
        raise ForgeError("The 8-pixel atlas needs unique, consecutive terrain indices: " + name)
    terrain = tiled_source(spec, spec_path)
    if terrain is not None:
        spec["rows"] = read_tiled_rows(bundle, terrain, tiles)
    rows = spec["rows"]
    if not rows or not rows[0] or any(len(row) != len(rows[0]) for row in rows):
        raise ForgeError("Terrain must be a rectangular matrix: " + name)
    border = spec["border"]
    border = [border]*4 if isinstance(border,str) else border
    if len(border) != 4 or any(symbol not in tiles for row in [*rows,border] for symbol in row):
        raise ForgeError("Unknown terrain symbol or border: " + name)
    width, height = len(rows[0]), len(rows)
    if any(tile["collision"] not in (0, 1) for tile in infos) or any(tiles[s]["collision"] != 1 for s in border):
        raise ForgeError("Terrain needs an explicit floor or wall; the outside border must block travel.")
    for tile in infos:
        behavior = tile.get("behavior", 0)
        if behavior not in (0, 0x65, 0x80) or (behavior == 0x65 and tile["collision"]) or (
                behavior == 0x80 and tile["collision"] != 1):
            raise ForgeError("Invalid authored threshold or counter terrain: " + name)
    source_paths = [spec_path, art_path]
    if terrain is not None:
        source_paths.append(terrain)
    shared = spec.get("reuse_atlas")
    if shared:
        source_paths.extend((art_path.with_name("map.json"), art_path.with_name("manifest.json")))
        source, metatiles, entries = integrated_tiles(bundle, art_path, infos, shared)
        atlas = None
    else:
        source = None
        atlas, metatiles, entries = authored_tiles(bundle, art_path, infos, name)
    atlas_index = {(entry["TileId"], entry["Palette"]): entry["Index"] for entry in entries}

    cells, draw = [], []
    for y, row in enumerate(rows):
        for x, symbol in enumerate(row):
            tile = tiles[symbol]
            index, collision = tile["index"], tile["collision"]
            elevation = 0 if collision else 3
            cells.append(dict(X=x, Y=y, Raw=index | collision << 10 | elevation << 12,
                              MetatileId=index, Collision=collision, Elevation=elevation))
            if source:
                draw.extend(compose_metatile(x, y, metatiles[index], atlas_index))
            else:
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

    warps, objects = [], []
    for warp in spec.get("warps", []):
        x, y, target = warp["x"], warp["y"], warp["warp"]
        if kind != "interior" or (x, y) in positions or not (0 <= x < width and y == height-1) or target < 0:
            raise ForgeError("Invalid authored interior threshold: " + name)
        positions.add((x, y))
        if tiles[rows[y][x]].get("behavior") != 0x65 or cells[(y-1)*width+x]["Collision"] != 0:
            raise ForgeError("An interior needs a down-arrow threshold with clear return space: " + name)
        warps.append(dict(x=x, y=y, elevation=3, dest_map=warp["map"], dest_warp_id=target))
    if kind == "interior" and not warps:
        raise ForgeError("An interior needs a return warp: " + name)
    if sum(tile.get("behavior", 0) == 0x65 for row in rows for tile in map(tiles.get, row)) != len(warps):
        raise ForgeError("Every exit threshold must have a warp: " + name)
    if "shop" in spec:
        provenance = dict(schemaVersion=1, sourcePath=spec_path.as_posix(), sourceLine=0, sourceSha256=map_hash)
        actor, script, texts = compile_shop(bundle, spec, cells, width, height, provenance)
        objects.append(actor)
        scripts.append(script)
        dialogues.extend(texts)

    if "actors" in spec:
        if "shop" in spec:
            occupied_clerk = (spec["shop"]["x"], spec["shop"]["y"])
            positions.add(occupied_clerk)
        provenance = dict(schemaVersion=1, sourcePath=spec_path.as_posix(), sourceLine=0, sourceSha256=map_hash)
        actors, actor_events, actor_text = compile_actors(bundle, spec, cells, width, height, positions, provenance)
        objects.extend(actors)
        scripts.extend(actor_events)
        dialogues.extend(actor_text)

    sources = [dict(Path=path.as_posix(), Sha256=sha256(safe_relative(bundle, path)),
                    Bytes=safe_relative(bundle, path).stat().st_size) for path in source_paths]
    header = dict(id=expected_id, name=name, display_name=spec["title"], layout="LAYOUT_" + expected_id[4:],
                  music=spec["music"], map_type="MAP_TYPE_INDOOR" if kind == "interior" else "MAP_TYPE_ROUTE",
                  battle_scene="MAP_BATTLE_SCENE_NORMAL", show_map_name=kind != "interior", allow_running=True,
                  allow_cycling=False, allow_escaping=False, connections=[], object_events=objects,
                  warp_events=warps, coord_events=[], bg_events=signs)
    if "region_map_section" in spec:
        header["region_map_section"] = spec["region_map_section"]
    if shared:
        header["project_atlas_map"] = shared
    data = dict(ContractVersion=1, Name=name, Width=width, Height=height, LayoutVersion="authored",
                PrimaryTileOffset=512, PrimaryMetatileCount=512, PrimaryPaletteCount=source["PrimaryPaletteCount"] if source else 1, Header=header,
                Layout=dict(id=header["layout"], width=width, height=height, layout_version="authored"),
                Border=[tiles[symbol]["index"] for symbol in border], Tilesets=source["Tilesets"] if source else [],
                Cells=cells, Metatiles=metatiles,
                DrawCells=draw, Atlas=entries, PaletteBgr555=source["PaletteBgr555"] if source else [],
                Animations=[], Sources=sources, SourceGaps=[],
                AnimationPolicy="Use integrated atlas provider" if source else "Static authored terrain",
                ColorPolicy=source["ColorPolicy"] if source else "Authored RGBA pixel artwork")
    if "shop" in spec:
        entrances = [(warp["x"], warp["y"]) for warp in warps]
        target = (spec["shop"]["x"], spec["shop"]["y"] + 2)
        if target not in reachable(data, entrances):
            raise ForgeError("The shop counter is unreachable from its entrance: " + name)
    return data, atlas, scripts, dialogues


def edge(map_data, direction):
    width, height = map_data["Width"], map_data["Height"]
    if direction in ("left", "right"):
        x = 0 if direction == "left" else width - 1
        return [map_data["Cells"][y * width + x] for y in range(height)]
    y = 0 if direction == "up" else height - 1
    return map_data["Cells"][y * width:y * width + width]


def reachable(map_data, starts, blocked=frozenset()):
    width, height = map_data["Width"], map_data["Height"]
    visited = set(starts)
    pending = deque(starts)
    while pending:
        x, y = pending.popleft()
        for px, py in ((x-1,y),(x+1,y),(x,y-1),(x,y+1)):
            if (px,py) in visited or (px,py) in blocked or not (0 <= px < width and 0 <= py < height):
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
        locations.extend((warp["x"], warp["y"]) for warp in maps[map_id]["Header"].get("warp_events", []))
        header = maps[map_id]["Header"]
        actors = header.get("object_events") or []
        blocked = {(actor["x"], actor["y"]) for actor in actors}
        walkable = reachable(maps[map_id], [locations[0]], blocked) if locations else set()
        if not locations or not set(locations) <= walkable or blocked.intersection(locations):
            raise ForgeError("The authored entrances have no path between them: " + map_id)
        for activity in [*actors, *(header.get("bg_events") or [])]:
            if activity.get("local_id") == "LOCALID_PROJECT_SHOP_CLERK":
                continue  # its counter approach was checked during compilation
            x, y = activity["x"], activity["y"]
            if not any(point in walkable for point in ((x-1,y), (x+1,y), (x,y-1), (x,y+1))):
                raise ForgeError(f"Unreachable actor or sign in {map_id}: ({x},{y})")
    return [dict(Map=mid, Direction=d, Cells=pts) for (mid,d),pts in ports.items()]


def validate_warps(maps, authored):
    result = []
    for origin in authored:
        exits = maps[origin]["Header"].get("warp_events", [])
        for index, warp in enumerate(exits):
            target = maps.get(warp["dest_map"])
            entries = (target["Header"].get("warp_events") or []) if target else []
            destination = warp["dest_warp_id"]
            if not 0 <= destination < len(entries):
                raise ForgeError("An authored interior has no destination entry: " + origin)
            entry = entries[destination]
            canonical_exit = int(entry["dest_warp_id"])
            if (entry["dest_map"] != origin or not 0 <= canonical_exit < len(exits) or
                    (exits[canonical_exit]["dest_map"], exits[canonical_exit]["dest_warp_id"]) !=
                    (warp["dest_map"], destination)):
                raise ForgeError("An authored interior must link to its exterior door: " + origin)
            x, y = entry["x"], entry["y"]
            width, height = target["Width"], target["Height"]
            if not (0 <= x < width and 0 <= y < height - 1):
                raise ForgeError("The exterior door has no arrival tile: " + origin)
            cell = target["Cells"][y*width+x]
            behavior = next(tile["Behavior"] for tile in target["Metatiles"] if tile["Id"] == cell["MetatileId"])
            landing = target["Cells"][(y+1)*width+x]
            if behavior not in (0x60, 0x69) or landing["Collision"] != 0:
                raise ForgeError("The exterior door has no walkable forced exit: " + origin)
            result.append(dict(Map=origin, Index=index, Destination=warp["dest_map"], DestinationWarp=destination))
    return result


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
        data, spec, art = read_spec(project, name)
        files.extend((spec, art))
        terrain = tiled_source(data, spec)
        if terrain is not None:
            files.append(terrain)
        if "reuse_atlas" in data:
            if data["reuse_atlas"] not in originals:
                raise ForgeError("Only registered base resources can provide an integrated atlas.")
            files.extend((art.with_name("map.json"), art.with_name("manifest.json")))
        if "shop" in data:
            files.append(SHOP_CATALOG)
        if "actors" in data:
            files.extend(ACTOR_CATALOGS)
            actors = actor_catalog(project)
            authored_trainers = trainers_for(project) if any("trainer" in actor for actor in data["actors"]) else {}
            for actor in data["actors"]:
                if (original := actors.get(actor["graphics"])) is None:
                    raise ForgeError("Unregistered original field actor: " + actor["graphics"])
                files.append(actor_texture(original))
                if "trainer" in actor:
                    files.append(TRAINERS)
                    binding = actor["trainer"]
                    for trainer in (binding, binding.get("rematch", binding)):
                        profile = authored_trainers.get(trainer["profile"])
                        if profile is None or not re.fullmatch(r"res://BattleAnimations003/[A-Za-z0-9_-]+\.png",
                                                              profile["FrontResource"]):
                            raise ForgeError("The trainer needs a registered battle portrait.")
                        files.append(GODOT / profile["FrontResource"].removeprefix("res://"))
        for warp in data.get("warps", []):
            target = warp["name"]
            if target not in originals:
                raise ForgeError("An authored interior requires a registered exterior: " + target)
            files.append(GODOT / "Imported" / target / "map.json")
    for link in manifest["Links"]:
        name = link["SourceName"]
        if name in authored:
            continue
        if name not in originals:
            raise ForgeError("Unknown existing map: " + name)
        files.append(GODOT / "Imported" / name / "map.json")
    return sorted({file.as_posix() for file in files})


def compile_registered_maps(bundle, manifest):
    authored, maps = {}, {}
    events, dialogues, errors = [], [], []
    seen = set()
    for entry in manifest["Maps"]:
        name, map_id = entry["Name"], entry["Id"]
        if map_id in seen:
            raise ForgeError("Map identifier is already registered: " + map_id)
        seen.add(map_id)
        try:
            data, atlas, scripts, text = compile_map(bundle, name, map_id)
        except (ForgeError, OSError, KeyError, TypeError, ValueError) as error:
            errors.append(f"{name}: {error}")
            continue
        maps[map_id] = data
        authored[map_id] = atlas
        events.extend(scripts)
        dialogues.extend(text)
    if errors:
        raise ForgeError("Authored map errors:\n" + "\n".join(errors))
    return maps, authored, events, dialogues


def validate_region(bundle, manifest, maps, authored):
    existing = [(link["SourceName"], link["Source"]) for link in manifest["Links"]]
    for entry in manifest["Maps"]:
        spec, _, _ = read_spec(bundle, entry["Name"])
        existing.extend((warp["name"], warp["map"]) for warp in spec.get("warps", []))
    for name, map_id in existing:
        if map_id in maps:
            if maps[map_id]["Name"] != name:
                raise ForgeError("Existing map does not match its declared identity: " + name)
            continue
        data = read_json(safe_relative(bundle, GODOT / "Imported" / name / "map.json"))
        if data["Header"]["id"] != map_id:
            raise ForgeError("Existing map does not match its declared identity: " + name)
        maps[map_id] = data
    if any(link["Destination"] not in maps for link in manifest["Links"]):
        raise ForgeError("An authored connection points to an unregistered destination.")
    for entry in manifest["Maps"]:
        original = entry.get("ReplacesInterior")
        if original is None:
            continue
        interior = entry["Id"]
        doors = {(warp["dest_map"], int(warp["dest_warp_id"]))
                 for warp in maps[interior]["Header"].get("warp_events", [])}
        if not doors or interior == original:
            raise ForgeError("Invalid extension interior: " + interior)
        for exterior, index in doors:
            entries = maps[exterior]["Header"]["warp_events"]
            if not 0 <= index < len(entries) or entries[index]["dest_map"] != original:
                raise ForgeError("Unexpected exterior door for " + interior)
            entries[index]["dest_map"] = interior
    return validate_connections(manifest, maps, authored), validate_warps(maps, authored)


def check(project):
    inputs = select_inputs(project, EXTENSIONS)
    missing = [path for path in inputs if not safe_relative(project, path).is_file()]
    if missing:
        raise ForgeError("Required project files missing:\n" + "\n".join(missing))
    manifest = read_json(safe_relative(project, EXTENSIONS))
    maps, authored, _, _ = compile_registered_maps(project, manifest)
    ports, warps = validate_region(project, manifest, maps, authored)
    names = {maps[map_id]["Name"] for map_id in authored}
    drafts = {path.parent.name for path in safe_relative(project, MAPS).glob("*/map.json")} - names
    return dict(Maps=sorted(names), Drafts=sorted(drafts), Connections=len(ports), Warps=len(warps))


def publish(project, label):
    if not re.fullmatch(r"[a-z][a-z0-9-]*", label):
        raise ForgeError("Provide a simple candidate label.")
    candidate = trusted_workspace() / label
    inputs = select_inputs(project, EXTENSIONS)
    plan = asset_plan(project, [], [], inputs)
    plan_path = candidate / "plan.json"
    publish_json(plan, plan_path)
    bundle = candidate / "source"
    bundle_assets(plan_path, project, bundle)
    if validate_manifest(bundle / "manifest.json"):
        raise ForgeError("Forge rejected the source bundle.")
    manifest = read_json(safe_relative(bundle, EXTENSIONS))
    maps, authored, events, dialogues = compile_registered_maps(bundle, manifest)
    ports, warps = validate_region(bundle, manifest, maps, authored)

    def emit(payload):
        for map_id, atlas in authored.items():
            data = maps[map_id]
            folder = payload / "Imported" / data["Name"]
            folder.mkdir(parents=True)
            write_json(data, folder / "map.json")
            authored_files = ["map.json"]
            if atlas is not None:
                with (folder / "atlas.png").open("xb") as out:
                    atlas.save(out, format="PNG")
                authored_files.append("atlas.png")
            files = [dict(path=f,sha256=sha256(folder/f).upper()) for f in authored_files]
            write_json(dict(schema=1, map=data["Name"], files=files), folder / "manifest.json")
        output_events = payload / "Events"
        output_events.mkdir()
        write_json(dict(schemaVersion=1, events=events, dialogues=dialogues,
                        macroSourceSha256=plan["plan_sha256"]), output_events / "project-world.json")
        write_json(dict(SourcePlan=plan["plan_sha256"], AuthoredMaps=sorted(authored), Ports=ports, Warps=warps),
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
    parser.add_argument("candidate", nargs="?")
    parser.add_argument("--check", action="store_true", help="validate the registered maps without writing files")
    args = parser.parse_args()
    if args.check == (args.candidate is not None):
        parser.error("provide a candidate label or --check")
    try:
        project = args.project.resolve(strict=True)
        print(json.dumps(check(project), ensure_ascii=False, indent=2) if args.check else publish(project, args.candidate))
    except (ForgeError, OSError) as error:
        parser.exit(1, f"{parser.prog}: {error}\n")
