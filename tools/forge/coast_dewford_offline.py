"""Mount the second Dewford home; the Center's upper floor stays outside the campaign."""
import subprocess

from prepare_local_maps import read, sha

OFFLINE_INTERIORS = ("DewfordTown_House2",)
HOUSE_TEXT = "DewfordTown_House2_Text_BrawlySoCool"


def add_offline_interiors(project, source, offline_source, output, event_tool, dialogue):
    name, = OFFLINE_INTERIORS
    header = read(source / "data/maps" / name / "map.json")
    field = next(m for m in project["maps"] if m["id"] == header["id"])
    field["name"] = "Dewford House"
    field["campaignRegion"] = header["region_map_section"]
    path = f"data/maps/{name}/scripts.inc"
    texts_path = output / "dewford-offline-dialogue.json"
    subprocess.run(["dotnet", event_tool, "dialogues", offline_source, texts_path, HOUSE_TEXT], check=True)
    line, = read(texts_path)
    if line["id"] != HOUSE_TEXT or line["sourcePath"] != path or sha(source / path) != line["sourceSha256"].lower():
        raise ValueError("Dewford house dialogue differs from the reviewed source")
    for entry in header["object_events"]:
        label = entry["script"]
        identity = label.rsplit("_", 1)[1].lower()
        direction = entry["movement_type"].removeprefix("MOVEMENT_TYPE_FACE_").lower()
        field["actors"].append(dict(id=identity, at=dict(x=entry["x"], y=entry["y"]), event=identity,
                                    facing=direction if direction in {"up", "down", "left", "right"} else "down",
                                    tile=None, campaignGraphics=entry["graphics_id"]))
        actions = [dict(action="facePlayer", actor=identity)]
        if label == "DewfordTown_House2_EventScript_Boy":
            actions.extend(dialogue(line["displayText"]))
        elif label == "DewfordTown_House2_EventScript_Man":
            actions.append(dict(action="say", text="The Silk Scarf gift is unavailable in this edition."))
        else:
            raise ValueError("Unexpected actor in Dewford's second home: " + label)
        field["events"].append(dict(id=identity, actions=actions))
