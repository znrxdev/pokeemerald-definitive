"""Build an integration patch for a batch of local maps."""
from __future__ import annotations

import argparse
import os
from pathlib import Path
from shutil import copyfile
import subprocess
import tempfile

from emerald_forge.core import ForgeError, assert_safe_tree, read_json, safe_relative, sha256, trusted_workspace, validate_manifest
from emerald_forge.publication import publish_directory, write_complete

from project_maps import EXTENSIONS, GODOT, MAPS, OPPOSITE, actor_catalog, actor_texture, publish, write_json
from project_world_inventory import (
    BASE_MAPS, EVENTS, IMPORTED, MAP_NAME, audit_routes, check_map, effective_connections,
    map_routes, registered_files, static_reach,
)

PROJECT_EVENTS = EVENTS / "project-world.json"
PROJECT_CALLBACKS = EVENTS / "lifecycle-066.json"
SCRIPT_FIELDS = ("object_events", "coord_events", "bg_events")
MAP_IMPORTER = Path("tools/Emerald.MapImport.Cli/Emerald.MapImport.Cli.csproj")
DEBUG_ASSEMBLIES = GODOT / ".godot/mono/temp/bin/Debug"


def run(args, cwd, accepted=(0,), env=None):
    result = subprocess.run([str(arg) for arg in args], cwd=cwd, env=env, capture_output=True,
                            text=True, encoding="utf-8", errors="replace", timeout=180,
                            creationflags=subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0)
    if result.returncode not in accepted:
        raise ForgeError(f"{args[0]} failed ({result.returncode}):\n{result.stdout}{result.stderr}")
    return result.stdout


def copy(source, target):
    target.parent.mkdir(parents=True, exist_ok=True)
    copyfile(source, target)


def map_contract(data):
    data = dict(data)
    data.pop("AnimationPolicy", None)
    data["Animations"] = [dict(track, Program=track.get("Program")) for track in data["Animations"]]
    return data


def compile_source(project, source, names, base_names, scratch):
    assert_safe_tree(source)
    compiler = scratch / "importer"
    run(["dotnet", "build", safe_relative(project, MAP_IMPORTER), "--output", compiler], project)
    result, source_versions = {}, {}
    for name in names:
        # Validate the explicit header path before the importer reads the bundle.
        safe_relative(source, Path("data/maps") / name / "map.json")
        target = scratch / "native" / name
        options = []
        previous = None
        if name in base_names:
            previous = read_json(safe_relative(project, IMPORTED / name / "map.json"))
            tracks = previous["Animations"]
            timed = [track["Name"] for track in tracks if track.get("Program")]
            if timed and len(timed) == len(tracks):
                options.append("--timed-source-animations")
            else:
                options.extend(f"--timed-track={track}" for track in timed)
            used = {cell["MetatileId"] for cell in previous["Cells"]}
            extra = sorted({tile["Id"] for tile in previous["Metatiles"]} - used)
            if extra:
                options.append("--extra-metatiles=" + ",".join(map(str, extra)))
            if previous["SourceGaps"]:
                options.append("--allow-source-gaps")
        run(["dotnet", compiler / "Emerald.MapImport.Cli.dll", source, name, target, *options], project)
        current = read_json(target / "map.json")
        for record in current["Sources"]:
            filename = record["Path"]
            digest = record["Sha256"].lower()
            if source_versions.setdefault(filename, digest) != digest:
                raise ForgeError(f"Map source changed during the batch: {filename}")
        if previous is not None:
            if previous["Header"] != current["Header"]:
                raise ForgeError(f"{name}: reimport would change the registered map header.")
            previous_gaps = {(gap["TileId"], gap["Palette"]) for gap in previous["SourceGaps"]}
            if {(gap["TileId"], gap["Palette"]) for gap in current["SourceGaps"]} - previous_gaps:
                raise ForgeError(f"{name}: reimport would add unresolved atlas tiles.")
            if map_contract(previous) == map_contract(current) and sha256(target / "atlas.png") == sha256(
                    safe_relative(project, IMPORTED / name / "atlas.png")):
                # Keep exact published bytes and hashes for an equivalent reimport.
                for filename in ("map.json", "manifest.json"):
                    copy(safe_relative(project, IMPORTED / name / filename), target / filename)
        result[name] = target
    for filename, digest in source_versions.items():
        if sha256(safe_relative(source, filename)) != digest:
            raise ForgeError(f"Map source changed during the batch: {filename}")
    return result


