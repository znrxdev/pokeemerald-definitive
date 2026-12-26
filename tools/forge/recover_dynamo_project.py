"""Recover the editable Dynamo package and its original atlases from a local Windows PCK."""

import argparse
import hashlib
import json
from pathlib import Path
import struct

from prepare_local_maps import ROOT, write


MANIFEST = "NativeCampaign/campaign-packages.json"
PACKAGE = "NativeCampaign/legacy-route104/forge-package.json"


def read_directory(pack):
    header = pack.read(40)
    if header[:8] != b"GDPC\x04\x00\x00\x00":
        raise ValueError("Expected a standalone Godot v4 PCK.")
    base, index = struct.unpack_from("<QQ", header, 24)
    pack.seek(index)
    count, = struct.unpack("<I", pack.read(4))
    entries = {}
    for _ in range(count):
        length, = struct.unpack("<I", pack.read(4))
        if not 0 < length < 4096:
            raise ValueError("Invalid PCK path length.")
        name = pack.read(length).rstrip(b"\0").decode("utf-8")
        offset, size, _, flags = struct.unpack("<QQ16sI", pack.read(36))
        if name in entries:
            raise ValueError(f"Duplicate PCK entry: {name}")
        entries[name] = (base + offset, size, flags)
    return entries


def recover(pck, output):
    if output.exists() or output.is_relative_to(ROOT) or output.is_relative_to(pck.parent):
        raise ValueError("Use a new private directory outside the checkout and the backup.")
    with pck.open("rb") as pack:
        entries = read_directory(pack)

        def read(name):
            offset, size, flags = entries[name]
            if flags:
                raise ValueError(f"Expected an ordinary PCK resource: {name}")
            pack.seek(offset)
            data = pack.read(size)
            if len(data) != size:
                raise ValueError(f"Incomplete PCK resource: {name}")
            return data

        manifest = read(MANIFEST)
        installed, = [item for item in json.loads(manifest)["packages"] if item["id"] == "legacy-route104"]
        package_bytes = read(PACKAGE)
        if hashlib.sha256(package_bytes).hexdigest() != installed["sha256"]:
            raise ValueError("Campaign package checksum mismatch.")
        package = json.loads(package_bytes)
        project = package["project"]
        maps = {field["id"] for field in project["maps"]}
        if len(maps) != 35 or not {"MAP_ROUTE110", "MAP_MAUVILLE_CITY_GYM", "MAP_MAUVILLE_CITY_POKEMON_CENTER_1F"} <= maps:
            raise ValueError("This PCK is not the 35-map Dynamo backup.")

        atlases = {}
        for filename, digest in package["assets"].items():
            if Path(filename).name != filename or not filename.endswith(".png"):
                raise ValueError(f"Invalid atlas filename: {filename}")
            image = read(f"NativeCampaign/legacy-route104/assets/{digest}.png.bytes")
            if hashlib.sha256(image).hexdigest() != digest:
                raise ValueError(f"Atlas checksum mismatch: {filename}")
            atlases[filename] = image

        # Copy the installed input contracts verbatim for the private host overlay.
        overlay = output / "host-overlay"
        for name in entries:
            if not (name.startswith("NativeCampaign/") and name.endswith((".json", ".png.bytes")) or
                    name.startswith(("Imported/", "Events/")) and name.endswith(".json") or
                    name in {"WorldMaps.json", "WorldExtensions.json", "InteriorVisibility.json"}):
                continue
            file = overlay / name
            if not file.resolve().is_relative_to(overlay.resolve()):
                raise ValueError(f"Invalid overlay entry: {name}")
            file.parent.mkdir(parents=True, exist_ok=True)
            file.write_bytes(read(name))

    editable = output / "project"
    editable.mkdir(parents=True, exist_ok=False)
    (output / "campaign-packages.json").write_bytes(manifest)
    write(editable / "project.json", project)
    for name, data in atlases.items():
        (editable / name).write_bytes(data)
    print(f"Recovered {len(maps)} maps and {len(atlases)} verified atlases in {output}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("pck", type=lambda value: Path(value).resolve())
    parser.add_argument("output", type=lambda value: Path(value).resolve())
    args = parser.parse_args()
    recover(args.pck, args.output)
