"""Compose the private Granite Cave maps with native Forge actions."""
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


def add_cave(project, source, imported, report, ask, dialogue, texts):
    def say(key):
        return dialogue(texts[key])

    maps = {m["id"]: m for m in project["maps"]}
    for name in CAVES:
        layout = read(imported / "catalogue/Imported" / name / "map.json")
        header = layout["Header"]
        field = maps[header["id"]]
        field["name"] = "Granite Cave"
        field["campaignRegion"] = header["region_map_section"]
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
