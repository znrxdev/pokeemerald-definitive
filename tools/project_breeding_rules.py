"""Project breeding groups and hatch cycles from the authorized local historical revision."""

import hashlib
import json
from pathlib import Path
import re
import subprocess


ROOT = Path(__file__).resolve().parents[1]
DATA = ROOT / "data/generated"
REVISION = "e3ecd96adac04644015918cc891cd3261617b74e"
CATALOGUES = ("species-facts.json", "evolution-rules.json", "hoenn-route104-species.json",
              "hoenn-dewford-species.json")


def project():
    species = {}
    for name in CATALOGUES:
        for row in json.loads((DATA / name).read_text(encoding="utf-8"))["Species"]:
            if species.setdefault(row["Id"], row["Identifier"]) != row["Identifier"]:
                raise ValueError(f"Conflicting species identity in {name}")
    wild = {row["id"]: row for row in json.loads((DATA / "wild-species.json").read_text(encoding="utf-8"))["species"]}
    for table in json.loads((DATA / "progression.json").read_text(encoding="utf-8")).values():
        for row in table["Species"]:
            identity = row["Id"]
            if identity not in species:
                species[identity] = wild[identity]["identifier"]

    hashes = {}

    def source(path):
        contents = subprocess.check_output(["git", "show", f"{REVISION}:{path}"], cwd=ROOT)
        hashes[path] = hashlib.sha256(contents).hexdigest()
        return contents.decode("utf-8")

    settings = source("include/config/pokemon.h")
    general = source("include/config/general.h")
    if not re.search(r"(?m)^#define P_UPDATED_EGG_GROUPS\s+GEN_LATEST\b", settings) or \
            not re.search(r"(?m)^#define GEN_LATEST\s+GEN_9\b", general):
        raise ValueError("Review the effective egg-group generation")

    groups = re.findall(r"(?m)^\s*(EGG_GROUP_\w+),\s*$", source("include/constants/pokemon.h"))
    if len(groups) != 16 or groups[0] != "EGG_GROUP_NONE" or groups[13] != "EGG_GROUP_DITTO" or \
            groups[15] != "EGG_GROUP_NO_EGGS_DISCOVERED":
        raise ValueError("Review the source egg-group identities")
    scores = re.findall(r"(?m)^#define PARENTS_(\w+)\s+(\d+)\s*$", source("include/constants/daycare.h"))
    if dict(scores) != {"INCOMPATIBLE": "0", "LOW_COMPATIBILITY": "20", "MED_COMPATIBILITY": "50", "MAX_COMPATIBILITY": "70"}:
        raise ValueError("Review the compatibility scores")
    source("src/daycare.c")

    expected = set(species.values())
    projected = {}
    for generation in range(1, 10):
        path = f"src/data/pokemon/species_info/gen_{generation}_families.h"
        text = source(path)
        if generation == 3:
            ralts = re.search(r"(?m)^#if P_UPDATED_EGG_GROUPS >= GEN_8\s*\n\s*"
                              r"#define RALTS_FAMILY_EGG_GROUPS (MON_EGG_GROUPS\([^\n]+\))", text)
            if ralts is None:
                raise ValueError("Review the Ralts family egg-group definition")
            text = re.sub(r"(?m)(\.eggGroups\s*=\s*)RALTS_FAMILY_EGG_GROUPS,",
                          lambda match: match[1] + ralts[1] + ",", text)
        blocks = re.split(r"(?m)^\s*\[SPECIES_(\w+)\]\s*=\s*\n\s*\{", text)
        for identifier, block in zip(blocks[1::2], blocks[2::2]):
            if identifier not in expected:
                continue
            egg_groups = re.findall(r"(?m)^\s*\.eggGroups\s*=\s*MON_EGG_GROUPS\(([^\n]+)\),\s*$", block)
            cycles = re.findall(r"(?m)^\s*\.eggCycles\s*=\s*(\d+),\s*$", block)
            if identifier in projected or len(egg_groups) != 1 or len(cycles) != 1:
                raise ValueError(f"Review the breeding data for {identifier}")
            group_ids = [groups.index(group.strip()) for group in egg_groups[0].split(",")]
            if not 1 <= len(group_ids) <= 2 or 0 in group_ids or not 1 <= int(cycles[0]) <= 255:
                raise ValueError(f"Invalid breeding data for {identifier}")
            projected[identifier] = (group_ids, int(cycles[0]), path)
    if set(projected) != expected:
        raise ValueError(f"Missing breeding data: {expected - set(projected)}")

    rows = []
    for identity, identifier in sorted(species.items()):
        group_ids, cycles, path = projected[identifier]
        rows.append(dict(Id=identity, Identifier=identifier, Groups=group_ids, HatchCycles=cycles, Source=path))
    return dict(Schema=1, SourceRevision=REVISION, SourceHashes=hashes, Species=rows)


if __name__ == "__main__":
    result = project()
    (DATA / "breeding-rules.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8", newline="\n")
    print(f"Projected {len(result['Species'])} breeding profiles.")
