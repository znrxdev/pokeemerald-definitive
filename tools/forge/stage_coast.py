"""Build the private coastal extension of the existing Route 104 Forge project."""
import argparse
import json
from itertools import groupby
from pathlib import Path
import re
import shutil
import subprocess

from coast_incoming_calls import bind_roxanne_call
from coast_pokenav import bind_pokenav
from coast_cave import CAVES, STEVEN_TEXTS, add_cave, verified_rocks
from coast_fishing import add_fishing
from coast_gym import GYM, GYM_TEXTS, add_gym
from coast_center import CENTER, add_center
from coast_dewford_offline import OFFLINE_INTERIORS, add_offline_interiors
from coast_hall import DEWFORD_HOUSE, HALL, RUSTBORO_INTERIORS, bind_interior
from coast_slateport import SLATEPORT_MAPS, SLATEPORT_TEXTS, add_slateport, slateport_catalogue
from prepare_local_maps import ROOT, build_tools, check_paths, read, sha, write

HOUSE = "MAP_ROUTE104_MR_BRINEYS_HOUSE"
ROUTE = "MAP_ROUTE104"
TOWN = "MAP_DEWFORD_TOWN"
COAST = ("DewfordTown", "Route105", "Route106", CENTER)
TEXTS = """Route104_MrBrineysHouse_Text_WaitUpPeeko
Route104_MrBrineysHouse_Text_ItsYouLetsSailToDewford
Route104_MrBrineysHouse_Text_SetSailForDewford
Route104_MrBrineysHouse_Text_DeclineDeliverySail
Route104_MrBrineysHouse_Text_NeedToMakeDeliveriesSailToDewford
Route104_MrBrineysHouse_Text_Peeko
Route104_Text_DadPokenavCall
Route104_Text_RegisteredDadInPokenav
Route104_Text_LandedInDewfordDeliverLetter
DewfordTown_Text_SetSailBackToPetalburg
DewfordTown_Text_PetalburgWereSettingSail2
DewfordTown_Text_GoDeliverIllBeWaiting
DewfordTown_Text_TinyIslandCommunity
DewfordTown_Text_GettingItchToFish
DewfordTown_Text_GiveYouOneOfMyRods
DewfordTown_Text_ThrowInFishingAdvice
DewfordTown_Text_ThatsTooBadThen
DewfordTown_Text_GreatHaulInSomeBigOnes
DewfordTown_Text_FishingAdvice""".split()


def steps(source, name, label):
    body = (source / "data/maps" / name / "scripts.inc").read_text(encoding="utf-8")
    marker = name + "_Movement_" + label + ":\n"
    if body.count(marker) != 1:
        raise ValueError("Missing or ambiguous path: " + label)
    commands = []
    for raw in body.split(marker)[1].splitlines():
        line = raw.partition("@")[0].strip()
        if line == "step_end" and commands:
            return commands
        if line.endswith(":"):
            break
        if line:
            commands.append(line)
    raise ValueError("Missing movement terminator: " + label)


def travel(commands, start, frame, layout):
    """Group identical movement commands and express each shot in the departure frame."""
    x, y = start
    dx, dy, _, _ = layout[frame]
    for command, batch in groupby(commands):
        match = re.fullmatch(r"walk(_fast|_faster)?_(up|down|left|right)", command)
        if not match:
            raise ValueError("Unknown transport movement: " + command)
        speed, direction = match.groups()
        count = len(list(batch))
        ticks = {None: 16, "_fast": 8, "_faster": 4}[speed]
        x += count * ((direction == "right") - (direction == "left"))
        y += count * ((direction == "down") - (direction == "up"))
        target = next((name for name, (left, top, width, height) in layout.items()
                       if left <= x < left + width and top <= y < top + height), None)
        if target is None:
            raise ValueError("Transport left the connected maps")
        pan = dict(action="cameraMove", position=dict(x=x-dx, y=y-dy), durationTicks=count*ticks)
        if target != frame:
            pan["connectedMap"] = target
        yield pan


def dialogue(text):
    pages = []
    for page in text.replace("\x1b", "\n").split("\f"):
        lines = []
        for line in page.splitlines():
            if len(lines) == 3 or sum(len(s)+1 for s in lines)+len(line) > 84:
                pages.append("\n".join(lines))
                lines = []
            lines.append(line)
        pages.append("\n".join(lines))
    return [dict(action="say", text=page) for page in pages]


