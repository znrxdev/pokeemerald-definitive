"""Add the validated aquatic tables to an editable private campaign project."""
import argparse
from pathlib import Path
import shutil

from coast_fishing import add_fishing
from local_encounters import encounter_tables
from prepare_local_maps import build_tools, check_paths, read, run, write
from stage_coast import overlay


AQUATIC_MAPS = ("MAP_ROUTE110", "MAP_SLATEPORT_CITY")


def stage(base, archive, manifest, output):
    for path in (base, archive.parent, manifest.parent):
        check_paths(path, output)
    output.mkdir(parents=True)
    (output / ".gitignore").write_text("*\n", encoding="ascii")
    workspace = output / "project"
    shutil.copytree(base, workspace)
    project_path = workspace / "project.json"
    project = read(project_path)
    maps = {field["id"]: field for field in project["maps"]}
    water = encounter_tables(archive, AQUATIC_MAPS, "water")
    for map_id, table in water["maps"].items():
        field = maps[map_id]
        tables = field.get("encounters") or []
        if any(existing["method"] == "water" for existing in tables):
            raise ValueError(f"{map_id} already has a water encounter table")
        field["encounters"] = [*tables, table]
    old_rod = add_fishing(project, archive, AQUATIC_MAPS)
    write(output / "encounter-input.json", dict(water=water, oldRod=old_rod))
    write(project_path, project)
    forge = build_tools()["forge"]
    print(run("dotnet", forge, "world", "validate", "--project", project_path, "--json"))
    package = output / "package"
    print(run("dotnet", forge, "content", "build", "--project", project_path,
              "--output", package, "--json"))
    overlay(package, manifest, output)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for option in ("base", "archive", "manifest", "output"):
        parser.add_argument("--" + option, type=lambda value: Path(value).resolve(), required=True)
    args = parser.parse_args()
    stage(args.base, args.archive, args.manifest, args.output)
