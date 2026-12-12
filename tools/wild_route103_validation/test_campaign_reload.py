"""Cases that are awkward to time reliably on the private graphical desktop."""
import unittest

from verify_new_game import check_restored_campaign


def receipt(process, seconds, host):
    return {
        "process": process,
        "identity": {"OriginalTrainerId": 1},
        "state": {"Actors": [{"X": 10}]},
        "campaign": {
            "Clock": {"Configured": True, "MinutesOfDay": (seconds // 60) % 1440},
            "Scene": "Field",
        },
        "clock": {"Configured": True, "AbsoluteSeconds": seconds, "HostUtcSeconds": host},
        "rng": {"Counter": 42},
        "saveSha256": "same-file",
        "fingerprint": "same-state",
        "loadedFingerprint": "same-state",
    }


class CampaignReloadTests(unittest.TestCase):
    def setUp(self):
        self.saved = receipt(1, 86399, 100000)
        self.loaded = receipt(2, 86401, 100002)

    def test_elapsed_time_can_cross_midnight(self):
        check_restored_campaign(self.saved, self.loaded)

    def test_one_second_drift_fails_even_in_the_same_displayed_minute(self):
        self.loaded["clock"]["AbsoluteSeconds"] += 1
        with self.assertRaises(AssertionError):
            check_restored_campaign(self.saved, self.loaded)

    def test_display_must_agree_with_absolute_time(self):
        self.loaded["campaign"]["Clock"]["MinutesOfDay"] = 1439
        with self.assertRaises(AssertionError):
            check_restored_campaign(self.saved, self.loaded)

    def test_scene_and_actor_changes_are_still_detected(self):
        self.loaded["campaign"]["Scene"] = "Intro"
        with self.assertRaises(AssertionError):
            check_restored_campaign(self.saved, self.loaded)
        self.loaded["campaign"]["Scene"] = self.saved["campaign"]["Scene"]
        self.loaded["state"]["Actors"][0]["X"] -= 1
        with self.assertRaises(AssertionError):
            check_restored_campaign(self.saved, self.loaded)

    def test_legacy_receipts_require_identical_displayed_time(self):
        del self.saved["clock"], self.loaded["clock"]
        with self.assertRaises(AssertionError):
            check_restored_campaign(self.saved, self.loaded)
        self.loaded["campaign"]["Clock"] = self.saved["campaign"]["Clock"].copy()
        check_restored_campaign(self.saved, self.loaded)


if __name__ == "__main__":
    unittest.main()
