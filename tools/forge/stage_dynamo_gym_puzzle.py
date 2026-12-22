"""Translate the owner's gym switch data into a private editable Forge project."""

import argparse
import re
import shutil
from pathlib import Path

from prepare_local_maps import build_tools, check_paths, read, run, write


MAP = "MauvilleCity_Gym"
ALT = "gym-barriers-alternate"
DISABLED = "gym-puzzle-disabled"
METATILE = r"METATILE_MauvilleGym_\w+"


def puzzle_data(source):
    scripts = (source / "data/maps" / MAP / "scripts.inc").read_text(encoding="utf-8")
    labels = (source / "include/constants/metatile_labels.h").read_text(encoding="utf-8")
    ids = {name: int(number, 16) for name, number in re.findall(rf"(?m)^#define ({METATILE})\s+(0x[\da-fA-F]+)", labels)}
    special = (source / "src/field_specials.c").read_text(encoding="utf-8")
    coordinates = special.split("sMauvilleGymSwitchCoords[] =", 1)[1].split("};", 1)[0]
    switches = [(int(x), int(y)) for x, y in re.findall(r"\{\s*(\d+) \+ MAP_OFFSET,\s*(\d+) \+ MAP_OFFSET\s*\}", coordinates)]
    function = special.split("void MauvilleGymDeactivatePuzzle(void)", 1)[1].split("\n}", 1)[0]
    deactivate = {}
    for match in re.finditer(rf"((?:case {METATILE}:\s*)+)MapGridSetMetatileIdAt\(x, y, ({METATILE})( \| MAPGRID_IMPASSABLE)?\);", function):
        for prior in re.findall(METATILE, match[1]):
            deactivate[ids[prior]] = (ids[match[2]], bool(match[3]))
    program = scripts.split(f"{MAP}_EventScript_SetAltBarriers::", 1)[1].split("\n\n", 1)[0]
    alternate = {}
    for line in program.strip().splitlines():
        if line.strip() == "end":
            continue
        match = re.fullmatch(rf"setmetatile (\d+), (\d+), ({METATILE}), (TRUE|FALSE)", line.strip())
        if not match:
            raise ValueError("Review unsupported barrier operation: " + line.strip())
        alternate[(int(match[1]), int(match[2]))] = (ids[match[3]], match[4] == "TRUE")
    if len(alternate) != 26 or len(deactivate) != 13 or len(switches) != 4:
        raise ValueError("Review changed gym puzzle structure")
    return ids, alternate, deactivate, switches


def attach_puzzle(project, imported, source):
    field, = [field for field in project["maps"] if field["id"] == "MAP_MAUVILLE_CITY_GYM"]
    sheet, = [sheet for sheet in project["tilesets"] if sheet["id"] == field["tileset"]]
    ids, alternate, deactivate, switches = puzzle_data(source)
    header = read(source / "data/maps" / MAP / "map.json")
    if {(row["x"], row["y"]) for row in header["coord_events"]} != set(switches):
        raise ValueError("Switches no longer match their source trigger coordinates")
    if field.get("cellVariants") or field.get("stepTriggers"):
        raise ValueError("Start from the freshly imported Forge map")
    entrance = header["warp_events"][0]
    entry_x, entry_y = entrance["x"], entrance["y"] - 1
    if field["terrain"][entry_y * field["width"] + entry_x] != "walk":
        raise ValueError("Review the gym entrance landing tile")
    field["spawn"] = dict(x=entry_x, y=entry_y)
    cells = {(cell["X"], cell["Y"]): cell for cell in imported["Cells"]}
    tiles = {tile["id"] for tile in sheet["tiles"]}
    variants = []

    def variant(at, condition, target):
        metatile, blocked = target
        tile = f"metatile-{metatile:04d}"
        if tile not in tiles:
            raise ValueError(f"Reimport the existing map with additional metatile {metatile}")
        art = [tile + "-base", tile + "-front"] if tile + "-front" in tiles else [tile, None]
        variants.append(dict(at=dict(x=at[0], y=at[1]), flag=condition, whenSet=True,
                             terrain="blocked" if blocked else "walk", tiles=art))

    if [layer["id"] for layer in field["layers"]] != ["ground", "canopy"]:
        raise ValueError("Review the layer order of the imported palette")
    for position, cell in cells.items():
        base = cell["MetatileId"]
        # A disabled puzzle takes precedence over either active barrier arrangement.
        disabled = deactivate.get(base)
        if disabled is not None:
            variant(position, DISABLED, disabled)
        if position in alternate:
            variant(position, ALT, alternate[position])
    pressed = ids["METATILE_MauvilleGym_PressedSwitch"]
    field["stepTriggers"] = []
    for index, position in enumerate(switches, 1):
        flag = f"gym-switch-{index}"
        variant(position, DISABLED, (pressed, False))
        variant(position, flag, (pressed, False))
        actions = [dict(action="setFlag", flag=f"gym-switch-{other}", value=other == index)
                   for other in range(1, len(switches) + 1)]
        actions.append(dict(action="ifFlag", flag=ALT, value=True,
                            then=[dict(action="setFlag", flag=ALT, value=False)],
                            otherwise=[dict(action="setFlag", flag=ALT)]))
        field["events"].append(dict(id=flag, actions=[dict(action="ifFlag", flag=DISABLED, value=False,
            then=[dict(action="ifFlag", flag=flag, value=False, then=actions)])]))
        field["stepTriggers"].append(dict(id=flag, at=dict(x=position[0], y=position[1]), event=flag,
                                          variable="gym-switch-trigger", value=0))
    field["cellVariants"] = variants


def stage(palette, source, imported, output):
    for path in (palette, source, imported.parent):
        check_paths(path, output)
    output.mkdir(parents=True)
    (output / ".gitignore").write_text("*\n", encoding="ascii")
    workspace = output / "project"
    shutil.copytree(palette, workspace)
    path = workspace / "project.json"
    project = read(path)
    attach_puzzle(project, read(imported), source)
    write(path, project)
    forge = build_tools()["forge"]
    print(run("dotnet", forge, "world", "validate", "--project", path, "--json"))
    print(run("dotnet", forge, "content", "build", "--project", path, "--output", output / "package", "--json"))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for option in ("palette", "source", "imported", "output"):
        parser.add_argument("--" + option, type=lambda value: Path(value).resolve(), required=True)
    args = parser.parse_args()
    stage(args.palette, args.source, args.imported, args.output)
