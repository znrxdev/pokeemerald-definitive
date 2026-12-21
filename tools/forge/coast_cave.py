"""Compose the private Granite Cave maps with native Forge actions."""
from hashlib import sha256
import json
from zipfile import ZipFile

from prepare_local_maps import read, sha

CAVES = ("GraniteCave_1F", "GraniteCave_B1F", "GraniteCave_B2F", "GraniteCave_StevensRoom")
STEVEN_TEXTS = ["GraniteCave_StevensRoom_Text_" + key for key in (
    "ImStevenLetterForMe", "ThankYouTakeThis", "CouldBecomeChampionLetsRegister",
    "RegisteredSteven", "IveGotToHurryAlong", "OhBagIsFull")]
LETTER, STEEL_WING, FLASH = 732, 628, 686
PICKUPS = {
    "FLAG_ITEM_GRANITE_CAVE_1F_ESCAPE_ROPE": (120, "Escape Rope"),
    "FLAG_ITEM_GRANITE_CAVE_B1F_POKE_BALL": (1, "Poké Ball"),
    "FLAG_ITEM_GRANITE_CAVE_B2F_REPEL": (114, "Repel"),
    "FLAG_ITEM_GRANITE_CAVE_B2F_RARE_CANDY": (102, "Rare Candy"),
}


def mark(key):
    return dict(action="setFlag", flag=key, value=True)


def give(item, name, full=None):
    return [dict(action="giveItem", item=item, quantity=1,
                 ifFull=[*(full or [dict(action="say", text="Your Bag is full.")]), dict(action="end")]),
            dict(action="fanfare", track="MUS_OBTAIN_ITEM"),
            dict(action="say", text="Obtained " + name + "!"), dict(action="waitFanfare")]


def steven_event(actor, say):
    # The approach from above blocks the straight path to the exit.
    straight = [dict(direction="up", tiles=5)]
    detour = [dict(direction=d, tiles=n) for d, n in (("left", 1), ("up", 3), ("right", 1), ("up", 2))]
    close = dict(action="closeDialogue")
    pause = dict(action="wait", ticks=30)
    return [dict(action="facePlayer", actor=actor),
            dict(action="ifFlag", flag="delivered-steven-letter", value=False, then=[
                dict(action="if", condition=dict(type="itemCount", item=LETTER,
                                                 operator="equal", value=0),
                     then=[dict(action="say", text="STEVEN: I'm studying the stones in this cave."),
                           dict(action="end")]),
                *say("ImStevenLetterForMe"), dict(action="removeItem", item=LETTER, quantity=1),
                mark("delivered-steven-letter")]),
            *say("ThankYouTakeThis"), *give(STEEL_WING, "TM47 Steel Wing", say("OhBagIsFull")),
            *say("CouldBecomeChampionLetsRegister"), close, pause,
            *say("RegisteredSteven"), close, pause, mark("registered-steven-pokenav"),
            *say("IveGotToHurryAlong"), close,
            dict(action="ifVariable", variable="$playerFacing", value=1,
                 then=[dict(action="move", actor=actor, path=detour)],
                 otherwise=[dict(action="move", actor=actor, path=straight)]),
            dict(action="face", actor="PLAYER", direction="up"),
            dict(action="wait", ticks=8), mark("steven-left")]


def verified_rocks(imported, report, archive):
    path = "source/data/maps/GraniteCave_B2F/map.json"
    asset = "source/graphics/object_events/pics/misc/breakable_rock.png"
    with ZipFile(archive) as supplied:
        manifest = json.loads(supplied.read("manifest.json"))
        if not manifest["complete"]:
            raise ValueError("Incomplete rock supplement")
        entries = {entry["path"]: entry for entry in manifest["files"]}
        for name in (path, asset):
            raw = supplied.read(name)
            if len(raw) != entries[name]["bytes"] or sha256(raw).hexdigest() != entries[name]["sha256"]:
                raise ValueError("Rock supplement checksum mismatch: " + name)
    if entries[path]["sha256"] != report["inputs"][path.removeprefix("source/")]:
        raise ValueError("The rock supplement and imported B2F use different map revisions")

    layout = read(imported / "catalogue/Imported/GraniteCave_B2F/map.json")
    rocks = []
    for actor in layout["Header"]["object_events"]:
        if actor["script"] != "EventScript_RockSmash":
            continue
        if actor["graphics_id"] != "OBJ_EVENT_GFX_BREAKABLE_ROCK" or not actor["flag"].startswith("FLAG_TEMP_"):
            raise ValueError("Unexpected obstacle contract in B2F")
        identity = actor.get("local_id") or "cave-" + actor["flag"].lower()
        rocks.append((identity, actor["x"], actor["y"], actor["graphics_id"]))
    if len(rocks) != 7:
        raise ValueError("Expected seven verified B2F rock references")
    return rocks


