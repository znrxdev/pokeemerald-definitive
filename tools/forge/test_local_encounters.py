from hashlib import sha256
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch
from zipfile import ZipFile

from local_encounters import add_land, encounter_tables, land_tables


class LocalEncounterTests(unittest.TestCase):
    def archive(self, directory, corrupt=False):
        path = "source/src/data/wild_encounters.json"
        data = {"wild_encounter_groups": [{
            "for_maps": True,
            "fields": [
                {"type": "land_mons", "encounter_rates": [55, 45]},
                {"type": "fishing_mons", "encounter_rates": [30, 100, 70],
                 "groups": {"old_rod": [2, 0]}}
            ],
            "encounters": [{
                "map": "MAP_TEST",
                "land_mons": {"encounter_rate": 12, "mons": [
                    {"species": "SPECIES_TEST", "min_level": 2, "max_level": 4},
                    {"species": "SPECIES_OTHER", "min_level": 4, "max_level": 4}
                ]},
                "fishing_mons": {"encounter_rate": 30, "mons": [
                    {"species": "SPECIES_TEST", "min_level": 8, "max_level": 10},
                    {"species": "SPECIES_UNUSED", "min_level": 20, "max_level": 30},
                    {"species": "SPECIES_OTHER", "min_level": 5, "max_level": 7}
                ]}
            }]
        }]}
        raw = json.dumps(data).encode()
        manifest = {"sourceRevision": "fixture", "files": [{"path": path,
                    "bytes": len(raw), "sha256": "0" * 64 if corrupt else sha256(raw).hexdigest()}]}
        archive = Path(directory) / "source.zip"
        with ZipFile(archive, "w") as target:
            target.writestr(path, raw)
            target.writestr("manifest.json", json.dumps(manifest))
        return archive

    def test_order_levels_and_weights_are_preserved(self):
        with TemporaryDirectory() as directory:
            archive = self.archive(directory)
            result = land_tables(archive, ["MAP_TEST"],
                                 {"SPECIES_TEST": 901, "SPECIES_OTHER": 902})["maps"]["MAP_TEST"]
            self.assertEqual(result["rate"], 12)
            self.assertEqual(result["slots"], [
                dict(species=901, minLevel=2, maxLevel=4, weight=55),
                dict(species=902, minLevel=4, maxLevel=4, weight=45)
            ])

    def test_modified_archive_rejected(self):
        with TemporaryDirectory() as directory:
            archive = self.archive(directory, corrupt=True)
            with self.assertRaisesRegex(ValueError, "checksum"):
                land_tables(archive, ["MAP_TEST"], {})

    def test_old_rod_uses_source_group_order_and_weights(self):
        with TemporaryDirectory() as directory:
            result = encounter_tables(self.archive(directory), ["MAP_TEST"], "oldRod",
                                      {"SPECIES_TEST": 901, "SPECIES_OTHER": 902})["maps"]["MAP_TEST"]
            self.assertEqual(result, dict(method="oldRod", rate=30, slots=[
                dict(species=902, minLevel=5, maxLevel=7, weight=70),
                dict(species=901, minLevel=8, maxLevel=10, weight=30)
            ]))

    def test_unknown_identity_rejected(self):
        with TemporaryDirectory() as directory:
            archive = self.archive(directory)
            with self.assertRaisesRegex(ValueError, "slot 1"):
                land_tables(archive, ["MAP_TEST"], {"SPECIES_TEST": 901})

    def test_apply_checks_all_maps_before_changing_any(self):
        first = {"id": "MAP_TEST", "terrain": ["encounterGround"]}
        second = {"id": "MAP_OTHER", "terrain": ["walk"]}
        project = {"maps": [first, second]}
        table = dict(method="land", rate=12, slots=[dict(species=1, minLevel=2, maxLevel=4, weight=100)])
        report = {"maps": {"MAP_TEST": table, "MAP_OTHER": table}}
        with patch("local_encounters.land_tables", return_value=report):
            with self.assertRaisesRegex(ValueError, "Paint encounter ground"):
                add_land(project, None, ["MAP_TEST", "MAP_OTHER"])
            self.assertNotIn("encounters", first)
            second["terrain"] = ["grass"]
            self.assertEqual(report, add_land(project, None, ["MAP_TEST", "MAP_OTHER"]))
            self.assertEqual(first["encounters"], [table])
            self.assertEqual(second["encounters"], [table])
