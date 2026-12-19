"""Assemble reviewed source event groups for a private campaign build."""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
import subprocess

from prepare_local_maps import ROOT, build_tools, check_paths, read, sha


MAPS = ("RustboroCity", "Route116", "Route116_TunnelersRestHouse", "RusturfTunnel",
        "RustboroCity_DevonCorp_1F", "RustboroCity_DevonCorp_2F", "RustboroCity_DevonCorp_3F")


def write(path, value):
    data = (json.dumps(value, ensure_ascii=False, indent=2) + "\n").encode()
    path.write_bytes(data)
    return {"file": path.name, "sha256": hashlib.sha256(data).hexdigest()}


def encounter(actor, trigger, programs):
    """Translate the two reviewed interaction forms, retaining the source text ID."""
    for step in (False, True):
        label = trigger["script"] if step else actor["script"]
        ops = programs[label]["operations"]
        start = ["applyMovement", "applyMovement", "waitMovement"] if step else ["facePlayer"]
        codes = ["lockAll", *start, "message", "setVar", "releaseAll", "end"]
        if [op["code"] for op in ops] != codes or ops[-3]["argument"] != trigger["var"]:
            raise ValueError("Review changed interaction: " + label)
        story = {"flags": [], "variables": [trigger["var"]]}
        first = {"action": "facePlayer", "actor": actor["local_id"]}
        if step:
            story["step"] = {"at": point(trigger), "variable": trigger["var"],
                             "value": int(trigger["var_value"])}
            moves = []
            for op in ops[1:3]:
                direction = op["argument"].removeprefix("Common_Movement_WalkInPlaceFaster").lower()
                if direction not in ("right", "left", "up", "down"):
                    raise ValueError("Unexpected movement: " + op["argument"])
                moves.append({"actor": op["target"], "path": [], "finishFacing": direction,
                              "finishSpeed": "faster", "finishCount": 1})
            first = {"action": "parallelMovement", "movements": moves}
        yield {"id": label, "story": story, "actions": [
            first, {"action": "campaignMessage", "textId": ops[-4]["argument"]},
            {"action": "setVariable", "variable": trigger["var"], "value": ops[-3]["value"]}]}


def point(row):
    return {"x": row["x"], "y": row["y"]}


def build_route(source, imported, output, bundle, forge):
    workspace = output / "route-author"
    subprocess.run(["dotnet", forge, "project", "import-legacy", "Route116", "RusturfTunnel",
                    "Route116_TunnelersRestHouse", "--legacy", imported / "catalogue",
                    "--output", workspace, "--json"], check=True)
    path = workspace / "project.json"
    project = read(path)
    programs = {e["id"]: e["program"] for e in bundle["events"]}
    for field in project["maps"]:
        field["campaignBase"] = field["name"]
        field["inheritedActors"] = []
        doc = read(source / "data/maps" / field["name"] / "map.json")
        for index, actor in enumerate(doc["object_events"], 1):
            identity = actor.get("local_id", f"LOCALID_{index}")
            if actor["graphics_id"] == "OBJ_EVENT_GFX_CUTTABLE_TREE":
                tree = next(t for t in field["actors"] if t["at"] == point(actor))
                old = tree["id"]
                tree["id"] = identity
                bind_actor(field["events"], old, identity)
            elif identity == "LOCALID_ROUTE116_BRINEY":
                field["actors"].append({"id": identity, "at": point(actor), "facing": "right",
                    "tile": None, "event": actor["script"], "campaignGraphics": actor["graphics_id"],
                    "movement": {"kind": "lookAround"}})
                trigger = next(c for c in doc["coord_events"] if c["script"] == actor["script"] + "Trigger")
                field["events"].extend(encounter(actor, trigger, programs))
            else:
                field["inheritedActors"].append({"id": identity, "script": actor["script"],
                                                 "reason": "Preserve imported campaign behavior."})
    write(path, project)
    subprocess.run(["dotnet", forge, "content", "build", "--project", path,
                    "--output", output / "route-package", "--json"], check=True)


def bind_actor(value, old, identity):
    if isinstance(value, dict):
        if value.get("actor") == old:
            value["actor"] = identity
        for child in value.values():
            bind_actor(child, old, identity)
    elif isinstance(value, list):
        for child in value:
            bind_actor(child, old, identity)



