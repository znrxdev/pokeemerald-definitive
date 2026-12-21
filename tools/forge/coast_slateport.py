"""Attach the letter-gated coastal passage using the owner's imported maps."""

import shutil

from coast_beach_services import add_hidden_items
from coast_cave import give, mark
from prepare_local_maps import read, write


SLATEPORT_MAPS = ("Route107", "Route108", "Route109", "SlateportCity")
SLATEPORT_TEXTS = [
    "DewfordTown_Text_" + name for name in (
        "WhereAreWeBound", "PetalburgWereSettingSail", "SlateportWereSettingSail",
        "JustTellMeWhenYouNeedToSetSail", "BrineyLandedInSlateportDeliverGoods",
        "BrineyLandedInDewford")
] + ["Route109_Text_" + name for name in (
    "BrineySailToDewfordQuestion", "BrineyDewfordItIs", "BrineyDeliverDevonGoods")]
SLATEPORT_AMBIENT = {
    "Girl": ("slateport-girl", "SlateportWonderfulPlace"),
    "Sailor1": ("slateport-east-sailor", "SeaIsSoWet"),
    "Sailor2": ("slateport-south-sailor", "SinkOldBoats"),
}
SLATEPORT_TEXTS += ["SlateportCity_Text_" + label for _, label in SLATEPORT_AMBIENT.values()]

DEWFORD = "MAP_DEWFORD_TOWN"
BEACH = "MAP_ROUTE109"
CITY = "MAP_SLATEPORT_CITY"
BRINEY = "route109-briney"
BERTH = "briney-route109"


def slateport_catalogue(imported, output, maps):
    """Project the audited geometry without installing the unavailable harbor entrance."""
    original = imported / "catalogue/Imported"
    catalogue = output / "slateport-catalogue"
    selected = set()
    for name in maps:
        target = catalogue / "Imported" / name
        target.mkdir(parents=True)
        for filename in ("map.json", "atlas.png"):
            shutil.copyfile(original / name / filename, target / filename)
        selected.add(read(target / "map.json")["Header"]["id"])
    city_path = catalogue / "Imported/SlateportCity/map.json"
    city = read(city_path)
    warps = city["Header"]["warp_events"]
    invalid = [warp for warp in warps if not (0 <= warp["x"] < city["Width"] and 0 <= warp["y"] < city["Height"])]
    if [(warp["x"], warp["y"], warp["dest_map"], str(warp["dest_warp_id"])) for warp in invalid] != [
        (40, 7, "MAP_SLATEPORT_CITY_HARBOR", "2")
    ]:
        raise ValueError("Review changed Slateport harbor references before generating the arrival package")
    # None of the original city portals enter a map in the early-arrival package.
    if any(warp["dest_map"] in selected for warp in warps):
        raise ValueError("A Slateport interior has been selected and needs its portal IDs reviewed")
    city["Header"]["warp_events"] = []
    write(city_path, city)
    write(catalogue / "WorldMaps.json", list(maps))
    return catalogue


