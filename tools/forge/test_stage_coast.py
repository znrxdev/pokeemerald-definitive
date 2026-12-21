import unittest
from contextlib import redirect_stdout
from io import StringIO
from coast_gym import roster
from coast_cave import attach_floor_drops, steven_event
from stage_coast import dialogue, steps, travel
from pathlib import Path
from tempfile import TemporaryDirectory


class CoastalTravelTests(unittest.TestCase):
    def test_camera_stays_in_departure_frame_in_both_directions(self):
        layout = {"port": (0, 0, 5, 3), "sea": (0, 3, 5, 8), "island": (2, 11, 3, 4)}
        commands = ["walk_down"] * 2 + ["walk_faster_down"] * 8
        outward = list(travel(commands, (3, 2), "port", layout))
        self.assertEqual([32, 32], [pan["durationTicks"] for pan in outward])
        self.assertEqual(["sea", "island"], [pan["connectedMap"] for pan in outward])
        inward = list(travel(["walk_fast_up"] * 10, (3, 12), "island", layout))
        self.assertEqual({"x": 1, "y": -9}, inward[0]["position"])
        self.assertEqual("port", inward[0]["connectedMap"])

    def test_missing_or_unsupported_movement_is_not_dropped(self):
        layout = {"port": (0, 0, 2, 2)}
        for command in ("walk_up", "jump_right"):
            with self.assertRaises(ValueError):
                list(travel([command], (0, 0), "port", layout))
        with TemporaryDirectory() as temp:
            root = Path(temp)
            path = root / "data/maps/Harbor/scripts.inc"
            path.parent.mkdir(parents=True)
            path.write_text("Harbor_Movement_Out:\n walk_down @ note\n step_end\n")
            self.assertEqual(["walk_down"], steps(root, "Harbor", "Out"))
            path.write_text("Harbor_Movement_Out:\n walk_down\n")
            with self.assertRaises(ValueError):
                steps(root, "Harbor", "Out")

    def test_dialogue_preserves_substitutions_and_splits_long_pages(self):
        text = "Hello, {PLAYER}!\x1b" + "a" * 70 + "\fNext"
        self.assertEqual(["Hello, {PLAYER}!", "a" * 70, "Next"], [a["text"] for a in dialogue(text)])

class IslandEventTests(unittest.TestCase):
    def test_level_move_variant_keeps_leader_team_levels_and_berry(self):
        with redirect_stdout(StringIO()):
            source = list(roster(False))
            playable = list(roster(True))
        self.assertEqual(7, len(playable))
        for original, variant in zip(source, playable, strict=True):
            self.assertEqual(original["id"], variant["id"])
            self.assertEqual(original["rewardMoney"], variant["rewardMoney"])
            for before, after in zip(original["party"], variant["party"], strict=True):
                self.assertEqual({k: v for k, v in before.items() if k != "moves"},
                                 {k: v for k, v in after.items() if k != "moves"})
                self.assertTrue(1 <= len(after["moves"]) <= 4)
                self.assertTrue({67, 264}.isdisjoint(after["moves"]))
        leader = next(t for t in playable if t["id"] == "dewford-brawly")
        self.assertEqual([16, 16, 19], [m["level"] for m in leader["party"]])
        self.assertIn("heldItem", leader["party"][-1])

    def test_bag_full_stops_before_departure_and_retry_skips_letter(self):
        actions = steven_event("visitor", lambda key: [{"action": "say", "text": key}])
        delivery = actions[1]
        self.assertFalse(delivery["value"])
        self.assertEqual(["removeItem", "setFlag"], [op["action"] for op in delivery["then"][-2:]])
        self.assertEqual(delivery["flag"], delivery["then"][-1]["flag"])
        gift = next(op for op in actions if op["action"] == "giveItem")
        self.assertEqual("end", gift["ifFull"][-1]["action"])
        self.assertEqual("steven-left", actions[-1]["flag"])

class FragileFloorTests(unittest.TestCase):
    def test_binds_verified_floor_without_opening_foreign_or_blocked_cells(self):
        upper = dict(width=3, height=1, terrain=["blocked", "blocked", "blocked"])
        lower = dict(id="MAP_LOWER", width=3, height=1, terrain=["walk", "blocked", "walk"])
        layout = dict(Width=3, Height=1, Metatiles=[dict(Id=1, Behavior=210), dict(Id=2, Behavior=208)],
                      Cells=[dict(X=x, Y=0, Collision=collision, MetatileId=tile)
                             for x, (tile, collision) in enumerate([(1, 0), (2, 0), (1, 1)])])
        self.assertEqual(1, attach_floor_drops(upper, lower, layout, 210))
        self.assertEqual(["walk", "blocked", "blocked"], upper["terrain"])
        self.assertEqual([dict(at=dict(x=0, y=0), map="MAP_LOWER", arrival=dict(x=0, y=0),
                               crossing=dict(mode="cycling", bike="mach", minimumSpeed=3, continuous=True))], upper["floorDrops"])

    def test_rejects_unsafe_landing_without_partial_mutation(self):
        upper = dict(width=2, height=1, terrain=["blocked", "blocked"])
        lower = dict(id="MAP_LOWER", width=2, height=1, terrain=["walk", "blocked"])
        layout = dict(Width=2, Height=1, Metatiles=[dict(Id=1, Behavior=210)],
                      Cells=[dict(X=x, Y=0, Collision=0, MetatileId=1) for x in range(2)])
        with self.assertRaisesRegex(ValueError, "Unsafe floor drop"):
            attach_floor_drops(upper, lower, layout, 210)
        self.assertEqual(["blocked", "blocked"], upper["terrain"])
        self.assertNotIn("floorDrops", upper)
