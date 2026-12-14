"""Prepara una copia aislada del recorrido de entrada a una casa."""

import argparse
import json
from pathlib import Path
import shutil
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[1]
TOWN = "MAP_OLDALE_TOWN"


def build(forge, output):
    shutil.copytree(ROOT / "content/authored/maps/OldaleCampaign", output)
    project = output / "project.json"
    data = json.loads(project.read_bytes())
    data["id"] = "forge-oldale-house-visit"
    data["name"] = "An Oldale Visit"
    project.write_text(json.dumps(data, indent=2), encoding="utf-8")

    def edit(*arguments):
        subprocess.run([forge, *arguments, "--project", project], check=True)

    edit("map", "put-event", TOWN, ROOT / "content/authored/events/oldale-house-visit.json")
    with tempfile.TemporaryDirectory() as temporary:
        changes = Path(temporary) / "changes.json"
        changes.write_text(json.dumps({
            "spawn": {"x": 5, "y": 10},
            "stepTriggers": [{"id": "house-visit", "at": {"x": 5, "y": 9},
                              "event": "visit-house", "variable": "house-visit", "value": 0}]
        }), encoding="utf-8")
        edit("map", "apply", TOWN, changes)
    edit("world", "validate")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--forge", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    args = parser.parse_args()
    build(args.forge.resolve(strict=True), args.output.resolve())
