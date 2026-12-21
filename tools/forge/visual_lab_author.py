"""Normalize the original Visual Lab reference sheets and author a Forge project.

The reference PNGs are the only source of the environment and character artwork.
The generated PNG atlas and JSON remain editable by the ordinary Forge tools.
"""
import argparse
from itertools import groupby
import json
import math
from pathlib import Path

from PIL import Image, ImageOps, ImageStat


CELL = 16
TILESET = "valley-original"
PROVENANCE = "Original Emerald Visual Lab artwork generated with ImageGen and normalized locally."
VILLAGE = "MAP_VISUAL_LAB_VILLAGE"
TRAIL = "MAP_VISUAL_LAB_TRAIL"
CHARACTERS = ("adventurer-male", "adventurer-female", "rival", "researcher", "mother", "rival-mother", "villager")


def point(x, y):
    return {"x": x, "y": y}


def grid_crop(image, columns, rows, column, row):
    return image.crop((round(image.width * column / columns), round(image.height * row / rows),
                       round(image.width * (column + 1) / columns), round(image.height * (row + 1) / rows)))


def opaque_crop(image):
    # ImageGen leaves low-alpha colored fringe pixels outside the asset.
    # Isolate the substantially opaque original drawing before resampling.
    alpha = image.getchannel("A").point(lambda a: 255 if a >= 192 else 0)
    box = alpha.getbbox()
    if box is None:
        raise ValueError("A reference cell has no visible pixels")
    result = image.copy()
    result.putalpha(alpha)
    return result.crop(box)


def pixel_art(image, size, colors=32):
    # BOX collects the original pixel clusters. Threshold the resampled alpha
    # to retain sharp silhouettes at the final resolution.
    scaled = image.resize(size, Image.Resampling.BOX)
    alpha = scaled.getchannel("A").point(lambda a: 255 if a >= 112 else 0)
    rgb = scaled.convert("RGB").quantize(colors=colors, method=Image.Quantize.MEDIANCUT,
                                         dither=Image.Dither.NONE).convert("RGBA")
    rgb.putalpha(alpha)
    return rgb


