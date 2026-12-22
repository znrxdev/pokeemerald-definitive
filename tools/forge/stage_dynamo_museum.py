"""Compose the supplied Museum events and connect them to the private campaign."""

import argparse
from pathlib import Path
import re
import shutil

from prepare_local_maps import build_tools, check_paths, read, run, write
from stage_coast import ask, dialogue, flag, mark, overlay
from stage_dynamo_shipyard import DOCK, REJECTED, check_source


LOWER = "SlateportCity_OceanicMuseum_1F"
UPPER = "SlateportCity_OceanicMuseum_2F"
CITY = "MAP_SLATEPORT_CITY"
DELIVERED = "FLAG_DELIVERED_DEVON_GOODS"
FEE = "museum-admitted"
OPEN = "museum-queue-cleared"
COMPLETE = "museum-delivered"
PARTS = 733
SCENE = "museum-scene-actor"


def at(x, y):
    return dict(x=x, y=y)


def face(actor, direction):
    return dict(action="face", actor=actor, direction=direction)


def visible(actor, value):
    return dict(action="setActorVisible", actor=actor, visible=value)


def move(actor, *segments, **options):
    return dict(action="move", actor=actor,
                path=[dict(direction=direction, tiles=count) for direction, count in segments], **options)


def place(actor, x, y, facing="down"):
    return dict(action="setActorPosition", actor=actor, position=at(x, y), facing=facing)


def value(key, number):
    return dict(action="setVariable", variable=key, value=number)


def condition(key, number, yes, no=()):
    return dict(action="ifVariable", variable=key, value=number, then=yes, otherwise=list(no))


def actions_for_label(source, labels, output, events):
    text = output / "museum-dialogues.json"
    run("dotnet", events, "dialogues", source, text, *sorted(labels))
    by_id = {line["id"]: line["displayText"] for line in read(text)}
    return lambda name, key: dialogue(by_id[name + "_Text_" + key])


def museum_fee(field, say):
    accepted = [*say("PleaseEnjoyYourself"), value(FEE, 1)]
    back = [move("PLAYER", ("down", 1))]
    free = [*say("CatchUpWithYourGroup"), value(FEE, 1)]
    insufficient = dict(action="ifFlag", flag=COMPLETE, value=True, then=[*say("NotEnoughMoney"), *back], otherwise=free)
    yes = [dict(action="payMoney", amount=50, ifInsufficient=[insufficient]), *accepted]
    field["stepTriggers"] = []
    for x, side in ((9, "left"), (10, "right")):
        event = "museum-fee-" + side
        # The fee is selected only for an admission attempt from the entrance.
        # A negative choice returns the player to the arrival tile.
        field["events"].append(dict(id=event, actions=[
            face("PLAYER", side), *ask(say("WouldYouLikeToEnter"), yes, back)
        ]))
        field["stepTriggers"].append(dict(id=event, at=at(x, 7), event=event, variable=FEE, value=0))
    # Admission is reset on each entry from the city. The staircase arrives
    # far from the pay line and does not ask for a second payment on return.


def museum_actor(field, header, symbol, id, x, y, event, visibility=None):
    original, = [actor for actor in header["object_events"] if actor.get("local_id") == symbol]
    actor = dict(id=id, at=at(x, y), event=event, tile=None, facing="down", campaignGraphics=original["graphics_id"])
    if visibility is not None:
        actor["visibleWhen"] = visibility
    field["actors"].append(actor)


