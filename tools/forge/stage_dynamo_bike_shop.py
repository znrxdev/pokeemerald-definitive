"""Stage the owner-provided Mauville bicycle shop in a private Forge project."""

import argparse
from pathlib import Path
import re
import shutil

from prepare_local_maps import build_tools, check_paths, read, run, write
from stage_coast import ask, dialogue, flag, mark
from stage_dynamo_shipyard import check_source


SHOP = "MauvilleCity_BikeShop"
PREFIX = SHOP + "_Text_"
RECEIVED = "FLAG_RECEIVED_BIKE"
DECLINED = "FLAG_DECLINED_BIKE"
MACH, ACRO = 707, 708


def compose(field, header, texts):
    def say(key):
        return dialogue(texts[PREFIX + key])

    def exchange(outgoing, incoming, receipt):
        return [dict(action="exchangeItem", outgoingItem=outgoing, outgoingQuantity=1,
                     incomingItem=incoming, incomingQuantity=1, ifUnavailable=say("OhYourBikeIsInPC")),
                *say(receipt)]

    def has(item, then, otherwise):
        return dict(action="if", condition=dict(type="itemCount", item=item, operator="greaterThan", value=0),
                    then=then, otherwise=otherwise)

    def offer():
        pages = say("ExplainBikesChooseWhichOne")
        return [
            *pages[:-1],
            dict(action="choice", prompt=pages[-1]["text"].replace("\n", " "), options=[
                dict(id=id, text=name, actions=[*say(label),
                     dict(action="giveItem", item=item, quantity=1,
                          ifFull=[dict(action="say", text="There is no room in your Bag.")]),
                     mark(RECEIVED), *say("ComeBackToSwitchBikes")])
                for id, name, label, item in (("mach", "Mach Bike", "ChoseMachBike", MACH),
                                             ("acro", "Acro Bike", "ChoseAcroBike", ACRO))])
        ]

    replacement = [
        *say("IllSwitchBikes"),
        has(ACRO, exchange(ACRO, MACH, "ExchangedAcroForMach"),
            [has(MACH, exchange(MACH, ACRO, "ExchangedMachForAcro"), say("OhYourBikeIsInPC"))])
    ]
    question = ask(say("DidYouComeFromFarAway"), offer(), [mark(DECLINED), *say("GuessYouDontNeedBike")])
    branch = flag(RECEIVED, ask(say("WantToSwitchBikes"), replacement, say("HappyYouLikeIt")),
                  [flag(DECLINED, question, [*say("RydelGreeting"), *question])])
    actors = {row["script"].split("_")[-1]: row for row in header["object_events"]}
    if set(actors) != {"Rydel", "Assistant"} or any(actor["flag"] != "0" for actor in actors.values()):
        raise ValueError("Review changed bicycle shop actors")
    field.update(name="Rydel's Cycles", allowCycling=header["allow_cycling"],
                 campaignRegion=header["region_map_section"])
    for name, actor in actors.items():
        identity = name.lower()
        field["actors"].append(dict(id=identity, at=dict(x=actor["x"], y=actor["y"]), tile=None,
                                    facing="left" if name == "Rydel" else "down",
                                    event=actor["script"], campaignGraphics=actor["graphics_id"]))
        if actor["movement_type"] == "MOVEMENT_TYPE_WANDER_AROUND":
            field["actors"][-1]["movement"] = dict(kind="wanderAround", rangeX=actor["movement_range_x"],
                                                   rangeY=actor["movement_range_y"])
        action = [dict(action="facePlayer", actor=identity)]
        event = dict(id=actor["script"], actions=action)
        if name == "Rydel":
            event["story"] = dict(flags=[RECEIVED, DECLINED])
            action.append(branch)
        else:
            action.extend(say("HandbooksAreInBack"))
        field["events"].append(event)


def stage(source, imported, base, output):
    for path in (source, imported, base):
        check_paths(path, output)
    check_source(source, imported, read(imported / "report.json"), SHOP)
    output.mkdir(parents=True)
    (output / ".gitignore").write_text("*\n", encoding="ascii")
    workspace = output / "project"
    shutil.copytree(base, workspace)
    project_file = workspace / "project.json"
    project = read(project_file)
    source_map = source / "data/maps" / SHOP
    header = read(source_map / "map.json")
    field, = [field for field in project["maps"] if field["id"] == header["id"]]
    if field["actors"] or field["events"]:
        raise ValueError("The shop already has authored actors or events")
    script = (source_map / "scripts.inc").read_text(encoding="utf-8")
    labels = sorted(set(re.findall(r"\b(?:msgbox|message)\s+(" + PREFIX + r"\w+)", script)))
    tools = build_tools()
    text_file = output / "dialogues.json"
    run("dotnet", tools["events"], "dialogues", source, text_file, *labels)
    compose(field, header, {line["id"]: line["displayText"] for line in read(text_file)})
    write(project_file, project)
    print(run("dotnet", tools["forge"], "world", "validate", "--project", project_file, "--json"))
    print(run("dotnet", tools["forge"], "content", "build", "--project", project_file,
              "--output", output / "package", "--json"))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for option in ("source", "imported", "base", "output"):
        parser.add_argument("--" + option, type=lambda value: Path(value).resolve(), required=True)
    args = parser.parse_args()
    stage(args.source, args.imported, args.base, args.output)
