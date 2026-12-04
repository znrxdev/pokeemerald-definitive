"""Inspect imported maps, static navigation and published event programs."""
from __future__ import annotations

import argparse
from collections import Counter, defaultdict, deque
import hashlib
import json
from pathlib import Path
import re

from emerald_forge.core import ForgeError, read_json, safe_relative, trusted_workspace
from emerald_forge.publication import publish_json
from emerald_forge.source_assets import asset_plan

from project_maps import EXTENSIONS, GODOT, MAPS, OPPOSITE, edge


BASE_MAPS = GODOT / "WorldMaps.json"
IMPORTED = GODOT / "Imported"
EVENTS = GODOT / "Events"
MAP_NAME = re.compile(r"[A-Z][A-Za-z0-9_]*")


def registered_files(base_names, manifest):
    if manifest["Schema"] != 1:
        raise ForgeError("Unsupported world registration.")
    names = [*base_names, *(entry["Name"] for entry in manifest["Maps"])]
    if len(set(names)) != len(names) or any(not MAP_NAME.fullmatch(name) for name in names):
        raise ForgeError("The registered map folders must be unique.")
    return [IMPORTED / name / "map.json" for name in names]


def map_int(value):
    if type(value) is int or isinstance(value, str) and re.fullmatch(r"[+-]?[0-9]+", value.strip()):
        return int(value)
    raise ValueError("Expected an integer in the map header.")


def warp_index(value):
    return 0x7F if value == "WARP_ID_DYNAMIC" else map_int(value)


def warp_status(source, warp, headers):
    destination = warp["dest_map"]
    try:
        index = warp_index(warp["dest_warp_id"])
    except (TypeError, ValueError):
        index = -1
    if destination == "MAP_DYNAMIC" and index == 0x7F:
        return "DYNAMIC"
    if destination not in headers:
        return "MISSING_MAP"
    returns = headers[destination].get("warp_events") or []
    if not 0 <= index < len(returns):
        return "MISSING_ARRIVAL"
    landing = returns[index]
    if landing["dest_map"] != source:
        return "REGISTERED_RETURN_DIFFERENT"
    return "REGISTERED_ROUND_TRIP"


def effective_connections(headers, links, map_names=None):
    connections = {mid: {entry["direction"].lower(): entry for entry in (header.get("connections") or [])}
                   for mid, header in headers.items()}
    problems, overrides = [], {}
    link_counts = Counter((link["Source"], link["Direction"].lower()) for link in links)
    for link in links:
        source, direction, dest = link["Source"], link["Direction"].lower(), link["Destination"]
        key = (source, direction)
        if direction not in OPPOSITE or type(link["Offset"]) is not int or link_counts[key] > 1:
            problems.append(f"{source}/{direction}: invalid or repeated connection override.")
        elif source not in headers or dest not in headers or (map_names is not None and dest not in map_names):
            problems.append(f"{source}/{direction}: unregistered map in connection override to {dest}.")
        elif map_names is not None and (source == dest or map_names.get(source) != link["SourceName"]):
            problems.append(f"{source}/{direction}: connection override has a mismatched origin.")
        elif connections[source].get(direction, {}).get("map") != link["Replaces"]:
            problems.append(f"{source}/{direction}: connection override does not match its previous edge.")
        else:
            overrides[key] = dict(map=dest, direction=direction, offset=link["Offset"])
    for (source, direction), entry in overrides.items():
        reverse = overrides.get((entry["map"], OPPOSITE[direction]))
        if map_names is not None and (reverse is None or reverse["map"] != source or
                                      reverse["offset"] != -entry["offset"]):
            problems.append(f"{source}/{direction}: connection override has no reciprocal edge.")
        else:
            connections[source][direction] = entry
    return connections, problems


def map_routes(source, headers, connections):
    return dict(
        Doors=[dict(Index=i, X=warp["x"], Y=warp["y"], Destination=warp["dest_map"],
                    DestinationWarp=warp["dest_warp_id"], State=warp_status(source, warp, headers))
               for i, warp in enumerate(headers[source].get("warp_events") or [])],
        Connections=[dict(Destination=edge["map"], Direction=direction, Offset=edge["offset"],
                          State="REGISTERED" if edge["map"] in headers else "MISSING_MAP")
                     for direction, edge in sorted(connections[source].items())])


