"""Project the verified Match Call registration branches into the campaign."""
import hashlib
import json
import re
import subprocess

from prepare_local_maps import ROOT, read, sha

MATCH_CALL = "FLAG_HAS_MATCH_CALL"
TRAINERS = (
    ("Calvin", "Route102", "Route102_Text_CalvinRegister", None),
    ("Haley", "Route104", "Route104_Text_HaleyRegister1", "route104"),
    ("Winston", "Route104", "Route104_Text_WinstonRegister1", "route104"),
    ("Cindy", "Route104", "Route104_Text_CindyRegister1", "route104"),
    ("James", "PetalburgWoods", "PetalburgWoods_Text_IWantRematch2", "woods"),
)
MOM = "PlayersHouse_1F_EventScript_Mom"
MOM_FLAG = "FLAG_ENABLE_MOM_MATCH_CALL"
MOM_TEXT = ("PlayersHouse_1F_Text_IsThatAPokenav", "PlayersHouse_1F_Text_RegisteredMom")
CALVIN = "Route102_EventScript_Calvin"
BIRCH = "LittlerootTown_ProfessorBirchsLab_EventScript_Birch"
BIRCH_FLAG = "FLAG_ENABLE_PROF_BIRCH_MATCH_CALL"
BIRCH_LINES = ("MatchCall_Text_BirchRegisterCall", "MatchCall_Text_RegisteredBirch",
               "LittlerootTown_ProfessorBirchsLab_Text_CountlessPokemonAwait",
               "LittlerootTown_ProfessorBirchsLab_Text_BirchRivalGoneHome")


def birch_program(source):
    path = "data/maps/LittlerootTown_ProfessorBirchsLab/scripts.inc"
    raw = (source / path).read_bytes()
    lines = raw.decode("utf-8").splitlines()
    entry = lines.index(BIRCH + "::")
    if not all(key in raw.decode("utf-8") for key in (*BIRCH_LINES, BIRCH_FLAG, MATCH_CALL)):
        raise ValueError("Changed registration branch for Birch")
    actions = [op("lockAll"), op("facePlayer", target="SELECTED"),
               op("branchIfFlagUnset", MATCH_CALL, target="13"),
               op("branchIfFlagSet", BIRCH_FLAG, target="13"),
               op("message", BIRCH_LINES[0]), op("closeMessage"),
               op("playFanfare", "MUS_REGISTER_MATCH_CALL"), op("message", BIRCH_LINES[1]),
               op("waitFanfare"), op("closeMessage"), op("setFlag", BIRCH_FLAG),
               dict(op("setVar", "VAR_REGISTER_BIRCH_STATE"), value=2), op("jump", "16"),
               dict(op("branchIf", "VAR_BIRCH_LAB_STATE", target="15"), value=5),
               op("message", BIRCH_LINES[3]), op("message", BIRCH_LINES[2]), op("releaseAll"), op("end")]
    actions.insert(15, op("jump", "17"))
    actions[12]["argument"] = "17"
    actions[13]["target"] = "16"
    return dict(id=BIRCH, blockReason=None, program=dict(schemaVersion=1, label=BIRCH,
        backend="control-flow", sourcePath=path, sourceLine=entry + 1,
        sourceSha256=hashlib.sha256(raw).hexdigest().upper(), unsupportedCommands=[], operations=actions))


def registration_flag(name):
    return "FLAG_POKENAV_CONTACT_" + name.upper()


def op(code, argument="", *, target="PLAYER"):
    return dict(code=code, argument=argument, value=0, target=target, value2=0, argument2="")


def append_registration(program, positions, flag, actions):
    """Keep the program's original PCs. Route only the selected entry PCs through a new branch."""
    operations = program["operations"]
    for pc in positions:
        original = operations[pc]
        start = len(operations)
        fallback = start + len(actions) + 4
        operations[pc] = op("jump", str(start))
        operations.extend([
            op("branchIfFlagUnset", MATCH_CALL, target=str(fallback)),
            op("branchIfFlagSet", flag, target=str(fallback)),
            *actions, op("releaseAll"), op("end"), original, op("jump", str(pc + 1)),
        ])