def sprite_in_canvas(image, width, height):
    image = opaque_crop(image)
    scale = min(width / image.width, height / image.height)
    size = (max(1, round(image.width * scale)), max(1, round(image.height * scale)))
    sprite = pixel_art(image, size)
    canvas = Image.new("RGBA", (width, height))
    canvas.alpha_composite(sprite, ((width - size[0]) // 2, height - size[1]))
    return canvas


class Atlas:
    def __init__(self):
        self.images = {}

    def add(self, name, image):
        if name in self.images or image.size != (CELL, CELL):
            raise ValueError(f"Invalid or duplicate atlas tile {name}")
        self.images[name] = image.convert("RGBA")
        return name

    def split(self, name, image):
        if image.width % CELL or image.height % CELL:
            raise ValueError(f"Unaligned prefab {name}")
        tiles = []
        for y in range(0, image.height, CELL):
            for x in range(0, image.width, CELL):
                tile = image.crop((x, y, x + CELL, y + CELL))
                tiles.append(self.add(f"{name}-{x // CELL}-{y // CELL}", tile)
                             if tile.getchannel("A").getbbox() else None)
        return tiles

    def save(self, path):
        columns = 32
        rows = math.ceil(len(self.images) / columns)
        output = Image.new("RGBA", (columns * CELL, rows * CELL))
        tiles = []
        for index, (identity, image) in enumerate(self.images.items()):
            x, y = index % columns * CELL, index // columns * CELL
            output.alpha_composite(image, (x, y))
            tiles.append({"id": identity, "x": x, "y": y})
        output.save(path)
        return tiles


def edge_tile(outside, inside, mask, shore=False):
    """Family of 256 neighbour masks used by Forge's edge brushes."""
    result = inside.copy()
    wave = (0, 0, 1, 1, 0, -1, -1, 0, 1, 0, -1, 0, 0, 1, 0, 0)
    for y in range(CELL):
        for x in range(CELL):
            depths = ((1, y, wave[x]), (2, CELL - 1 - x, wave[y]),
                      (4, CELL - 1 - y, wave[x]), (8, x, wave[y]))
            distance = min((depth - wobble for bit, depth, wobble in depths if mask & bit), default=30)
            corners = ((1, 8, 16, x, y), (1, 2, 32, 15 - x, y),
                       (4, 2, 64, 15 - x, 15 - y), (4, 8, 128, x, 15 - y))
            for a, b, diagonal, dx, dy in corners:
                if mask & a and mask & b and dx < 6 and dy < 6:
                    if (6 - dx) ** 2 + (6 - dy) ** 2 > 6 ** 2:
                        distance = min(distance, 1)
                if mask & diagonal and dx + dy <= 3:
                    distance = min(distance, dx + dy - 1)
            if distance < 3:
                result.putpixel((x, y), outside.getpixel((x, y)))
            elif distance == 3 or shore and distance == 4:
                p, q = outside.getpixel((x, y)), inside.getpixel((x, y))
                result.putpixel((x, y), tuple(round((p[i] + q[i]) / 2) for i in range(3)) + (255,))
    return result


def layer(identity, values, foreground=False):
    return {"id": identity, "foreground": foreground, "tiles": values}


def make_prefab(atlas, identity, label, image, kind):
    width, height = image.width // CELL, image.height // CELL
    tiles = atlas.split(identity, image)
    count = width * height
    background, foreground = [None] * count, [None] * count
    navigation = [None] * count
    for index, tile in enumerate(tiles):
        x, y = index % width, index // width
        if tile is None:
            continue
        if kind == "tree" and y < height - 1:
            foreground[index] = tile
        else:
            background[index] = tile
        if kind == "tree" and y == height - 1 and abs(x - (width - 1) / 2) <= 0.5:
            navigation[index] = "blocked"
        elif kind in ("building", "rock", "fence", "hedge", "sign"):
            navigation[index] = "blocked"
    shadows = [None] * count
    if kind in ("tree", "building", "rock"):
        # Project the original silhouette onto the floor, keeping the shadow
        # in the authored footprint. This is static art, not runtime lighting.
        height_px = max(4, image.height // 5)
        shape = image.getchannel("A").resize((image.width, height_px), Image.Resampling.BOX)
        shape = shape.point(lambda value: round(value * .27))
        silhouette = Image.new("RGBA", (image.width, height_px), (47, 67, 53, 0))
        silhouette.putalpha(shape)
        shadow = Image.new("RGBA", image.size)
        shadow.alpha_composite(silhouette, (2, image.height - height_px))
        shadows = atlas.split(f"{identity}-shadow", shadow)
    return {"id": identity, "name": label, "category": kind, "tileset": TILESET,
            "width": width, "height": height, "anchor": point(0, 0),
            "layers": [layer("shadows", shadows), layer("objects", background), layer("canopy", foreground, True)],
            "navigation": navigation, "elevations": None, "attachments": [], "provenance": PROVENANCE}


def build_environment(master, atlas):
    def asset(column, row):
        return grid_crop(master, 4, 4, column, row)

    def swatch(column, offset=0):
        image = opaque_crop(asset(column, 0))
        cropped = ImageOps.fit(image, (min(image.width, image.height),) * 2)
        margin = round(cropped.width * .25)
        center = cropped.crop((margin + offset, margin, cropped.width - margin + offset, cropped.height - margin))
        return pixel_art(center, (CELL, CELL), 16).convert("RGB").convert("RGBA")

    meadow, dirt, forest, water = (swatch(i) for i in range(4))
    # Keep the hand-generated grain but make adjacent repetitions unobtrusive.
    # The route silhouette, rather than a repeated texture motif, leads the eye.
    def quiet(image, amount):
        color = tuple(round(channel) for channel in ImageStat.Stat(image).mean)
        return Image.blend(image, Image.new("RGBA", image.size, color), amount)

    meadow = quiet(meadow, .42)
    dirt = quiet(dirt, .58)
    atlas.add("meadow", meadow)
    for i, offset in enumerate((-28, 28, 45), 1):
        atlas.add(f"meadow-{i}", quiet(swatch(0, offset), .42))
    atlas.add("forest-floor", forest)
    atlas.add("dirt-solid", dirt)
    atlas.add("water-solid", water)
    # The same texture samples give the entire path and shore family a
    # consistent color and grain. No independent generated corner tiles.
    brushes = []
    for name, label, inside, navigation in (("path", "Packed dirt path", dirt, "walk"),
                                            ("pond", "River and pond", water, "water")):
        rules = [{"mask": mask, "tile": atlas.add(f"{name}-{mask}", edge_tile(meadow, inside, mask, name == "pond"))}
                 for mask in range(256)]
        brushes.append({"id": name, "name": label, "category": "Terrain", "tileset": TILESET,
                        "kind": "edges", "navigation": navigation, "tiles": rules,
                        "connectionGroup": name, "provenance": PROVENANCE})

    specifications = [
        ("maple", "Broadleaf maple", 0, 1, 3, 4, "tree"),
        ("pine", "Mountain pine", 1, 1, 3, 4, "tree"),
        ("hedge", "Dense shrub", 2, 1, 2, 1, "hedge"),
        ("cottage-clay", "Terracotta cottage", 0, 2, 6, 5, "building"),
        ("research-station", "Research station", 1, 2, 8, 5, "building"),
        ("cottage-sage", "Sage cottage", 2, 2, 6, 5, "building"),
        ("boulders", "Limestone boulders", 3, 2, 2, 2, "rock"),
        ("fence", "Wooden fence", 0, 3, 2, 1, "fence"),
        ("sign", "Trail sign", 1, 3, 1, 1, "sign"),
        ("flowers", "Valley wildflowers", 2, 3, 1, 1, "decoration"),
        ("supplies", "Field supplies", 3, 3, 2, 1, "decoration"),
    ]
    prefabs = []
    for identity, label, column, row, width, height, kind in specifications:
        image = sprite_in_canvas(asset(column, row), width * CELL, height * CELL)
        prefabs.append(make_prefab(atlas, identity, label, image, kind))

    tall = sprite_in_canvas(asset(3, 1), CELL, CELL)
    atlas.add("tall-grass", tall)

    # A cliff face is a continuous crop of the original limestone boulder
    # art, reused at each cell rather than generated as unrelated tiles.
    stones = opaque_crop(asset(3, 2))
    for index, fraction in enumerate((.43, .53, .63)):
        # Sample a solid section of the large source boulder face. Reuse the
        # grass and stone colors to create a continuous ledge lip and shaded toe.
        w, h = stones.size
        center = round(w * fraction)
        crop = stones.crop((center - round(w * .15), round(h * .30), center + round(w * .15), round(h * .68)))
        face = pixel_art(crop, (CELL, CELL), 16).convert("RGB").convert("RGBA")
        cliff = meadow.copy()
        cliff.alpha_composite(face.crop((0, 3, CELL, 14)), (0, 3))
        for x in range(CELL):
            rock = face.getpixel((x, 13))
            cliff.putpixel((x, 13), tuple(int(c * .72) for c in rock[:3]) + (255,))
        atlas.add(f"cliff-face-{index}", cliff)
    return prefabs, brushes


def build_characters(master, directory):
    definitions = []
    alpha = master.getchannel("A").point(lambda a: 255 if a >= 192 else 0)
    # The generated sheet has separators, but the rows are not exactly equal.
    # Read the actual blank horizontal gutters to avoid cropping a neighbour.
    occupied = [alpha.crop((0, y, master.width, y + 1)).getbbox() is not None
                for y in range(master.height)]
    rows = []
    y = 0
    for visible, group in groupby(occupied):
        length = sum(1 for _ in group)
        if visible and length > 30:
            rows.append((y, y + length))
        y += length
    if len(rows) != len(CHARACTERS):
        raise ValueError("The character master must have seven separated rows")
    for row, identity in enumerate(CHARACTERS):
        output = Image.new("RGBA", (48, 128))
        strip = master.crop((0, rows[row][0], master.width, rows[row][1]))
        # Reference directions: south, north, west, east.
        for direction in range(4):
            crop = grid_crop(strip, 4, 1, direction, 0)
            rest = sprite_in_canvas(crop, 16, 26)
            base = Image.new("RGBA", (16, 32))
            base.alpha_composite(rest, (0, 6))
            for frame in range(3):
                image = base if frame == 0 else walking_pose(base, direction, frame)
                output.alpha_composite(image, (frame * 16, direction * 32))
        filename = f"characters/{identity}.png"
        output.save(directory / filename)
        definitions.append({"id": identity, "image": f"art/{filename}", "provenance": PROVENANCE})
    return definitions


def walking_pose(base, direction, frame):
    """Keep the identity and head pixels from the reference; articulate feet.

    A one-pixel rise and alternate lower-leg extensions produce a short
    portable-RPG walk cycle without redrawing the face or changing colors.
    """
    result = Image.new("RGBA", base.size)
    result.alpha_composite(base.crop((0, 0, 16, 26)), (0, -1))
    if direction < 2:
        for column in range(2):
            legs = base.crop((column * 8, 25, (column + 1) * 8, 32))
            rise = 0 if column == frame - 1 else -2
            result.alpha_composite(legs, (column * 8, 25 + rise))
    else:
        upper_legs = base.crop((0, 25, 16, 30))
        feet = base.crop((0, 30, 16, 32))
        shift = (1 if frame == 1 else -1) * (1 if direction == 3 else -1)
        result.alpha_composite(upper_legs, (0, 25))
        result.alpha_composite(feet, (shift, 30))
    return result


class Field:
    def __init__(self, identity, title, width, height, spawn):
        self.width, self.height = width, height
        self.count = width * height
        self.path, self.water = set(), set()
        self.map = {"id": identity, "name": title, "width": width, "height": height,
                    "tileset": TILESET, "spawn": point(*spawn), "terrain": ["walk"] * self.count,
                    "elevations": [3] * self.count, "layers": [layer("ground", [
                        f"meadow-{1 + (i * 13 + i // width) % 3}" if (i * 7 + i // width * 11) % 13 < 3
                        else "meadow" for i in range(self.count)]),
                    layer("shadows", [None] * self.count), layer("objects", [None] * self.count),
                    layer("canopy", [None] * self.count, True)],
                    "actors": [], "connections": [], "warps": [], "events": [], "interactPoints": [],
                    "authoring": {"prefabs": [], "terrain": [], "overrides": []}}

    def rectangle(self, x, y, width, height):
        return {(a, b) for b in range(y, y + height) for a in range(x, x + width)}

    def index(self, x, y):
        if not (0 <= x < self.width and 0 <= y < self.height):
            raise ValueError(f"Out of bounds: {x},{y}")
        return y * self.width + x

    def path_rect(self, *rect):
        self.path |= self.rectangle(*rect)

    def pond(self, *rect):
        self.water |= self.rectangle(*rect)

    def terrain(self, x, y, name, elevation=None):
        index = self.index(x, y)
        self.map["terrain"][index] = name
        if elevation is not None:
            self.map["elevations"][index] = elevation

    def ground(self, x, y, tile):
        self.map["layers"][0]["tiles"][self.index(x, y)] = tile

    def prefab(self, identity, kind, x, y):
        self.map["authoring"]["prefabs"].append({"id": identity, "prefab": kind, "at": point(x, y)})

    def person(self, identity, sprite, x, y, facing, speech, movement=None):
        event = f"talk-{identity}"
        actor = {"id": identity, "at": point(x, y), "facing": facing, "tile": None,
                 "sprite": sprite, "event": event}
        if movement:
            actor["movement"] = movement
        self.map["actors"].append(actor)
        self.map["events"].append({"id": event, "actions": [{"action": "facePlayer", "actor": identity},
                                                         {"action": "say", "text": speech}]})

    def sign(self, identity, x, y, text):
        # Use the ordinary static actor representation for the readable sign.
        # Actor occupancy provides collision and dispatch on the visible tile.
        event = f"read-{identity}"
        self.map["actors"].append({"id": identity, "at": point(x, y), "facing": "down",
                                   "tile": "sign-0-0", "event": event})
        self.map["events"].append({"id": event, "actions": [{"action": "say", "text": text}]})

    def grass(self, cells):
        for x, y in cells:
            index = self.index(x, y)
            self.terrain(x, y, "grass")
            self.map["layers"][2]["tiles"][index] = "tall-grass"

    def finish(self):
        if self.path & self.water:
            raise ValueError("Path and water brushes overlap")
        for name, cells in (("path", self.path), ("pond", self.water)):
            if cells:
                self.map["authoring"]["terrain"].append({"brush": name,
                    "cells": [point(x, y) for x, y in sorted(cells, key=lambda p: (p[1], p[0]))]})
        return self.map

    def connection_boundary(self, y):
        for x in range(self.width):
            if (x, y) not in self.path:
                self.map["layers"][2]["tiles"][self.index(x, y)] = f"hedge-{x % 2}-0"
                self.terrain(x, y, "blocked")


def village():
    field = Field(VILLAGE, "Alderbank Village", 34, 26, (9, 9))
    field.path_rect(11, 0, 3, 8)
    field.path_rect(11, 7, 4, 7)
    field.path_rect(12, 13, 3, 8)
    field.path_rect(6, 9, 6, 2)
    field.path_rect(5, 9, 3, 2)
    field.path_rect(6, 11, 5, 1)
    field.path_rect(14, 9, 10, 3)
    field.path_rect(21, 8, 3, 2)
    field.path_rect(24, 10, 1, 2)
    field.path_rect(6, 17, 7, 2)
    field.path_rect(7, 19, 5, 1)
    field.path_rect(14, 18, 12, 2)
    field.path_rect(15, 20, 9, 1)
    field.path_rect(24, 16, 3, 3)
    field.pond(2, 22, 7, 3)
    field.pond(3, 20, 5, 2)
    field.pond(3, 25, 4, 1)
    field.pond(8, 23, 2, 1)
    field.prefab("home", "cottage-clay", 3, 4)
    field.prefab("rival-home", "cottage-sage", 3, 12)
    field.prefab("laboratory", "research-station", 18, 3)
    field.prefab("east-cottage", "cottage-clay", 22, 11)
    for i, (kind, x, y) in enumerate([
        ("maple", 0, 0), ("pine", 4, 0), ("maple", 8, 0), ("pine", 15, 0),
        ("maple", 28, 0), ("pine", 31, 3), ("maple", 29, 8), ("pine", 31, 13),
        ("maple", 0, 6), ("pine", 0, 11), ("maple", 0, 16), ("maple", 30, 19),
        ("pine", 27, 22), ("maple", 19, 22), ("maple", 13, 22),
        ("hedge", 18, 10), ("hedge", 20, 10), ("hedge", 28, 16),
        ("fence", 3, 10), ("fence", 9, 16), ("fence", 27, 10),
        ("flowers", 10, 8), ("flowers", 16, 8), ("flowers", 9, 20),
        ("flowers", 17, 21), ("flowers", 26, 21), ("supplies", 26, 6),
        ("flowers", 4, 9), ("flowers", 10, 12), ("flowers", 16, 12),
        ("flowers", 26, 8), ("flowers", 27, 8), ("flowers", 25, 21),
        ("maple", 16, 14), ("hedge", 18, 19), ("boulders", 28, 18),
    ]):
        field.prefab(f"village-decoration-{i}", kind, x, y)
    field.sign("north-sign", 16, 5, "Alderbank Trail lies north. Please stay on the paths near the hillside.")
    field.person("researcher", "researcher", 22, 9, "down", "Welcome to Alderbank. I study the valley's plants and creatures.")
    field.person("mother", "mother", 6, 9, "down", "Take your time outside. The river is lovely this morning.")
    field.person("rival-mother", "rival-mother", 6, 18, "right", "The trail has a fine view of the valley, past the maple trees.")
    field.person("rival", "rival", 13, 5, "down", "Ready to explore? I'll meet you up by the ridge.")
    field.person("villager", "villager", 20, 18, "left", "The limestone by the river stays cool even in summer.",
                 {"kind": "walkSequenceDownRightUpLeft", "rangeX": 1, "rangeY": 1})
    field.map["connections"] = [{"direction": "up", "map": TRAIL, "offset": 0}]
    field.connection_boundary(0)
    return field.finish()


def trail():
    field = Field(TRAIL, "Alderbank Trail", 34, 28, (12, 26))
    field.path_rect(11, 22, 3, 6)
    field.path_rect(11, 19, 4, 4)
    field.path_rect(12, 17, 7, 3)
    field.path_rect(17, 15, 4, 4)
    field.path_rect(18, 11, 3, 5)
    field.path_rect(12, 10, 8, 3)
    field.path_rect(10, 8, 4, 4)
    field.path_rect(10, 5, 3, 4)
    field.path_rect(10, 4, 8, 3)
    field.pond(26, 17, 5, 8)
    field.pond(27, 16, 3, 1)
    field.pond(25, 19, 1, 4)
    field.pond(31, 20, 1, 3)
    field.pond(27, 25, 3, 1)
    for x, y in field.rectangle(3, 1, 7, 7):
        field.ground(x, y, "forest-floor")
        # The existing native ledge supports a directional jump at compatible
        # elevations. The upper wooded bank is inaccessible; the lower ridge
        # is traversable from the path with the ordinary field height.
        field.terrain(x, y, "blocked" if y <= 3 else "walk", 4 if y <= 3 else 3)
    for x in range(3, 10):
        field.ground(x, 8, f"cliff-face-{(x - 3) % 3}")
        field.terrain(x, 8, "ledgeDown" if 5 <= x <= 7 else "blocked", 3)
    field.grass(field.rectangle(4, 13, 6, 6) | field.rectangle(22, 9, 6, 5) |
                field.rectangle(16, 22, 6, 4))
    for i, (kind, x, y) in enumerate([
        ("pine", 0, 0), ("maple", 0, 4), ("pine", 0, 8), ("maple", 0, 12),
        ("pine", 0, 16), ("maple", 0, 20), ("pine", 0, 24),
        ("maple", 3, 0), ("pine", 6, 0), ("maple", 18, 0), ("pine", 21, 0),
        ("maple", 24, 0), ("pine", 27, 0), ("maple", 30, 0),
        ("pine", 31, 4), ("maple", 31, 8), ("pine", 31, 12),
        ("maple", 4, 9), ("pine", 7, 9), ("maple", 22, 4), ("pine", 27, 5),
        ("maple", 24, 12), ("pine", 3, 21), ("maple", 6, 24),
        ("boulders", 15, 2), ("boulders", 13, 13), ("boulders", 22, 15),
        ("hedge", 21, 26), ("hedge", 28, 26), ("flowers", 10, 15),
        ("flowers", 15, 19), ("flowers", 20, 7), ("flowers", 23, 22),
    ]):
        field.prefab(f"trail-decoration-{i}", kind, x, y)
    field.sign("ridge-sign", 14, 6, "Limestone ridge. The western bank has a low ledge.")
    field.person("trail-walker", "villager", 19, 14, "down", "Look for the meadow past the rocks. Alderbank is just south.")
    field.map["connections"] = [{"direction": "down", "map": VILLAGE, "offset": 0}]
    field.connection_boundary(27)
    return field.finish()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project", type=Path, required=True, help="Directory containing the original reference sheets")
    args = parser.parse_args()
    root = args.project.resolve()
    source = root / "references"
    art = root / "art"
    (art / "characters").mkdir(parents=True, exist_ok=True)
    atlas = Atlas()
    prefabs, brushes = build_environment(Image.open(source / "environment-master.png").convert("RGBA"), atlas)
    characters = build_characters(Image.open(source / "characters-master.png").convert("RGBA"), art)
    tiles = atlas.save(art / "valley.png")
    project = {"schemaVersion": 1, "id": "emerald-visual-lab", "name": "Emerald Visual Lab",
               "tilesets": [{"id": TILESET, "image": "art/valley.png", "provenance": PROVENANCE, "tiles": tiles}],
               "characterSprites": characters,
               "playerSprites": {"male": CHARACTERS[0], "female": CHARACTERS[1]},
               "maps": [village(), trail()],
               "authoring": {"schemaVersion": 1, "prefabs": prefabs, "terrainBrushes": brushes}}
    (root / "project.json").write_text(json.dumps(project, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
