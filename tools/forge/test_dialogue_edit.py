"""Prueba el contrato público de la CLI. Compila antes tools/Emerald.Forge.Cli en Debug."""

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


class DialogueEditingTests(unittest.TestCase):
    def setUp(self):
        directory = Path(self.enterContext(tempfile.TemporaryDirectory()))
        self.project = directory / "native-campaign.json"
        shutil.copyfile(FIXTURE / self.project.name, self.project)
        shutil.copytree(FIXTURE / "art", directory / "art")

    def forge(self, *args, success=True):
        result = subprocess.run(
            ["dotnet", CLI, *args, "--project", self.project, "--json"],
            capture_output=True, text=True, encoding="utf-8", timeout=30,
        )
        self.assertEqual(result.returncode, 0 if success else 2, result.stdout + result.stderr)
        response = json.loads(result.stdout)
        self.assertEqual(response["ok"], success)
        return response["result"] if success else response["diagnostics"][0]

    def test_edits_one_dialogue_and_keeps_all_other_actions(self):
        before = self.project.read_bytes()
        # El fixture omite valores por defecto. Comparamos las dos revisiones serializadas con el mismo contrato.
        baseline = self.forge("content", "build", "--output", self.project.parent / "baseline")
        expected = json.loads(Path(baseline["manifest"]).read_bytes())["project"]
        args = ("map", "set-dialogue", MAP, "trial", "3", "First page.\n\nSecond page.")
        preview = self.forge(*args, "--dry-run")
        self.assertEqual(self.project.read_bytes(), before)
        self.forge(*args, "--expected-hash", preview["fingerprint"])
        self.forge("map", "set-dialogue", MAP, "trial", "9/ifFull/0", "No room.")
        self.forge("map", "set-dialogue", MAP, "notice", "0/otherwise/0", "Come on in.")
        events = expected["maps"][0]["events"]
        events[0]["actions"][3]["text"] = "First page.\fSecond page."
        events[0]["actions"][9]["ifFull"][0]["text"] = "No room."
        events[1]["actions"][0]["otherwise"][0]["text"] = "Come on in."
        self.assertEqual(json.loads(self.project.read_bytes()), expected)
        package = self.forge("content", "build", "--output", self.project.parent / "package")
        self.assertEqual(json.loads(Path(package["manifest"]).read_bytes())["project"], expected)

    def test_rejects_bad_paths_bad_content_and_stale_revision_without_writing(self):
        before = self.project.read_bytes()
        for path in ("0", "3/then/0", "9/ifFull/25", "-2", "3/"):
            with self.subTest(path=path):
                problem = self.forge("map", "set-dialogue", MAP, "trial", path, "Oops", success=False)
                self.assertEqual(problem["location"], f"maps/{MAP}/events/trial/{path}")
        problem = self.forge("map", "set-dialogue", MAP, "trial", "3", "x" * 85, success=False)
        self.assertEqual(problem["location"], f"maps/{MAP}/events/trial/3")
        problem = self.forge("map", "set-dialogue", MAP, "trial", "3", "Oops",
                             "--expected-hash", "0" * 64, success=False)
        self.assertEqual(problem["code"], "write-conflict")
        self.assertEqual(self.project.read_bytes(), before)

    def test_newer_project_fields_are_not_silently_dropped(self):
        data = json.loads(self.project.read_bytes())
        data["maps"][0]["events"][0]["futureOption"] = True
        self.project.write_text(json.dumps(data), encoding="utf-8")
        before = self.project.read_bytes()
        error = self.forge("map", "set-dialogue", MAP, "trial", "3", "Oops", success=False)
        self.assertEqual(error["code"], "invalid-json")
        self.assertEqual(self.project.read_bytes(), before)

    def test_linked_text_keeps_script_identity_and_scroll_controls(self):
        data = json.loads(self.project.read_bytes())
        area = data["maps"][0]
        area["campaignBase"] = "SurveyGarden"
        # Las conversaciones enlazadas pertenecen a mapas con actores del catálogo de la campaña.
        for actor in area["actors"]:
            actor.pop("tile")
            actor["campaignGraphics"] = "OBJ_EVENT_GFX_GIRL_3"
        entry = area["events"][1]
        entry.update(campaignScript="GuideScript", campaignDialogue="GuideText",
                     actions=[{"action": "say", "text": "Hello."}])
        self.project.write_text(json.dumps(data), encoding="utf-8")
        self.forge("map", "set-dialogue", MAP, entry["id"], "0", "A.\nB.\n\nC.\\lD.")
        entry["actions"][0]["text"] = r"A.\nB.\pC.\lD."
        self.assertEqual(json.loads(self.project.read_bytes())["maps"][0]["events"][1], entry)


if __name__ == "__main__":
    unittest.main()