def ask(lines, yes, no):
    return [*lines[:-1], dict(action="choice", prompt=lines[-1]["text"].replace("\n", " "),
            options=[dict(id="yes", text="Yes", actions=yes), dict(id="no", text="No", actions=no)],
            cancelOption="no")]


def flag(key, yes, no):
    return dict(action="ifFlag", flag=key, value=True, then=yes, otherwise=no)


def mark(key):
    return dict(action="setFlag", flag=key, value=True)


def show(visible):
    return dict(action="setActorVisible", actor="PLAYER", visible=visible)


def dock(name, x, y, facing, actions):
    return dict(action="warp", map=name, position=dict(x=x, y=y), facing=facing, arrival=actions)


def compose(project, source, texts, *, boat=False, music=False):
    maps = {m["id"]: m for m in project["maps"]}
    route, house, town = maps[ROUTE], maps[HOUSE], maps[TOWN]
    route["connections"].append(dict(direction="down", map="MAP_ROUTE105", offset=0))
    maps["MAP_ROUTE105"]["connections"].append(dict(direction="up", map=ROUTE, offset=0))

    def say(key):
        return dialogue(texts[key])

    close = dict(action="closeDialogue")
    before = steps(source, "Route104", "SailToDewfordBeforeDadCalls")
    after = steps(source, "Route104", "SailToDewfordAfterDadCalls")
    if before + after != steps(source, "Route104", "SailToDewford"):
        raise ValueError("The two sailing variants have different trajectories")
    layout = {}
    left = top = 0
    for name in ("Route104", "Route105", "Route106", "DewfordTown"):
        header = read(source / "data/maps" / name / "map.json")
        field = maps[header["id"]]
        field["campaignRegion"] = header["region_map_section"]
        field["campaignMapType"] = header["map_type"].removeprefix("MAP_TYPE_").lower()
        layout[field["id"]] = (left, top, field["width"], field["height"])
        if name != "DewfordTown":
            edge = next(edge for edge in field["connections"] if edge["direction"] == "down")
            left += edge["offset"]
            top += field["height"]
    town["name"] = "Dewford Town"
    maps["MAP_DEWFORD_TOWN_POKEMON_CENTER_1F"]["name"] = "Dewford Pokémon Center"
    for number in (104, 105, 106):
        maps[f"MAP_ROUTE{number}"]["name"] = f"Route {number}"
    outward = list(travel(before, (12, 54), ROUTE, layout))
    last = outward[-1]["position"]
    onward = list(travel(after, (last["x"], last["y"]), ROUTE, layout))
    home = list(travel(steps(source, "DewfordTown", "SailToPetalburg"), (left+12, top+8), TOWN, layout))
    if boat:
        for segment in (*outward, *onward, *home):
            segment["subjectGraphics"] = "OBJ_EVENT_GFX_MR_BRINEYS_BOAT"
    if onward[-1]["position"] != dict(x=left+12, y=top+8) or home[-1]["position"] != dict(x=12-left, y=54-top):
        raise ValueError("Sailing path missed a pier")
    call = [*say("DadPokenavCall"), *say("RegisteredDadInPokenav"), close, mark("norman-call")]
    sailing_music = [dict(action="sceneMusic", track="MUS_SAILING")] if music else []
    restore_music = [dict(action="sceneMusic")] if music else []
    sailing = [show(False), *sailing_music, dict(action="cameraMove", position=dict(x=12, y=54), durationTicks=32),
               *outward, flag("norman-call", [], call), *onward,
               dock(TOWN, 11, 9, "right", [show(True), *restore_music, mark("coastal-passage"), *say("LandedInDewfordDeliverLetter")])]
    depart = [*say("SetSailForDewford"), close, dock(ROUTE, 13, 51, "down", sailing)]
    decline = say("DeclineDeliverySail")
    intro = [mark("briney-intro"), *say("WaitUpPeeko"), *ask(say("ItsYouLetsSailToDewford"), depart, decline)]
    repeat = ask(say("NeedToMakeDeliveriesSailToDewford"), depart, decline)
    events = {e["id"]: e for e in house["events"]}
    visit = events["briney-house-talk"]
    visit["actions"] = [dict(action="facePlayer", actor="briney-house-briney"),
        dict(action="if", condition=dict(type="any", conditions=[
             dict(type="itemCount", item=732, operator="greaterThanOrEqual", value=1),
             dict(type="flag", flag="coastal-passage")]),
             then=[flag("briney-intro", repeat, intro)], otherwise=visit["actions"])]
    events["briney-house-peeko-talk"]["actions"] = say("Peeko")
    back = [*say("PetalburgWereSettingSail2"), close, show(False), *sailing_music,
            dict(action="cameraMove", position=dict(x=12, y=8), durationTicks=16),
            *home, dock(HOUSE, 5, 4, "up", [show(True), *restore_music])]
    talk = ask(say("SetSailBackToPetalburg"), back, say("GoDeliverIllBeWaiting"))
    rod = [dict(action="giveItem", item=709, quantity=1, ifFull=[dict(action="say", text="Your Bag is full.")]),
           dict(action="if", condition=dict(type="itemCount", item=709, operator="greaterThanOrEqual", value=1),
                then=[mark("old-rod"), *say("GiveYouOneOfMyRods"), *say("ThrowInFishingAdvice")])]
    fish = [flag("old-rod", ask([dict(action="say", text="Is the fishing going well?")],
                 say("GreatHaulInSomeBigOnes"), say("FishingAdvice")),
                 ask(say("GettingItchToFish"), rod, say("ThatsTooBadThen")))]
    actors = read(source / "data/maps/DewfordTown/map.json")["object_events"]
    trend = [dict(action="say", text="Today's trend is:\n{DEWFORD_TREND}"),
             *ask([dict(action="say", text="Suggest a new phrase?")],
                  [dict(action="closeDialogue"), dict(action="editTrend", resultVariable="trend-result"),
                   dict(action="ifVariable", variable="trend-result", value=1,
                        then=[dict(action="say", text="The new trend is now:\n{DEWFORD_TREND}")],
                        otherwise=[dict(action="ifVariable", variable="trend-result", value=2,
                                        then=[dict(action="say", text="That phrase didn't take the lead.")],
                                        otherwise=[dict(action="say", text="Come back with another idea!")] )])],
                  [])]
    for key, actions in (("Briney", talk), ("Woman", say("TinyIslandCommunity")), ("OldRodFisherman", fish),
                         ("TrendyPhraseBoy", trend)):
        actor = next(a for a in actors if a["script"] == "DewfordTown_EventScript_" + key)
        identity = "dewford-" + key.lower()
        town["actors"].append(dict(id=identity, at=dict(x=actor["x"], y=actor["y"]),
            facing="left", tile=None, event=identity, campaignGraphics=actor["graphics_id"]))
        if key == "TrendyPhraseBoy":
            town["actors"][-1]["movement"] = dict(kind="lookAround")
        town["events"].append(dict(id=identity, actions=[dict(action="facePlayer", actor=identity), *actions]))


