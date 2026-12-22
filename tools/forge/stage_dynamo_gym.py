"""Bind the existing owner-supplied Forge gym to the private Mauville campaign."""

import argparse
from pathlib import Path
import shutil

from prepare_local_maps import ROOT, build_tools, check_paths, read, run, write
from stage_coast import dialogue, overlay
from stage_dynamo_gym_puzzle import DISABLED, MAP
from stage_dynamo_museum import at

CITY = "MAP_MAUVILLE_CITY"
GYM = "MAP_MAUVILLE_CITY_GYM"
LEADER = "gym-wattson"
DEFEATED = "FLAG_DEFEATED_MAUVILLE_GYM"
RECEIVED = "FLAG_RECEIVED_TM_SHOCK_WAVE"
GYM_VICTORY = 3
SHOCK_WAVE_TM = 615
TRAINERS = ("Shawn", "Vivian", "Ben", "Kirk", "Angelo", "Wattson")


def source_header(source, map_name):
    return read(source / "data/maps" / map_name / "map.json")


def connect_gym(city, gym, source):
    outside = source_header(source, "MauvilleCity")["warp_events"]
    inside = source_header(source, MAP)["warp_events"]
    exterior_index, = [i for i, warp in enumerate(outside) if warp["dest_map"] == GYM]
    exterior = outside[exterior_index]
    interior_index = int(exterior["dest_warp_id"])
    if len(inside) != 2 or any(warp["dest_map"] != CITY or int(warp["dest_warp_id"]) != exterior_index for warp in inside):
        raise ValueError("Review the gym entrance and exit indexes")
    if any(warp["map"] == GYM for warp in city["warps"]) or gym["warps"]:
        raise ValueError("Expected an unlinked gym in this campaign and puzzle project")

    def portal(field, door, index, target, other_index, *, one_way=False):
        x, y = door["x"], door["y"]
        field["terrain"][y * field["width"] + x] = "portal"
        field["warps"].append(dict(id=f"warp-{index}", at=at(x, y), map=target,
                                  destination=f"warp-{other_index}", oneWay=one_way))

    portal(city, exterior, exterior_index, GYM, interior_index)
    for index, door in enumerate(inside):
        portal(gym, door, index, CITY, exterior_index, one_way=index != interior_index)


def roster():
    data = ROOT / "data/generated"
    parties = {entry["symbol"]: entry for entry in read(data / "trainer-metadata-complete.json")["records"]}
    moves = {entry["name"]: entry["id"] for entry in read(data / "move-metadata-012d.json")["records"]}
    items = {entry["Name"]: entry["Id"] for entry in read(data / "berry-items.json")["Items"]}
    rates = {entry["ClassSymbol"]: entry["ClassMoney"] for entry in read(data / "trainer-rewards.json")["Records"]}
    for name in TRAINERS:
        symbol = "TRAINER_" + name.upper() + ("_1" if name == "Wattson" else "")
        trainer = parties[symbol]
        if trainer["doubleBattle"]:
            raise ValueError(f"{symbol} requires a double battle")
        team = []
        for member in trainer["party"]:
            species = member["speciesId"]
            learned = member["moves"]
            if name == "Wattson" and member["species"] == "Voltorb":
                learned = ["Screech" if move == "Self Destruct" else move for move in learned]
            if name == "Wattson" and member["species"] == "Magneton":
                # Its pre-evolution has the reviewed gameplay profile. Keep level and role.
                species = 81
            if name == "Shawn" and not learned:
                learned = {100: ["Spark", "Shock Wave", "Screech"],
                            81: ["Tackle", "Thunder Wave", "Thunderbolt"]}[species]
            if name == "Kirk" and member["species"] == "Voltorb":
                learned = ["Spark" if move == "Charge" else move for move in learned]
            mon = dict(species=species, level=member["level"], moves=[moves[move] for move in learned])
            if member["heldItem"]:
                mon["heldItem"] = items[member["heldItem"]]
            team.append(mon)
        category = trainer["className"]
        rate = rates["TRAINER_CLASS_" + category.upper().replace(" ", "_")]
        yield dict(id="gym-" + name.lower(), name=trainer["name"].title(), className=category,
                   party=team, rewardMoney=4 * rate * team[-1]["level"])


