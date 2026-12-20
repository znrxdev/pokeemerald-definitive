"""Assemble the native gym using the private map, dialogue and installed party catalogue."""
from prepare_local_maps import ROOT, read, sha

GYM = "DewfordTown_Gym"
LEADER = "dewford-brawly"
TRAINERS = ("Brawly", "Takao", "Jocelyn", "Laura", "Brenden", "Cristian", "Lilith")
GYM_TEXTS = [GYM + "_Text_" + label for label in [
    *(trainer + phase for trainer in TRAINERS for phase in ("Intro", "Defeat", "PostBattle")),
    "GymGuideAdvice", "GymGuidePostVictory", "ReceivedKnuckleBadge", "KnuckleBadgeInfoTakeThis",
    "ExplainBulkUp", "RegisteredBrawly"]]


def supported_moves(species, level):
    data = ROOT / "data/generated"
    profiles = read(data / "hoenn-dewford-species.json")["Species"]
    profiles += read(data / "progression.json")["Base"]["Species"]
    row = next(r for r in profiles if r["Id"] == species)
    # Exclude unsupported moves and Low Kick, which lacks the necessary weight profiles.
    eligible = [m["Id"] for m in row["Moves"] if m["Level"] <= level and m["Id"] not in (67, 279, 364, 252, 282)]
    print(row["Name"], level, "using available level-up moves", eligible[-4:])
    return eligible[-4:]


def roster(level_moves):
    data = ROOT / "data/generated"
    parties = {t["symbol"]: t for t in read(data / "trainer-metadata-complete.json")["records"]}
    moves = {m["name"]: m["id"] for m in read(data / "move-metadata-012d.json")["records"]}
    items = {i["name"]: i["id"] for i in read(data / "items-metadata.json")["items"]}
    items.update({i["Name"]: i["Id"] for i in read(data / "berry-items.json")["Items"]})
    rates = {r["ClassSymbol"]: r["ClassMoney"] for r in read(data / "trainer-rewards.json")["Records"]}
    # gTrainerClasses in src/battle_main.c, revision e3ecd96adac04644015918cc891cd3261617b74e.
    # These classes are outside the frozen single-trainer reward corpus.
    rates.update(TRAINER_CLASS_BLACK_BELT=8, TRAINER_CLASS_SAILOR=8)
    for name in TRAINERS:
        symbol = "TRAINER_" + name.upper() + ("_1" if name == "Brawly" else "")
        trainer = parties[symbol]
        if trainer["doubleBattle"]:
            raise ValueError("Double battle required: " + symbol)
        party = []
        for member in trainer["party"]:
            mon = dict(species=member["speciesId"], level=member["level"])
            if member["heldItem"]:
                mon["heldItem"] = items[member["heldItem"]]
            if level_moves and ("Focus Punch" in member["moves"] or not member["moves"]):
                mon["moves"] = supported_moves(mon["species"], mon["level"])
            elif member["moves"]:
                selected = [moves[m] for m in member["moves"]]
                if level_moves and 67 in selected:
                    legal = supported_moves(mon["species"], mon["level"])
                    replacement = next(move for move in reversed(legal) if move not in selected)
                    print(symbol, "Low Kick lacks required weight profiles, using level move", replacement)
                    selected[selected.index(67)] = replacement
                mon["moves"] = selected
            party.append(mon)
        category = trainer["className"]
        class_symbol = "TRAINER_CLASS_" + category.upper().replace(" ", "_")
        if class_symbol not in rates:
            raise ValueError(f"{symbol} has no verified class payout for {class_symbol}")
        yield dict(id="dewford-" + name.lower(), name=trainer["name"].title(), className=category,
                   party=party, rewardMoney=4 * rates[class_symbol] * party[-1]["level"])


def add_gym(project, source, imported, report, ask, dialogue, texts, *, level_moves=False):
    gym = next(m for m in project["maps"] if m["id"] == "MAP_DEWFORD_TOWN_GYM")
    path = imported / "catalogue/Imported" / GYM / "map.json"
    if sha(path) != report["maps"][GYM]["layout"]["map.json"]:
        raise ValueError("Changed gym layout")
    gym["name"] = "Dewford Gym"
    gym["lighting"] = dict(radius=24, allowFlash=False, pixelsPerVictory=16, clearOnBadge=2)
    project["trainers"].extend(roster(level_moves))

    def say(key):
        return dialogue(texts[key])

    def defeated(yes, no):
        return dict(action="ifTrainerDefeated", trainer=LEADER, then=yes, otherwise=no)

    def award():
        gift = [dict(action="setFlag", flag="bulk-up-full", value=False),
                dict(action="giveItem", item=589, quantity=1,
                     ifFull=[dict(action="setFlag", flag="bulk-up-full", value=True)]),
                dict(action="ifFlag", flag="bulk-up-full", value=True,
                     then=[dict(action="say", text="Your Bag is full.")],
                     otherwise=[dict(action="setFlag", flag="bulk-up-received", value=True),
                                *say("ExplainBulkUp")])]
        return gift

    for npc in read(path)["Header"]["object_events"]:
        name = npc["script"].split("_EventScript_")[1]
        identity = "dewford-" + name.lower()
        actor = dict(id=identity, at=dict(x=npc["x"], y=npc["y"]), event=identity,
                     facing=npc["movement_type"].removeprefix("MOVEMENT_TYPE_FACE_").lower(),
                     tile=None, campaignGraphics=npc["graphics_id"])
        actions = [dict(action="facePlayer", actor=identity)]
        if name == "GymGuide":
            actions.append(defeated(say("GymGuidePostVictory"), say("GymGuideAdvice")))
        else:
            defeat = "\f".join(page["text"] for page in say(name + "Defeat"))
            after = say(name + "PostBattle")
            if identity == LEADER:
                register = dict(action="ifFlag", flag="registered-brawly-pokenav", value=False,
                                then=[*say("RegisteredBrawly"),
                                      dict(action="setFlag", flag="registered-brawly-pokenav", value=True)])
                fight = [*say(name + "Intro"), dict(action="trainerBattle", trainer=identity, defeat=defeat),
                          dict(action="awardBadge", trainer=identity, badge=2),
                          *say("ReceivedKnuckleBadge"), *say("KnuckleBadgeInfoTakeThis"),
                          *award(), register]
                after = [dict(action="ifFlag", flag="bulk-up-received", value=True,
                              then=after, otherwise=award()), register]
                actions.append(defeated(after, fight))
            else:
                actor["trainerSight"] = dict(trainer=identity, stopAfterBadge=2, range=int(npc["trainer_sight_or_berry_tree_id"]),
                    defeat=defeat, intro="\f".join(p["text"] for p in say(name + "Intro")))
                # Native trainer sight owns both the first interaction and line-of-sight challenge.
                actions.extend(after)
        gym["actors"].append(actor)
        gym["events"].append(dict(id=identity, actions=actions))