def bind_contacts(source, events, history, event_tool, project):
    labels = [*MOM_TEXT, *BIRCH_LINES]
    for name, map_name, label, _ in TRAINERS:
        script = (source / "data/maps" / map_name / "scripts.inc").read_text(encoding="utf-8")
        expected = rf"msgbox {label}, MSGBOX_DEFAULT\s+register_matchcall TRAINER_{name.upper()}_1"
        if not re.search(expected, script):
            raise ValueError(f"Changed registration branch for {name}")
        labels.append(label)
    mother = (source / "data/scripts/players_house.inc").read_text(encoding="utf-8")
    if not all(key in mother for key in (*MOM_TEXT, MOM_FLAG, MATCH_CALL)):
        raise ValueError("Changed registration branch for Mom")
    dialogue_path = events.parent / "match-call-dialogues.json"
    subprocess.run(["dotnet", event_tool, "dialogues", source, dialogue_path, *labels], check=True)
    dialogues = read(dialogue_path)
    local_text = {row["id"]: row["displayText"] for row in dialogues}

    migrated = []
    replacements = {}
    macro_hashes = set()
    for filename, label, positions, flag, actions in (
        ("mom-heal-001.json", MOM, [(8, "message", "PlayersHouse_1F_Text_YouShouldRestABit")], MOM_FLAG,
         [op("message", MOM_TEXT[0]), op("closeMessage"), op("playFanfare", "MUS_REGISTER_MATCH_CALL"),
          op("message", MOM_TEXT[1]), op("waitFanfare"), op("closeMessage"), op("setFlag", MOM_FLAG)]),
        ("route102-trainers-002.json", CALVIN,
         [(6, "releaseAll", ""), (9, "message", "Route102_Text_CalvinPostBattle")], registration_flag("Calvin"),
         [op("facePlayer", target="SELECTED"), op("message", "Route102_Text_CalvinRegister"),
          op("closeMessage"), op("setFlag", registration_flag("Calvin"))]),
    ):
        entry, = (item for item in history["bundles"] if item["file"] == filename)
        upstream = ROOT / "src/Emerald.Godot/Events" / filename
        if hashlib.sha256(upstream.read_bytes().replace(b"\r\n", b"\n")).hexdigest() != entry["sha256"]:
            raise ValueError("Changed contact source program: " + filename)
        document = read(upstream)
        macro_hashes.add(document["macroSourceSha256"])
        event, = (item for item in document["events"] if item["id"] == label)
        program = event["program"]
        for position, code, argument in positions:
            actual = program["operations"][position]
            if (actual["code"], actual["argument"]) != (code, argument):
                raise ValueError(f"Changed contact entry point {label} PC {position}")
        constraints = program.get("entryConditions", {})
        if constraints.get(MATCH_CALL) == 0:
            del constraints[MATCH_CALL]
            if not constraints:
                program.pop("entryConditions", None)
                program.update(schemaVersion=1, backend="control-flow")
        append_registration(program, [pc for pc, _, _ in positions], flag, actions)
        migrated.append(event)
        replacements[label] = filename
    migrated.append(birch_program(source))
    replacements[BIRCH] = "interior-events-054.json"
    macro, = macro_hashes
    bundle = events / "match-call-contacts.json"
    bundle.write_bytes((json.dumps(dict(schemaVersion=1, events=migrated, dialogues=dialogues,
                                       macroSourceSha256=macro), indent=2, ensure_ascii=False) + "\n").encode())
    history["bundles"].append(dict(file=bundle.name, sha256=sha(bundle), replacesEvents=replacements))

    for name, _, label, actor_prefix in TRAINERS:
        if actor_prefix is None:
            continue
        identity = f"{actor_prefix}-{name.lower()}"
        field, = (field for field in project["maps"] if any(a["id"] == identity for a in field["actors"]))
        actor, = (a for a in field["actors"] if a["id"] == identity)
        event, = (e for e in field["events"] if e["id"] == actor["event"])
        flag = registration_flag(name)
        actor["trainerSight"]["runInteractionAfterVictory"] = True
        event["story"] = dict(flags=[MATCH_CALL, flag], variables=[])
        event["actions"] = [dict(action="if", condition=dict(type="all", conditions=[
            dict(type="flag", flag=MATCH_CALL),
            dict(type="not", condition=dict(type="flag", flag=flag)),
            dict(type="trainerDefeated", trainer=actor["trainerSight"]["trainer"]),
        ]), then=[*(dict(action="say", text=page) for page in local_text[label].replace("\x1b", "\n").split("\f") if page),
                   dict(action="setFlag", flag=flag, value=True)], otherwise=event["actions"])]
