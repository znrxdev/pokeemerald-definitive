"""Inventory the registered doors and map connections used by a campaign build."""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import re

from emerald_forge.core import ForgeError, read_json, safe_relative, trusted_workspace
from emerald_forge.publication import publish_json
from emerald_forge.source_assets import asset_plan

from project_maps import EXTENSIONS, GODOT


BASE_MAPS = GODOT / "WorldMaps.json"


def registered_files(base_names, manifest):
    if manifest["Schema"] != 1:
        raise ForgeError("Unsupported world registration.")
    names = [*base_names, *(entry["Name"] for entry in manifest["Maps"])]
    if len(set(names)) != len(names) or any(not re.fullmatch(r"[A-Z][A-Za-z0-9_]*", name) for name in names):
        raise ForgeError("The registered map folders must be unique.")
    return [GODOT / "Imported" / name / "map.json" for name in names]


def warp_status(source, warp, headers):
    destination = warp["dest_map"]
    entry = warp["dest_warp_id"]
    if destination == "MAP_DYNAMIC" and entry in ("WARP_ID_DYNAMIC", 0x7F, "127"):
        return "DYNAMIC"
    if destination not in headers:
        return "MISSING_MAP"
    returns = headers[destination].get("warp_events") or []
    try:
        index = int(entry)
    except (TypeError, ValueError):
        return "MISSING_ARRIVAL"
    if not 0 <= index < len(returns):
        return "MISSING_ARRIVAL"
    landing = returns[index]
    if landing["dest_map"] != source:
        return "REGISTERED_RETURN_DIFFERENT"
    return "REGISTERED_ROUND_TRIP"


def map_inventory(headers, links, origins):
    missing = set(origins) - headers.keys()
    if missing:
        raise ForgeError("Unregistered starting maps: " + ", ".join(sorted(missing)))
    connections = {mid: {edge["direction"]: edge for edge in (header.get("connections") or [])}
                   for mid, header in headers.items()}
    for link in links:
        source, direction, dest = link["Source"], link["Direction"], link["Destination"]
        if source not in headers or dest not in headers:
            raise ForgeError("The effective connection refers to an unregistered map.")
        if connections[source].get(direction, {}).get("map") != link["Replaces"]:
            raise ForgeError("The effective connection does not match its previous edge: " + source)
        connections[source][direction] = dict(map=dest, direction=direction, offset=link["Offset"])
    result = {}
    for source in origins:
        header = headers[source]
        result[source] = dict(
            Doors=[dict(Index=i, X=warp["x"], Y=warp["y"], Destination=warp["dest_map"],
                        DestinationWarp=warp["dest_warp_id"], State=warp_status(source, warp, headers))
                   for i, warp in enumerate(header.get("warp_events") or [])],
            Connections=[dict(Destination=edge["map"], Direction=direction, Offset=edge["offset"],
                              State="REGISTERED" if edge["map"] in headers else "MISSING_MAP")
                         for direction, edge in sorted(connections[source].items())])
    return result


def publish_inventory(project, label, origins):
    if not re.fullmatch(r"[a-z][a-z0-9-]*", label):
        raise ForgeError("Provide a simple candidate label.")
    folder = trusted_workspace() / label
    map_files = registered_files(read_json(safe_relative(project, BASE_MAPS)),
                                 read_json(safe_relative(project, EXTENSIONS)))
    files = [BASE_MAPS, EXTENSIONS, Path("tools/forge/project_maps.py"),
             Path("tools/forge/project_world_inventory.py"), *map_files]
    plan = asset_plan(project, [], [], [file.as_posix() for file in files])
    inputs = {row["path"]: row for row in plan["files"]}

    def planned_json(path):
        row = inputs[path.as_posix()]
        data = safe_relative(project, path).read_bytes()
        if len(data) != row["bytes"] or hashlib.sha256(data).hexdigest() != row["sha256"]:
            raise ForgeError("Input changed after building the plan: " + str(path))
        return json.loads(data)

    manifest = planned_json(EXTENSIONS)
    if map_files != registered_files(planned_json(BASE_MAPS), manifest):
        raise ForgeError("Map registration changed after selecting the inputs.")
    headers = {}
    for path in map_files:
        header = planned_json(path)["Header"]
        if header["id"] in headers:
            raise ForgeError("Duplicate map ID: " + header["id"])
        headers[header["id"]] = header
    links = manifest["Links"]
    report = dict(Schema=1, SourcePlan=plan["plan_sha256"], Scope="STATIC_REGISTRATION_ONLY",
                  MapCount=len(headers), Maps=map_inventory(headers, links, origins))
    receipt = folder / "inventory.json"
    publish_json(plan, folder / "plan.json")
    publish_json(report, receipt)
    return receipt


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("project", type=Path)
    parser.add_argument("candidate")
    parser.add_argument("map", nargs="+")
    args = parser.parse_args()
    print(publish_inventory(args.project.resolve(strict=True), args.candidate, args.map))
