import json
from pathlib import Path
import tempfile
import unittest

from PIL import Image

from project_maps import (
    EXTENSIONS, GODOT, MAPS, ForgeError, check, compile_map, compile_trainer, select_inputs, validate_connections, validate_warps,
)


def sample_map(name, passable):
    cells = [dict(X=x, Y=y, Collision=int((x,y) not in passable), Elevation=3)
             for y in range(3) for x in range(3)]
    return dict(Name=name, Width=3, Height=3, Cells=cells, Header=dict(connections=[]))


class GymProgressTests(unittest.TestCase):
    def test_badge_variable_requires_named_unsigned_value(self):
        award = dict(badge_flag="FLAG_BADGE01_GET", gym_flag="FLAG_DEFEATED_TEST_GYM", text=[])
        leader = dict(profile="TRAINER_PROJECT_TEST", intro=[], defeat=[], after=[], award=award)
        for key, value in [("FLAG_TEST", 1), ("VAR_TEST", -1), ("VAR_TEST", 65536), ("VAR_TEST", True)]:
            award["set_variable"] = dict(name=key, value=value)
            with self.subTest(key=key, value=value), self.assertRaises(ForgeError):
                compile_trainer(leader, {leader["profile"]}, lambda name, lines: name, 0)


class ProjectConnectionTests(unittest.TestCase):
    def setUp(self):
        self.maps = {
            'EAST': sample_map('East', {(0,2)}),
            'TRAIL': sample_map('Trail', {(2,2),(1,2),(1,1),(1,0)}),
            'NORTH': sample_map('North', {(1,2)}),
        }
        self.maps['EAST']['Header']['connections'] = [dict(map='OLD', direction='left', offset=8)]
        self.links = [
            dict(Source='EAST', SourceName='East', Destination='TRAIL', Direction='left', Offset=0, Replaces='OLD'),
            dict(Source='TRAIL', SourceName='Trail', Destination='EAST', Direction='right', Offset=0, Replaces=None),
            dict(Source='TRAIL', SourceName='Trail', Destination='NORTH', Direction='up', Offset=0, Replaces=None),
            dict(Source='NORTH', SourceName='North', Destination='TRAIL', Direction='down', Offset=0, Replaces=None),
        ]

    def test_two_passable_seams_and_a_reciprocal_route(self):
        ports = validate_connections(dict(Links=self.links), self.maps, {'TRAIL'})
        self.assertEqual([[(0,2)],[(2,2)],[(1,0)],[(1,2)]], [port['Cells'] for port in ports])

    def test_inconsistent_reverse_offset_cannot_be_published(self):
        self.links[1]['Offset'] = 1
        with self.assertRaisesRegex(ForgeError, 'reciprocal'):
            validate_connections(dict(Links=self.links), self.maps, {'TRAIL'})

    def test_facing_edges_with_no_walkable_overlap_are_rejected(self):
        self.maps['NORTH']['Cells'][7]['Collision'] = 1
        with self.assertRaisesRegex(ForgeError, 'walkable overlap'):
            validate_connections(dict(Links=self.links), self.maps, {'TRAIL'})

    def test_individually_open_but_disconnected_entrances_are_rejected(self):
        self.maps['TRAIL']['Cells'][4]['Collision'] = 1
        with self.assertRaisesRegex(ForgeError, 'no path'):
            validate_connections(dict(Links=self.links), self.maps, {'TRAIL'})

    def test_actor_cannot_block_the_only_path_between_entrances(self):
        self.maps['TRAIL']['Header']['object_events'] = [dict(x=1, y=1)]
        with self.assertRaisesRegex(ForgeError, 'no path'):
            validate_connections(dict(Links=self.links), self.maps, {'TRAIL'})

    def test_sign_must_have_a_reachable_approach_from_an_entrance(self):
        self.maps['NORTH']['Header']['bg_events'] = [dict(x=2, y=0)]
        with self.assertRaisesRegex(ForgeError, 'Unreachable actor or sign'):
            validate_connections(dict(Links=self.links), self.maps, {'TRAIL', 'NORTH'})

    def test_previously_declared_destination_must_match(self):
        self.links[0]['Replaces'] = 'DIFFERENT'
        with self.assertRaisesRegex(ForgeError, 'previous edge changed'):
            validate_connections(dict(Links=self.links), self.maps, {'TRAIL'})


class ProjectDoorTests(unittest.TestCase):
    def setUp(self):
        room = sample_map("Room", {(1,2),(1,1)})
        city = sample_map("City", {(1,1),(1,2)})
        room["Header"]["warp_events"] = [dict(x=1,y=2,dest_map="CITY",dest_warp_id=0)]
        city["Header"]["warp_events"] = [dict(x=1,y=1,dest_map="ROOM",dest_warp_id="0")]
        city["Cells"][4]["MetatileId"] = 4
        city["Metatiles"] = [dict(Id=4,Behavior=0x69)]
        self.maps = {"ROOM":room, "CITY":city}

    def test_correct_door_and_forced_return(self):
        self.assertEqual([dict(Map="ROOM",Index=0,Destination="CITY",DestinationWarp=0)],
                         validate_warps(self.maps, {"ROOM"}))

    def test_unregistered_arrival_is_rejected(self):
        self.maps["ROOM"]["Header"]["warp_events"][0]["dest_warp_id"] = 2
        with self.assertRaisesRegex(ForgeError, "no destination entry"):
            validate_warps(self.maps, {"ROOM"})

    def test_wrong_return_is_rejected(self):
        self.maps["CITY"]["Header"]["warp_events"][0]["dest_warp_id"] = "1"
        with self.assertRaisesRegex(ForgeError, "exterior door"):
            validate_warps(self.maps, {"ROOM"})

    def test_return_step_into_collision_is_rejected(self):
        self.maps["CITY"]["Cells"][7]["Collision"] = 1
        with self.assertRaisesRegex(ForgeError, "forced exit"):
            validate_warps(self.maps, {"ROOM"})


