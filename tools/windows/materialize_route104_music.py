"""Render historical campaign tracks from the local project history into campaign-music."""

import argparse
from array import array
import hashlib
from io import BytesIO
import json
import os
from pathlib import Path, PurePosixPath
import re
import subprocess
from tempfile import TemporaryDirectory
import wave
from zipfile import ZipFile


ROOT = Path(__file__).resolve().parents[2]
REVISION = "e3ecd96adac04644015918cc891cd3261617b74e"
RENDERER_REPOSITORY = "https://github.com/mudassarzahid/gba-audio-tools"
RENDERER_REVISION = "f58aa998d5b65bb7034333b623ce6c50bb1927da"
RENDERER_HASHES = {
    "core/mp2k/mp2k.c": "8089642eab3a040ff71b7b8f6ecd987f3308b12fd5a45eb2ab8d0f9512b367bc",
    "core/mp2k/mp2k.h": "ec1a7fb759e791d319f4f6e7e8608a6c094d8936f93f2fab9797e02f5a731e7a",
    "core/gba_export.h": "22c8938ee70c02143982cff71acc50eaab2a3eecd0d77d24da4c8c62f9c1d113",
}
SONGS = (("route104", 10), ("petalburg_woods", 9), ("dewford", 10), ("sailing", 9),
         ("encounter_aqua", 10), ("slateport", 10), ("register_match_call", 5))
FANFARE_TICKS = {"register_match_call": 135}
MIDIS = "sound/songs/midi"
BANKS = "sound/voicegroups"
ASSEMBLY = ("asm/macros/bit_width.inc", "asm/macros/m4a.inc", "asm/macros/music_voice.inc",
            "sound/MPlayDef.s")
CONFIG = ("include/config/battle.h", "include/config/general.h")
SAMPLE_TABLES = ("sound/direct_sound_data.inc", "sound/programmable_wave_data.inc")
KEYSPLITS = "sound/keysplit_tables.inc"
MIDI_CONFIG = f"{MIDIS}/midi.cfg"
SAMPLE_SYMBOL = r"(?:DirectSoundWaveData|ProgrammableWaveData)_\w+"
SAMPLE_RATE = 44100


def sha256(data):
    return hashlib.sha256(data).hexdigest()


def read_history(checkout, *paths):
    archive = subprocess.check_output(["git", "archive", "--format=zip", REVISION, *paths], cwd=checkout)
    with ZipFile(BytesIO(archive)) as sources:
        return {entry.filename: sources.read(entry) for entry in sources.infolist() if not entry.is_dir()}


def write_source(directory, relative, data):
    path = directory / relative
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(data)
    return path


def asm(text):
    # Adapt the native assembly's section and label syntax to Windows GNU as.
    text = re.sub(r"(?m)@[^\n]*", "", text)
    text = text.replace(".section .rodata", ".data")
    text = re.sub(r"(?m)^(\w+)::", r"\1:", text)
    return re.sub(r"(?m)\.align 2[^\S\n]*$", ".balign 4", text)