def graph(project, base_names, extensions, replacements):
    maps, names = {}, {}
    expected_ids = {row["Name"]: row["Id"] for row in extensions["Maps"]}
    for relative in registered_files(base_names, extensions):
        name = relative.parent.name
        try:
            data = check_map(replacements.get(name, safe_relative(project, relative)), name, expected_ids.get(name))
        except (KeyError, TypeError, ValueError, AttributeError) as error:
            raise ForgeError(f"Invalid map contract for {name}: {error}") from error
        map_id = data["Header"]["id"]
        if map_id in maps:
            raise ForgeError(f"Duplicate registered map ID {map_id}: {names[map_id]} and {name}.")
        maps[map_id] = data
        names[map_id] = name
    headers = {map_id: data["Header"] for map_id, data in maps.items()}
    connections, problems = effective_connections(headers, extensions["Links"], names)
    routes = {map_id: map_routes(map_id, headers, connections) for map_id in maps}
    audit_routes(maps, routes, names)
    issues = set(problems)
    for map_id, route in routes.items():
        for door in route["Doors"]:
            if door["State"] not in ("DYNAMIC", "REGISTERED_ROUND_TRIP", "REGISTERED_RETURN_DIFFERENT"):
                issues.add(f"{map_id} warp {door['Index']} to {door['Destination']}: {door['State']}")
        for link in route["Connections"]:
            direction, target = link["Direction"], link["Destination"]
            if link["State"] != "REGISTERED":
                issues.add(f"{map_id} {direction} to {target}: {link['State']}")
                continue
            reverse = connections[target].get(OPPOSITE[direction])
            if not reverse or reverse["map"] != map_id or reverse["offset"] != -link["Offset"]:
                issues.add(f"{map_id} {direction} to {target}: NO_RECIPROCAL_CONNECTION")
    return maps, routes, issues


def validate_batch(project, base_names, extensions, data, before, additions, events, callbacks, authored=()):
    maps, routes, issues = graph(project, base_names + additions, extensions, data)
    problems = issues - before[2]
    new_names = set(additions) | set(authored)
    if new_names:
        known_events = {entry["id"]: entry for entry in events["events"]}
        actors = actor_catalog(project)
        registered = {record["Map"]: record for record in callbacks}
        reachable = static_reach(routes, set(maps), ["MAP_LITTLEROOT_TOWN"])
        for map_id, map_data in maps.items():
            if map_data["Name"] not in new_names:
                continue
            if map_id not in reachable:
                problems.add(f"{map_id}: no static path from MAP_LITTLEROOT_TOWN.")
            header = map_data["Header"]
            labels = {hook.get("script") for field in SCRIPT_FIELDS for hook in header.get(field) or []}
            callback = registered.get(map_id, {})
            labels.update(entry["Label"] for section in ("Callbacks", "Conditions")
                          for entry in callback.get(section, []))
            for label in labels - {None, "", "0", "0x0"}:
                event = known_events.get(label, {})
                if event.get("blockReason") or not event.get("program") or event["program"].get("unsupportedCommands"):
                    reason = event.get("blockReason") or "missing executable event"
                    problems.add(f"{map_id}/{label}: {reason}.")
            for obj in header.get("object_events") or []:
                graphics = obj.get("graphics_id")
                if graphics not in actors or not safe_relative(project, actor_texture(actors[graphics])).is_file():
                    problems.add(f"{map_id}/{graphics}: missing registered field sprite.")
    if problems:
        raise ForgeError("Batch changes would leave incomplete navigation or events:\n" + "\n".join(sorted(problems)))


def attach_source_events(project, scratch, source, names, output):
    events = read_json(safe_relative(project, PROJECT_EVENTS))
    callbacks = read_json(safe_relative(project, PROJECT_CALLBACKS))
    compiler = scratch / "event-importer"
    run(["dotnet", "build", project / "tools/Emerald.EventImport.Cli", "--output", compiler], project)
    command = ["dotnet", compiler / "Emerald.EventImport.Cli.dll"]
    labels = set()
    for name in names:
        path = scratch / f"{name}-callbacks.json"
        run([*command, "map-callbacks", source, name, path], project)
        for record in read_json(path):
            callbacks.append(record)
            labels.update(entry["Label"] for section in ("Callbacks", "Conditions") for entry in record[section])
        header = read_json(safe_relative(source, Path("data/maps") / name / "map.json"))
        labels.update(hook.get("script") for field in SCRIPT_FIELDS for hook in header.get(field) or [])
    labels.difference_update((None, "", "0", "0x0"))
    if labels:
        path = scratch / "events.json"
        run([*command, source, path, *names, "--timed-movement", "--trainer-battles", "--source-objects",
             "--scene-services", "--require-executable", *(f"--event={label}" for label in sorted(labels))], project)
        compiled = read_json(path)
        for key in ("events", "dialogues"):
            current = {row["id"]: row for row in events[key]}
            for row in compiled[key]:
                old = current.get(row["id"])
                if old is None:
                    events[key].append(row)
                elif old != row:
                    raise ForgeError(f"Imported event would override existing {key} {row['id']}.")
        write_json(events, output / PROJECT_EVENTS)
    write_json(callbacks, output / PROJECT_CALLBACKS)
    return events, callbacks


