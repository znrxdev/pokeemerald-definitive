"""Mount the two Dewford interiors whose offline portions are playable."""
import subprocess

from prepare_local_maps import read, sha

OFFLINE_INTERIORS = ("DewfordTown_House2", "DewfordTown_PokemonCenter_2F")

HOUSE_TEXT = "DewfordTown_House2_Text_BrawlySoCool"
WIRELESS_TEXT = "CableClub_Text_ExplainWirelessClub"
CENTER_TEXT_SOURCE = "data/text/cable_club.inc"
NURSE_SCRIPTS = {
    "Common_EventScript_UnionRoomAttendant": "The Union Room requires wireless connectivity. It is unavailable in this edition.",
    "Common_EventScript_WirelessClubAttendant": "I can explain the Wireless Club. Wireless services are unavailable in this edition.",
    "Common_EventScript_DirectCornerAttendant": "Link trades and battles are unavailable in this edition.",
}


def add_offline_interiors(project, source, offline_source, output, event_tool, dialogue):
    maps = {field["id"]: field for field in project["maps"]}
    house_name, center_name = OFFLINE_INTERIORS
    paths = {
        "data/maps/" + house_name + "/scripts.inc": source / "data/maps" / house_name / "scripts.inc",
        CENTER_TEXT_SOURCE: offline_source / CENTER_TEXT_SOURCE,
    }
    texts_path = output / "dewford-offline-dialogue.json"
    subprocess.run(["dotnet", event_tool, "dialogues", offline_source, texts_path, HOUSE_TEXT, WIRELESS_TEXT],
                   check=True)
    lines = {}
    for line in read(texts_path):
        path = paths[line["sourcePath"]]
        if sha(path) != line["sourceSha256"].lower():
            raise ValueError("Dewford dialogue changed: " + line["sourcePath"])
        lines[line["id"]] = dialogue(line["displayText"])
    if set(lines) != {HOUSE_TEXT, WIRELESS_TEXT}:
        raise ValueError("Expected both reviewed offline dialogues")

    for name in OFFLINE_INTERIORS:
        header = read(source / "data/maps" / name / "map.json")
        field = maps[header["id"]]
        field["name"] = "Dewford Pokémon Center 2F" if name == center_name else "Dewford House"
        field["campaignRegion"] = header["region_map_section"]
        for entry in header["object_events"]:
            label = entry["script"]
            if label == "CableClub_EventScript_MysteryGiftMan":
                if entry["flag"] != "FLAG_HIDE_POKEMON_CENTER_2F_MYSTERY_GIFT_MAN":
                    raise ValueError("Unexpected gift courier visibility")
                # No eligible gift can be received in the offline campaign.
                continue
            identity = label.rsplit("_", 1)[1].lower()
            direction = entry["movement_type"].removeprefix("MOVEMENT_TYPE_FACE_").lower()
            field["actors"].append(dict(id=identity, at=dict(x=entry["x"], y=entry["y"]), event=identity,
                                        facing=direction if direction in {"up", "down", "left", "right"} else "down",
                                        tile=None, campaignGraphics=entry["graphics_id"]))
            actions = [dict(action="facePlayer", actor=identity)]
            if label == "DewfordTown_House2_EventScript_Boy":
                actions.extend(lines[HOUSE_TEXT])
            elif label == "DewfordTown_House2_EventScript_Man":
                actions.append(dict(action="say", text="The Silk Scarf gift is unavailable in this edition."))
            else:
                actions.append(dict(action="say", text=NURSE_SCRIPTS[label]))
                if label == "Common_EventScript_WirelessClubAttendant":
                    actions.extend(lines[WIRELESS_TEXT])
            field["events"].append(dict(id=identity, actions=actions))