def map_inventory(headers, links, origins):
    missing = set(origins) - headers.keys()
    if missing:
        raise ForgeError("Unregistered starting maps: " + ", ".join(sorted(missing)))
    connections, problems = effective_connections(headers, links)
    if problems:
        raise ForgeError("\n".join(problems))
    return {source: map_routes(source, headers, connections) for source in origins}


def check_map(path, name, expected_id):
    """Read the neutral contract and put cells in the order used by Forge's edge helper."""
    data = read_json(path)
    if data["ContractVersion"] != 1 or data["Name"] != name:
        raise ForgeError("Unexpected imported map contract or folder name.")
    header = data["Header"]
    map_id = header["id"]
    if not isinstance(map_id, str) or not map_id or (expected_id is not None and map_id != expected_id):
        raise ForgeError("Imported map ID does not match the registration.")
    width, height = data["Width"], data["Height"]
    cells = data["Cells"]
    if type(width) is not int or type(height) is not int or width <= 0 or height <= 0 or len(cells) != width * height:
        raise ForgeError("Imported map has invalid dimensions.")
    for cell in cells:
        if (any(type(cell[key]) is not int for key in ("X", "Y", "Collision", "Elevation")) or
                not (0 <= cell["X"] < width and 0 <= cell["Y"] < height and
                     0 <= cell["Collision"] <= 3 and 0 <= cell["Elevation"] <= 15)):
            raise ForgeError("Imported map has invalid cell coordinates or terrain metadata.")
    data["Cells"] = sorted(cells, key=lambda cell: (cell["Y"], cell["X"]))
    if any(cell["Y"] * width + cell["X"] != i for i, cell in enumerate(data["Cells"])):
        raise ForgeError("Imported map has missing or duplicate cells.")
    directions = set()
    for connection in header.get("connections") or []:
        direction = connection["direction"].lower()
        if (direction not in OPPOSITE or direction in directions or type(connection["offset"]) is not int or
                not isinstance(connection["map"], str)):
            raise ForgeError("Invalid or repeated connection direction or offset.")
        directions.add(direction)
        connection["direction"] = direction
    for warp in header.get("warp_events") or []:
        warp["x"], warp["y"] = map_int(warp["x"]), map_int(warp["y"])
        if not isinstance(warp["dest_map"], str) or type(warp["dest_warp_id"]) not in (int, str):
            raise ForgeError("Imported map has an incomplete warp.")
    for field in ("bg_events", "coord_events", "object_events"):
        if any(not isinstance(hook, dict) for hook in (header.get(field) or [])):
            raise ForgeError(f"Imported map has invalid {field} records.")
    return data


def audit_routes(maps, routes, registered):
    def inside(map_data, x, y):
        return 0 <= x < map_data["Width"] and 0 <= y < map_data["Height"]

    for source, route in routes.items():
        for door in route["Doors"]:
            dest = door["Destination"]
            if not inside(maps[source], door["X"], door["Y"]):
                door["State"] = "INVALID_WARP_TILE"
            elif door["State"] in ("REGISTERED_ROUND_TRIP", "REGISTERED_RETURN_DIFFERENT"):
                arrival = routes[dest]["Doors"][warp_index(door["DestinationWarp"])]
                if dest not in registered:
                    door["State"] = "UNREGISTERED_MAP"
                elif not inside(maps[dest], arrival["X"], arrival["Y"]):
                    door["State"] = "INVALID_ARRIVAL_TILE"

        for connection in route["Connections"]:
            if connection["State"] != "REGISTERED":
                continue
            direction = connection["Direction"]
            dest = connection["Destination"]
            if dest not in registered:
                connection["State"] = "UNREGISTERED_MAP"
                continue
            other_side = edge(maps[dest], OPPOSITE[direction])
            offset = connection["Offset"]
            overlap = [(cell, other_side[i - offset]) for i, cell in enumerate(edge(maps[source], direction))
                       if 0 <= i - offset < len(other_side)]
            if not overlap:
                connection["State"] = "NO_SHARED_EDGE"
            elif not any(left["Collision"] == right["Collision"] == 0 and
                         (left["Elevation"] == 0 or right["Elevation"] in (0, 15) or
                          left["Elevation"] == right["Elevation"]) for left, right in overlap):
                connection["State"] = "NO_WALKABLE_OVERLAP"


