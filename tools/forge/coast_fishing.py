"""Attach the Old Rod slots from an explicitly supplied encounter archive."""
from hashlib import sha256
import json
from zipfile import ZipFile

SPECIES = {"SPECIES_MAGIKARP": 129, "SPECIES_TENTACOOL": 72}


def add_fishing(project, archive):
    path = "source/src/data/wild_encounters.json"
    with ZipFile(archive) as files:
        manifest = json.loads(files.read("manifest.json"))
        entry, = [row for row in manifest["files"] if row["path"] == path]
        raw = files.read(path)
        if len(raw) != entry["bytes"] or sha256(raw).hexdigest() != entry["sha256"]:
            raise ValueError("Fishing table checksum mismatch")

    group, = [g for g in json.loads(raw)["wild_encounter_groups"] if g.get("for_maps")]
    method, = [f for f in group["fields"] if f["type"] == "fishing_mons"]
    selected = {}
    for field in project["maps"]:
        if field["id"] not in ("MAP_ROUTE104", "MAP_ROUTE105", "MAP_ROUTE106", "MAP_DEWFORD_TOWN"):
            continue
        record, = [e for e in group["encounters"] if e["map"] == field["id"]]
        fishing = record["fishing_mons"]
        slots = []
        for index in method["groups"]["old_rod"]:
            row = fishing["mons"][index]
            slots.append(dict(species=SPECIES[row["species"]], minLevel=row["min_level"],
                              maxLevel=row["max_level"], weight=method["encounter_rates"][index]))
        table = dict(method="oldRod", rate=fishing["encounter_rate"], slots=slots)
        field.setdefault("encounters", []).append(table)
        selected[field["id"]] = table
    return dict(source=path, revision=manifest["sourceRevision"], sha256=entry["sha256"], maps=selected)
