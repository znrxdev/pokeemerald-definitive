"""Prepare independent, size-limited ZIPs for a private handoff of owner-selected material."""
import argparse
import hashlib
from pathlib import Path
import subprocess
import sys
import zipfile

import prepare_local_maps as pipeline

MIB = 1024 * 1024
FORMATS = set(".json .inc .s .h .c .txt .party .bin .pal .png .4bpp .8bpp .gbapal "
              ".mid .midi .wav .ogg .flac .aif .aiff .mp3 .webp .bmp .gif .csv .tbl .lz".split())
ERRORS = (OSError, ValueError, KeyError, TypeError, subprocess.SubprocessError)


def revision(root):
    try:
        head = pipeline.run("git", "-C", root, "rev-parse", "--show-toplevel").strip()
        if Path(head).resolve() == root:
            return pipeline.run("git", "-C", root, "rev-parse", "--verify", "HEAD").strip()
    except (OSError, ValueError):
        pass
    return "unversioned"


def checked(root, relative):
    parts = relative.replace("\\", "/").split("/")
    if any(not part or part.startswith(".") or ":" in part or part.endswith((" ", ".")) for part in parts):
        raise ValueError(f"Unsafe relative path: {relative}")
    path = root
    for part in parts:
        path /= part
        if path.is_symlink() or getattr(path.lstat(), "st_file_attributes", 0) & 0x400:
            raise ValueError(f"Links are not allowed: {relative}")
    if not path.resolve().is_relative_to(root):
        raise ValueError(f"Outside source: {relative}")
    return path


def selected(root, relative):
    path = checked(root, relative)
    if path.is_dir():
        if (path / ".git").exists():
            raise ValueError(f"Nested repository: {relative}")
        for child in sorted(path.iterdir()):
            if not child.name.startswith("."):
                yield from selected(root, child.relative_to(root).as_posix())
    elif path.is_file() and path.suffix.lower() in FORMATS:
        yield path


def digest(path):
    sha = hashlib.sha256()
    with path.open("rb") as stream:
        for data in iter(lambda: stream.read(MIB), b""):
            sha.update(data)
    return sha.hexdigest()