def pack_songs(checkout, scratch, invoke, source_hashes):
    midi_files = [f"{MIDIS}/mus_{name}.mid" for name, _ in SONGS]
    source_files = read_history(checkout, "tools/mid2agb", "tools/wav2agb", BANKS, *ASSEMBLY,
                                *CONFIG, *SAMPLE_TABLES, KEYSPLITS, MIDI_CONFIG, *midi_files)

    def use(relative):
        data = source_files[relative]
        source_hashes[relative] = sha256(data)
        return data

    def source_asm(relative):
        return asm(use(relative).decode())

    for path in CONFIG:
        write_source(scratch, path, use(path))
    for converter, standard in (("mid2agb", "c++11"), ("wav2agb", "c++17")):
        files = [write_source(scratch, path, use(path)) for path in source_files
                 if path.startswith(f"tools/{converter}/") and Path(path).suffix in {".cpp", ".h"}]
        invoke("g++", f"-std={standard}", "-O2", *(file for file in files if file.suffix == ".cpp"),
               "-o", f"{converter}.exe")

    options = dict(line.split(":", 1) for line in use(MIDI_CONFIG).decode().splitlines() if ":" in line)
    for path in midi_files:
        midi = write_source(scratch, path, use(path))
        invoke(scratch / "mid2agb.exe", midi, f"{midi.stem}.s", *options[midi.name].split())

    all_banks = {}
    for path, data in source_files.items():
        if path.startswith(f"{BANKS}/") and path.endswith(".inc"):
            voice_group = re.search(rb"(?m)^voice_group (\w+)", data)
            if voice_group:
                all_banks[voice_group[1].decode()] = path

    queue = [name for name, _ in SONGS]
    banks = {}
    for name in queue:
        if name not in banks:
            bank = banks[name] = source_asm(all_banks[name])
            queue.extend(re.findall(r"(?m)^\s+voice_keysplit(?:_all)?\s+voicegroup_(\w+)", bank))

    tables = "\n".join(source_asm(path) for path in SAMPLE_TABLES)
    sample_paths = dict(re.findall(rf'(?m)^({SAMPLE_SYMBOL}):\s*\.incbin\s+"([^"]+)"', tables))
    samples = {symbol: PurePosixPath(sample_paths[symbol])
               for symbol in sorted(set(re.findall(SAMPLE_SYMBOL, "\n".join(banks.values()))))}
    inputs = {path: path.with_suffix(".wav") if path.suffix == ".bin" else path for path in samples.values()}
    source_files.update(read_history(checkout, *sorted({str(path) for path in inputs.values()})))

    parts = [".data\n.equiv VER_64BIT, 0", *(source_asm(path) for path in ASSEMBLY)]
    # Resolve pointers to byte offsets inside the shared song and instrument pool.
    parts.append(r"""
.purgem ptrvalue
.macro ptrvalue symbol:req
.ifc \symbol,0
.int 0
.else
.int \symbol - blob_start
.endif
.endm
blob_start:
""")
    parts.extend(f"ptrvalue mus_{name}" for name, _ in SONGS)
    parts.extend([source_asm(KEYSPLITS), *banks.values()])
    for symbol, path in samples.items():
        original = str(inputs[path])
        sample = write_source(scratch, original, use(original))
        if path.suffix == ".bin":
            binary = sample.with_suffix(".bin")
            invoke(scratch / "wav2agb.exe", "-b", sample, binary)
            sample = binary
        parts.append(f'.balign 4\n{symbol}:\n.incbin "{sample.relative_to(scratch).as_posix()}"')
    for name, _ in SONGS:
        sequence = (scratch / f"mus_{name}.s").read_text(encoding="utf-8")
        parts.append(asm(re.sub(r"(?m)^\s*\.(?:include .*|end\s*)$", "", sequence)))

    (scratch / "songs.s").write_text("\n".join(parts) + "\n", encoding="utf-8", newline="\n")
    invoke("as", "--64", "-o", "songs.o", "songs.s")
    if "RELOCATION RECORDS" in invoke("objdump", "-r", "songs.o", capture=True):
        raise ValueError("Historical MP2K data did not assemble to self-contained offsets.")
    invoke("objcopy", "-O", "binary", "-j", ".data", "songs.o", "songs.bin")


def write_wave(path, raw, frames):
    values = array("h", raw)
    if len(values) != frames * 2 or not 0 < max(-min(values), max(values)) < 32767:
        raise ValueError(f"Unexpected PCM length, silence or clipping in {path.name}.")
    with wave.open(str(path), "wb") as output:
        output.setparams((2, 2, SAMPLE_RATE, frames, "NONE", "not compressed"))
        output.writeframes(raw)


