"""Build an isolated cycling fixture from two local source layouts.

Use the Release CLI outputs or pass --importer and --forge. The package is for
--developer-mode --forge-proof=acro-terrain, never for campaign installation.
"""
import argparse
from pathlib import Path
from tempfile import TemporaryDirectory

from prepare_local_maps import ROOT, check_paths, read, run, write


def stage_geometry(source, catalogue, importer, forge, output):
    names = ["Route119", "SafariZone_North"]
    for name in names:
        folder = catalogue / "Imported" / name
        run("dotnet", importer, source, name, folder, "--timed-source-animations")
        document = read(folder / "map.json")
        if document["SourceGaps"] or not document["Header"]["allow_cycling"]:
            raise ValueError(f"{name}: expected complete cycling geometry")
        # Solo el terreno. Los eventos de clima, conexiones y actores de historia
        # no forman parte de una prueba privada de navegación.
        for key in ("object_events", "coord_events", "warp_events", "bg_events", "connections"):
            document["Header"][key] = []
        if name == "Route119":
            # El trazado de 140 filas supera el máximo de Forge. El recorte norte
            # conserva el origen y las tres capas de las barandillas de la fila 10.
            height = 24
            document["Height"] = document["Layout"]["height"] = height
            document["Cells"] = [cell for cell in document["Cells"] if cell["Y"] < height]
            document["DrawCells"] = [cell for cell in document["DrawCells"] if cell["Y"] < 2 * height]
        write(folder / "map.json", document)
    write(catalogue / "WorldMaps.json", names)
    run("dotnet", forge, "project", "import-legacy", *names, "--legacy", catalogue, "--output", output / "project")


def assemble(output, forge):
    path = output / "project/project.json"
    project = read(path)
    project.update(id="acro-terrain", name="Acro Bike")
    rails, slope = project["maps"]
    if rails["id"] != "MAP_ROUTE119" or slope["id"] != "MAP_SAFARI_ZONE_NORTH":
        raise ValueError("Unexpected source layouts")
    if rails["terrain"][405:410] != ["verticalBikeRail", *["isolatedVerticalBikeRail"] * 3, "verticalBikeRail"]:
        raise ValueError("Route 119 rail geometry changed")
    if slope["terrain"][862:982:40] != ["bumpySlope"] * 3 or slope["elevations"][822:1022:40] != [5, 5, 5, 0, 3]:
        raise ValueError("Safari slope geometry changed")
    rails.update(id="MAP_ACRO_RAILS", spawn=dict(x=5, y=6))
    slope.update(id="MAP_ACRO_SLOPE", spawn=dict(x=22, y=24))
    for field in (rails, slope):
        field.update(allowCycling=True, campaignMusic=None)
        if field["connections"] or field["warps"] or field["actors"] or field["events"]:
            raise ValueError("Expected only terrain in this isolated fixture")
    write(path, project)
    run("dotnet", forge, "world", "validate", "--project", path, "--json")
    run("dotnet", forge, "content", "build", "--project", path, "--output", output / "package", "--json")
    print(output / "package/forge-package.json")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--importer", type=Path,
                        default=ROOT / "tools/Emerald.MapImport.Cli/bin/Release/net8.0/Emerald.MapImport.Cli.dll")
    parser.add_argument("--forge", type=Path, default=ROOT / "tools/Emerald.Forge.Cli/bin/Release/net8.0/forge.dll")
    args = parser.parse_args()
    source, output = args.source.resolve(), args.output.resolve()
    check_paths(source, output)
    output.mkdir(parents=True)
    with TemporaryDirectory(dir=output) as catalogue:
        stage_geometry(source, Path(catalogue), args.importer.resolve(), args.forge.resolve(), output)
    assemble(output, args.forge.resolve())
