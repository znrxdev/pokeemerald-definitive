"""Inventario de programas históricos preparados por los importadores de campaña."""

from collections import Counter
import json
from pathlib import Path

EVENTS = Path(__file__).resolve().parents[2] / "src" / "Emerald.Godot" / "Events"


def read(name):
    return json.loads((EVENTS / name).read_bytes())


def inventory():
    programs = {}
    for bundle in read("campaign.json")["bundles"]:
        for entry in read(bundle["file"])["events"]:
            programs[entry["id"]] = (bundle["file"], entry["program"])

    opcodes = Counter()
    specials = Counter()
    unknown = Counter()
    by_file = Counter()
    unavailable = []
    north = []
    for label, (bundle, program) in programs.items():
        if program is None:
            unavailable.append(label)
            continue
        codes = [operation["code"] for operation in program["operations"]]
        opcodes.update(codes)
        unknown.update(program.get("unsupportedCommands") or [])
        specials.update(
            operation["argument"]
            for operation in program["operations"]
            if operation["code"] in ("special", "specialVar")
        )
        by_file[bundle] += 1
        if "Route101" in label or "ProfessorBirchsLab" in label:
            north.append(dict(label=label, bundle=bundle, opcodes=sorted(set(codes))))

    return dict(
        scope="Imported programmes before native replacement and runtime service binding",
        programmesWithOperations=len(programs) - len(unavailable),
        entriesWithoutProgram=sorted(unavailable),
        opcodes=dict(sorted(opcodes.items())),
        specials=dict(sorted(specials.items())),
        unsupportedInstructions=dict(sorted(unknown.items())),
        bundles=dict(sorted(by_file.items())),
        rescueAndLab=sorted(north, key=lambda entry: entry["label"]),
    )


if __name__ == "__main__":
    print(json.dumps(inventory(), ensure_ascii=True, indent=2))