def write_json(path, value):
    path.write_text(json.dumps(value, indent=2) + "\n", encoding="utf-8", newline="\n")


def materialize(checkout, renderer, toolchain, output):
    if output.exists() and (not output.is_dir() or any(output.iterdir())):
        raise FileExistsError("Select a new or empty campaign-music directory.")
    for relative, digest in RENDERER_HASHES.items():
        if sha256((renderer / relative).read_bytes().replace(b"\r\n", b"\n")) != digest:
            raise ValueError(f"Renderer file {relative} does not match {RENDERER_REVISION}.")

    output.parent.mkdir(parents=True, exist_ok=True)
    environment = dict(os.environ, PATH=str(toolchain) + os.pathsep + os.environ["PATH"])
    with TemporaryDirectory(prefix=".route104-music-", dir=output.parent) as temporary:
        scratch = Path(temporary)
        stage = scratch / "campaign-music"
        stage.mkdir()

        def invoke(program, *args, capture=False):
            path = toolchain / (program + ".exe") if isinstance(program, str) else program
            result = subprocess.run([path, *args], check=True, cwd=scratch, env=environment,
                                    text=True, stdout=subprocess.PIPE if capture else None)
            return result.stdout

        source_hashes = {}
        pack_songs(checkout, scratch, invoke, source_hashes)
        invoke("gcc", "-std=c99", "-O2", "-I", renderer / "core",
               Path(__file__).with_name("render_mp2k_loops.c"), "-o", "render.exe", "-lm")

        tracks = []
        loop_markers = {}
        for index, (name, voices) in enumerate(SONGS):
            raw = scratch / f"{name}.pcm"
            duration = FANFARE_TICKS.get(name)
            arguments = [str(duration)] if duration else []
            markers = [int(value) for value in invoke(scratch / "render.exe", "songs.bin", str(index),
                                                    str(voices), raw, *arguments, capture=True).split()]
            begin, end, _ = markers
            frames = begin if duration else end
            if duration:
                begin = end = 0
            identifier = f"MUS_{name.upper()}"
            path = stage / f"mus_{name}.wav"
            write_wave(path, raw.read_bytes(), frames)
            origin = f"{MIDIS}/mus_{name}.mid"
            tracks.append({"Id": identifier, "Frames": frames, "SampleRate": SAMPLE_RATE, "Looping": not duration,
                           "LoopBeginFrame": begin, "LoopEndFrame": end, "Source": f"{REVISION}:{origin}",
                           "SourceSha256": source_hashes[origin], "WavSha256": sha256(path.read_bytes())})
            loop_markers[identifier] = markers
            print(f"{identifier} {frames} PCM frames at {SAMPLE_RATE} Hz")
        write_json(stage / "catalog.json", {"SchemaVersion": 1, "Tracks": tracks})
        write_json(stage / "provenance.json", {
            "SourceRevision": REVISION,
            "Renderer": {"Name": "gba-audio-tools MP2K", "Repository": RENDERER_REPOSITORY,
                         "Revision": RENDERER_REVISION, "SourceSha256LF": RENDERER_HASHES},
            "PackedDataSha256": sha256((scratch / "songs.bin").read_bytes()),
            "SourceHashes": dict(sorted(source_hashes.items())),
            "LoopMarkers": loop_markers,
        })
        if output.is_dir():
            output.rmdir()
        stage.rename(output)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path, help="New or empty campaign-music directory")
    parser.add_argument("--renderer", required=True, type=Path, help="Pinned local gba-audio-tools checkout")
    parser.add_argument("--toolchain", required=True, type=Path, help="MinGW-w64 UCRT64 bin directory")
    parser.add_argument("--source", type=Path, default=ROOT, help="Local Git repository holding the historical revision")
    args = parser.parse_args()
    materialize(args.source.resolve(), args.renderer.resolve(), args.toolchain.resolve(), args.output.resolve())


if __name__ == "__main__":
    main()