def update_authored_events(project, compilation):
    current = read_json(safe_relative(project, PROJECT_EVENTS))
    result = read_json(compilation)
    for key in ("events", "dialogues"):
        generated = {entry["id"] for entry in result[key]}
        for entry in current[key]:
            provenance = entry.get("program") if key == "events" else entry
            if (provenance or {}).get("sourcePath", "").startswith(MAPS.as_posix() + "/"):
                continue
            if entry["id"] in generated:
                raise ForgeError(f"Authored maps would replace imported {key} {entry['id']}.")
            result[key].append(entry)
    return result


def build_godot_resources(project, godot, folders, scratch):
    """Run the existing builder without importing or editing the active Godot project."""
    builder = scratch / "godot"
    for filename in ("project.godot", "BootHost.tscn", "Frontend/BootHost.cs", "TraversalHost.tscn",
                     "Traversal/TraversalHost.cs", "Diagnostics/PerformanceOverlay.cs", "Presentation/World/AmbientMapAnimation.cs"):
        copy(safe_relative(project, GODOT / filename), builder / filename)
    assemblies = safe_relative(project, DEBUG_ASSEMBLIES)
    if not (assemblies / "Emerald.Godot.dll").is_file():
        raise ForgeError("Build the host in Debug before preparing a map batch.")
    for path in assemblies.iterdir():
        if path.is_file():
            copy(safe_relative(project, DEBUG_ASSEMBLIES / path.name), builder / assemblies.relative_to(project / GODOT) / path.name)
    for name, folder in folders.items():
        for filename in ("map.json", "atlas.png"):
            source = folder / filename
            if source.is_file():
                copy(source, builder / "Imported" / name / filename)
        map_data = read_json(folder / "map.json")
        provider = map_data["Header"].get("project_atlas_map")
        if provider and provider not in folders:
            if not MAP_NAME.fullmatch(provider):
                raise ForgeError(f"Invalid atlas provider for {name}.")
            for filename in ("map.json", "atlas.png"):
                copy(safe_relative(project, IMPORTED / provider / filename), builder / "Imported" / provider / filename)

    env = os.environ.copy()
    for key in ("APPDATA", "LOCALAPPDATA", "TEMP", "TMP"):
        path = scratch / key
        path.mkdir(exist_ok=True)
        env[key] = str(path)
    command = [godot, "--headless", "--audio-driver", "Dummy", "--path", builder]
    run([*command, "--editor", "--import"], builder, env=env)
    for name, folder in folders.items():
        output = run([*command, "--quit-after", "180", "--", f"--build-map={name}"], builder, env=env)
        if f"MAP_RESOURCE_BUILT {name} " not in output:
            raise ForgeError(f"Godot did not build {name}:\n{output}")
        for filename in ("tileset.tres", f"{name}.tscn"):
            copy(builder / "Imported" / name / filename, folder / filename)


def make_patch(project, scratch, output):
    proposed = scratch / "ready"
    baseline = scratch / "base"
    proposed.mkdir()
    baseline.mkdir()
    for source in sorted(path for path in output.rglob("*") if path.is_file()):
        relative = source.relative_to(output)
        original = safe_relative(project, relative)
        copy(source, proposed / relative)
        if original.is_file():
            copy(original, baseline / relative)
    # Keep git's original diff bytes: CRLF map contracts and delta-encoded PNGs
    # must survive the round-trip. --no-prefix allows git apply to strip one folder.
    result = subprocess.run(["git", "-c", "core.autocrlf=false", "-c", "core.quotePath=false", "diff",
                             "--no-index", "--no-prefix", "--binary", "--", baseline.name, proposed.name],
                            cwd=scratch, capture_output=True,
                            creationflags=subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0, timeout=180)
    if result.returncode not in (0, 1):
        raise ForgeError(result.stderr.decode("utf-8", errors="replace"))
    return result.stdout


