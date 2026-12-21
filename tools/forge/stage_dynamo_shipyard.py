"""Extend the private coastal Forge project with the verified Stern shipyard.

The source corpus and generated output stay local. The base project retains
its ID and all progress flags. The museum and subsequent delivery are separate
increments, requiring the corresponding source materials.
"""
import argparse
import hashlib
from pathlib import Path
import re
import shutil
import subprocess

from prepare_local_maps import build_tools, check_paths, read, sha, write
from stage_coast import dialogue, overlay
from coast_hall import mount_imported_map


CITY = "SlateportCity"
SHIPYARDS = ("SlateportCity_SternsShipyard_1F", "SlateportCity_SternsShipyard_2F")
DOCK = SHIPYARDS[0] + "_EventScript_Dock"
REJECTED = "FLAG_DOCK_REJECTED_DEVON_GOODS"
QUEUE = "FLAG_HIDE_SLATEPORT_CITY_TEAM_AQUA"
DELIVERED = "FLAG_DELIVERED_DEVON_GOODS"


def check_source(source, imported, report, name):
    for filename in ("map.json", "scripts.inc"):
        relative = f"data/maps/{name}/{filename}"
        if sha(source / relative) != report["inputs"][relative]:
            raise ValueError("Source differs from the verified import: " + relative)
    original = imported / "catalogue/Imported" / name
    for filename in ("map.json", "atlas.png"):
        if sha(original / filename) != report["maps"][name]["layout"][filename]:
            raise ValueError("Imported geometry changed: " + name)
    return original


def import_shipyard(source, imported, report, output, forge):
    catalogue = output / "catalogue"
    for name in (CITY, *SHIPYARDS):
        original = check_source(source, imported, report, name)
        destination = catalogue / "Imported" / name
        destination.mkdir(parents=True)
        for filename in ("map.json", "atlas.png"):
            shutil.copyfile(original / filename, destination / filename)
    city_path = catalogue / "Imported" / CITY / "map.json"
    city = read(city_path)
    warps = city["Header"]["warp_events"]
    invalid = [(i, w) for i, w in enumerate(warps)
               if not (0 <= w["x"] < city["Width"] and 0 <= w["y"] < city["Height"])]
    if [(i, w["x"], w["y"], w["dest_map"], str(w["dest_warp_id"])) for i, w in invalid] != [
            (9, 40, 7, "MAP_SLATEPORT_CITY_HARBOR", "2")]:
        raise ValueError("Review the changed invalid harbor reference")
    # Only the unresolved harbor entry is removed from this authoring copy.
    # All shipyard endpoints precede it, so their source indices are unchanged.
    del warps[9]
    write(city_path, city)
    write(catalogue / "WorldMaps.json", [CITY, *SHIPYARDS])
    folder = output / "shipyard-import"
    subprocess.run(["dotnet", forge, "project", "import-legacy", CITY, *SHIPYARDS,
                    "--legacy", catalogue, "--output", folder, "--json"], check=True)
    return folder, read(folder / "project.json")


def attach_dock(field, actor, say, script):
    prefix = SHIPYARDS[0] + "_Text_"
    required = [f"goto_if_set {flag}, {SHIPYARDS[0]}_EventScript_{label}" for flag, label in (
        ("FLAG_SYS_GAME_CLEAR", "FerryReady"), ("FLAG_BADGE07_GET", "BrineyJoined"),
        (DELIVERED, "NeedVeteran"), (REJECTED, "GoFindStern"))]
    required += ["setflag " + REJECTED, "setflag " + QUEUE]
    if any(line not in script for line in required):
        raise ValueError("The verified Dock progression branches have changed")

    def branch(flag, yes, no):
        return [dict(action="ifFlag", flag=flag, value=True, then=yes, otherwise=no)]

    first = [*say(prefix + "CantMakeHeadsOrTails"), *say(prefix + "MeetDockDeliverToStern"),
             dict(action="setFlag", flag=REJECTED, value=True), dict(action="setFlag", flag=QUEUE, value=True)]
    actions = branch(REJECTED, say(prefix + "CouldYouFindStern"), first)
    actions = branch(DELIVERED, say(prefix + "CouldUseAdviceFromVeteran"), actions)
    actions = branch("FLAG_BADGE07_GET", say(prefix + "BrineyJoinedUs"), actions)
    actions = branch("FLAG_SYS_GAME_CLEAR", say(prefix + "FerryIsReady"), actions)
    field["events"].append(dict(id=DOCK, story=dict(flags=[REJECTED, QUEUE, DELIVERED,
        "FLAG_BADGE07_GET", "FLAG_SYS_GAME_CLEAR"]), actions=[dict(action="facePlayer", actor=actor), *actions]))