def make_overlay(output, imported, report):
    """Emit a private overlay for a clean disposable host, never the installed game."""
    host = ROOT / "src/Emerald.Godot"
    overlay = output / "overlay"
    events = overlay / "Events"
    events.mkdir(parents=True)
    for name in ("campaign.json", "east-events.json", "east-lifecycle.json"):
        shutil.copyfile(output / name, events / name)
    world = read(host / "WorldMaps.json")
    for name in MAPS:
        if name in world:
            continue
        origin = imported / "catalogue/Imported" / name
        folder = overlay / "Imported" / name
        folder.mkdir(parents=True)
        for file in ("map.json", "atlas.png"):
            if sha(origin / file) != report["maps"][name]["layout"][file]:
                raise ValueError("Map changed since import: " + name)
            shutil.copyfile(origin / file, folder / file)
        shutil.copyfile(origin / "manifest.json", folder / "manifest.json")
        world.append(name)
    write(overlay / "WorldMaps.json", world)
    relative = "NativeCampaign/campaign-packages.json"
    campaign = read(host / relative)
    package = output / "route-package"
    manifest = package / "forge-package.json"
    project = read(manifest)["project"]
    identity = project["id"]
    if identity != "legacy-route116" or any(p["id"] == identity for p in campaign["packages"]):
        raise ValueError("Unexpected or duplicate route package")
    installed = overlay / "NativeCampaign" / identity
    shutil.copytree(package, installed)
    # Preserve the PNG bytes in the PCK exactly as CampaignBuild does.
    for image in (installed / "assets").glob("*.png"):
        image.rename(image.with_suffix(".png.bytes"))
    campaign["packages"].append({
        "id": identity, "manifest": identity + "/forge-package.json",
        "sha256": sha(manifest),
        "adaptMaps": [m["id"] for m in project["maps"]]})
    write(overlay / relative, campaign)


def stage(source, imported, output):
    check_paths(source, output)
    check_paths(imported, output)
    report = read(imported / "report.json")
    for path, digest in report["inputs"].items():
        if sha(source / path) != digest.lower():
            raise ValueError("Import input changed: " + path)
    base = ROOT / "src/Emerald.Godot/Events"
    tools = build_tools()
    campaign = read(base / "campaign.json")
    labels = set()
    texts = set()
    for ref in campaign["bundles"]:
        bundle = read(base / ref["file"])
        labels.update(row["id"] for row in bundle["events"])
        texts.update(row["id"] for row in bundle["dialogues"])
    ids = set()
    excluded = {}
    scripts = []
    pending = set()
    for name in MAPS:
        directory = imported / "events" / name
        path = directory / "events.json"
        key = "events" if path.exists() else "partial"
        path = directory / (key + ".json")
        if sha(path) != report["maps"][name][key]["sha256"]:
            raise ValueError("Event output changed: " + name)
        doc = read(path)
        failures = report["errors"].get(name + "/events", "")
        blocked = {line.partition(":")[0] for line in failures.splitlines()}
        for row in doc["events"]:
            label = row["id"]
            if not label.startswith(name + "_"):
                continue
            if row.get("blockReason") or label in blocked:
                excluded[label] = row.get("blockReason") or next(
                    line for line in failures.splitlines() if line.startswith(label + ":"))
            else:
                ids.add(label)
        if name in ("RustboroCity", "Route116"):
            # These tables still need the rival and abnormal weather services.
            continue
        callbacks = directory / "callbacks.json"
        if sha(callbacks) != report["maps"][name]["callbacks"]["sha256"]:
            raise ValueError("Callback output changed: " + name)
        for script in read(callbacks):
            if sha(source / script["SourcePath"]) != script["SourceSha256"].lower():
                raise ValueError("Source changed: " + name)
            scripts.append(script)
            ids.update(cb["Label"] for cb in script["Callbacks"])
            for condition in script["Conditions"]:
                label = condition["Label"]
                if label == "RusturfTunnel_EventScript_ClearTunnelScene":
                    pending.add(label)
                else:
                    ids.add(label)
    required = {
        "Route116_EventScript_Briney", "Route116_EventScript_BrineyTrigger",
        "RusturfTunnel_EventScript_Grunt", "RusturfTunnel_EventScript_Peeko",
        "RustboroCity_DevonCorp_3F_EventScript_MeetPresident",
        *(f"RustboroCity_EventScript_StolenGoodsTrigger{i}" for i in range(5)),
    }
    missing = required - ids - labels
    if missing:
        raise ValueError("Missing campaign entries: " + ", ".join(sorted(missing)))
    output.mkdir(parents=True)
    (output / ".gitignore").write_text("*\n", encoding="ascii")
    target = output / "east-events.json"
    subprocess.run(["dotnet", tools["events"], source, target, "--timed-movement", "--scene-services",
                    "--source-objects", "--trainer-battles", "--require-executable",
                    "--shared-dialogue=" + str(base / "oldale-employee008.json"),
                    *["--event=" + label for label in sorted(ids - labels)]], check=True)
    bundle = read(target)
    bundle["dialogues"] = [row for row in bundle["dialogues"] if row["id"] not in texts]
    campaign["bundles"].append(write(target, bundle))
    campaign["scripts"].append(dict(write(output / "east-lifecycle.json", scripts), pendingConditions=sorted(pending)))
    write(output / "campaign.json", campaign)
    build_route(source, imported, output, bundle, tools["forge"])
    make_overlay(output, imported, report)
    write(output / "review.json", {"events": sorted(ids - labels), "excluded": excluded,
          "pendingTables": ["RustboroCity", "Route116"], "pendingConditions": sorted(pending),
          "reportSha256": sha(imported / "report.json")})


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for option in ("source", "imported", "output"):
        parser.add_argument("--" + option, type=Path, required=True)
    args = parser.parse_args()
    stage(args.source.resolve(), args.imported.resolve(), args.output.resolve())
