"""Prepara una copia aislada del recorrido de entrada a una casa."""

import argparse
import json
from pathlib import Path
import shutil
import subprocess
import tempfile
from uuid import uuid4

ROOT = Path(__file__).resolve().parents[1]
TOWN = "MAP_OLDALE_TOWN"
EVENTS = ROOT / "content/authored/events"
COURIER_TRIGGER = {"id": "courier", "at": {"x": 5, "y": 11}, "event": "courier-practice",
                   "variable": "courier-disabled", "value": 0}


def build(forge, output):
    shutil.copytree(ROOT / "content/authored/maps/OldaleCampaign", output)
    project = output / "project.json"
    data = json.loads(project.read_bytes())
    data["id"] = "forge-oldale-house-visit"
    data["name"] = "An Oldale Visit"
    project.write_text(json.dumps(data, indent=2), encoding="utf-8")

    edit(forge, project, "map", "put-event", TOWN, EVENTS / "oldale-house-visit.json")
    with tempfile.TemporaryDirectory() as temporary:
        changes = Path(temporary) / "changes.json"
        changes.write_text(json.dumps({
            "spawn": {"x": 5, "y": 10},
            "stepTriggers": [{"id": "house-visit", "at": {"x": 5, "y": 9},
                              "event": "visit-house", "variable": "house-visit", "value": 0}]
        }), encoding="utf-8")
        edit(forge, project, "map", "apply", TOWN, changes)
    add_courier(forge, project)


def edit(forge, project, *arguments):
    subprocess.run([forge, *arguments, "--project", project], check=True)


def add_courier(forge, project):
    original = project.read_bytes()
    town = next(item for item in json.loads(original)["maps"] if item["id"] == TOWN)
    triggers = town.get("stepTriggers") or []
    if any(trigger["id"] == COURIER_TRIGGER["id"] for trigger in triggers):
        raise ValueError("This project already contains a courier trigger.")
    if any(trigger["at"] == COURIER_TRIGGER["at"] for trigger in triggers):
        raise ValueError("The courier trigger tile is already in use.")
    if any(event["id"] in {"courier-zigzagoon", "courier-practice"} for event in town["events"]):
        raise ValueError("A courier event ID is already in use.")
    if any(actor["id"] == "practice-zigzagoon" for actor in town["actors"]):
        raise ValueError("The courier actor ID is already in use.")

    # El borrador comparte la carpeta del proyecto para resolver los atlas relativos.
    draft = project.with_name(f".courier-{uuid4().hex}.json")
    try:
        draft.write_bytes(original)
        edit(forge, draft, "map", "put-event", TOWN, EVENTS / "oldale-courier-zigzagoon.json")
        edit(forge, draft, "map", "put-actor", TOWN, ROOT / "content/authored/actors/oldale-courier-zigzagoon.json")
        edit(forge, draft, "map", "put-event", TOWN, EVENTS / "oldale-courier-practice.json")
        with tempfile.TemporaryDirectory() as temporary:
            changes = Path(temporary) / "changes.json"
            changes.write_text(json.dumps({"stepTriggers": [*triggers, COURIER_TRIGGER]}), encoding="utf-8")
            edit(forge, draft, "map", "apply", TOWN, changes)
        edit(forge, draft, "world", "validate")
        if project.read_bytes() != original:
            raise ValueError("The project changed during the courier update.")
        draft.replace(project)
    finally:
        draft.unlink(missing_ok=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--forge", required=True, type=Path)
    destination = parser.add_mutually_exclusive_group(required=True)
    destination.add_argument("--output", type=Path)
    destination.add_argument("--add-courier", type=Path, metavar="PROJECT")
    args = parser.parse_args()
    forge = args.forge.resolve(strict=True)
    if args.add_courier:
        add_courier(forge, args.add_courier.resolve(strict=True))
    else:
        build(forge, args.output.resolve())
