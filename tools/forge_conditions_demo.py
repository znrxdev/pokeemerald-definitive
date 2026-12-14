"""Crea un Creekside independiente con los contratos públicos de Forge."""
import argparse
import json
from pathlib import Path
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[1]
MAP = "MAP_FORGE_CREEK"


def prepare(forge, output, draft):
    if output.exists():
        raise FileExistsError(f"Use a new folder: {output}")
    project = output / "project.json"

    def run(*args):
        result = subprocess.run([forge, *args, "--json"], check=False, stdout=subprocess.PIPE)
        document = json.loads(result.stdout)
        if result.returncode or not document["ok"]:
            raise RuntimeError(document["diagnostics"])
        return document["result"]

    def edit(*args):
        return run(*args, "--project", project)

    run("demo", "ranger-trial", "--legacy", ROOT, "--output", output)
    # Asigna una sola vez una identidad nueva antes de la primera edición.
    data = json.loads(project.read_bytes())
    data["id"] = "forge-creekside-delivery"
    data["name"] = "Creekside Delivery"
    project.write_text(json.dumps(data, indent=2), encoding="utf-8")

    with tempfile.TemporaryDirectory() as folder:
        def put(kind, entity):
            source = Path(folder) / "input.json"
            source.write_text(json.dumps(entity), encoding="utf-8")
            edit("map", "put-" + kind, MAP, source)

        conversation = edit("map", "event", MAP, "guide")
        conversation["id"] = "trail-advice"
        put("event", conversation)
        for actor in edit("map", "inspect", MAP)["map"]["actors"]:
            if actor["event"] == "guide" and actor["id"] != "trail-keeper":
                actor["event"] = "trail-advice"
                put("actor", actor)

        events = ROOT / "content" / "authored" / "events"
        delivery = json.loads((events / "creekside-delivery.json").read_bytes())
        trial = json.loads((events / "creekside-first-aid.json").read_bytes())
        access = json.loads((events / "creekside-access.json").read_bytes())
        if draft:
            # Estado inicial para probar el ciclo CLI → Studio → CLI.
            check = delivery["actions"][0]["otherwise"][0]
            check["condition"]["value"] = 2
            yes = next(option for option in check["then"][0]["options"] if option["id"] == "yes")
            yes["actions"][1]["text"] = "A POTION! You helped me!"
            access["condition"]["condition"]["conditions"][0]["value"] = 2
        put("event", delivery)
        trial["actions"].insert(0, access)
        put("event", trial)
    print(json.dumps(edit("world", "validate"), indent=2))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--forge", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--draft", action="store_true", help="Use the two-item and two-badge editor exercise.")
    args = parser.parse_args()
    prepare(args.forge.resolve(strict=True), args.output.resolve(), args.draft)
