"""Attach verified Dewford interiors and their executable campaign event bundles."""
import json
import shutil
import subprocess

from prepare_local_maps import ROOT, read, sha, write

HALL = "DewfordTown_Hall"
DEWFORD_HOUSE = "DewfordTown_House1"
RUSTBORO_INTERIORS = {
    "RustboroCity_House2": ("Rustboro House", "rustboro-house2.json"),
    "RustboroCity_House3": ("Rustboro House", "rustboro-house3.json"),
    "RustboroCity_Flat2_1F": ("Rustboro Flats 1F", "rustboro-flats2-1f.json"),
    "RustboroCity_Flat2_2F": ("Rustboro Flats 2F", "rustboro-flats2-2f.json"),
    "RustboroCity_Flat2_3F": ("Rustboro Flats 3F", "rustboro-flats2-3f.json"),
    "RustboroCity_CuttersHouse": ("Cutter's House", "rustboro-cutter.json"),
}


def bind_interior(project, imported, output, report, source, event_tool, manifest, name):
    layout = imported / "catalogue/Imported" / name
    header = read(layout / "map.json")["Header"]
    interior = next(field for field in project["maps"] if field["id"] == header["id"])
    title, bundle_name = {HALL: ("Dewford Hall", "dewford-hall.json"),
                          DEWFORD_HOUSE: ("Dewford House", "dewford-house.json"), **RUSTBORO_INTERIORS}[name]
    interior.update(name=title, campaignBase=name)
    # Preserve original movement, source event dispatch and warp indexes in the adapted map.
    interior["inheritedActors"] = [
        dict(id=npc.get("local_id") or f"LOCALID_{index}", script=npc["script"],
             reason="Preserve the verified dialogue and movement of this campaign actor.")
        for index, npc in enumerate(header["object_events"], 1)
    ]

    source_script = f"data/maps/{name}/scripts.inc"
    if sha(source / source_script) != report["inputs"][source_script]:
        raise ValueError("The supplied script differs from the verified map revision: " + source_script)
    base = manifest.parent.parent
    events = output / "Events"
    events.mkdir(exist_ok=True)
    history_path = events / "campaign.json"
    if not history_path.is_file():
        shutil.copyfile(base / "Events/campaign.json", history_path)
    history = read(history_path)
    shared = []
    for entry in history["bundles"]:
        path = events / entry["file"]
        if not path.is_file():
            path = base / "Events" / entry["file"]
        if not path.is_file():
            path = ROOT / "src/Emerald.Godot/Events" / entry["file"]
        shared.append(path)

    bundle = events / bundle_name
    subprocess.run(["dotnet", event_tool, source, bundle, name, "--timed-movement",
                    "--scene-services", "--source-objects", "--require-executable",
                    *(f"--shared-dialogue={path}" for path in shared)], check=True)
    document = read(bundle)
    known = {entry["id"] for path in shared for entry in read(path)["dialogues"]}
    document["dialogues"] = [line for line in document["dialogues"] if line["id"] not in known]
    bundle.write_bytes((json.dumps(document, ensure_ascii=False, indent=2) + "\n").encode())
    history["bundles"].append(dict(file=bundle.name, sha256=sha(bundle)))
    write(history_path, history)

    mount_imported_map(imported, output, manifest, name)


def mount_imported_map(imported, output, manifest, name):
    layout = imported / "catalogue/Imported" / name
    base = manifest.parent.parent
    catalogue = output / "WorldMaps.json"
    world = read(catalogue if catalogue.is_file() else base / "WorldMaps.json")
    if name not in world:
        world.append(name)
    write(catalogue, world)
    destination = output / "Imported" / name
    destination.mkdir(parents=True)
    for filename in ("map.json", "atlas.png", "manifest.json"):
        shutil.copyfile(layout / filename, destination / filename)
