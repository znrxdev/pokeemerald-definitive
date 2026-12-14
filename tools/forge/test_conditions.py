"""Contratos de autoría por CLI. Compila tools/Emerald.Forge.Cli en Debug antes de ejecutar."""

import json
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[2]
CLI = ROOT / "tools/Emerald.Forge.Cli/bin/Debug/net8.0/forge.dll"
FIXTURE = ROOT / "tests/fixtures/forge/survey-garden"
MAP = "MAP_FORGE_NATIVE_SEQUENCE"


class ConditionEditingTests(unittest.TestCase):
    def setUp(self):
        self.directory = Path(self.enterContext(tempfile.TemporaryDirectory()))
        self.project = self.directory / "native-campaign.json"
        shutil.copyfile(FIXTURE / self.project.name, self.project)
        shutil.copytree(FIXTURE / "art", self.directory / "art")

    def forge(self, *args, success=True):
        source = [] if args[0] == "catalog" else ["--project", self.project]
        process = subprocess.run(
            ["dotnet", CLI, *args, *source, "--json"],
            capture_output=True, text=True, encoding="utf-8", timeout=30,
        )
        self.assertEqual(process.returncode, 0 if success else 2, process.stdout + process.stderr)
        result = json.loads(process.stdout)
        self.assertEqual(result["ok"], success)
        return result["result"] if success else result["diagnostics"][0]

    def document(self, data):
        path = self.directory / "input.json"
        path.write_text(json.dumps(data), encoding="utf-8")
        return path

    def test_contract_discovery_and_trainer_round_trip(self):
        contracts = self.forge("catalog", "contracts")
        self.assertEqual(contracts["schemaVersion"], 1)
        self.assertIn("ifInsufficient", next(x["fields"] for x in contracts["actions"] if x["id"] == "removeItem"))
        self.assertIn("cancelOption", next(x["fields"] for x in contracts["actions"] if x["id"] == "choice"))
        self.assertEqual(contracts["choice"]["option"], ["id", "text", "actions"])
        self.assertEqual(contracts["choice"]["branchSegment"], "option:<id>")
        self.assertIn("chooseStarter", [x["id"] for x in contracts["actions"]])
        self.assertEqual(contracts["starter"]["map"], "MAP_ROUTE101")
        self.assertIn("itemCount", [x["id"] for x in contracts["conditions"]])
        self.assertIn("greaterThanOrEqual", contracts["comparisons"])
        self.assertEqual(len(contracts["badges"]), 8)
        self.assertIn("TRAINER_MAY_ROUTE_103_TREECKO", self.forge("catalog", "trainers", "route_103")["campaignTrainers"])
        self.assertIn(28, [x["id"] for x in self.forge("catalog", "items", "potion")["items"]])
        info = self.forge("project", "inspect")
        self.assertIn("garden-ranger", info["trainers"])
        trainer = self.forge("project", "trainer", "garden-ranger")
        trainer["party"][0]["level"] = 6
        self.forge("project", "put-trainer", self.document(trainer), "--expected-hash", info["fingerprint"])
        self.assertEqual(self.forge("project", "trainer", "garden-ranger"), trainer)
        before = self.project.read_bytes()
        trainer["party"][0]["level"] = 0
        self.forge("project", "put-trainer", self.document(trainer), success=False)
        self.assertEqual(before, self.project.read_bytes())

    def test_nested_delivery_round_trip_and_actor_rename(self):
        delivery = json.loads((ROOT / "content/authored/events/creekside-delivery.json").read_bytes())
        delivery["id"] = "notice"
        check = delivery["actions"][0]["otherwise"][0]
        check["then"][0]["options"][0]["actions"][0]["actor"] = "guide"
        source = self.document(delivery)
        before = self.project.read_bytes()
        preview = self.forge("map", "put-event", MAP, source, "--dry-run")
        self.assertEqual(before, self.project.read_bytes())
        self.forge("map", "put-event", MAP, source, "--expected-hash", preview["fingerprint"])
        problem = self.forge("map", "put-event", MAP, source, "--expected-hash", preview["fingerprint"], success=False)
        self.assertEqual(problem["code"], "write-conflict")
        no_path = "0/otherwise/0/then/0/option:no/0"
        yes_path = "0/otherwise/0/then/0/option:yes/2/ifInsufficient/0"
        self.forge("map", "set-dialogue", MAP, "notice", yes_path, "Not enough.")
        self.forge("map", "set-dialogue", MAP, "notice", no_path, "Come back anytime.")
        original = self.project.read_bytes()
        diagnostic = self.forge("map", "set-dialogue", MAP, "notice", no_path.replace(":no", ":NO"),
                                "An invalid path.", success=False)
        self.assertEqual(diagnostic["code"], "dialogue-path")
        self.assertEqual(original, self.project.read_bytes())
        actor = self.forge("map", "inspect", MAP)["map"]["actors"][0]
        actor["id"] = "keeper"
        self.forge("map", "put-actor", MAP, self.document(actor), "--previous", "guide")
        notice = self.forge("map", "event", MAP, "notice")
        choice = notice["actions"][0]["otherwise"][0]["then"][0]
        actions = choice["options"][0]["actions"]
        self.assertEqual(actions[0]["actor"], "keeper")
        self.assertEqual(actions[2]["ifInsufficient"][0]["text"], "Not enough.")
        self.assertEqual(choice["cancelOption"], "no")
        self.assertEqual(choice["options"][1]["actions"][0]["text"], "Come back anytime.")
        package = self.forge("content", "build", "--output", self.directory / "package")
        compiled = json.loads(Path(package["manifest"]).read_bytes())["project"]
        self.assertEqual(compiled["maps"][0]["events"][1], notice)

    def test_multi_option_edits_follow_ids_when_reordered(self):
        option = lambda id: {"id": id, "text": id.title(), "actions": [{"action": "say", "text": id.title()}]}
        choice = {
            "action": "choice", "prompt": "Choose a trail.", "cancelOption": "return",
            "options": [option("pond"), option("forest"), option("return")]
        }
        event = {"id": "notice", "actions": [choice]}
        self.forge("map", "put-event", MAP, self.document(event))
        choice["options"].reverse()
        self.forge("map", "put-event", MAP, self.document(event))
        self.forge("map", "set-dialogue", MAP, "notice", "0/option:pond/0", "This way.")
        saved = self.forge("map", "event", MAP, "notice")["actions"][0]
        self.assertEqual(saved["cancelOption"], "return")
        self.assertEqual([x["id"] for x in saved["options"]], ["return", "forest", "pond"])
        self.assertEqual([x["actions"][0]["text"] for x in saved["options"]], ["Return", "Forest", "This way."])
        before = self.project.read_bytes()
        choice["cancelOption"] = "unknown"
        self.forge("map", "put-event", MAP, self.document(event), success=False)
        self.assertEqual(before, self.project.read_bytes())

    def test_malformed_edits_leave_the_file_intact(self):
        before = self.project.read_bytes()
        for condition in ({"type": "all", "conditions": []}, {"type": "hasBadge", "badge": 9},
                          {"type": "flag", "flag": "gate", "lostProperty": 4}, {"type": "unknown"}):
            proposal = {"id": "notice", "actions": [{"action": "if", "condition": condition, "then": []}]}
            self.forge("map", "put-event", MAP, self.document(proposal), success=False)
        wrong_map = {"id": "notice", "actions": [{"action": "chooseStarter"}]}
        problem = self.forge("map", "put-event", MAP, self.document(wrong_map), success=False)
        self.assertEqual(problem["code"], "starter-rescue-context")
        entry = {"visitedFlag": "FLAG_VISITED", "placements": [], "variables": []}
        self.forge("map", "entry", MAP, self.document(entry), success=False)
        self.assertEqual(before, self.project.read_bytes())


if __name__ == "__main__":
    unittest.main()