def bind_devon_letter(manifest, output, package_id):
    """Bind the imported Devon reward to the authored receipt for Steven's letter."""
    original = manifest.parent.parent / "Events"
    campaign = read(original / "campaign.json")
    entry, = (item for item in campaign["bundles"] if item["file"] == "east-events.json")
    bundle_path = original / entry["file"]
    if sha(bundle_path) != entry["sha256"]:
        raise ValueError("Devon event bundle changed")
    bundle = read(bundle_path)
    stone, = (event for event in bundle["events"]
              if event["id"] == "RustboroCity_DevonCorp_3F_EventScript_MrStone")
    condition, = (op for op in stone["program"]["operations"]
                  if op["code"] == "branchIfFlagSet" and op["argument"] == "FLAG_DELIVERED_STEVEN_LETTER")
    condition["argument"] = "FLAG_FORGE_" + package_id + ":delivered-steven-letter"
    events = output / "Events"
    events.mkdir()
    # HistoricalCampaign hashes UTF-8 with normalized line endings.
    payload = (json.dumps(bundle, ensure_ascii=False, indent=2) + "\n").encode("utf-8")
    (events / entry["file"]).write_bytes(payload)
    entry["sha256"] = sha(events / entry["file"])
    write(events / "campaign.json", campaign)


