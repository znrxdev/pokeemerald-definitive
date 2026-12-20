"""Attach the Old Rod slots from an explicitly supplied encounter archive."""
from local_encounters import read_archive

SPECIES = {"SPECIES_MAGIKARP": 129, "SPECIES_TENTACOOL": 72}


def add_fishing(project, archive):
    group, provenance = read_archive(archive)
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
    return dict(**provenance, maps=selected)