class ProjectTiledTests(unittest.TestCase):
    def setUp(self):
        self.project = Path(self.enterContext(tempfile.TemporaryDirectory())).resolve()
        self.maps = [dict(Name="CopperLookout", Id="MAP_COPPER_LOOKOUT"),
                     dict(Name="JuniperGlen", Id="MAP_JUNIPER_GLEN")]
        self.terrain = dict(orientation="orthogonal", infinite=False, tilewidth=16, tileheight=16,
                            width=3, height=3, tilesets=[{"firstgid": 8, "source": "terrain.tsj"}],
                            layers=[dict(type="tilelayer", name="Terrain", width=3, height=3,
                                         data=[9, 9, 9, 8, 8, 8, 9, 9, 9])])
        for entry in self.maps:
            folder = self.project / MAPS / entry["Name"]
            self.write_json(folder / "map.json", self.spec(entry))
            self.write_json(folder / "layout.tmj", self.terrain)
            with Image.new("RGBA", (32, 16), (80, 130, 100, 255)) as image:
                image.paste((35, 54, 60, 255), (16, 0, 32, 16))
                image.save(folder / "terrain.png")
        links = [dict(Source=source["Id"], SourceName=source["Name"], Destination=target["Id"],
                      Direction=direction, Offset=0, Replaces=None)
                 for source, target, direction in ((self.maps[0], self.maps[1], "right"),
                                                   (self.maps[1], self.maps[0], "left"))]
        self.write_json(self.project / EXTENSIONS, dict(Schema=1, Maps=self.maps, Links=links))
        self.write_json(self.project / GODOT / "WorldMaps.json", [])
        compiler = self.project / "tools/forge/project_maps.py"
        compiler.parent.mkdir(parents=True)
        compiler.write_bytes(Path(__file__).with_name("project_maps.py").read_bytes())

    @staticmethod
    def spec(entry):
        return dict(schema=1, name=entry["Name"], id=entry["Id"], title=entry["Name"], music="NONE",
                    tiled_map="layout.tmj", art="terrain.png", border="#",
                    tiles={".": dict(index=0, collision=0), "#": dict(index=1, collision=1)})

    @staticmethod
    def write_json(path, payload):
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(json.dumps(payload), encoding="utf-8")

    def test_same_world_cells_and_atlas_as_a_handwritten_map(self):
        entry = self.maps[0]
        folder = MAPS / entry["Name"]
        self.assertIn((folder / "layout.tmj").as_posix(), select_inputs(self.project, EXTENSIONS))
        tiled, tiled_atlas, _, _ = compile_map(self.project, entry["Name"], entry["Id"])
        spec = self.spec(entry)
        del spec["tiled_map"]
        spec["rows"] = ["###", "...", "###"]
        self.write_json(self.project / folder / "map.json", spec)
        handwritten, handwritten_atlas, _, _ = compile_map(self.project, entry["Name"], entry["Id"])
        self.assertEqual([0, 0, 0], [cell["Collision"] for cell in tiled["Cells"][3:6]])
        self.assertEqual([0, 3, 0], [cell["Elevation"] for cell in tiled["Cells"][1::3]])
        self.assertEqual(handwritten["Cells"], tiled["Cells"])
        self.assertEqual(handwritten["DrawCells"], tiled["DrawCells"])
        self.assertEqual(handwritten_atlas.tobytes(), tiled_atlas.tobytes())
        self.assertIn((folder / "layout.tmj").as_posix(), [source["Path"] for source in tiled["Sources"]])

    def test_empty_transformed_and_unmapped_cells_are_reported_with_coordinates(self):
        entry = self.maps[0]
        path = self.project / MAPS / entry["Name"] / "layout.tmj"
        for gid in (0, 0x80000008, 10):
            with self.subTest(gid=gid):
                self.terrain["layers"][0]["data"][4] = gid
                self.write_json(path, self.terrain)
                with self.assertRaisesRegex(ForgeError, r"layout\.tmj: .* at \(1,1\)"):
                    compile_map(self.project, entry["Name"], entry["Id"])

    def test_check_discovers_drafts_without_writing_or_registering_them(self):
        self.write_json(self.project / MAPS / "DraftBasin" / "map.json", {})
        before = sorted(self.project.rglob("*"))
        self.assertEqual(dict(Maps=["CopperLookout", "JuniperGlen"], Drafts=["DraftBasin"], Connections=2, Warps=0),
                         check(self.project))
        self.assertEqual(before, sorted(self.project.rglob("*")))

    def test_check_reports_invalid_terrain_in_both_registered_maps(self):
        self.terrain["layers"][0]["data"][0] = 0
        for entry in self.maps:
            self.write_json(self.project / MAPS / entry["Name"] / "layout.tmj", self.terrain)
        with self.assertRaises(ForgeError) as failure:
            check(self.project)
        self.assertIn("CopperLookout:", str(failure.exception))
        self.assertIn("JuniperGlen:", str(failure.exception))


if __name__ == '__main__':
    unittest.main()
