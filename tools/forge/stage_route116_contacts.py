"""Attach the two verified single-battle Match Call branches to Route 116."""
import argparse
from pathlib import Path
import re
import shutil
import subprocess

from prepare_local_maps import ROOT, build_tools, check_paths, read, sha
from stage_devon_events import point, write
from pokenav_contacts import MATCH_CALL, registration_flag

MAP = "Route116"
NAMES = ("Jerry", "Karen")


def messages(name, suffix):
    return f"{MAP}_Text_{name}{suffix}"


def attach_contacts(project, source, imported, output, event_tool):
    report = read(imported / "report.json")
    base = f"data/maps/{MAP}/"
    for file in ("map.json", "scripts.inc"):
        if sha(source / (base + file)) != report["inputs"][base + file]:
            raise ValueError("Changed Route 116 source: " + file)
    header = read(source / (base + "map.json"))
    script = (source / (base + "scripts.inc")).read_text(encoding="utf-8")
    texts = [messages(name, suffix) for name in NAMES
             for suffix in ("Intro", "Defeat", "PostBattle", "Register1", "Register2")]
    text_path = output / "route116-contact-dialogues.json"
    subprocess.run(["dotnet", event_tool, "dialogues", source, text_path, *texts], check=True)
    lines = read(text_path)
    for line in lines:
        if sha(source / line["sourcePath"]) != line["sourceSha256"].lower():
            raise ValueError("Changed contact dialogue: " + line["id"])
    text = {line["id"]: line["displayText"].replace("\x1b", "\n") for line in lines}

    classes = (source / "src/battle_main.c").read_text(encoding="utf-8")
    payout = (source / "src/battle_script_commands.c").read_text(encoding="utf-8")
    if not re.search(r'\[TRAINER_CLASS_SCHOOL_KID\]\s*=\s*\{\s*_\("SCHOOL KID"\)\s*\}', classes) or \
            "gTrainerClasses[GetTrainerClassFromId(trainerId)].money ?: 5" not in payout or \
            "4 * lastMonLevel * gBattleStruct->moneyMultiplier * trainerMoney" not in payout:
        raise ValueError("Review changed School Kid payout formula")
    field, = (item for item in project["maps"] if item["id"] == header["id"])
    parties = {part["symbol"]: part for part in
               read(ROOT / "data/generated/trainer-metadata-complete.json")["records"]}
    for name in NAMES:
        symbol = "TRAINER_" + name.upper() + "_1"
        event = f"{MAP}_EventScript_{name}"
        if not re.search(rf"trainerbattle_single {symbol}, {messages(name, 'Intro')}, {messages(name, 'Defeat')}, {MAP}_EventScript_TryRegister{name}AfterBattle", script):
            raise ValueError("Review changed first battle: " + name)
        for suffix in ("Register1", "Register2"):
            if not re.search(rf"msgbox {messages(name, suffix)}, MSGBOX_DEFAULT\s+register_matchcall {symbol}", script):
                raise ValueError("Review changed registration: " + name)

        index, actor = next((i, row) for i, row in enumerate(header["object_events"], 1) if row["script"] == event)
        identity = actor.get("local_id", f"LOCALID_{index}")
        trainer = "route116-" + name.lower()
        source_trainer = parties[symbol]
        if source_trainer["doubleBattle"] or source_trainer["className"] != "School Kid":
            raise ValueError("Unexpected trainer profile: " + name)
        team = []
        for member in source_trainer["party"]:
            if member["moves"] or member["heldItem"]:
                raise ValueError("Review trainer custom party: " + name)
            team.append(dict(species=member["speciesId"], level=member["level"]))
        if name == "Karen":
            # Battle is frozen for this milestone. Keep the original species and
            # level and omit only Leech Seed, whose mechanic is unavailable.
            profile = read(ROOT / "data/generated/progression.json")
            member, = team
            species, = (row for section in profile.values() for row in section["Species"]
                        if row["Id"] == member["species"])
            learned = list(dict.fromkeys(row["Id"] for row in species["Moves"]
                                         if row["Level"] <= member["level"]))[-4:]
            if learned != [33, 71, 78, 73]:
                raise ValueError("Review Karen's changed source learnset")
            member["moves"] = [move for move in learned if move != 73]
            print("Karen: Leech Seed omitted until the Battle mechanic is available.")
        project.setdefault("trainers", []).append(dict(id=trainer, name=source_trainer["name"].title(),
            className=source_trainer["className"], party=team, rewardMoney=4 * 5 * team[-1]["level"]))

        original, = (row for row in field["inheritedActors"] if row["id"] == identity and row["script"] == event)
        field["inheritedActors"].remove(original)
        movement = actor["movement_type"]
        facing = {"MOVEMENT_TYPE_FACE_UP": "up", "MOVEMENT_TYPE_FACE_DOWN_AND_UP": "down"}[movement]
        field["actors"].append(dict(id=identity, at=point(actor), facing=facing, tile=None, event=event,
            campaignGraphics=actor["graphics_id"], trainerSight=dict(trainer=trainer,
                range=int(actor["trainer_sight_or_berry_tree_id"]), defeat=text[messages(name, "Defeat")],
                intro=text[messages(name, "Intro")], runInteractionAfterVictory=True)))
        if movement == "MOVEMENT_TYPE_FACE_DOWN_AND_UP":
            field["actors"][-1]["movement"] = dict(kind="faceDownAndUp")
        flag = registration_flag(name)
        register = [dict(action="campaignMessage", textId=messages(name, "Register1")),
                    dict(action="setFlag", flag=flag, value=True)]
        field["events"].append(dict(id=event, story=dict(flags=[MATCH_CALL, flag], variables=[]), actions=[
            dict(action="if", condition=dict(type="all", conditions=[
                dict(type="flag", flag=MATCH_CALL),
                dict(type="not", condition=dict(type="flag", flag=flag)),
                dict(type="trainerDefeated", trainer=trainer)]),
                then=register, otherwise=[dict(action="campaignMessage", textId=messages(name, "PostBattle"))])]))
    return lines


