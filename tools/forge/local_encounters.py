"""Read numeric encounter tables from an explicitly supplied, verified local archive."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
from zipfile import ZipFile

from prepare_local_maps import ROOT, read, write


def read_archive(archive):
    path = "source/src/data/wild_encounters.json"
    with ZipFile(archive) as files:
        manifest = json.loads(files.read("manifest.json"))
        entry, = [row for row in manifest["files"] if row["path"] == path]
        raw = files.read(path)
        if len(raw) != entry["bytes"] or sha256(raw).hexdigest() != entry["sha256"]:
            raise ValueError("Encounter table checksum mismatch")
    group, = [g for g in json.loads(raw)["wild_encounter_groups"] if g.get("for_maps")]
    return group, dict(source=path, revision=manifest["sourceRevision"], sha256=entry["sha256"])


def species_symbols():
    # The Pokédex catalogue supplies identity references only. Forge's gameplay
    # validator independently decides if each species and level is executable.
    return {entry["Symbol"]: entry["SpeciesId"]
            for entry in read(ROOT / "data/generated/pokedex-catalog.json")["Species"]}


def land_tables(archive, map_ids, species=None):
    group, provenance = read_archive(archive)
    species = species_symbols() if species is None else species
    method, = [f for f in group["fields"] if f["type"] == "land_mons"]
    weights = method["encounter_rates"]
    if not 1 <= len(weights) <= 32 or any(not isinstance(w, int) or w < 1 for w in weights) or sum(weights) != 100:
        raise ValueError("Unsupported land slot weights")
    result = {}
    for map_id in map_ids:
        record, = [e for e in group["encounters"] if e["map"] == map_id]
        table = record["land_mons"]
        rate = table["encounter_rate"]
        if not isinstance(rate, int) or not 1 <= rate <= 180 or len(table["mons"]) != len(weights):
            raise ValueError(f"Invalid land table for {map_id}")
        slots = []
        for index, (row, weight) in enumerate(zip(table["mons"], weights, strict=True)):
            symbol = row["species"]
            if symbol not in species:
                raise ValueError(f"{map_id} slot {index} has unknown species symbol {symbol}")
            low, high = row["min_level"], row["max_level"]
            if not isinstance(low, int) or not isinstance(high, int) or not 1 <= low <= high <= 100:
                raise ValueError(f"{map_id} slot {index} has invalid levels")
            slots.append(dict(species=species[symbol], minLevel=low, maxLevel=high, weight=weight))
        result[map_id] = dict(method="land", rate=rate, slots=slots)
    return dict(**provenance, maps=result)


def add_land(project, archive, map_ids):
    report = land_tables(archive, map_ids)
    maps = {field["id"]: field for field in project["maps"]}
    for map_id in report["maps"]:
        if map_id not in maps:
            raise ValueError("No editable map " + map_id)
        field = maps[map_id]
        if not any(t in ("grass", "encounterGround") for t in field["terrain"]):
            raise ValueError("Paint encounter ground or grass before attaching land encounters: " + map_id)
        if any(table["method"] == "land" for table in field.get("encounters") or []):
            raise ValueError("Existing land encounter table: " + map_id)
    for map_id, table in report["maps"].items():
        field = maps[map_id]
        field["encounters"] = [*(field.get("encounters") or []), table]
    return report


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archive", required=True, type=Path)
    parser.add_argument("--map", required=True, action="append", dest="maps")
    parser.add_argument("--output", required=True, type=Path,
                        help="New private JSON report with tables for Forge")
    args = parser.parse_args()
    output = args.output.resolve()
    if output.is_relative_to(ROOT) or output.exists():
        parser.error("Choose a new report path outside the repository.")
    if any(not map_id.startswith("MAP_") for map_id in args.maps) or len(set(args.maps)) != len(args.maps):
        parser.error("Supply unique map IDs.")
    write(output, land_tables(args.archive, args.maps))