def attach_events(gym, source, tool, output):
    labels = [*(name + phase for name in TRAINERS for phase in ("Intro", "Defeat", "PostBattle")),
              "GymGuideAdvice", "GymGuidePostVictory", "ReceivedDynamoBadge", "ExplainDynamoBadgeTakeThis",
              "ExplainShockWave", "GymStatue", "GymStatueCertified"]
    text_path = output / "gym-dialogues.json"
    prefix = MAP + "_Text_"
    run("dotnet", tool, "dialogues", source, text_path, *(prefix + key for key in labels))
    texts = {line["id"].removeprefix(prefix): line["displayText"] for line in read(text_path)}

    def say(key):
        return dialogue(texts[key])

    def voice(key):
        return "\f".join(page["text"] for page in say(key))

    def defeated(yes, no):
        return dict(action="ifTrainerDefeated", trainer=LEADER, then=yes, otherwise=no)

    def give_tm():
        return [dict(action="giveItem", item=SHOCK_WAVE_TM, quantity=1,
                     ifFull=[dict(action="say", text="Your Bag is full."), dict(action="end")]),
                dict(action="setFlag", flag=RECEIVED), *say("ExplainShockWave")]

    header = source_header(source, MAP)
    for npc in header["object_events"]:
        name = npc["script"].removeprefix(MAP + "_EventScript_")
        identity = "gym-" + name.lower()
        facing = npc["movement_type"].removeprefix("MOVEMENT_TYPE_FACE_").lower()
        actor = dict(id=identity, at=at(npc["x"], npc["y"]), event=identity, facing=facing,
                     tile=None, campaignGraphics=npc["graphics_id"])
        actions = [dict(action="facePlayer", actor=identity)]
        event = dict(id=identity, actions=actions)
        if name == "GymGuide":
            actions.append(defeated(say("GymGuidePostVictory"), say("GymGuideAdvice")))
        elif identity == LEADER:
            event["story"] = dict(flags=[DEFEATED, RECEIVED])
            win = [dict(action="awardBadge", trainer=identity, badge=GYM_VICTORY),
                   dict(action="setFlag", flag=DEFEATED), dict(action="setFlag", flag=DISABLED),
                   *say("ReceivedDynamoBadge"), *say("ExplainDynamoBadgeTakeThis"), *give_tm()]
            fight = [*say("WattsonIntro"), dict(action="trainerBattle", trainer=identity, defeat=voice("WattsonDefeat")),
                     defeated(win, [])]
            after = [dict(action="ifFlag", flag=RECEIVED, value=True,
                          then=say("WattsonPostBattle"), otherwise=give_tm())]
            actions.append(defeated(after, fight))
        elif name in TRAINERS:
            actor["trainerSight"] = dict(trainer=identity, range=int(npc["trainer_sight_or_berry_tree_id"]),
                                         stopAfterBadge=GYM_VICTORY, intro=voice(name + "Intro"), defeat=voice(name + "Defeat"))
            actions.extend(say(name + "PostBattle"))
        else:
            raise ValueError(f"Unreviewed gym actor: {name}")
        gym["actors"].append(actor)
        gym["events"].append(event)

    statues = [row for row in header["bg_events"] if row["script"].endswith("GymStatue")]
    if len(statues) != 2:
        raise ValueError("Review the gym statue events")
    gym["interactPoints"] = [dict(id=f"gym-statue-{i}", at=at(row["x"], row["y"]), event="gym-statue")
                             for i, row in enumerate(statues)]
    gym["events"].append(dict(id="gym-statue", actions=[defeated(say("GymStatueCertified"), say("GymStatue"))]))


def stage(base, puzzle, source, manifest, output):
    for path in (base, puzzle, source):
        check_paths(path, output)
    output.mkdir(parents=True)
    (output / ".gitignore").write_text("*\n", encoding="ascii")
    workspace = output / "project"
    shutil.copytree(base, workspace)
    project_path = workspace / "project.json"
    project = read(project_path)
    gym_project = read(puzzle / "project.json")
    gym, = [field for field in gym_project["maps"] if field["id"] == GYM]
    city, = [field for field in project["maps"] if field["id"] == CITY]
    if any(field["id"] == GYM for field in project["maps"]) or not gym.get("cellVariants"):
        raise ValueError("Start from the active campaign and the checked switch project")
    sheet, = [sheet for sheet in gym_project["tilesets"] if sheet["id"] == gym["tileset"]]
    image = Path(sheet["image"])
    if image.is_absolute() or ".." in image.parts or (workspace / image).exists():
        raise ValueError("Unexpected gym atlas path")
    (workspace / image).parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(puzzle / image, workspace / image)
    project["maps"].append(gym)
    project["tilesets"].append(sheet)
    project.setdefault("trainers", []).extend(roster())
    connect_gym(city, gym, source)
    tools = build_tools()
    attach_events(gym, source, tools["events"], output)
    write(project_path, project)
    print(run("dotnet", tools["forge"], "world", "validate", "--project", project_path, "--json"))
    package = output / "package"
    print(run("dotnet", tools["forge"], "content", "build", "--project", project_path, "--output", package, "--json"))
    overlay(package, manifest, output)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for option in ("base", "puzzle", "source", "manifest", "output"):
        parser.add_argument("--" + option, type=lambda value: Path(value).resolve(), required=True)
    args = parser.parse_args()
    stage(args.base, args.puzzle, args.source, args.manifest, args.output)
