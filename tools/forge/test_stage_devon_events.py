import unittest

from stage_devon_events import bind_actor, encounter


class StageEventsTests(unittest.TestCase):
    def setUp(self):
        self.actor = {"local_id": "GUIDE", "script": "Guide"}
        self.trigger = {"script": "Step", "x": 4, "y": 7, "var": "VAR_TRIP", "var_value": "1"}
        tail = [{"code": "message", "argument": "Greeting"},
                {"code": "setVar", "argument": "VAR_TRIP", "value": 2},
                {"code": "releaseAll"}, {"code": "end"}]
        self.programs = {
            "Guide": {"operations": [{"code": "lockAll"}, {"code": "facePlayer"}, *tail]},
            "Step": {"operations": [{"code": "lockAll"},
                     {"code": "applyMovement", "target": "GUIDE",
                      "argument": "Common_Movement_WalkInPlaceFasterRight"},
                     {"code": "applyMovement", "target": "PLAYER",
                      "argument": "Common_Movement_WalkInPlaceFasterLeft"},
                     {"code": "waitMovement"}, *tail]}}

    def test_both_entries_keep_the_same_dialogue_and_progression(self):
        direct, step = encounter(self.actor, self.trigger, self.programs)
        self.assertNotIn("step", direct["story"])
        self.assertEqual({"at": {"x": 4, "y": 7}, "variable": "VAR_TRIP", "value": 1},
                         step["story"]["step"])
        self.assertEqual(direct["actions"][1:], step["actions"][1:])
        self.assertEqual("Greeting", step["actions"][1]["textId"])
        self.assertEqual(2, step["actions"][2]["value"])
        self.assertEqual([("GUIDE", [], "right"), ("PLAYER", [], "left")],
                         [(m["actor"], m["path"], m["finishFacing"])
                          for m in step["actions"][0]["movements"]])

    def test_changed_source_cannot_silently_lose_an_operation(self):
        self.programs["Step"]["operations"].insert(2, {"code": "delay"})
        with self.assertRaises(ValueError):
            list(encounter(self.actor, self.trigger, self.programs))

    def test_cut_binding_keeps_event_and_flag_names(self):
        events = [{"id": "tree", "then": [{"actor": "tree", "flag": "tree"}]}]
        bind_actor(events, "tree", "LOCALID_2")
        self.assertEqual([{"id": "tree", "then": [{"actor": "LOCALID_2", "flag": "tree"}]}], events)