def stage(base, source, imported, output):
    for path in (base, source, imported):
        check_paths(path, output)
    output.mkdir(parents=True)
    (output / ".gitignore").write_text("*\n", encoding="ascii")
    shutil.copytree(base / "route-author", output / "route-author")
    shutil.copytree(base / "overlay", output / "overlay")
    tools = build_tools()
    project_path = output / "route-author/project.json"
    project = read(project_path)
    lines = attach_contacts(project, source, imported, output, tools["events"])
    write(project_path, project)
    package = output / "route-package"
    subprocess.run(["dotnet", tools["forge"], "content", "build", "--project", project_path,
                    "--output", package, "--json"], check=True)
    overlay = output / "overlay"
    manifest_path = overlay / "NativeCampaign/campaign-packages.json"
    manifest = read(manifest_path)
    record, = (row for row in manifest["packages"] if row["id"] == project["id"])
    target = overlay / "NativeCampaign" / project["id"]
    # The output is a new private copy. Replace only the verified generated files.
    shutil.copytree(package, target, dirs_exist_ok=True)
    for image in (target / "assets").glob("*.png"):
        image.replace(image.with_suffix(".png.bytes"))
    record["sha256"] = sha(target / "forge-package.json")
    write(manifest_path, manifest)
    events = overlay / "Events"
    history = read(events / "campaign.json")
    east = read(events / "east-events.json")
    entry = write(events / "route116-contact-dialogues.json", dict(schemaVersion=1, events=[], dialogues=lines,
                                                                  macroSourceSha256=east["macroSourceSha256"]))
    history["bundles"].append(entry)
    write(events / "campaign.json", history)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for option in ("base", "source", "imported", "output"):
        parser.add_argument("--" + option, type=Path, required=True)
    args = parser.parse_args()
    stage(args.base.resolve(), args.source.resolve(), args.imported.resolve(), args.output.resolve())
