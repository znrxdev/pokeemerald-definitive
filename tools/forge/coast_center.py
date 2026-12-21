"""Attach a privately imported 1F clinic and its original surface doors."""
from prepare_local_maps import ROOT, read, sha
from coast_hall import mount_imported_map

CENTER = "DewfordTown_PokemonCenter_1F"


def add_center(project, imported, output, manifest, report, ask, dialogue):
    center = next(m for m in project["maps"] if m["id"] == "MAP_DEWFORD_TOWN_POKEMON_CENTER_1F")
    center["campaignBase"] = CENTER
    mount_imported_map(imported, output, manifest, CENTER)
    layout = read(imported / "catalogue/Imported" / CENTER / "map.json")
    details = report["maps"][CENTER]
    key = "events" if details["events"] else "partial"
    path = imported / "events" / CENTER / (key + ".json")
    if sha(path) != details[key]["sha256"]:
        raise ValueError("Changed Center event bundle")
    bundle = read(path)
    shared = read(ROOT / "src/Emerald.Godot/Events/petalburg-center-002.json")
    messages = {d["id"]: d["displayText"] for d in bundle["dialogues"] + shared["dialogues"]}
    events = {entry["id"]: entry["program"] for entry in bundle["events"]}

    def say(key):
        return dialogue(messages[key])

    for i, npc in enumerate(layout["Header"]["object_events"], 1):
        label = npc["script"]
        actor = dict(id=npc.get("local_id", f"LOCALID_{i}"), at=dict(x=npc["x"], y=npc["y"]),
                     facing="down", tile=None, event=label, campaignGraphics=npc["graphics_id"])
        if npc["graphics_id"] == "OBJ_EVENT_GFX_NURSE":
            accept = [*say("gText_IllTakeYourPkmn"), dict(action="closeDialogue"),
                      dict(action="healParty", nurse=actor["id"]), *say("gText_RestoredPkmnToFullHealth")]
            actions = [*ask(say("gText_WouldYouLikeToRestYourPkmn"), accept, []),
                       *say("gText_WeHopeToSeeYouAgain")]
        else:
            message, = (op["argument"] for op in events[label]["operations"] if op["code"] == "message")
            actions = [dict(action="facePlayer", actor=actor["id"]), *say(message)]
            if npc["movement_type"] == "MOVEMENT_TYPE_WANDER_LEFT_AND_RIGHT":
                actor["movement"] = dict(kind="wanderHorizontal", rangeX=npc["movement_range_x"],
                                         rangeY=npc["movement_range_y"])
            else:
                actor["facing"] = npc["movement_type"].removeprefix("MOVEMENT_TYPE_FACE_").lower()
        center["actors"].append(actor)
        center["events"].append(dict(id=label, actions=actions))