def prepare(project, label, godot, source=None, names=()):
    workspace = trusted_workspace()
    destination = safe_relative(workspace, label)
    base_names = read_json(safe_relative(project, BASE_MAPS))
    extensions = read_json(safe_relative(project, EXTENSIONS))
    authored_new = [entry for entry in extensions["Maps"] if
                    not safe_relative(project, IMPORTED / entry["Name"] / "map.json").is_file()]
    new_ids = {entry["Id"] for entry in authored_new}
    prior_extensions = dict(extensions, Maps=[entry for entry in extensions["Maps"] if entry["Id"] not in new_ids],
                            Links=[link for link in extensions["Links"]
                                   if not {link["Source"], link["Destination"]} & new_ids])
    before = graph(project, base_names, prior_extensions, {})
    compiled = None
    if source is None:
        compiled = publish(project, label + "-forge")
        if errors := validate_manifest(compiled / "manifest.json"):
            raise ForgeError(f"Invalid compiled Forge batch: {errors}")
        names = [entry["Name"] for entry in extensions["Maps"]]
    if not names or len({name.casefold() for name in names}) != len(names) or any(
            not MAP_NAME.fullmatch(name) for name in names):
        raise ForgeError("Pass a batch of unique map folder names.")
    if source is not None and set(names).intersection(entry["Name"] for entry in extensions["Maps"]):
        raise ForgeError("A source import cannot replace a map registered by WorldExtensions.json.")

    def emit(payload):
        with tempfile.TemporaryDirectory(prefix=".batch-", dir=workspace) as temp:
            scratch = Path(temp)
            inputs = (compile_source(project, source, names, base_names, scratch) if source else
                      {name: compiled / "Imported" / name for name in names})
            output = payload / "files"
            folders, replacements = {}, {}
            for name, origin in inputs.items():
                folder = folders[name] = output / IMPORTED / name
                for filename in ("map.json", "atlas.png", "manifest.json"):
                    path = origin / filename
                    if path.is_file():
                        copy(path, folder / filename)
                replacements[name] = folder / "map.json"
            additions = [name for name in names if name not in base_names] if source else []
            events, callbacks = {"events": []}, []
            if additions or compiled:
                (output / EVENTS).mkdir(parents=True, exist_ok=True)
            if additions:
                write_json(base_names + additions, output / BASE_MAPS)
                events, callbacks = attach_source_events(project, scratch, source, additions, output)
            if compiled:
                events = update_authored_events(project, compiled / "Events/project-world.json")
                write_json(events, output / PROJECT_EVENTS)
            validate_batch(project, base_names, extensions, replacements, before, additions, events, callbacks,
                           [entry["Name"] for entry in authored_new])
            build_godot_resources(project, godot, folders, scratch)
            patch = make_patch(project, scratch, output)
            if patch:
                staged = payload / "integrate.patch"
                write_complete(staged, patch)
                run(["git", "apply", "--check", staged], project)
            files = [dict(path=file.relative_to(payload).as_posix(), sha256=sha256(file), bytes=file.stat().st_size)
                     for file in sorted(payload.rglob("*")) if file.is_file()]
            write_json(dict(schema=2, files=files), payload / "manifest.json")
            if errors := validate_manifest(payload / "manifest.json"):
                raise ForgeError(f"Invalid prepared Godot batch: {errors}")

    publish_directory(destination, emit)
    return destination


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("project", type=Path)
    parser.add_argument("label")
    parser.add_argument("--godot", required=True, type=Path, help="Godot .NET console executable")
    parser.add_argument("--source", type=Path, help="explicit local source bundle; otherwise compile WorldExtensions")
    parser.add_argument("--map", action="append", default=[], help="map folder in the local source; repeat for a batch")
    args = parser.parse_args()
    if bool(args.source) != bool(args.map):
        parser.error("--source and --map must be used together")
    if not args.label or not args.label[0].islower() or not all(char.isascii() and (
            char.islower() or char.isdecimal() or char == "-") for char in args.label):
        parser.error("use a simple candidate label")
    try:
        print(prepare(args.project.resolve(strict=True), args.label, args.godot.resolve(strict=True),
                      args.source.resolve(strict=True) if args.source else None, sorted(args.map)))
    except (ForgeError, OSError, subprocess.TimeoutExpired) as error:
        parser.exit(1, f"{parser.prog}: {error}\n")