def static_reach(routes, integrated, entries):
    missing = set(entries) - integrated
    if missing:
        raise ForgeError("Campaign entries need integrated maps: " + ", ".join(sorted(missing)))
    seen, pending = set(entries), deque(entries)
    while pending:
        route = routes[pending.popleft()]
        destinations = {row["Destination"] for row in route["Connections"] if row["State"] == "REGISTERED"}
        destinations.update(row["Destination"] for row in route["Doors"]
                            if row["State"] in ("REGISTERED_ROUND_TRIP", "REGISTERED_RETURN_DIFFERENT"))
        new_maps = (destinations & integrated) - seen
        seen.update(new_maps)
        pending.extend(sorted(new_maps))
    return seen


def event_backlog(project, headers):
    references = defaultdict(set)
    for map_id, header in headers.items():
        for field in ("bg_events", "coord_events", "object_events"):
            for hook in header.get(field) or []:
                label = hook.get("script")
                if isinstance(label, str) and label not in ("", "0"):
                    references[label].add(map_id)
    barriers, compiled = defaultdict(dict), set()
    bundles, problems = 0, []
    for path in sorted(safe_relative(project, EVENTS).glob("*.json")):
        try:
            data = read_json(safe_relative(project, path.relative_to(project)))
            if not isinstance(data, dict) or "events" not in data:
                continue
            if data.get("schemaVersion") != 1:
                raise ForgeError("Unsupported event bundle schema.")
            entries = []
            for event in data["events"]:
                event_id = event["id"]
                program = event.get("program")
                commands = (program or {}).get("unsupportedCommands") or []
                if not isinstance(event_id, str) or not isinstance(commands, list):
                    raise ForgeError("Invalid event ID or list of unsupported commands.")
                capabilities = {command.split(":", 1)[0] for command in commands}
                entries.append((event_id, program and not event.get("blockReason") and not commands, capabilities))
            for event_id, available, capabilities in entries:
                if available:
                    compiled.add(event_id)
                    continue
                for capability in capabilities or {"blocked-without-command"}:
                    barriers[capability].setdefault(event_id, set()).add(path.name)
            bundles += 1
        except (ForgeError, KeyError, TypeError, ValueError, AttributeError) as error:
            problems.append(f"{path.name}: {error}")
    capabilities = {
        capability: dict(
            Events=len(events),
            WithoutCompiledAlternative=len(events.keys() - compiled),
            Maps=sorted({map_id for event_id in events for map_id in references.get(event_id, ())}),
            Examples=[dict(Id=event_id, Bundles=sorted(events[event_id]), HasCompiledAlternative=event_id in compiled)
                      for event_id in sorted(events, key=lambda value: (value in compiled, value))[:3]])
        for capability, events in sorted(barriers.items())
    }
    return dict(Bundles=bundles, Capabilities=capabilities, Problems=problems,
                Scope="BUNDLE_DECLARATIONS_AND_MAP_HOOKS")