def stern_scene(field, header, say):
    stern, first, second, archie = "stern", "museum-grunt-a", "museum-grunt-b", "museum-archie"
    event = "deliver-to-stern"
    local = "LOCALID_OCEANIC_MUSEUM_2F_"
    museum_actor(field, header, local + "CAPT_STERN", stern, 13, 6, event, dict(flag=COMPLETE, value=False))
    for original, id, x, y in (("GRUNT_1", first, 7, 2), ("GRUNT_2", second, 8, 2), ("ARCHIE", archie, 5, 2)):
        museum_actor(field, header, local + original, id, x, y, "museum-scene-actor",
                     dict(flag=SCENE, value=True))
    field["events"].append(dict(id="museum-scene-actor", actions=[dict(action="end")]))

    def say_scene(key):
        return say(UPPER, key)

    def battle(id, label):
        # Read the full supplied line without truncating multi-page defeat text.
        return dict(action="trainerBattle", trainer=id, defeat="\f".join(row["text"] for row in say_scene(label)))

    # The originals spawn on the same staircase and immediately take their first
    # step. Use the first floor cell as the entrance before separating the paths.
    enter_a = [visible(first, True), move(first, ("down", 3), ("right", 3), finishFacing="right")]
    enter_b = [place(second, 6, 2), visible(second, True), move(second, ("down", 4), ("right", 4), finishFacing="right")]
    player_position = [
        condition("$playerFacing", 1, [move("PLAYER", ("left", 1), ("down", 1), finishFacing="left")]),
        condition("$playerFacing", 3, [move("PLAYER", ("up", 1), ("left", 2), ("down", 1), finishFacing="left")]),
        face("PLAYER", "left"),
    ]
    handoff = [
        *say_scene("SternThankYouForSavingUs"),
        dict(action="removeItem", item=PARTS, quantity=1,
             ifInsufficient=[dict(action="say", text="The Devon Parts are missing.")]),
        *say_scene("SternIveGotToGo"),
        dict(action="fadeScreen", out=True),
        dict(action="healParty"), visible(stern, False),
        mark(COMPLETE), mark("route110-aqua-cleared"),
        mark("FLAG_HIDE_ROUTE_110_TEAM_AQUA"), mark(DELIVERED),
        mark("FLAG_HIDE_SLATEPORT_CITY_OCEANIC_MUSEUM_AQUA_GRUNTS"),
        dict(action="setFlag", flag="FLAG_HIDE_ROUTE_116_DEVON_EMPLOYEE", value=False),
        mark("FLAG_HIDE_RUSTBORO_CITY_DEVON_CORP_3F_EMPLOYEE"),
        dict(action="fadeScreen", out=False),
    ]
    scene = [
        dict(action="facePlayer", actor=stern), *say_scene("ThankYouForTheParts"),
        dict(action="sceneMusic", track="MUS_ENCOUNTER_AQUA"),
        *enter_a, *enter_b,
        *say_scene("WellTakeThoseParts"), face(stern, "left"),
        *say_scene("SternWhoAreYou"), *say_scene("WereTeamAqua"),
        move(second, ("right", 1)), *player_position,
        battle("museum-grunt-1", "Grunt1Defeat"), *say_scene("BossGoingToBeFurious"),
        move(second, ("left", 1), finishFacing="right"),
        move(first, ("right", 1)), *say_scene("LetMeTakeCareOfThis"),
        battle("museum-grunt-2", "Grunt2Defeat"),
        move(first, ("left", 1), finishFacing="right"),
        *say_scene("MeddlingKid"),
        place(archie, 6, 2), visible(archie, True),
        move(archie, ("down", 4), ("right", 3)),
        *say_scene("CameToSeeWhatsTakingSoLong"),
        move(second, ("down", 1), finishFacing="up"),
        move(archie, ("right", 2)),
        *say_scene("ArchieWarning"), dict(action="sceneMusic"),
        dict(action="fadeScreen", out=True),
        visible(first, False), visible(second, False), visible(archie, False),
        dict(action="fadeScreen", out=False), face("PLAYER", "right"), *handoff,
    ]
    flags = [DELIVERED, "FLAG_HIDE_ROUTE_110_TEAM_AQUA", "FLAG_HIDE_ROUTE_116_DEVON_EMPLOYEE",
             "FLAG_HIDE_RUSTBORO_CITY_DEVON_CORP_3F_EMPLOYEE", "FLAG_HIDE_SLATEPORT_CITY_OCEANIC_MUSEUM_AQUA_GRUNTS"]
    field["events"].append(dict(id=event, story=dict(flags=flags), actions=[
        dict(action="if", condition=dict(type="itemCount", item=PARTS, operator="greaterThan", value=0),
             then=scene, otherwise=[dict(action="say", text="I'm waiting for the Devon Parts.")])
    ]))


def merge_sheet(workspace, project, imported, geometry, field):
    sheet, = [sheet for sheet in geometry["tilesets"] if sheet["id"] == field["tileset"]]
    if not any(existing["id"] == sheet["id"] for existing in project["tilesets"]):
        target = workspace / sheet["image"]
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(imported / sheet["image"], target)
        project["tilesets"].append(sheet)


def connect_museum(city, lower, city_header, lower_header):
    for index, door in enumerate(lower_header["warp_events"][:2]):
        source_index = int(door["dest_warp_id"])
        target = city_header["warp_events"][source_index]
        if target["dest_map"] != lower["id"] or int(target["dest_warp_id"]) != index:
            raise ValueError("Museum entry no longer reciprocates the supplied city header")
        for field, original in ((city, target), (lower, door)):
            field["terrain"][original["y"] * field["width"] + original["x"]] = "portal"
        city["warps"].append(dict(id=f"warp-{source_index}", at=at(target["x"], target["y"]),
                                  map=lower["id"], destination=f"warp-{index}"))
        lower["warps"].append(dict(id=f"warp-{index}", at=at(door["x"], door["y"]),
                                   map=CITY, destination=f"warp-{source_index}"))


def normalize_route103_crossing(host, output, source):
    # Move the original one-sided legacy edge to the campaign manifest,
    # which mounts and validates both directions together.
    reverse = [link for link in read(source / "data/maps/Route110/map.json")["connections"]
               if link["map"] == "MAP_ROUTE103"]
    if reverse != [dict(map="MAP_ROUTE103", direction="left", offset=60)]:
        raise ValueError("Review the supplied Route110 reciprocal crossing")
    relative = Path("Imported/Route103/map.json")
    route = read(host / relative)
    links = route["Header"]["connections"]
    match = dict(map="MAP_ROUTE110", direction="right", offset=-60)
    if links.count(match) != 1:
        raise ValueError("Review the changed legacy Route103 edge to Route110")
    links.remove(match)
    target = output / relative
    target.parent.mkdir(parents=True)
    write(target, route)


