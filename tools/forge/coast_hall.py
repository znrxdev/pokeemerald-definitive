"""Attach the verified Dewford Hall map and its imported campaign event bundle."""
import json
import shutil
import subprocess

from prepare_local_maps import ROOT, read, sha, write

HALL = "DewfordTown_Hall"


def bind_hall(project, imported, output, report, source, event_tool, manifest):
    layout = imported / "catalogue/Imported" / HALL
    header = read(layout / "map.json")["Header"]
    hall = next(field for field in project["maps"] if field["id"] == header["id"])
    hall.update(name="Dewford Hall", campaignBase=HALL)
    # Preserve original movement, source event dispatch and warp indexes in the adapted map.
    hall["inheritedActors"] = [
        dict(id=npc.get("local_id") or f"LOCALID_{index}", script=npc["script"],
             reason="Preserve the verified dialogue and movement of this campaign actor.")
        for index, npc in enumerate(header["object_events"], 1)
    ]

    source_script = f"data/maps/{HALL}/scripts.inc"
    if sha(source / source_script) != report["inputs"][source_script]:
        raise ValueError("The supplied Hall script differs from the verified map revision")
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

    bundle = events / "dewford-hall.json"
    subprocess.run(["dotnet", event_tool, source, bundle, HALL, "--timed-movement",
                    "--scene-services", "--source-objects", "--require-executable",
                    *(f"--shared-dialogue={path}" for path in shared)], check=True)
    document = read(bundle)
    known = {entry["id"] for path in shared for entry in read(path)["dialogues"]}
    document["dialogues"] = [line for line in document["dialogues"] if line["id"] not in known]
    bundle.write_bytes((json.dumps(document, ensure_ascii=False, indent=2) + "\n").encode())
    history["bundles"].append(dict(file=bundle.name, sha256=sha(bundle)))
    write(history_path, history)

    world = read(base / "WorldMaps.json")
    if HALL not in world:
        world.append(HALL)
    write(output / "WorldMaps.json", world)
    destination = output / "Imported" / HALL
    destination.mkdir(parents=True)
    for filename in ("map.json", "atlas.png", "manifest.json"):
        shutil.copyfile(layout / filename, destination / filename)
