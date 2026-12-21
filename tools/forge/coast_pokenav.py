"""Bind the verified Rustboro PokéNav tutorial to the private campaign."""
import json
import subprocess

from pokenav_contacts import bind_contacts
from prepare_local_maps import read, sha, write

MAP = "RustboroCity"
TUTORIAL = "RustboroCity_EventScript_ScientistAddMatchCall"
TRANSITION = "RustboroCity_OnTransition"


def bind_pokenav(source, imported, output, report, event_tool, manifest, project):
    base = manifest.parent.parent / "Events"
    events = output / "Events"
    history_path = events / "campaign.json"
    history = read(history_path)
    callbacks_path = imported / "events" / MAP / "callbacks.json"
    if sha(callbacks_path) != report["maps"][MAP]["callbacks"]["sha256"]:
        raise ValueError("Rustboro callback output changed")
    callbacks = read(callbacks_path)
    callback, = callbacks
    if sha(source / callback["SourcePath"]) != callback["SourceSha256"].lower():
        raise ValueError("Rustboro tutorial source changed")
    if not any(row["Variable"] == "VAR_RUSTBORO_CITY_STATE" and row["Value"] == 6
               and row["Label"] == TUTORIAL for row in callback["Conditions"]):
        raise ValueError("Rustboro's tutorial trigger differs from the reviewed callback")

    bundle = events / "rustboro-pokenav.json"
    subprocess.run(["dotnet", event_tool, source, bundle, "--timed-movement",
                    "--scene-services", "--source-objects", "--require-executable",
                    "--event=" + TUTORIAL, "--event=" + TRANSITION], check=True)
    document = read(bundle)
    shared = []
    for entry in history["bundles"]:
        path = events / entry["file"]
        if not path.is_file():
            path = base / entry["file"]
        if path.is_file():
            shared.extend(read(path)["dialogues"])
    known = {row["id"]: row["displayText"] for row in shared}
    for row in document["dialogues"]:
        if row["id"] in known and known[row["id"]] != row["displayText"]:
            raise ValueError("Conflicting Rustboro dialogue " + row["id"])
    document["dialogues"] = [row for row in document["dialogues"] if row["id"] not in known]
    bundle.write_bytes((json.dumps(document, indent=2, ensure_ascii=False) + "\n").encode())
    lifecycle = events / "rustboro-pokenav-lifecycle.json"
    lifecycle.write_bytes((json.dumps(callbacks, indent=2, ensure_ascii=False) + "\n").encode())
    history["bundles"].append(dict(file=bundle.name, sha256=sha(bundle)))
    history["scripts"].append(dict(file=lifecycle.name, sha256=sha(lifecycle)))
    bind_contacts(source, events, history, event_tool, project)
    write(history_path, history)