def add_slateport(project, source, texts, steps, travel, dialogue, ask, dock, *, boat, music):
    maps = {field["id"]: field for field in project["maps"]}
    town = maps[DEWFORD]
    beach = maps[BEACH]
    headers = {field["id"]: field for field in
               (read(source / "data/maps" / name / "map.json") for name in ("DewfordTown", *SLATEPORT_MAPS))}
    active = set(headers)
    for identity, header in headers.items():
        field = maps[identity]
        existing = {edge["map"] for edge in field["connections"]}
        field["connections"].extend(edge for edge in header["connections"]
                                    if edge["map"] in active and edge["map"] not in existing)
        if identity != DEWFORD:
            field["name"] = "Slateport City" if identity == CITY else f"Route {identity[-3:]}"
            field["campaignRegion"] = header["region_map_section"]
            field["campaignMapType"] = header["map_type"].removeprefix("MAP_TYPE_").lower()

    chart = {}
    left = top = 0
    for identity in (DEWFORD, "MAP_ROUTE107", "MAP_ROUTE108", BEACH):
        field = maps[identity]
        chart[identity] = left, top, field["width"], field["height"]
        if identity != BEACH:
            edge, = (edge for edge in field["connections"] if edge["direction"] == "right")
            left += field["width"]
            top += edge["offset"]
    piers = {DEWFORD: (12, 8), BEACH: (21, 26)}

    def say(key):
        return dialogue(texts[key])

    def visible(value):
        return dict(action="setActorVisible", actor="PLAYER", visible=value)

    def voyage(origin, destination, name, movement, arrival, facing, message):
        arrival_map = maps[destination]
        if arrival_map["terrain"][arrival[1] * arrival_map["width"] + arrival[0]] != "walk":
            raise ValueError("The reviewed sailing disembarkation tile is not walkable")
        x, y = piers[origin]
        offset_x, offset_y, _, _ = chart[origin]
        instructions = steps(source, name, movement)
        turn = "walk_in_place_faster_down"
        pans = list(travel([command for command in instructions if command != turn],
                           (offset_x+x, offset_y+y), origin, chart))
        arrival_x, arrival_y, _, _ = chart[destination]
        pier_x, pier_y = piers[destination]
        if pans[-1]["position"] != dict(x=arrival_x+pier_x-offset_x, y=arrival_y+pier_y-offset_y):
            raise ValueError("The reviewed sailing sequence no longer reaches the expected pier")
        if boat:
            for pan in pans:
                pan["subjectGraphics"] = "OBJ_EVENT_GFX_MR_BRINEYS_BOAT"
        start_music = [dict(action="sceneMusic", track="MUS_SAILING")] if music else []
        restore_music = [dict(action="sceneMusic")] if music else []
        return [dict(action="closeDialogue"), visible(False), *start_music,
                dict(action="cameraMove", position=dict(x=x, y=y), durationTicks=16), *pans,
                dock(destination, *arrival, facing, [visible(True), *restore_music,
                     dict(action="setFlag", flag=BERTH, value=destination == BEACH), *say(message)])]

    to_beach = voyage(DEWFORD, BEACH, "DewfordTown", "SailToSlateport", (21, 23), "down",
                      "BrineyLandedInSlateportDeliverGoods")
    # The runner uses the same walkable disembarkation tile as the westbound route.
    to_town = voyage(BEACH, DEWFORD, "Route109", "SailToDewford", (11, 9), "right", "BrineyLandedInDewford")
    briney, = (actor for actor in town["actors"] if actor["id"] == "dewford-briney")
    briney["visibleWhen"] = dict(flag=BERTH, value=False)
    departure, = (event for event in town["events"] if event["id"] == "dewford-briney")
    face, *prompts = departure["actions"]
    prompt = prompts[-1]
    home = next(option["actions"] for option in prompt["options"] if option["id"] == "yes")
    embark = next(index for index, action in enumerate(home) if action["action"] == "closeDialogue")
    cancel = say("JustTellMeWhenYouNeedToSetSail")
    selection = dict(action="choice", prompt=say("WhereAreWeBound")[-1]["text"].replace("\n", " "), options=[
        dict(id="petalburg", text="Petalburg", actions=[*say("PetalburgWereSettingSail"), *home[embark:]]),
        dict(id="slateport", text="Slateport", actions=[*say("SlateportWereSettingSail"), *to_beach]),
        dict(id="cancel", text="Cancel", actions=cancel)], cancelOption="cancel")
    departure["actions"] = [face, dict(action="ifFlag", flag="delivered-steven-letter", value=True,
                                       then=[selection], otherwise=prompts)]

    origin, = (actor for actor in headers[BEACH]["object_events"] if actor.get("local_id") == "LOCALID_ROUTE109_BRINEY")
    beach["actors"].append(dict(id=BRINEY, at=dict(x=origin["x"], y=origin["y"]), facing="up", tile=None,
                                event=BRINEY, campaignGraphics=origin["graphics_id"], visibleWhen=dict(flag=BERTH, value=True)))
    beach["events"].append(dict(id=BRINEY, actions=[dict(action="facePlayer", actor=BRINEY),
        *ask(say("BrineySailToDewfordQuestion"), [*say("BrineyDewfordItIs"), *to_town], say("BrineyDeliverDevonGoods"))]))

    potion, = (actor for actor in headers[BEACH]["object_events"]
               if actor["flag"] == "FLAG_ITEM_ROUTE_109_POTION")
    if (potion["graphics_id"], potion["script"]) != ("OBJ_EVENT_GFX_ITEM_BALL", "Common_EventScript_FindItem"):
        raise ValueError("Review the changed Route 109 Potion pickup")
    pickup = "route109-potion"
    beach["actors"].append(dict(id=pickup, at=dict(x=potion["x"], y=potion["y"]), facing="down",
                                tile=None, event=pickup, campaignGraphics=potion["graphics_id"],
                                visibleWhen=dict(flag=pickup, value=False)))
    beach["events"].append(dict(id=pickup, actions=[*give(28, "Potion"), mark(pickup)]))

    add_hidden_items(beach, headers[BEACH])

    city = maps[CITY]
    for name, (identity, label) in SLATEPORT_AMBIENT.items():
        actor, = (value for value in headers[CITY]["object_events"]
                  if value["script"] == "SlateportCity_EventScript_" + name)
        direction = actor["movement_type"].removeprefix("MOVEMENT_TYPE_FACE_").lower()
        city["actors"].append(dict(id=identity, at=dict(x=actor["x"], y=actor["y"]),
                                   facing=direction if direction in {"up", "down", "left", "right"} else "down",
                                   tile=None, event=identity, campaignGraphics=actor["graphics_id"]))
        city["events"].append(dict(id=identity, actions=[dict(action="facePlayer", actor=identity), *say(label)]))