def stage(base, source, imported, output, route=None, host=None):
    if route is not None and host is None:
        raise ValueError("Supply --host to review the inherited Route103 connection")
    for path in (base, source, imported, route, host):
        if path is not None:
            check_paths(path, output)
    output.mkdir(parents=True)
    (output / ".gitignore").write_text("*\n", encoding="ascii")
    workspace = output / "project"
    shutil.copytree(base / "project", workspace)
    project_file = workspace / "project.json"
    project = read(project_file)
    geometry_dir = imported / "projects/combined"
    geometry = read(geometry_dir / "project.json")
    tools = build_tools()
    report = read(imported / "report.json")
    headers = {}
    labels = set()
    map_dirs = source / "data/maps"
    for name in (LOWER, UPPER):
        check_source(source, imported, report, name)
        headers[name] = read(map_dirs / name / "map.json")
        script = (map_dirs / name / "scripts.inc").read_text(encoding="utf-8")
        labels.update(re.findall(r"\bmsgbox\s+(" + name + r"_Text_\w+),", script))
    labels.difference_update({LOWER + "_Text_InterviewRequest"})
    labels.update(UPPER + "_Text_" + label for label in ("Grunt1Defeat", "Grunt2Defeat"))
    talk = actions_for_label(source, labels, output, tools["events"])
    by_id = {field["id"]: field for field in geometry["maps"]}
    lower, upper = (by_id[headers[name]["id"]] for name in (LOWER, UPPER))
    for name, field in ((LOWER, lower), (UPPER, upper)):
        merge_sheet(workspace, project, geometry_dir, geometry, field)
        field["campaignRegion"] = headers[name]["region_map_section"]
        field["allowCycling"] = False
        # The museum track is absent from the supplied sound bank.
        field.pop("campaignMusic", None)
        project["maps"].append(field)
    city = next(field for field in project["maps"] if field["id"] == CITY)
    city_header = read(base / "catalogue/Imported/SlateportCity/map.json")["Header"]
    connect_museum(city, lower, city_header, headers[LOWER])
    dock_field = next(field for field in project["maps"] if any(event["id"] == DOCK for event in field["events"]))
    dock, = [event for event in dock_field["events"] if event["id"] == DOCK]
    dock["actions"].append(dict(action="ifFlag", flag=REJECTED, value=True, then=[mark(OPEN)]))
    for x in (30, 31):
        # The walkable approach and entrance cannot both be occupied by
        # actors. Gate the approach without changing the portal's geometry.
        city.setdefault("stepTriggers", []).extend([
            dict(id=f"museum-approach-{x}-{admitted}", at=at(x, 27), event="museum-approach",
                 variable=FEE, value=admitted)
            for admitted in (0, 1)
        ])
    city["events"].append(dict(id="museum-approach", actions=[
        flag(OPEN, [value(FEE, 0)], [
            dict(action="say", text="The museum will open when the group is ready."),
            move("PLAYER", ("down", 1))
        ])
    ]))
    museum_fee(lower, lambda key: talk(LOWER, key))
    stern_scene(upper, headers[UPPER], talk)
    # Both trainer slots retain supplied species, levels and zero IVs.
    # Choose the already reviewed runtime moves for the frozen Battle build.
    carvanha = dict(species=318, moves=[44, 43, 116])
    zubat = dict(species=41, moves=[48, 310])
    project.setdefault("trainers", []).extend([
        dict(id="museum-grunt-1", name="Grunt", className="Team Aqua",
             party=[dict(carvanha, level=15)], rewardMoney=300),
        dict(id="museum-grunt-2", name="Grunt", className="Team Aqua",
             party=[dict(zubat, level=14), dict(carvanha, level=14)], rewardMoney=280),
    ])
    if route:
        from stage_dynamo_route_link import attach_route
        attach_route(workspace, project, route, source, tools=tools, available_music={"MUS_RUSTBORO"})
        if host is not None:
            normalize_route103_crossing(host, output, source)
    write(project_file, project)
    print(run("dotnet", tools["forge"], "world", "validate", "--project", project_file, "--json"))
    package = output / "package"
    print(run("dotnet", tools["forge"], "content", "build", "--project", project_file, "--output", package, "--json"))
    overlay(package, base / "NativeCampaign/campaign-packages.json", output)
    if route:
        path = output / "NativeCampaign/campaign-packages.json"
        manifest = read(path)
        edge = dict(from_="MAP_ROUTE103", to="MAP_ROUTE110", direction="right", offset=-60, separateView=True)
        edge["from"] = edge.pop("from_")
        manifest.setdefault("connections", []).append(edge)
        write(path, manifest)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for option in ("base", "source", "imported", "output", "route", "host"):
        parser.add_argument("--" + option, type=lambda value: Path(value).resolve(), required=option not in {"route", "host"})
    args = parser.parse_args()
    stage(args.base, args.source, args.imported, args.output, args.route, args.host)
