"""Validate a local source selection and build private Forge authoring packages."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]
INVENTORY = ROOT / "docs/development/knuckle-resources.md"
TOOLS = {"map": "Emerald.MapImport.Cli", "events": "Emerald.EventImport.Cli", "forge": "Emerald.Forge.Cli"}
COMMON = """data/layouts/layouts.json src/data/tilesets/headers.h src/data/tilesets/graphics.h
src/data/tilesets/metatiles.h src/graphics.c src/tileset_anims.c include/fieldmap.h
include/global.fieldmap.h include/constants/metatile_behaviors.h src/field_camera.c src/fieldmap.c
data/scripts/std_msgbox.inc asm/macros/event.inc""".split()


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def write(path, value):
    path.write_text(json.dumps(value, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def inventory(path):
    maps, tiles = {}, {}
    for line in path.read_text(encoding="utf-8-sig").splitlines():
        if not line.startswith("| "):
            continue
        row = [cell.strip() for cell in line.strip("|").split("|")]
        if len(row) == 7 and "×" in row[1]:
            name, size, layout, pair = row[:4]
            if name in maps or not re.fullmatch(r"[A-Z]\w*", name, re.ASCII):
                raise ValueError(f"Invalid or duplicate map {name}")
            maps[name] = (tuple(map(int, size.split("×"))), layout, pair.split(" / "))
        if len(row) == 3 and re.fullmatch(r"(primary|secondary)/\w+", row[1]):
            tiles[row[0]] = row[1]
    if not maps or not tiles:
        raise ValueError("Missing map or tileset inventory")
    return maps, tiles


def required_inputs(maps, tiles):
    required = set(COMMON)
    for name, (_, layout, pair) in maps.items():
        required.update(f"data/maps/{name}/{f}" for f in ("map.json", "scripts.inc"))
        required.update(f"data/layouts/{layout}/{f}" for f in ("map.bin", "border.bin"))
        primary, secondary = pair
        for symbol, banks in ((primary, range(6)), (secondary, range(6, 13))):
            folder = "data/tilesets/" + tiles[symbol]
            required.update(f"{folder}/{f}" for f in ("tiles.png", "metatiles.bin", "metatile_attributes.bin"))
            required.update(f"{folder}/palettes/{i:02}.pal" for i in banks)
    return required


def validate(source, maps, tiles):
    required = required_inputs(maps, tiles)
    errors = []
    hashes = {}
    for rel in sorted(required):
        file = source / rel
        if not file.resolve().is_relative_to(source) or not file.is_file() or not file.stat().st_size:
            errors.append(rel)
        else:
            hashes[rel] = sha(file)
    if errors:
        raise ValueError("Missing, external or empty inputs:\n" + "\n".join(errors))
    layouts = read(source / COMMON[0])["layouts"]
    seen = set()
    for name, (size, folder, pair) in maps.items():
        header = read(source / f"data/maps/{name}/map.json")
        layout, = [v for v in layouts if v["id"] == header["layout"]]
        block = f"data/layouts/{folder}/map.bin"
        if (header["name"] != name or header["id"] in seen or
                (layout["width"], layout["height"]) != size or layout["blockdata_filepath"] != block or
                layout["border_filepath"] != f"data/layouts/{folder}/border.bin" or
                (source / block).stat().st_size != 2 * size[0] * size[1] or
                [layout[k + "_tileset"] for k in ("primary", "secondary")] != ["gTileset_" + t for t in pair]):
            raise ValueError(f"{name}: header, layout, dimensions or tilesets differ from inventory")
        seen.add(header["id"])
    return hashes


def run(*args):
    proc = subprocess.run(list(map(str, args)), cwd=ROOT, capture_output=True, encoding="utf-8", errors="replace")
    if proc.returncode:
        raise ValueError((proc.stderr or proc.stdout or f"Exit {proc.returncode}").strip())
    return proc.stdout


def build_tools():
    tools = {}
    for key, project in TOOLS.items():
        base = ROOT / "tools" / project
        run("dotnet", "build", base / (project + ".csproj"), "-c", "Release", "--nologo")
        binary = "forge" if key == "forge" else project
        tools[key] = base / "bin/Release/net8.0" / (binary + ".dll")
    return tools


def check_paths(source, output):
    if not source.is_dir():
        raise ValueError("Supply the root containing data, include, asm and src")
    if any(output.is_relative_to(p) or p.is_relative_to(output) for p in (ROOT, source)):
        raise ValueError("Use a new external output separate from source and checkout")
    if output.exists() or any((p / ".git").exists() for p in output.parents):
        raise ValueError("Output must be new and outside Git worktrees")


def prepare(source, output, maps, tiles, check_only, inventory_path=INVENTORY):
    check_paths(source, output)
    hashes = validate(source, maps, tiles)
    if check_only:
        print(f"Checked {len(hashes)} inputs for {len(maps)} maps")
        return 0
    tools = build_tools()
    output.mkdir(parents=True, exist_ok=False)
    (output / ".gitignore").write_text("*\n", encoding="ascii")
    catalog = output / "catalogue"
    (catalog / "Imported").mkdir(parents=True)
    report = {"inventory": sha(inventory_path), "inputs": hashes, "maps": {}, "errors": {},
              "scope": "Editable terrain, horizontal links, cut trees and field lighting. Event documents are separate. No campaign installation."}

    def stage(key, action):
        try:
            return action()
        except (ValueError, OSError, KeyError, TypeError) as error:
            report["errors"][key] = str(error)
            print(f"{key} failed. See report.json", file=sys.stderr)
            return None

    def import_layout(name):
        directory = catalog / "Imported" / name
        try:
            run("dotnet", tools["map"], source, name, directory, "--timed-source-animations")
        except ValueError as error:
            if not str(error).startswith("Map import failed: Missing animation frames: "):
                raise
            report["errors"][name + "/animations"] = str(error)
            report["maps"][name]["animationMode"] = "base-tiles-only"
            run("dotnet", tools["map"], source, name, directory, "--base-tiles-only")
        manifest = read(directory / "manifest.json")
        files = {f["path"]: f["sha256"].lower() for f in manifest["files"]}
        if (manifest["map"] != name or set(files) != {"map.json", "atlas.png"} or
                any(sha(directory / f) != digest for f, digest in files.items())):
            raise ValueError("Map output identity or checksum mismatch")
        data = read(directory / "map.json")
        if data["SourceGaps"] or data["Name"] != name:
            raise ValueError("Incomplete map")
        for entry in data["Sources"]:
            relative = entry["Path"]
            actual = entry["Sha256"].lower()
            if hashes.setdefault(relative, actual) != actual:
                raise ValueError(f"Source changed during import: {relative}")
        return files

    def compile_events(name, callbacks):
        directory = output / "events" / name
        directory.mkdir(parents=True, exist_ok=True)
        path = directory / ("callbacks.json" if callbacks else "events.json")
        args = (["map-callbacks", source, name, path] if callbacks else
                [source, path, name, "--timed-movement", "--trainer-battles", "--source-objects",
                 "--scene-services", "--require-executable"])
        if not callbacks:
            for key in ("oldale-employee008", "post-rival-lab-006-r2", "item-balls-002"):
                shared = ROOT / "src/Emerald.Godot/Events" / (key + ".json")
                if shared.is_file():
                    args.insert(-1, f"--shared-dialogue={shared}")
                    report.setdefault("sharedDialogue", {})[key] = sha(shared)
        try:
            summary = run("dotnet", tools["events"], *args)
        except ValueError:
            if not callbacks:
                partial = directory / "partial.json"
                args[1] = partial
                try:
                    diagnostic = run("dotnet", tools["events"], *args[:-1])
                    report["maps"][name]["partial"] = {"sha256": sha(partial), "validation": diagnostic.strip()}
                except ValueError as error:
                    report["errors"][name + "/partial"] = str(error)
            raise
        document = read(path)
        if not document:
            raise ValueError("Empty event document")
        if callbacks:
            for script in document:
                for relative, digest in script.get("SharedTableHashes", {}).items():
                    if sha(source / relative) != digest.lower() or hashes.setdefault(relative, digest.lower()) != digest.lower():
                        raise ValueError("Shared callback changed during import: " + relative)
        return {"sha256": sha(path), "validation": summary.strip()}

    valid = []
    for name in maps:
        print(name, flush=True)
        entry = report["maps"][name] = {}
        entry["layout"] = stage(name + "/layout", lambda: import_layout(name))
        if entry["layout"]:
            data = read(catalog / "Imported" / name / "map.json")
            invalid = [(warp["x"], warp["y"]) for warp in data["Header"].get("warp_events") or []
                       if not (0 <= warp["x"] < data["Width"] and 0 <= warp["y"] < data["Height"])]
            if invalid:
                report["errors"][name + "/forge"] = f"Warp coordinates outside layout: {invalid}"
            else:
                valid.append(name)
            for link in data["Header"].get("connections") or []:
                if link["direction"] in ("dive", "emerge"):
                    report["errors"][name + "/vertical-links"] = "Unsupported vertical connection to " + link["map"]
        for kind in ("callbacks", "events"):
            entry[kind] = stage(name + "/" + kind, lambda: compile_events(name, kind == "callbacks"))
        write(output / "report.json", report)

    write(catalog / "WorldMaps.json", valid)

    def package(names, key):
        directory = output / "projects" / key
        project = directory / "project.json"
        forge = ["dotnet", tools["forge"]]
        run(*forge, "project", "import-legacy", *names, "--legacy", catalog, "--output", directory, "--json")
        run(*forge, "world", "validate", "--project", project, "--json")
        dest = output / "packages" / key
        run(*forge, "content", "build", "--project", project, "--output", dest, "--json")
        manifest = dest / "forge-package.json"
        if len(read(project)["maps"]) != len(names) or not read(manifest):
            raise ValueError("Incomplete Forge package")
        return {"project": project.relative_to(output).as_posix(), "manifest": sha(manifest)}

    report["projects"] = {}
    if valid:
        (output / "projects").mkdir()
        (output / "packages").mkdir()
        joined = stage("forge/combined", lambda: package(valid, "combined"))
        if joined:
            report["projects"]["combined"] = joined
        elif len(valid) > 1:
            for name in valid:
                result = stage("forge/" + name, lambda: package([name], name))
                if result:
                    report["projects"][name] = result
    for rel, digest in hashes.items():
        if not (source / rel).is_file() or sha(source / rel) != digest:
            report["errors"]["source/" + rel] = "Changed during import"
    report["complete"] = not report["errors"] and bool(report["projects"])
    write(output / "report.json", report)
    print(output / "report.json")
    return 0 if report["complete"] else 1


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--map", action="append", dest="selection", help="Inventory name. Repeat to select multiple maps.")
    parser.add_argument("--inventory", type=Path, default=INVENTORY)
    parser.add_argument("--check", action="store_true", help="Validate source inputs only")
    args = parser.parse_args()
    maps, tiles = inventory(args.inventory)
    if args.selection:
        unknown = set(args.selection) - maps.keys()
        if unknown:
            raise ValueError("Outside inventory: " + ", ".join(sorted(unknown)))
        maps = {name: maps[name] for name in args.selection}
    return prepare(args.source.resolve(), args.output.resolve(), maps, tiles, args.check, args.inventory)


if __name__ == "__main__":
    try:
        sys.exit(main())
    except (OSError, ValueError, KeyError, TypeError) as error:
        sys.exit(str(error))
