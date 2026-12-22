"""Connect the authorized Mauville approach and bicycle shop to a campaign project."""

import argparse
from pathlib import Path
import re
import shutil

from prepare_local_maps import build_tools, check_paths, read, run, sha, write
from stage_coast import dialogue


CITY = "MAP_SLATEPORT_CITY"
ROUTE = "MAP_ROUTE110"
MAUVILLE = "MAP_MAUVILLE_CITY"
SHOP = "MAP_MAUVILLE_CITY_BIKE_SHOP"
QUEUE = "route110-aqua-cleared"
MAP_NAMES = {ROUTE: "Route110", MAUVILLE: "MauvilleCity", SHOP: "MauvilleCity_BikeShop"}


def load_header(source, name):
    return read(source / "data/maps" / name / "map.json")


def add_edge(field, edge):
    existing = [link for link in field["connections"] if link["direction"] == edge["direction"]]
    if existing:
        if existing != [edge]:
            raise ValueError("Connection already claimed: " + field["id"] + "/" + edge["direction"])
    else:
        field["connections"].append(edge)


def add_route_queue(route, header, script_path, source, events_tool, work):
    queue = [row for row in header["object_events"] if row["flag"] == "FLAG_HIDE_ROUTE_110_TEAM_AQUA"]
    if not queue or any(row["trainer_type"] != "TRAINER_TYPE_NONE" for row in queue):
        raise ValueError("Review changed Route110 queue")
    script = script_path.read_text(encoding="utf-8")
    labels = {}
    for row in queue:
        event = row["script"]
        if event == "0x0":
            continue
        match = re.search(r"(?m)^" + re.escape(event) + r"::\s+lock\s+faceplayer\s+msgbox (\w+), MSGBOX_DEFAULT", script)
        if match is None:
            raise ValueError("Review changed Aqua field dialogue: " + event)
        labels[event] = match[1]
    run("dotnet", events_tool, "dialogues", source, work, *sorted(set(labels.values())))
    texts = {line["id"]: line["displayText"] for line in read(work)}
    for index, row in enumerate(queue, 1):
        facing = row["movement_type"].removeprefix("MOVEMENT_TYPE_FACE_").lower()
        if facing not in {"up", "down", "left", "right"}:
            raise ValueError("Review changed Aqua field movement")
        actor = f"aqua-queue-{index}"
        event = row["script"] if row["script"] != "0x0" else "aqua-queue-silent"
        route["actors"].append(dict(id=actor, facing=facing, at=dict(x=row["x"], y=row["y"]),
                                    tile=None, event=event, campaignGraphics=row["graphics_id"],
                                    visibleWhen=dict(flag=QUEUE, value=False)))
        actions = [dict(action="end")]
        if event in labels:
            actions = [dict(action="facePlayer", actor=actor), *dialogue(texts[labels[event]]),
                       dict(action="restoreFacing", actor=actor)]
        route["events"].append(dict(id=event, actions=actions))


def restore_footpath_underpasses(route, header, source):
    # The two lower-path underpasses use elevation 15 to preserve the
    # protagonist's current height while passing beneath the raised road.
    layout, = [value for value in read(source / "data/layouts/layouts.json")["layouts"]
               if value["id"] == header["layout"]]
    data = (source / layout["blockdata_filepath"]).read_bytes()
    width, height = route["width"], route["height"]
    if len(data) != width * height * 2 or (layout["width"], layout["height"]) != (width, height):
        raise ValueError("Route110 underpass source dimensions changed")
    for left, top in ((16, 69), (11, 39)):
        for y in range(top, top + 3):
            for x in range(left, left + 3):
                index = y * width + x
                raw = int.from_bytes(data[index * 2 : index * 2 + 2], "little")
                tile = raw & 0x3FF
                if (raw >> 10 != 60 or tile not in {741, 742, 766} or route["elevations"][index] != 15 or
                        not any(layer["tiles"][index] == f"metatile-{tile:04d}-front" for layer in route["layers"])):
                    raise ValueError(f"Review changed Route110 underpass metatile at {x},{y}")
                route["terrain"][index] = "walk"


