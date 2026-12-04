import json
from pathlib import Path
import tempfile
import unittest

from project_maps import EXTENSIONS, MAPS
from project_world_inventory import BASE_MAPS, EVENTS, IMPORTED, check_inventory, map_inventory


class WorldInventoryTests(unittest.TestCase):
    def setUp(self):
        self.project = Path(self.enterContext(tempfile.TemporaryDirectory())).resolve()
        self.write_json(BASE_MAPS, [])
        self.write_json(EXTENSIONS, dict(Schema=1, Maps=[], Links=[]))

    def write_json(self, path, data):
        actual = self.project / path
        actual.parent.mkdir(parents=True, exist_ok=True)
        actual.write_text(json.dumps(data), encoding="utf-8")

    def write_map(self, name, map_id, *, assets=True, collision=0, **header):
        directory = IMPORTED / name
        self.write_json(directory / "map.json", dict(
            ContractVersion=1, Name=name, Width=1, Height=1, Header=dict(id=map_id, **header),
            Cells=[dict(X=0, Y=0, Collision=collision, Elevation=3)]))
        folder = self.project / directory
        if "project_atlas_map" not in header:
            (folder / "atlas.png").touch()
        if assets:
            (folder / "tileset.tres").touch()
            (folder / f"{name}.tscn").touch()

    def test_distinguishes_draft_import_integration_and_static_campaign_path(self):
        self.write_json(MAPS / "LakeDraft" / "map.json", {})
        self.write_json(BASE_MAPS, ["Barn", "Lookout", "Mill"])
        self.write_json(EXTENSIONS, dict(
            Schema=1, Maps=[dict(Name="Hillside", Id="MAP_HILL")], Links=[
                dict(Source="MAP_BARN", SourceName="Barn", Direction="right", Destination="MAP_HILL",
                     Offset=0, Replaces="MAP_OLD"),
                dict(Source="MAP_HILL", SourceName="Hillside", Direction="left", Destination="MAP_BARN",
                     Offset=0, Replaces=None),
            ]))
        self.write_map("Barn", "MAP_BARN", connections=[dict(direction="right", map="MAP_OLD", offset=0)])
        self.write_map("Hillside", "MAP_HILL", project_atlas_map="Barn")
        self.write_map("Lookout", "MAP_LOOKOUT")
        self.write_map("Mill", "MAP_MILL", assets=False)
        self.write_map("UnregisteredCottage", "MAP_COTTAGE")
        before = sorted(self.project.rglob("*"))

        report = check_inventory(self.project, ["MAP_BARN"])
        self.assertEqual(before, sorted(self.project.rglob("*")))
        self.assertEqual(dict(Authored=1, Imported=5, ReadyForDevelopment=5, Registered=4, Integrated=3,
                              StaticPaths=2, SourceGaps=0), report["Summary"])
        self.assertEqual([], report["ConnectionProblems"])
        maps = report["Maps"]
        self.assertFalse(maps["LakeDraft"]["Imported"])
        self.assertFalse(maps["UnregisteredCottage"]["Integrated"])
        self.assertTrue(maps["Mill"]["ReadyForDevelopment"])
        self.assertEqual(2, len(maps["Mill"]["Problems"]))
        self.assertTrue(maps["Hillside"]["StaticPathFromEntry"])
        self.assertFalse(maps["Lookout"]["StaticPathFromEntry"])
        self.assertIsNone(check_inventory(self.project, [])["Maps"]["Hillside"]["StaticPathFromEntry"])

    def test_invalid_routes_and_metadata_do_not_stop_the_batch(self):
        self.write_json(BASE_MAPS, ["Barn", "Hillside", "Mill", "Broken"])
        self.write_map("Barn", "MAP_BARN",
                       connections=[dict(direction="right", map="MAP_HILL", offset=3),
                                    dict(direction="left", map="MAP_MILL", offset=0)],
                       warp_events=[dict(x="0", y="0", dest_map="MAP_MILL", dest_warp_id=5),
                                    dict(x=0, y=0, dest_map="MAP_MISSING", dest_warp_id=0),
                                    dict(x=0, y=0, dest_map="MAP_DYNAMIC", dest_warp_id="WARP_ID_DYNAMIC"),
                                    dict(x=1, y=0, dest_map="MAP_HILL", dest_warp_id=0)])
        self.write_map("Hillside", "MAP_HILL")
        self.write_map("Mill", "MAP_MILL", collision=1,
                       warp_events=[dict(x=0, y=0, dest_map="MAP_BARN", dest_warp_id=0)])
        self.write_json(IMPORTED / "Broken" / "map.json", dict(ContractVersion=0))

        report = check_inventory(self.project, ["MAP_BARN"])
        self.assertEqual(dict(NO_SHARED_EDGE=1, NO_WALKABLE_OVERLAP=1), report["ConnectionStates"])
        self.assertEqual(["MISSING_ARRIVAL", "MISSING_MAP", "DYNAMIC", "INVALID_WARP_TILE"],
                         [door["State"] for door in report["Maps"]["Barn"]["Doors"]])
        self.assertTrue(report["Maps"]["Broken"]["Problems"])
        self.assertEqual(3, report["Summary"]["Integrated"])
        self.assertEqual(1, report["Summary"]["StaticPaths"])

    def test_deduplicates_commands_and_reports_compiled_alternatives(self):
        self.write_json(BASE_MAPS, ["Hillside"])
        self.write_map("Hillside", "MAP_HILL", object_events=[dict(script="OpenGate"), dict(script="RaiseBridge")])
        gate = dict(id="OpenGate", program=dict(unsupportedCommands=["missing-label:A", "missing-label:B"]))
        bridge = dict(id="RaiseBridge", program=dict(unsupportedCommands=["missing-label:C", "wait_signal"]))
        self.write_json(EVENTS / "old.json", dict(schemaVersion=1, events=[gate, bridge]))
        self.write_json(EVENTS / "sandbox.json", dict(schemaVersion=1, events=[bridge, dict(
            id="OtherEvent", program=None, blockReason="Deferred during compilation")]))
        self.write_json(EVENTS / "updated.json", dict(schemaVersion=1, events=[
            dict(id="OpenGate", program=dict(unsupportedCommands=[], operations=[dict(code="end")]))]))
        self.write_json(EVENTS / "bad.json", dict(schemaVersion=1, events=[
            dict(id="RaiseBridge", program=dict(unsupportedCommands=[], operations=[dict(code="end")])), {}]))
        self.write_json(EVENTS / "bindings.json", [])

        events = check_inventory(self.project, [])["Events"]
        self.assertEqual(3, events["Bundles"])
        self.assertTrue(events["Problems"][0].startswith("bad.json"))
        capabilities = events["Capabilities"]
        missing_label = capabilities["missing-label"]
        self.assertEqual(2, missing_label["Events"])
        self.assertEqual(1, missing_label["WithoutCompiledAlternative"])
        self.assertEqual(["MAP_HILL"], missing_label["Maps"])
        self.assertEqual(dict(Id="RaiseBridge", Bundles=["old.json", "sandbox.json"], HasCompiledAlternative=False),
                         missing_label["Examples"][0])
        self.assertEqual(1, capabilities["wait_signal"]["Events"])
        self.assertEqual(1, capabilities["blocked-without-command"]["Events"])

    def test_legacy_selection_keeps_the_registered_route_shape(self):
        headers = dict(A=dict(connections=[dict(direction="up", map="B", offset=2)]), B={})
        self.assertEqual(dict(A=dict(Doors=[], Connections=[
            dict(Destination="B", Direction="up", Offset=2, State="REGISTERED")])),
            map_inventory(headers, [], ["A"]))


if __name__ == "__main__":
    unittest.main()
