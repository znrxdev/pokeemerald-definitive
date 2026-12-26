"""Stage reviewed Route 110 trainers and the Route 117 training service."""
import argparse
from pathlib import Path
import re
import shutil

from prepare_local_maps import ROOT, build_tools, check_paths, read, run, sha, write
from stage_coast import dialogue, overlay
from stage_dynamo_city_services import verified_header
from stage_dynamo_museum import at, merge_sheet
from stage_dynamo_route_link import add_edge


TRAINERS = ("Alyssa", "Joseph")
CITY = "MauvilleCity"
ROUTE = "Route117"
DAY_CARE = "Route117_PokemonDayCare"


def trainer_reward(class_table, source_party, symbol, record):
    # La clase y el último nivel deben coincidir entre la fuente y el perfil de autoría.
    party = re.search(rf"(?ms)^=== {re.escape(symbol)} ===\s*\n(.*?)(?=^=== |\Z)", source_party)
    category = record["className"]
    levels = [member["level"] for member in record["party"]]
    if not party or re.findall(r"(?m)^Class: (.+)$", party[1]) != [category] or \
            re.findall(r"(?m)^Double Battle: (.+)$", party[1]) != ["No"] or \
            [int(level) for level in re.findall(r"(?m)^Level: (\d+)$", party[1])] != levels or not levels:
        raise ValueError(f"Trainer class or levels differ from the reviewed source: {symbol}")

    class_symbol = "TRAINER_CLASS_" + category.upper().replace(" ", "_")
    entries = re.findall(rf'(?m)^\s*\[{re.escape(class_symbol)}\]\s*=\s*'
                         r'\{\s*_\("([^"\n]+)"\)\s*,\s*(\d+)\s*(?=[,}])', class_table)
    if len(entries) != 1 or entries[0][0].casefold() != category.casefold() or int(entries[0][1]) == 0:
        raise ValueError(f"Missing or changed money entry for {class_symbol}")
    # GetTrainerMoneyToGive applies this rate to the last party member in an ordinary single battle.
    return 4 * levels[-1] * int(entries[0][1])


def attach_trainers(project, source, report, events_tool, output, trainer_source):
    header = verified_header(source, report, "Route110")
    route, = [field for field in project["maps"] if field["id"] == header["id"]]
    relative = "data/maps/Route110/scripts.inc"
    script_path = source / relative
    if sha(script_path) != report["inputs"][relative]:
        raise ValueError("Route 110 trainer scripts changed since import.")
    script = script_path.read_text(encoding="utf-8")
    data = ROOT / "data/generated"
    records = {row["symbol"]: row for row in read(data / "trainer-metadata-complete.json")["records"]}
    class_table = (trainer_source / "src/battle_main.c").read_text(encoding="utf-8")
    source_party = (trainer_source / "src/data/trainers.party").read_text(encoding="utf-8")
    payout = (trainer_source / "src/battle_script_commands.c").read_text(encoding="utf-8")
    if ("gTrainerClasses[GetTrainerClassFromId(trainerId)].money ?: 5" not in payout or
            "4 * lastMonLevel * gBattleStruct->moneyMultiplier * trainerMoney" not in payout):
        raise ValueError("Review changed single-battle reward formula")
    labels = ("Intro", "Defeated", "PostBattle")
    dialogue_file = output / "route110-secondary-dialogues.json"
    run("dotnet", events_tool, "dialogues", source, dialogue_file,
        *(f"Route110_Text_{name}{label}" for name in TRAINERS for label in labels))
    texts = {row["id"]: row["displayText"] for row in read(dialogue_file)}

    for name in TRAINERS:
        event_label = "Route110_EventScript_" + name
        actor, = [row for row in header["object_events"] if row["script"] == event_label]
        intro, defeated, post = (f"Route110_Text_{name}{label}" for label in labels)
        battle = re.search(rf"(?m)^{event_label}::\s+trainerbattle_single (\w+), {intro}, {defeated}"
                           rf"\s+msgbox {post}, MSGBOX_AUTOCLOSE\s+end", script)
        if battle is None:
            raise ValueError(f"Review changed trainer script: {event_label}")
        record = records[battle[1]]
        if record["doubleBattle"] or any(row["moves"] or row["heldItem"] for row in record["party"]):
            raise ValueError("Review non-default team: " + battle[1])
        if actor["movement_type"] not in ("MOVEMENT_TYPE_FACE_LEFT", "MOVEMENT_TYPE_WALK_IN_PLACE_LEFT"):
            raise ValueError("Review changed trainer facing: " + event_label)
        trainer = "route110-" + name.lower()
        members = [dict(species=row["speciesId"], level=row["level"]) for row in record["party"]]
        reward = trainer_reward(class_table, source_party, battle[1], record)
        project.setdefault("trainers", []).append(dict(id=trainer, name=record["name"].title(),
            className=record["className"], party=members, rewardMoney=reward))

        def voice(label):
            return "\f".join(page["text"] for page in dialogue(texts[label]))

        route["actors"].append(dict(id=trainer, at=at(actor["x"], actor["y"]), event=trainer, facing="left",
            tile=None, campaignGraphics=actor["graphics_id"], trainerSight=dict(trainer=trainer,
            range=int(actor["trainer_sight_or_berry_tree_id"]), intro=voice(intro), defeat=voice(defeated),
            runInteractionAfterVictory=True)))
        route["events"].append(dict(id=trainer, actions=[
            dict(action="facePlayer", actor=trainer), *dialogue(texts[post]), dict(action="restoreFacing", actor=trainer)]))