def attach_route(workspace, project, route_workspace, source, *, tools=None, available_music=None):
    imported = read(route_workspace / "project.json")
    originals = {field["id"]: field for field in imported["maps"]}
    fields = {field["id"]: field for field in project["maps"]}
    if set(MAP_NAMES).intersection(fields):
        raise ValueError("Review previously authored Route110 or Mauville maps before installing")
    if CITY not in fields:
        raise ValueError("Start from a campaign project with Slateport City")
    extensions = [originals[map_id] for map_id in MAP_NAMES]
    existing = {sheet["id"]: sheet for sheet in project["tilesets"]}
    required = {field["tileset"] for field in extensions}
    for sheet in imported["tilesets"]:
        if sheet["id"] not in required:
            continue
        path = Path(sheet["image"])
        if path.is_absolute() or ".." in path.parts:
            raise ValueError("Invalid tileset path: " + str(path))
        if sheet["id"] in existing:
            if existing[sheet["id"]] != sheet or sha(workspace / path) != sha(route_workspace / path):
                raise ValueError("Conflicting atlas: " + sheet["id"])
            continue
        target = workspace / path
        target.parent.mkdir(parents=True, exist_ok=True)
        if target.exists():
            if sha(target) != sha(route_workspace / path):
                raise ValueError("Conflicting atlas path: " + str(path))
        else:
            shutil.copyfile(route_workspace / path, target)
        project["tilesets"].append(sheet)

    supported = set(fields) | set(MAP_NAMES)
    for field in extensions:
        header = load_header(source, MAP_NAMES[field["id"]])
        if header["id"] != field["id"]:
            raise ValueError("Map source identity changed")
        field["campaignRegion"] = header["region_map_section"]
        field["allowCycling"] = header["allow_cycling"]
        if available_music is not None and field.get("campaignMusic") not in available_music:
            field.pop("campaignMusic", None)
        for warp in field["warps"]:
            if warp["map"] in supported:
                continue
            if (field["id"], warp["map"]) != (MAUVILLE, "MAP_MAUVILLE_CITY_GYM"):
                raise ValueError("Review unopened portal: " + field["id"] + "/" + warp["map"])
            at = warp["at"]
            field["terrain"][at["y"] * field["width"] + at["x"]] = "blocked"
        field["warps"] = [warp for warp in field["warps"] if warp["map"] in supported]

    route, mauville, shop = extensions
    route["campaignMapType"] = "route"
    mauville["campaignMapType"] = "city"
    route_header = load_header(source, MAP_NAMES[ROUTE])
    restore_footpath_underpasses(route, route_header, source)
    south, = [link for link in route_header["connections"] if link["map"] == CITY]
    if south["direction"] != "down":
        raise ValueError("Review the changed Route110 edge toward Slateport")
    add_edge(route, dict(**south, oneWay=False))
    add_edge(fields[CITY], dict(map=ROUTE, direction="up", offset=-south["offset"], oneWay=False))
    if not any(link["map"] == MAUVILLE for link in route["connections"]):
        raise ValueError("The map selection must include the original north edge toward Mauville")
    if not shop["events"] or not any(warp["map"] == SHOP for warp in mauville["warps"]):
        raise ValueError("Use the authored bicycle shop with its original city entrance")

    tools = tools or build_tools()
    work = workspace.parent / "route110-dialogues.json"
    add_route_queue(route, route_header,
                    source / "data/maps/Route110/scripts.inc", source, tools["events"], work)
    project["maps"].extend(extensions)


def stage(base, route_workspace, source, output, music_manifest):
    for path in (base, route_workspace, source):
        check_paths(path, output)
    output.mkdir(parents=True)
    (output / ".gitignore").write_text("*\n", encoding="ascii")
    workspace = output / "project"
    shutil.copytree(base, workspace)
    path = workspace / "project.json"
    project = read(path)
    tools = build_tools()
    music = None if music_manifest is None else {track["Id"] for track in read(music_manifest)["Tracks"]}
    attach_route(workspace, project, route_workspace, source, tools=tools, available_music=music)
    write(path, project)
    print(run("dotnet", tools["forge"], "world", "validate", "--project", path, "--json"))
    print(run("dotnet", tools["forge"], "content", "build", "--project", path,
              "--output", output / "package", "--json"))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for option in ("base", "route-workspace", "source", "output", "music-manifest"):
        parser.add_argument("--" + option, type=lambda value: Path(value).resolve(), required=option != "music-manifest")
    args = parser.parse_args()
    stage(args.base, args.route_workspace, args.source, args.output, args.music_manifest)