def attach_floor_drops(upper, lower, layout, behavior):
    """Bind floor cells from verified geometry to existing, aligned landing cells."""
    bounds = (upper["width"], upper["height"])
    if bounds != (lower["width"], lower["height"]) or bounds != (layout["Width"], layout["Height"]):
        raise ValueError("The source and destination floors do not share an aligned grid")
    width, height = bounds
    attributes = {tile["Id"]: tile["Behavior"] for tile in layout["Metatiles"]}
    unchanged = upper["terrain"]
    terrain = unchanged.copy()
    drops = []
    for cell in layout["Cells"]:
        if cell["Collision"] or attributes[cell["MetatileId"]] != behavior:
            continue
        x, y = cell["X"], cell["Y"]
        if not (0 <= x < width and 0 <= y < height):
            raise ValueError("Floor cell outside the verified grid")
        index = y * width + x
        if unchanged[index] not in ("blocked", "walk") or lower["terrain"][index] not in ("walk", "encounterGround"):
            raise ValueError(f"Unsafe floor drop at {x},{y}")
        point = dict(x=x, y=y)
        terrain[index] = "walk"
        drops.append(dict(at=point, map=lower["id"], arrival=point,
                          crossing=dict(mode="cycling", bike="mach", minimumSpeed=3, continuous=True)))
    if not drops:
        raise ValueError("No fragile cells in the verified layout")
    upper.update(terrain=terrain, floorDrops=drops)
    return len(drops)


def add_cave(project, source, imported, report, ask, dialogue, texts, *, fragile_floor=False):
    def say(key):
        return dialogue(texts[key])

    maps = {m["id"]: m for m in project["maps"]}
    for name in CAVES:
        layout = read(imported / "catalogue/Imported" / name / "map.json")
        header = layout["Header"]
        field = maps[header["id"]]
        field["name"] = "Granite Cave"
        field["campaignRegion"] = header["region_map_section"]
        field["allowCycling"] = header["allow_cycling"]
        if header["requires_flash"]:
            field["lighting"] = dict(radius=24, allowFlash=True)

        for npc in header["object_events"]:
            script = npc["script"]
            if script == "EventScript_RockSmash":
                continue
            identity = npc.get("local_id", "cave-" + npc["flag"].lower())
            actor = dict(id=identity, at=dict(x=npc["x"], y=npc["y"]), facing="down",
                         tile=None, event=identity, campaignGraphics=npc["graphics_id"])
            if script == "GraniteCave_StevensRoom_EventScript_Steven":
                actor["visibleWhen"] = dict(flag="steven-left", value=False)
                actions = steven_event(identity, say)
            elif script == "GraniteCave_1F_EventScript_Hiker":
                details = report["maps"][name]
                key = "events" if details["events"] else "partial"
                path = imported / "events" / name / (key + ".json")
                if sha(path) != details[key]["sha256"]:
                    raise ValueError("Changed Granite Cave event bundle")
                lines = {d["id"]: d["displayText"] for d in read(path)["dialogues"]}
                actions = [dict(action="facePlayer", actor=identity),
                           dict(action="ifFlag", flag="received-hm-flash", value=False, then=[
                               *dialogue(lines[name + "_Text_GetsDarkAheadHereYouGo"]),
                               *give(FLASH, "HM05 Flash"), mark("received-hm-flash")]),
                           *dialogue(lines[name + "_Text_ExplainFlash"])]
            elif script == "Common_EventScript_FindItem":
                actor["visibleWhen"] = dict(flag=identity, value=False)
                actions = [*give(*PICKUPS[npc["flag"]]), mark(identity)]
            else:
                raise ValueError("Unknown cave actor: " + script)
            field["actors"].append(actor)
            field["events"].append(dict(id=identity, actions=actions))

    if fragile_floor:
        upper = maps["MAP_GRANITE_CAVE_B1F"]
        lower = maps["MAP_GRANITE_CAVE_B2F"]
        # The caller verifies the source and imported layout hashes before composing.
        layout = read(imported / "catalogue/Imported/GraniteCave_B1F/map.json")
        print("Verified fragile floor links:", attach_floor_drops(upper, lower, layout, behavior=210))
