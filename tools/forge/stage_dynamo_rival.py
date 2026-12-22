"""Adapt the owner-provided Route 110 rival data into a private Forge project."""

import argparse
from pathlib import Path
import re
import shutil

from prepare_local_maps import build_tools, check_paths, read, run, write
from stage_coast import dialogue, steps


ROUTE = "Route110"
MAP_ID = "MAP_ROUTE110"
TRIAL = "route110-rival"
STAGE = "route110-rival-state"
HIDDEN = "rival-cinematic-only"
STARTERS = ("Treecko", "Torchic", "Mudkip")
PARTY_SPECIES = {
    "Wingull": (278, [45, 55, 33]),
    "Lombre": (271, [71, 45, 33]),
    "Slugma": (218, [52, 106, 33]),
    "Grovyle": (253, [1, 43, 71]),
    "Combusken": (256, [10, 45, 52]),
    "Marshtomp": (259, [33, 45, 55]),
}


def trainer(source_party, name, choice):
    symbol = f"TRAINER_{name.upper()}_ROUTE_110_{choice.upper()}"
    match = re.search(rf"(?m)^=== {symbol} ===\s*\n(.+?)(?=^===|\Z)", source_party, re.DOTALL)
    if match is None or "Double Battle: No" not in match[1]:
        raise ValueError("Missing single trainer in owner handoff: " + symbol)
    party = []
    for species, level in re.findall(r"(?m)^(\w+)\nLevel: (\d+)$", match[1]):
        identity, moves = PARTY_SPECIES[species]
        party.append(dict(species=identity, level=int(level), moves=moves))
    if len(party) != 3:
        raise ValueError("Review the changed rival team: " + symbol)
    return dict(id=f"route110-{name.lower()}-{choice.lower()}", name=name, className="Rival",
                rewardMoney=party[-1]["level"] * 32, party=party)


def step_action(actor, segments):
    return dict(action="move", actor=actor, path=[
        dict(direction=direction, tiles=length) for direction, length in segments])


def approach(source, actor, index):
    commands = steps(source, ROUTE, f"RivalApproachPlayer{index}")
    segments = []
    finish = "down"
    for command in commands:
        if command == "walk_in_place_faster_down":
            continue
        match = re.fullmatch(r"walk_(up|down|left|right)", command)
        if not match:
            raise ValueError("Review changed rival approach: " + command)
        segments.append((match[1], 1))
    return [step_action(actor, segments), dict(action="face", actor=actor, direction=finish)]


def rival_actions(source, name, index, lines, trainers):
    actor = f"rival-{name.lower()}"
    def say(suffix):
        return dialogue(lines[f"{ROUTE}_Text_{name}{suffix}"])

    challenge = [dict(action="end")]
    for choice_index in reversed(range(len(STARTERS))):
        choice = STARTERS[choice_index]
        identity = f"route110-{name.lower()}-{choice.lower()}"
        assert identity in trainers
        battle = dict(action="trainerBattle", trainer=identity, defeat="\f".join(p["text"] for p in say("Defeated")))
        challenge = [dict(action="ifVariable", variable="$starterChoice", value=choice_index,
                          then=[battle], otherwise=challenge)]
    return [
        dict(action="setActorPosition", actor=actor, position=dict(x=34, y=54), facing="down"),
        dict(action="setActorVisible", actor=actor, visible=True),
        dict(action="emote", actor=actor),
        *approach(source, actor, index),
        dict(action="facePlayer", actor=actor),
        dict(action="face", actor="PLAYER", direction="up"),
        *say("LetsBattle"), *challenge, *say("TakeThis"),
        dict(action="giveItem", item=712, quantity=1, ifFull=[
            dict(action="say", text="There is no room in your Bag."), dict(action="end")]),
        *say("ExplainItemfinder"),
        step_action(actor, [("up", 6)]) | dict(speed="fast"),
        dict(action="setActorVisible", actor=actor, visible=False),
        dict(action="setVariable", variable=STAGE, value=1),
    ]


def attach_rival(project, source, events_tool, output):
    field, = [field for field in project["maps"] if field["id"] == MAP_ID]
    header = read(source / "data/maps" / ROUTE / "map.json")
    triggers = sorted((row for row in header["coord_events"] if row.get("var") == "VAR_ROUTE110_STATE"),
                      key=lambda row: row["x"])
    if len(triggers) != 3 or [row["script"].rsplit("Trigger", 1)[-1] for row in triggers] != ["1", "2", "3"]:
        raise ValueError("Review changed rival triggers")
    if any(event["id"].startswith(TRIAL) for event in field["events"]):
        raise ValueError("The route already has rival events")
    labels = [f"{ROUTE}_Text_{rival}{suffix}" for rival in ("May", "Brendan")
              for suffix in ("LetsBattle", "Defeated", "TakeThis", "ExplainItemfinder")]
    extracted = output / "route110-rival-dialogue.json"
    run("dotnet", events_tool, "dialogues", source, extracted, *labels)
    texts = {item["id"]: item["displayText"] for item in read(extracted)}
    party_file = (source / "src/data/trainers.party").read_text(encoding="utf-8")
    trainers = [trainer(party_file, rival, choice) for rival in ("May", "Brendan") for choice in STARTERS]
    project.setdefault("trainers", []).extend(trainers)
    keys = {entry["id"] for entry in trainers}

    for rival, x in (("May", 33), ("Brendan", 35)):
        field["actors"].append(dict(id=f"rival-{rival.lower()}", at=dict(x=x, y=54), facing="down",
                                    tile=None, event="rival-cinematic", visibleWhen=dict(flag=HIDDEN, value=True),
                                    campaignGraphics=f"OBJ_EVENT_GFX_{rival.upper()}_NORMAL"))
    field["events"].append(dict(id="rival-cinematic", actions=[dict(action="end")]))
    for index, row in enumerate(triggers, 1):
        name = f"{TRIAL}-{index}"
        events = dict(action="ifVariable", variable="$playerGender", value=0,
                      then=rival_actions(source, "May", index, texts, keys),
                      otherwise=rival_actions(source, "Brendan", index, texts, keys))
        field["events"].append(dict(id=name, actions=[
            dict(action="ifFlag", flag="route110-aqua-cleared", value=True, then=[events])]))
        field.setdefault("stepTriggers", []).append(dict(id=name, at=dict(x=row["x"], y=row["y"]),
                                                         event=name, variable=STAGE, value=0))


def stage(project_dir, source, output):
    for path in (project_dir, source):
        check_paths(path, output)
    output.mkdir(parents=True)
    (output / ".gitignore").write_text("*\n", encoding="ascii")
    workspace = output / "project"
    shutil.copytree(project_dir, workspace)
    project_file = workspace / "project.json"
    project = read(project_file)
    tools = build_tools()
    attach_rival(project, source, tools["events"], output)
    write(project_file, project)
    print(run("dotnet", tools["forge"], "world", "validate", "--project", project_file, "--json"))
    print(run("dotnet", tools["forge"], "content", "build", "--project", project_file,
              "--output", output / "package", "--json"))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for option in ("project", "source", "output"):
        parser.add_argument("--" + option, type=lambda value: Path(value).resolve(), required=True)
    args = parser.parse_args()
    stage(args.project, args.source, args.output)
