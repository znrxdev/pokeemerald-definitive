"""Stage the supplied Mauville Pokémon Center first floor for private campaign use."""

import argparse
from hashlib import sha256
from pathlib import Path
import shutil

from coast_hall import mount_imported_map
from prepare_local_maps import build_tools, check_paths, read, run, sha, write
from stage_coast import overlay
from stage_dynamo_museum import at, merge_sheet

CENTER = "MauvilleCity_PokemonCenter_1F"
CITY = "MauvilleCity"
HEAL_LOCATION = "HEAL_LOCATION_MAUVILLE_CITY"


def event_digest(path):
    # HistoricalCampaign normalizes Windows newlines before verifying JSON.
    return sha256(path.read_text(encoding="utf-8").encode("utf-8")).hexdigest()


def verified_header(source, report, name):
    relative = f"data/maps/{name}/map.json"
    path = source / relative
    if sha(path) != report["inputs"][relative]:
        raise ValueError("Map header changed since import: " + name)
    return read(path)


def link_interior(city, field, exterior, interior):
    entrance_index, = [index for index, warp in enumerate(exterior["warp_events"])
                        if warp["dest_map"] == field["id"]]
    entrance = exterior["warp_events"][entrance_index]
    arrival_index = int(entrance["dest_warp_id"])
    exits = [(index, warp) for index, warp in enumerate(interior["warp_events"])
             if warp["dest_map"] == city["id"]]
    if not exits or arrival_index not in {index for index, _ in exits}:
        raise ValueError("The supplied interior needs a reciprocal city exit.")
    expected = [dict(id=f"warp-{index}", at=at(warp["x"], warp["y"]), map=city["id"],
                     destination=f"warp-{entrance_index}", oneWay=index != arrival_index)
                for index, warp in exits]
    if field["warps"] != expected or any(warp["id"] == f"warp-{entrance_index}" for warp in city["warps"]):
        raise ValueError("The supplied doors differ from the unmodified import.")
    x, y = entrance["x"], entrance["y"]
    city["terrain"][y * city["width"] + x] = "portal"
    city["warps"].append(dict(id=f"warp-{entrance_index}", at=at(x, y), map=field["id"],
                              destination=f"warp-{arrival_index}", oneWay=False))
    city["warps"].sort(key=lambda warp: int(warp["id"].removeprefix("warp-")))
    if city["warps"][entrance_index]["id"] != f"warp-{entrance_index}":
        raise ValueError("The adapted interior requires its original city warp index.")


def attach_center(center, header, imported, report, host, output):
    nurse, = [actor for actor in header["object_events"] if actor["graphics_id"] == "OBJ_EVENT_GFX_NURSE"]
    center["campaignBase"] = CENTER
    center["inheritedActors"] = [
        dict(id=nurse["local_id"], script=nurse["script"],
             reason="Use the campaign's standard healing and recovery services.")
    ]

    layout = imported / "catalogue/Imported" / CENTER
    for name, expected in report["maps"][CENTER]["layout"].items():
        if sha(layout / name) != expected:
            raise ValueError("Center resource changed since import: " + name)
    mount_imported_map(imported, output, host / "NativeCampaign/campaign-packages.json", CENTER)
    projected = output / "Imported" / CENTER
    map_path = projected / "map.json"
    metadata = read(map_path)
    if metadata["Header"]["object_events"] != header["object_events"]:
        raise ValueError("The Center actors differ from the verified source header.")
    # The old man uses a dynamic profile that is currently missing. The other
    # visitors discuss him or the excluded connectivity service.
    metadata["Header"]["object_events"] = [nurse]
    write(map_path, metadata)
    projected_manifest = projected / "manifest.json"
    manifest = read(projected_manifest)
    for entry in manifest["files"]:
        if entry["path"] == "map.json":
            entry["sha256"] = sha(map_path).upper()
    write(projected_manifest, manifest)

    campaign = read(host / "Events/campaign.json")
    reference = campaign["centerBindings"]
    original = host / "Events" / reference["file"]
    if event_digest(original) != reference["sha256"].lower():
        raise ValueError("The base campaign center bindings have changed.")
    bindings = read(original)
    if HEAL_LOCATION in bindings["HealLocations"]:
        raise ValueError("Mauville's recovery point is already registered.")
    bindings["HealLocations"].append(HEAL_LOCATION)
    events = output / "Events"
    events.mkdir()
    binding_path = events / reference["file"]
    write(binding_path, bindings)
    reference["sha256"] = event_digest(binding_path)
    write(events / "campaign.json", campaign)


def stage(base, source, imported, manifest, host, output):
    for path in (base, source, imported, host):
        check_paths(path, output)
    report = read(imported / "report.json")
    center_header = verified_header(source, report, CENTER)
    city_header = verified_header(source, report, CITY)
    tools = build_tools()
    output.mkdir(parents=True)
    (output / ".gitignore").write_text("*\n", encoding="ascii")
    workspace = output / "project"
    shutil.copytree(base, workspace)
    project_file = workspace / "project.json"
    project = read(project_file)
    geometry_dir = imported / "projects/combined"
    geometry = read(geometry_dir / "project.json")
    city, = [field for field in project["maps"] if field["id"] == city_header["id"]]
    center, = [field for field in geometry["maps"] if field["id"] == center_header["id"]]
    if center["actors"] or center["events"] or any(field["id"] == center["id"] for field in project["maps"]):
        raise ValueError("Start from the active campaign and the unmodified Center geometry.")
    merge_sheet(workspace, project, geometry_dir, geometry, center)
    center.update(name="Mauville Pokémon Center", campaignRegion=center_header["region_map_section"],
                  allowCycling=False)
    link_interior(city, center, city_header, center_header)
    attach_center(center, center_header, imported, report, host, output)
    project["maps"].append(center)
    write(project_file, project)
    print(run("dotnet", tools["forge"], "world", "validate", "--project", project_file, "--json"))
    package = output / "package"
    print(run("dotnet", tools["forge"], "content", "build", "--project", project_file, "--output", package, "--json"))
    overlay(package, manifest, output)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for option in ("base", "source", "imported", "manifest", "host", "output"):
        parser.add_argument("--" + option, type=lambda value: Path(value).resolve(), required=True)
    args = parser.parse_args()
    stage(args.base, args.source, args.imported, args.manifest, args.host, args.output)
