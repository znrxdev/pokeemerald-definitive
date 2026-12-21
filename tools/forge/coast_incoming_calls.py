"""Compile the verified incoming campaign call using existing event playback."""
import json
import re
import subprocess

from prepare_local_maps import read, sha, write

SOURCE = "data/maps/RustboroCity_Gym/scripts.inc"
EVENT = "RustboroCity_Gym_EventScript_RegisterRoxanne"
CALL = "RustboroCity_Gym_Text_RoxanneRegisterCall"
REGISTERED = "RustboroCity_Gym_Text_RegisteredRoxanne"


def bind_roxanne_call(source, output, report, event_tool):
    path = source / SOURCE
    digest = sha(path)
    if digest != report["inputs"][SOURCE]:
        raise ValueError("Roxanne's call differs from the verified Rustboro Gym revision")
    script = path.read_text(encoding="utf-8")
    match = re.search(rf"^{EVENT}::\r?\n(?P<body>(?:[ \t].*\n)+)", script, re.MULTILINE)
    expected = ["lockall", f"pokenavcall {CALL}", "waitmessage", "delay 30",
                "playfanfare MUS_REGISTER_MATCH_CALL", f"msgbox {REGISTERED}, MSGBOX_DEFAULT",
                "waitfanfare", "closemessage", "delay 30", "setflag FLAG_ENABLE_ROXANNE_MATCH_CALL",
                "clearflag FLAG_ENABLE_ROXANNE_FIRST_CALL", "releaseall", "end"]
    if match is None or [" ".join(line.split()) for line in match["body"].splitlines()] != expected:
        raise ValueError("Review the changed Roxanne call sequence before projecting it")

    events = output / "Events"
    text_path = output / "roxanne-dialogues.json"
    subprocess.run(["dotnet", event_tool, "dialogues", source, text_path, CALL, REGISTERED], check=True)
    dialogues = read(text_path)
    if {line["id"] for line in dialogues} != {CALL, REGISTERED} or any(
        line["sourcePath"] != SOURCE or line["sourceSha256"].lower() != digest for line in dialogues
    ):
        raise ValueError("Unexpected provenance for Roxanne's call dialogue")

    def op(code, argument="", value=0):
        return dict(code=code, argument=argument, value=value, target="PLAYER", value2=0, argument2="")

    # The same event owns both the incoming dialogue and contact registration.
    operations = [op("lockAll"), op("message", CALL), op("closeMessage"), op("delay", value=30),
                  op("playFanfare", "MUS_REGISTER_MATCH_CALL"), op("message", REGISTERED),
                  op("waitFanfare"), op("closeMessage"), op("delay", value=30),
                  op("setFlag", "FLAG_ENABLE_ROXANNE_MATCH_CALL"),
                  op("clearFlag", "FLAG_ENABLE_ROXANNE_FIRST_CALL"), op("releaseAll"), op("end")]
    program = dict(schemaVersion=1, label=EVENT, backend="control-flow", sourcePath=SOURCE,
                   sourceLine=script.count("\n", 0, match.start()) + 1, sourceSha256=digest.upper(),
                   unsupportedCommands=[], operations=operations)
    manifest_path = events / "campaign.json"
    manifest = read(manifest_path)
    reference = next(bundle for bundle in manifest["bundles"] if bundle["file"] == "rustboro-pokenav.json")
    base = read(events / reference["file"])
    bundle = dict(schemaVersion=1, events=[dict(id=EVENT, program=program, blockReason=None)],
                  dialogues=dialogues, macroSourceSha256=base["macroSourceSha256"])
    target = events / "incoming-pokenav.json"
    target.write_bytes((json.dumps(bundle, ensure_ascii=False, indent=2) + "\n").encode())
    manifest["bundles"].append(dict(file=target.name, sha256=sha(target)))
    write(manifest_path, manifest)