class Volumes:
    """Budget for deflate expansion and both ZIP headers, then verify the closed archive."""
    def __init__(self, folder, limit):
        self.folder, self.limit = folder, limit
        self.archive = None
        self.paths = []
        self.entries = 0

    def close(self):
        if self.archive is None:
            return
        self.archive.close()
        self.archive = None
        path = self.paths[-1]
        if path.stat().st_size > self.limit:
            raise ValueError(f"ZIP size exceeded: {path.name}")
        with zipfile.ZipFile(path) as archive:
            if archive.testzip() is not None:
                raise ValueError(f"Corrupt ZIP: {path.name}")

    def add(self, path, name, origin, expected=None):
        size = path.stat().st_size
        budget = self.limit - 512 - 2 * len(name.encode())
        chunk = min(64 * MIB, budget * 99 // 100)
        if chunk <= 0:
            raise ValueError(f"Path too long for volume: {name}")
        parts = []
        whole = hashlib.sha256()
        with path.open("rb") as stream:
            while True:
                data = stream.read(chunk)
                if not data and parts:
                    break
                whole.update(data)
                member = name if size <= chunk else f"_chunks/{name}.{len(parts) + 1:05}"
                overhead = 256 + 2 * len(member.encode()) + len(data) // 100
                if (self.archive is None or self.entries >= 60000 or
                        self.archive.fp.tell() + self.directory + len(data) + overhead > self.limit):
                    self.close()
                    target = self.folder / f"forge-{len(self.paths) + 1:03}.zip"
                    self.paths.append(target)
                    self.archive = zipfile.ZipFile(target, "x", zipfile.ZIP_DEFLATED)
                    self.directory, self.entries = 22, 0
                self.archive.writestr(member, data)
                self.entries += 1
                self.directory += 46 + len(member.encode())
                parts.append(dict(zip=self.paths[-1].name, member=member, bytes=len(data),
                                  sha256=hashlib.sha256(data).hexdigest()))
                if not data:
                    break
        if size != sum(p["bytes"] for p in parts) or expected and expected != whole.hexdigest():
            raise ValueError(f"Changed input: {name}")
        return dict(path=name, origin=origin, bytes=size, sha256=whole.hexdigest(), parts=parts)


def generated_files(report):
    yield "catalogue/WorldMaps.json"
    for name, entry in report.get("maps", {}).items():
        if entry.get("layout"):
            for file in ("manifest.json", "map.json", "atlas.png"):
                yield f"catalogue/Imported/{name}/{file}"
        for stage in ("callbacks", "events", "partial"):
            if entry.get(stage):
                yield f"events/{name}/{stage}.json"
    for key in report.get("projects", {}):
        yield f"projects/{key}"
        yield f"packages/{key}"


def package(source, output, inventory, names, sources, intermediates, extras, limit, source_revision=None):
    pipeline.check_paths(source, output)
    maps, tiles = pipeline.inventory(inventory)
    if names:
        maps = {name: maps[name] for name in names}
    if not (sources or intermediates) or (extras and not sources):
        raise ValueError("Select sources or intermediates. Extra paths require --include-sources.")
    if not 1 <= limit <= 1024:
        raise ValueError("Use --max-mib between 1 and 1024")
    issues = {}
    inputs = pipeline.required_inputs(maps, tiles)
    supplemental = set()
    for rel in extras:
        try:
            files = list(selected(source, rel))
        except FileNotFoundError:
            issues["extra/" + rel] = "Requested dependency not found"
            continue
        if not files:
            issues["extra/" + rel] = "No supported files"
            continue
        supplemental.update(path.relative_to(source).as_posix() for path in files)
    if sources:
        used_tilesets = {symbol for _, _, pair in maps.values() for symbol in pair}
        for symbol in sorted(used_tilesets):
            relative = f"data/tilesets/{tiles[symbol]}/anim"
            if (source / relative).exists():
                supplemental.update(path.relative_to(source).as_posix() for path in selected(source, relative))
    # Keep valid maps when one map fails static checks. Never read through a link.
    valid = {}
    for name, row in maps.items():
        try:
            subset = {name: row}
            for rel in pipeline.required_inputs(subset, tiles):
                checked(source, rel)
            pipeline.validate(source, subset, tiles)
            valid[name] = row
        except ERRORS as error:
            issues[f"{name}/validation"] = str(error)

    output.mkdir(parents=True, exist_ok=False)
    (output / ".gitignore").write_text("*\n", encoding="ascii")
    build = output / "work"
    report = {}
    if intermediates and valid:
        try:
            pipeline.prepare(source, build, valid, tiles, False, inventory)
        except ERRORS as error:
            issues["import"] = str(error)
        if (build / "report.json").is_file():
            report = pipeline.read(build / "report.json")
            if report["inventory"] != pipeline.sha(inventory):
                raise ValueError("The inventory changed during import")
            inputs.update(report["inputs"])
            issues.update(report["errors"])

    def redact(message):
        for root, alias in ((source, "<source>"), (output, "<output>"), (pipeline.ROOT, "<engine>"),
                            (Path.home(), "<home>")):
            for version in (str(root), root.as_posix(), str(root).replace("\\", "\\\\")):
                message = message.replace(version, alias)
        return message

    files = {}
    def include(path, name, origin, expected=None):
        key = name.casefold()
        if key in files and files[key][1] != name:
            raise ValueError(f"Ambiguous path: {name}")
        files[key] = (path, name, origin, expected)

    if sources:
        for rel in sorted(inputs | supplemental):
            try:
                path = checked(source, rel)
                if not path.is_file() or path.suffix.lower() not in FORMATS:
                    raise ValueError("Unsupported source file")
                include(path, "source/" + path.relative_to(source).as_posix(), "source",
                        report.get("inputs", {}).get(rel))
            except ERRORS as error:
                issues["source/" + rel] = str(error)
    if report:
        for rel in generated_files(report):
            for path in selected(build, rel):
                include(path, "generated/" + path.relative_to(build).as_posix(), "generated")
    issues = {redact(key): redact(value) for key, value in issues.items()}
    complete = not issues and (not intermediates or bool(report.get("complete")))
    summary = dict(report, complete=complete, errors=issues, selected=list(maps), validated=list(valid))
    pipeline.write(output / "report.json", summary)
    include(output / "report.json", "report.json", "validation")
    manifest = dict(schema=1, sourceRevision=source_revision or revision(source),
                    engineRevision=revision(pipeline.ROOT), inventory=inventory.name,
                    inventorySha256=pipeline.sha(inventory), maps=list(maps), complete=complete,
                    sources=sources, intermediates=intermediates, files=[])
    staging = output / "pending"
    staging.mkdir()
    volumes = Volumes(staging, limit * MIB)
    try:
        for key in sorted(files):
            manifest["files"].append(volumes.add(*files[key]))
        pipeline.write(output / "manifest.json", manifest)
        volumes.add(output / "manifest.json", "manifest.json", "index")
    finally:
        volumes.close()
    (output / "SHA256SUMS").write_text("".join(f"{digest(p)}  {p.name}\n" for p in volumes.paths),
                                       encoding="ascii")
    staging.rename(output / "zip")
    print(f"ZIP files in {output / 'zip'}")
    for path in volumes.paths:
        print("  " + path.name)
    print("Complete" if complete else f"Partial result. Check {output / 'report.json'}")
    return 0 if complete else 1


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("--source", type=Path, required=True)
    cli.add_argument("--inventory", type=Path, default=pipeline.INVENTORY)
    cli.add_argument("--output", type=Path, required=True)
    cli.add_argument("--map", action="append", help="Repeat for a subset of inventory maps")
    cli.add_argument("--include-sources", action="store_true")
    cli.add_argument("--include-intermediates", action="store_true")
    cli.add_argument("--extra", action="append", default=[], help="Additional authorized relative file or directory")
    cli.add_argument("--max-mib", type=int, default=64, help="Maximum MiB per ZIP (1–1024, default 64)")
    cli.add_argument("--revision", help="Owner-supplied source revision if Git HEAD is unavailable")
    args = cli.parse_args()
    return package(args.source.resolve(), args.output.resolve(), args.inventory.resolve(), args.map,
                   args.include_sources, args.include_intermediates, args.extra, args.max_mib, args.revision)


if __name__ == "__main__":
    try:
        sys.exit(main())
    except ERRORS as error:
        sys.exit(f"Packaging failed: {error}")
