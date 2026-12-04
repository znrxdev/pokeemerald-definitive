import json
from pathlib import Path
import tempfile
import unittest

from emerald_forge.core import ForgeError
from project_map_batch import PROJECT_EVENTS, graph, make_patch, run, update_authored_events, validate_batch
from project_maps import ACTOR_CATALOGS
from project_world_inventory import IMPORTED


class MapBatchTests(unittest.TestCase):
    def setUp(self):
        self.project = Path(self.enterContext(tempfile.TemporaryDirectory())).resolve()
        self.extensions = dict(Schema=1, Maps=[], Links=[])
        self.names = ["Town"]
        self.town = "MAP_LITTLEROOT_TOWN"
        self.crossing = "MAP_TEST_CROSSING"
        self.write_map("Town", self.town, connections=[
            dict(direction="right", map=self.crossing, offset=0),
            dict(direction="up", map="MAP_MISSING_BEFORE_BATCH", offset=0),
        ])
        for catalog in ACTOR_CATALOGS:
            self.write(catalog, dict(Actors=[]))

    def write(self, relative, data):
        path = self.project / relative
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(json.dumps(data), encoding="utf-8")
        return path

    def write_map(self, name, map_id, **header):
        path = IMPORTED / name / "map.json"
        return self.write(path, dict(ContractVersion=1, Name=name, Width=1, Height=1,
                                     Cells=[dict(X=0, Y=0, Collision=0, Elevation=3)],
                                     Header=dict(id=map_id, **header)))

    def validate(self, path, events=None, callbacks=()):
        before = graph(self.project, self.names, self.extensions, {})
        validate_batch(self.project, self.names, self.extensions, {"Crossing": path}, before,
                       ["Crossing"], dict(events=events or []), callbacks)

    def test_batch_can_resolve_one_inherited_gap_without_changing_another(self):
        crossing = self.write_map("Crossing", self.crossing, connections=[
            dict(direction="left", map=self.town, offset=0),
        ])
        self.validate(crossing)

    def test_batch_rejects_a_missing_return_edge(self):
        crossing = self.write_map("Crossing", self.crossing)
        with self.assertRaisesRegex(ForgeError, "NO_RECIPROCAL_CONNECTION"):
            self.validate(crossing)

    def test_batch_rejects_map_callbacks_without_executable_programs(self):
        crossing = self.write_map("Crossing", self.crossing, connections=[
            dict(direction="left", map=self.town, offset=0),
        ])
        callbacks = [dict(Map=self.crossing, Callbacks=[dict(Label="OpenGate")])]
        events = [dict(id="OpenGate", program=dict(unsupportedCommands=["OpenGateSpecial"]), blockReason="OpenGateSpecial")]
        with self.assertRaisesRegex(ForgeError, r"OpenGate: OpenGateSpecial"):
            self.validate(crossing, events, callbacks)
        events = [dict(id="OpenGate", program=dict(operations=[dict(code="end")]))]
        self.validate(crossing, events, callbacks)

    def test_recompiling_authored_maps_keeps_the_separately_imported_events(self):
        authored_old = dict(id="OldSign", program=dict(sourcePath="content/authored/maps/Hill/map.json"))
        authored_new = dict(id="NewSign", program=dict(sourcePath="content/authored/maps/Hill/map.json"))
        source = dict(id="Visit", program=dict(sourcePath="data/maps/Crossing/scripts.inc"))
        self.write(PROJECT_EVENTS, dict(events=[authored_old, source], dialogues=[]))
        compiled = self.write("compilation.json", dict(events=[authored_new], dialogues=[]))
        self.assertEqual([authored_new, source], update_authored_events(self.project, compiled)["events"])

    def test_integration_patch_preserves_binary_and_crlf_and_checks_preimages(self):
        run(["git", "init", "-q"], self.project)
        (self.project / ".gitattributes").write_bytes(b"* -text\n")
        original = self.project / "map.json"
        original.write_bytes(b'{\r\n  "Width": 2\r\n}\r\n')
        scratch = self.project / "scratch"
        staged = self.project / "staged"
        scratch.mkdir()
        staged.mkdir()
        text = b'{\r\n  "Width": 3\r\n}\r\n'
        image = b"\x89PNG\x00\xff"
        (staged / "map.json").write_bytes(text)
        (staged / "atlas.png").write_bytes(image)
        patch = self.project / "integrate.patch"
        patch.write_bytes(make_patch(self.project, scratch, staged))

        run(["git", "-c", "core.autocrlf=true", "apply", "--check", patch], self.project)
        self.assertFalse((self.project / "atlas.png").exists())
        before = original.read_bytes()
        original.write_bytes(b"changed in the worktree")
        with self.assertRaises(ForgeError):
            run(["git", "apply", patch], self.project)
        self.assertFalse((self.project / "atlas.png").exists())
        original.write_bytes(before)
        run(["git", "apply", patch], self.project)
        self.assertEqual(text, original.read_bytes())
        self.assertEqual(image, (self.project / "atlas.png").read_bytes())


if __name__ == "__main__":
    unittest.main()