def attach_day_care(project, workspace, source, imported, report, events_tool, output):
    geometry_dir = imported / "projects/combined"
    geometry = read(geometry_dir / "project.json")
    city_header = verified_header(source, report, CITY)
    route_header = verified_header(source, report, ROUTE)
    care_header = verified_header(source, report, DAY_CARE)
    city, = [field for field in project["maps"] if field["id"] == city_header["id"]]
    route, care = (next(field for field in geometry["maps"] if field["id"] == header["id"])
                   for header in (route_header, care_header))
    for field, header in ((route, route_header), (care, care_header)):
        if any(existing["id"] == field["id"] for existing in project["maps"]):
            raise ValueError("Map is already staged: " + field["id"])
        merge_sheet(workspace, project, geometry_dir, geometry, field)
        field.update(campaignRegion=header["region_map_section"], allowCycling=header["allow_cycling"])

    for field, header, neighbor in ((city, city_header, route), (route, route_header, city)):
        edge, = [link for link in header["connections"] if link["map"] == neighbor["id"]]
        add_edge(field, dict(**edge, oneWay=False))
    route["campaignMapType"] = "route"
    # The recovered campaign does not yet have a playable Route 110 music track.
    # Keep the same audio availability as its adjacent authored route.
    route["campaignMusic"] = None
    care["allowCycling"] = False
    care["name"] = "Pokémon Day Care"
    attendant, = care_header["object_events"]
    if attendant["local_id"] != "LOCALID_DAYCARE_LADY" or care["actors"] or care["events"]:
        raise ValueError("Review changed Day Care geometry or attendant.")
    event = "day-care-attendant"
    care["actors"].append(dict(id=event, at=at(attendant["x"], attendant["y"]), facing="down", tile=None,
                               event=event, campaignGraphics=attendant["graphics_id"]))
    care["events"].append(dict(id=event, actions=[dict(action="facePlayer", actor=event), dict(action="dayCare")]))
    care["onTransition"] = dict(visitedFlag="FLAG_LANDMARK_POKEMON_DAYCARE", placements=[], variables=[])

    labels = ("RouteSignVerdanturf", "RouteSignMauville", "DayCareSign")
    texts_path = output / "route117-signs.json"
    run("dotnet", events_tool, "dialogues", source, texts_path, *(f"Route117_Text_{label}" for label in labels))
    texts = {row["id"]: row["displayText"] for row in read(texts_path)}
    for label in labels:
        sign, = [row for row in route_header["bg_events"] if row.get("script") == "Route117_EventScript_" + label]
        identity = "route117-" + label.lower()
        route.setdefault("interactPoints", []).append(dict(id=identity, at=at(sign["x"], sign["y"]), event=identity))
        route["events"].append(dict(id=identity, actions=dialogue(texts[f"Route117_Text_{label}"])))
    project["maps"].extend((route, care))


def stage(base, source, imported, manifest, output, day_care, trainer_source=None):
    trainer_source = trainer_source or source
    for path in (base, source, imported, manifest.parent, trainer_source):
        check_paths(path, output)
    report = read(imported / "report.json")
    output.mkdir(parents=True)
    (output / ".gitignore").write_text("*\n", encoding="ascii")
    workspace = output / "project"
    shutil.copytree(base, workspace)
    project_file = workspace / "project.json"
    project = read(project_file)
    # Earlier coastal packages predate the explicit hidden-item marker.
    hidden = {"route109-hidden-revive", "route109-hidden-great-ball", "route109-hidden-ether"}
    for field in project["maps"]:
        if field["id"] == "MAP_ROUTE109":
            for point in field.get("interactPoints") or []:
                if point["id"] in hidden and point.get("hideWhenFlag") == point["id"]:
                    point["detectableHiddenItem"] = True
    tools = build_tools()
    attach_trainers(project, source, report, tools["events"], output, trainer_source)
    if day_care:
        attach_day_care(project, workspace, source, imported, report, tools["events"], output)
    write(project_file, project)
    print(run("dotnet", tools["forge"], "world", "validate", "--project", project_file, "--json"))
    package = output / "package"
    print(run("dotnet", tools["forge"], "content", "build", "--project", project_file, "--output", package, "--json"))
    overlay(package, manifest, output)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for option in ("base", "source", "imported", "manifest", "output"):
        parser.add_argument("--" + option, type=lambda value: Path(value).resolve(), required=True)
    parser.add_argument("--day-care", action="store_true")
    parser.add_argument("--trainer-source", type=lambda value: Path(value).resolve(),
                        help="Local source tree with trainer parties and class rewards. Defaults to --source.")
    args = parser.parse_args()
    stage(args.base, args.source, args.imported, args.manifest, args.output, args.day_care, args.trainer_source)