def attach_actors(field, source, name, say):
    header = read(source / "data/maps" / name / "map.json")
    script = (source / "data/maps" / name / "scripts.inc").read_text(encoding="utf-8")
    field.update(name="Stern's Shipyard " + ("1F" if name == SHIPYARDS[0] else "2F"),
                 campaignRegion=header["region_map_section"], allowCycling=header["allow_cycling"])
    retained = field.get("campaignBase") is not None
    if retained:
        field["inheritedActors"] = []
    occupied = {(row["x"], row["y"]) for row in header["object_events"]}
    if (field["spawn"]["x"], field["spawn"]["y"]) in occupied:
        x, y = field["spawn"]["x"], field["spawn"]["y"]
        for px, py in ((x, y+1), (x-1, y), (x+1, y), (x, y-1)):
            if (px, py) not in occupied and field["terrain"][py * field["width"] + px] == "walk":
                field["spawn"] = dict(x=px, y=py)
                break
        else:
            raise ValueError("No free authoring spawn beside the original shipyard spawn")
    for index, original in enumerate(header["object_events"], 1):
        if original["flag"] != "0":
            # Briney moves into the shipyard in a later narrative interval.
            if original["flag"] != "FLAG_HIDE_SLATEPORT_CITY_STERNS_SHIPYARD_MR_BRINEY":
                raise ValueError("Unreviewed conditional shipyard actor")
            continue
        actor_id = original.get("local_id") or f"LOCALID_{index}"
        event_id = original["script"] if original["script"] != "0x0" else "shipyard-stationary"
        movement = original["movement_type"]
        facing = movement.removeprefix("MOVEMENT_TYPE_FACE_").lower()
        actor = dict(id=actor_id, at=dict(x=original["x"], y=original["y"]),
                     facing=facing if facing in {"up", "down", "left", "right"} else "down",
                     tile=None, event=event_id, campaignGraphics=original["graphics_id"])
        if movement == "MOVEMENT_TYPE_WANDER_LEFT_AND_RIGHT":
            actor["movement"] = dict(kind="wanderHorizontal", rangeX=original["movement_range_x"],
                                     rangeY=original["movement_range_y"])
        elif facing not in {"up", "down", "left", "right"}:
            raise ValueError("Unreviewed actor movement: " + movement)
        if retained:
            field["inheritedActors"].append(dict(id=actor_id, script=original["script"],
                                                 reason="Preserve the original engine placement and collision."))
            continue
        field["actors"].append(actor)
        if event_id == DOCK:
            attach_dock(field, actor_id, say, script)
        elif original["script"] == "0x0":
            field["events"].append(dict(id=event_id, actions=[dict(action="end")]))
        else:
            pattern = rf"(?m)^{re.escape(event_id)}::\s*msgbox\s+(\w+), MSGBOX_NPC\s*end\s*$"
            match = re.search(pattern, script)
            if not match:
                raise ValueError("Unreviewed ordinary NPC script: " + event_id)
            field["events"].append(dict(id=event_id, actions=[dict(action="facePlayer", actor=actor_id), *say(match[1])]))


def stage(base, source, imported, output):
    for path in (base, source, imported):
        check_paths(path, output)
    report = read(imported / "report.json")
    output.mkdir(parents=True)
    (output / ".gitignore").write_text("*\n", encoding="ascii")
    tools = build_tools()
    imported_folder, geometry = import_shipyard(source, imported, report, output, tools["forge"])
    workspace = output / "project"
    shutil.copytree(base / "project", workspace)
    path = workspace / "project.json"
    project = read(path)
    city_id = "MAP_SLATEPORT_CITY"
    city = next(m for m in project["maps"] if m["id"] == city_id)
    converted_city = next(m for m in geometry["maps"] if m["id"] == city_id)
    if city["tileset"] != converted_city["tileset"] or city["width"] != converted_city["width"] or city["height"] != converted_city["height"] or city["warps"]:
        raise ValueError("The existing coastal city geometry changed; review the shipyard portal")
    city["warps"] = converted_city["warps"]
    for warp in city["warps"]:
        pos = warp["at"]
        index = pos["y"] * city["width"] + pos["x"]
        city["terrain"][index] = converted_city["terrain"][index]

    for sheet in geometry["tilesets"]:
        if sheet["id"] not in {s["id"] for s in project["tilesets"]}:
            target = workspace / sheet["image"]
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(imported_folder / sheet["image"], target)
            project["tilesets"].append(sheet)
    labels = set()
    for name in SHIPYARDS:
        script = (source / "data/maps" / name / "scripts.inc").read_text(encoding="utf-8")
        labels.update(re.findall(r"\bmsgbox\s+(\w+),", script))
    dialogue_path = output / "shipyard-dialogues.json"
    subprocess.run(["dotnet", tools["events"], "dialogues", source, dialogue_path, *sorted(labels)], check=True)
    lines = read(dialogue_path)
    for line in lines:
        if sha(source / line["sourcePath"]) != line["sourceSha256"].lower():
            raise ValueError("Changed source dialogue: " + line["id"])
    texts = {line["id"]: line["displayText"] for line in lines}
    for name in SHIPYARDS:
        field = next(m for m in geometry["maps"] if m["id"] == read(source / "data/maps" / name / "map.json")["id"])
        if name == SHIPYARDS[1]:
            field["campaignBase"] = name
            mount_imported_map(imported, output, base / "NativeCampaign/campaign-packages.json", name)
            events = output / "Events"
            events.mkdir()
            bundle = events / "slateport-shipyard-2f.json"
            subprocess.run(["dotnet", tools["events"], source, bundle, name, "--timed-movement",
                            "--scene-services", "--source-objects", "--require-executable"], check=True)
            history = read(base / "Events/campaign.json")
            digest = hashlib.sha256(bundle.read_bytes().replace(b"\r\n", b"\n")).hexdigest()
            history["bundles"].append(dict(file=bundle.name, sha256=digest))
            write(events / "campaign.json", history)
        attach_actors(field, source, name, lambda label: dialogue(texts[label]))
        project["maps"].append(field)
    write(path, project)
    package = output / "package"
    subprocess.run(["dotnet", tools["forge"], "content", "build", "--project", path,
                    "--output", package, "--json"], check=True)
    overlay(package, base / "NativeCampaign/campaign-packages.json", output)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for option in ("base", "source", "imported", "output"):
        parser.add_argument("--" + option, type=Path, required=True)
    args = parser.parse_args()
    stage(args.base.resolve(), args.source.resolve(), args.imported.resolve(), args.output.resolve())