def overlay(package, manifest, output):
    """Replace the Route 104 package in a separate installation manifest."""
    campaign = read(manifest)
    matches = [p for p in campaign["packages"] if p["id"] == "legacy-route104"]
    if len(matches) != 1 or matches[0]["manifest"] != "legacy-route104/forge-package.json":
        raise ValueError("Expected one Route 104 campaign package")
    matches[0]["sha256"] = sha(package / "forge-package.json")
    matches[0]["adaptMaps"] = [field["id"] for field in read(package / "forge-package.json")["project"]["maps"]
                                if field.get("campaignBase")]
    installed = output / "NativeCampaign/legacy-route104"
    shutil.copytree(package, installed)
    for image in (installed / "assets").glob("*.png"):
        image.rename(image.with_suffix(".png.bytes"))
    write(installed.parent / "campaign-packages.json", campaign)


def build(source, imported, output, tools, manifest, *, silent_town=False, cave=False, gym=False, level_moves=False, boat=False, fishing_zip=None, fragile_floor=False, rock_zip=None, hall_source=None, dewford_house=False, slateport=False, pokenav_source=None, offline_source=None, rustboro_interiors_source=None):
    if offline_source and not (dewford_house and hall_source and gym):
        raise ValueError("--dewford-interiors-source requires --dewford-house, --hall-source and --gym")
    if dewford_house and not (hall_source and gym):
        raise ValueError("--dewford-house requires --hall-source and --gym to preserve Dewford's original warp indexes")
    if pokenav_source and not cave:
        raise ValueError("--pokenav-source requires the Devon campaign overlay linked by --cave")
    if slateport and not cave:
        raise ValueError("--slateport requires --cave to preserve the letter-delivery gate")
    if (fragile_floor or rock_zip) and not cave:
        raise ValueError("--fragile-floor and --rock-zip require --cave")
    check_paths(source, output)
    check_paths(imported, output)
    report = read(imported / "report.json")
    interiors = [name for name, include in ((HALL, hall_source), (DEWFORD_HOUSE, dewford_house)) if include]
    if rustboro_interiors_source:
        interiors.extend(RUSTBORO_INTERIORS)
    maps = (*COAST, *(CAVES if cave else ()), *((GYM,) if gym else ()), *interiors,
            *(SLATEPORT_MAPS if slateport else ()), *(OFFLINE_INTERIORS if offline_source else ()))
    labels = TEXTS + (STEVEN_TEXTS if cave else []) + (GYM_TEXTS if gym else []) + (SLATEPORT_TEXTS if slateport else [])
    for name in (*maps, "Route104", "Route104_MrBrineysHouse"):
        for kind in ("scripts.inc", "map.json"):
            path = f"data/maps/{name}/{kind}"
            if sha(source / path) != report["inputs"][path]:
                raise ValueError("Source changed: " + path)
    for name in maps:
        for filename in ("map.json", "atlas.png"):
            if sha(imported / "catalogue/Imported" / name / filename) != report["maps"][name]["layout"][filename]:
                raise ValueError("Map changed since import: " + name)
    output.mkdir(parents=True)
    (output / ".gitignore").write_text("*\n", encoding="ascii")
    workspace = output / "project"
    catalogue = slateport_catalogue(imported, output, maps) if slateport else imported / "catalogue"
    subprocess.run(["dotnet", tools["forge"], "project", "import-legacy", *maps,
                    "--legacy", catalogue, "--output", workspace, "--json"], check=True)
    dialogue_file = output / "dialogues.json"
    subprocess.run(["dotnet", tools["events"], "dialogues", source, dialogue_file, *labels], check=True)
    texts = {}
    for line in read(dialogue_file):
        path = line["sourcePath"]
        if report["inputs"].get(path) != line["sourceSha256"].lower():
            raise ValueError("Dialogue source changed: " + path)
        texts[line["id"].split("_Text_")[1]] = line["displayText"]
    path = workspace / "project.json"
    coast = read(path)
    base = ROOT / "content/authored/maps/Route104Campaign"
    project = read(base / "project.json")
    for sheet in project["tilesets"]:
        shutil.copyfile(base / sheet["image"], workspace / sheet["image"])
    project["tilesets"].extend(coast["tilesets"])
    project["maps"].extend(coast["maps"])
    compose(project, source, texts, boat=boat, music=not silent_town)
    add_center(project, imported, output, manifest, report, ask, dialogue)
    if cave:
        add_cave(project, source, imported, report, ask, dialogue, texts, fragile_floor=fragile_floor)
    if gym:
        add_gym(project, source, imported, report, ask, dialogue, texts, level_moves=level_moves)
    if fishing_zip:
        write(output / "fishing-input.json", add_fishing(project, fishing_zip))
    if slateport:
        add_slateport(project, source, texts, steps, travel, dialogue, ask, dock, boat=boat, music=not silent_town)
    if offline_source:
        add_offline_interiors(project, source, offline_source, output, tools["events"], dialogue)
    if silent_town:
        town = next(field for field in project["maps"] if field["id"] == TOWN)
        missing = town.pop("campaignMusic")
        pending = {TOWN: missing}
        for name in interiors:
            header = read(imported / "catalogue/Imported" / name / "map.json")["Header"]
            interior = next(field for field in project["maps"] if field["id"] == header["id"])
            if interior.get("campaignMusic") == missing:
                pending[interior["id"]] = interior.pop("campaignMusic")
        write(output / "pending-audio.json", pending)
        print(f"{TOWN}: {missing} omitted from this private build")
    if cave:
        bind_devon_letter(manifest, output, project["id"])
    if pokenav_source:
        bind_pokenav(pokenav_source, imported, output, report, tools["events"], manifest, project)
        bind_roxanne_call(pokenav_source, output, report, tools["events"])
    for name in interiors:
        interior_source = hall_source if name == HALL else (
            rustboro_interiors_source if name in RUSTBORO_INTERIORS else source)
        bind_interior(project, imported, output, report, interior_source, tools["events"], manifest, name)
    write(path, project)
    if rock_zip:
        for identity, x, y, graphics in verified_rocks(imported, report, rock_zip):
            subprocess.run(["dotnet", tools["forge"], "map", "place-rock", "MAP_GRANITE_CAVE_B2F",
                            identity, "--at", f"{x},{y}", "--graphics", graphics,
                            "--project", path, "--json"], check=True)
    package = output / "package"
    subprocess.run(["dotnet", tools["forge"], "content", "build", "--project", path,
                    "--output", package, "--json"], check=True)
    overlay(package, manifest, output)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for option in ("source", "imported", "output"):
        parser.add_argument("--" + option, type=Path, required=True)
    parser.add_argument("--manifest", type=Path, required=True, help="Private campaign-packages.json with Devon mounted")
    parser.add_argument("--silent-town", action="store_true", help="Record the missing town track separately")
    parser.add_argument("--boat", action="store_true", help="Show the installed boat sheet during travel")
    parser.add_argument("--cave", action="store_true", help="Attach Granite Cave and Steven's room")
    parser.add_argument("--fragile-floor", action="store_true", help="Bind verified fragile floor cells using Forge traversal")
    parser.add_argument("--rock-zip", type=Path, help="Private source supplement for B2F rock obstacles")
    parser.add_argument("--gym", action="store_true", help="Attach Dewford Gym")
    parser.add_argument("--level-moves", action="store_true", help="Use supported level moves when the original moves or weight data are unavailable")
    parser.add_argument("--fishing-zip", type=Path, help="Private source archive with the wild encounter tables")
    parser.add_argument("--hall-source", type=Path, help="Owner-supplied source root for the reviewed Hall event dependencies")
    parser.add_argument("--dewford-house", action="store_true", help="Include the reviewed Dewford family home")
    parser.add_argument("--slateport", action="store_true", help="Allow the letter-gated return trip between Dewford and Route 109")
    parser.add_argument("--pokenav-source", type=Path, help="Owner-supplied source root for the Rustboro Match Call tutorial")
    parser.add_argument("--dewford-interiors-source", type=Path, help="Owner-supplied second Dewford home dialogue source")
    parser.add_argument("--rustboro-interiors-source", type=Path, help="Owner-supplied Rustboro interior event source")
    args = parser.parse_args()
    build(args.source.resolve(), args.imported.resolve(), args.output.resolve(), build_tools(), args.manifest.resolve(),
          silent_town=args.silent_town, cave=args.cave, gym=args.gym, level_moves=args.level_moves, boat=args.boat, fishing_zip=args.fishing_zip,
          fragile_floor=args.fragile_floor, rock_zip=args.rock_zip, hall_source=args.hall_source,
          dewford_house=args.dewford_house, slateport=args.slateport, pokenav_source=args.pokenav_source, offline_source=args.dewford_interiors_source,
          rustboro_interiors_source=args.rustboro_interiors_source)