def check_inventory(project, entries):
    manifest = read_json(safe_relative(project, EXTENSIONS))
    registered = {path.parent.name for path in registered_files(read_json(safe_relative(project, BASE_MAPS)), manifest)}
    expected_ids = {entry["Name"]: entry["Id"] for entry in manifest["Maps"]}
    imported = {path.parent.name for path in safe_relative(project, IMPORTED).glob("*/map.json")}
    authored = {path.parent.name for path in safe_relative(project, MAPS).glob("*/map.json")}
    maps, rows = {}, {}
    for name in sorted(registered | imported | authored):
        row = rows[name] = dict(Registered=name in registered, Imported=name in imported, Authored=name in authored,
                                ReadyForDevelopment=False, Integrated=False, Problems=[])
        relative = IMPORTED / name / "map.json"
        if not row["Imported"]:
            if row["Registered"]:
                row["Problems"].append(f"Missing {relative.as_posix()}")
            continue
        try:
            data = check_map(safe_relative(project, relative), name, expected_ids.get(name))
        except (ForgeError, KeyError, TypeError, ValueError, AttributeError) as error:
            row["Problems"].append(str(error))
            continue
        maps[name] = data
        row.update(Id=data["Header"]["id"], SourceGaps=len(data.get("SourceGaps") or []))
    ids = Counter(data["Header"]["id"] for data in maps.values())
    metadata, integrated = {}, set()
    for name, data in maps.items():
        row = rows[name]
        map_id = data["Header"]["id"]
        provider = data["Header"].get("project_atlas_map", name)
        if ids[map_id] > 1:
            row["Problems"].append("Duplicate map ID.")
            continue
        metadata[map_id] = data
        if (not isinstance(provider, str) or not MAP_NAME.fullmatch(provider) or provider not in maps or
                "project_atlas_map" in maps[provider]["Header"]):
            row["Problems"].append("Invalid shared atlas provider.")
            continue
        atlas = IMPORTED / provider / "atlas.png"
        if not safe_relative(project, atlas).is_file():
            row["Problems"].append(f"Missing {atlas.as_posix()}")
            continue
        row["ReadyForDevelopment"] = True
        for filename in (f"{name}.tscn", "tileset.tres"):
            path = IMPORTED / name / filename
            if row["Registered"] and not safe_relative(project, path).is_file():
                row["Problems"].append(f"Missing {path.as_posix()}")
        row["Integrated"] = row["Registered"] and not row["Problems"]
        if row["Integrated"]:
            integrated.add(map_id)

    headers = {map_id: data["Header"] for map_id, data in metadata.items()}
    named_ids = {row["Id"]: name for name, row in rows.items() if row["Registered"] and "Id" in row}
    connections, override_problems = effective_connections(headers, manifest["Links"], named_ids)
    routes = {map_id: map_routes(map_id, headers, connections) for map_id in headers}
    audit_routes(metadata, routes, named_ids)
    reachable = static_reach(routes, integrated, entries)
    for row in rows.values():
        map_id = row.get("Id")
        row["StaticPathFromEntry"] = map_id in reachable if entries else None
        if map_id in routes:
            row.update(routes[map_id])
    states = ("Authored", "Imported", "ReadyForDevelopment", "Registered", "Integrated")
    summary = {state: sum(row[state] for row in rows.values()) for state in states}
    summary.update(StaticPaths=len(reachable) if entries else None, SourceGaps=sum(row.get("SourceGaps", 0) for row in rows.values()))
    return dict(
        Schema=1, Scope="STATIC_RESOURCES_AND_MAP_GRAPH", Entries=sorted(set(entries)),
        Summary=summary,
        DoorStates=dict(Counter(door["State"] for route in routes.values() for door in route["Doors"])),
        ConnectionStates=dict(Counter(link["State"] for route in routes.values() for link in route["Connections"])),
        ConnectionProblems=override_problems, Maps=rows, Events=event_backlog(project, headers))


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
    parser.add_argument("candidate", nargs="?")
    parser.add_argument("map", nargs="*")
    parser.add_argument("--check", action="store_true", help="audit all maps and IR without writing files")
    parser.add_argument("--entry", action="append", default=[], metavar="MAP_ID",
                        help="starting map for static navigation without story conditions; repeat for more entries")
    args = parser.parse_args()
    selection = args.candidate or args.map
    if (args.check and selection) or (not args.check and (not args.candidate or not args.map or args.entry)):
        parser.error("use --check with optional --entry, or provide a candidate label and map IDs")
    try:
        project = args.project.resolve(strict=True)
        if args.check:
            print(json.dumps(check_inventory(project, args.entry), ensure_ascii=True, indent=2, sort_keys=True))
        else:
            print(publish_inventory(project, args.candidate, args.map))
    except (ForgeError, OSError) as error:
        parser.exit(1, f"{parser.prog}: {error}\n")
