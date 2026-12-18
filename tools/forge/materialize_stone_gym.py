"""Restore the local Rustboro Gym atlas from Git and the prebuilt import tools, offline."""

import argparse
from hashlib import sha256
from pathlib import Path
import subprocess
import tarfile
from tempfile import TemporaryDirectory


ROOT = Path(__file__).resolve().parents[2]
REVISION = "e3ecd96adac04644015918cc891cd3261617b74e"
ATLAS = "legacy-building-rustborogym-f57dc64a6df5.png"
DIGEST = "f57dc64a6df548cfe73c2f9bf63be35bf4c17aa4a9d20bf52cc0171aec0d264f"
SOURCE = (
    "data/maps/RustboroCity_Gym/map.json", "data/layouts/RustboroCity_Gym",
    "data/layouts/layouts.json", "data/tilesets/primary/building",
    "data/tilesets/secondary/rustboro_gym", "src/data/tilesets/headers.h",
    "src/data/tilesets/graphics.h", "src/data/tilesets/metatiles.h",
    "src/graphics.c", "src/tileset_anims.c", "include/fieldmap.h",
    "include/global.fieldmap.h", "include/constants/metatile_behaviors.h",
    "src/field_camera.c", "src/fieldmap.c",
)


def tool(project, assembly):
    for config in ("Release", "Debug"):
        path = ROOT / "tools" / project / "bin" / config / "net8.0" / assembly
        if path.is_file():
            return path
    raise FileNotFoundError(f"Build tools/{project}/{project}.csproj before importing.")


def verify(path):
    data = path.read_bytes()
    if sha256(data).hexdigest() != DIGEST:
        raise ValueError(f"Unexpected atlas SHA-256 at {path}. No files replaced.")
    return data


def materialize(directory):
    target = directory / ATLAS
    if target.exists():
        verify(target)
        return target

    importer = tool("Emerald.MapImport.Cli", "Emerald.MapImport.Cli.dll")
    forge = tool("Emerald.Forge.Cli", "forge.dll")
    with TemporaryDirectory(prefix="stone-gym-") as temp:
        folder = Path(temp)
        archive = folder / "source.tar"
        subprocess.run(["git", "--no-lazy-fetch", "archive", "-o", archive, REVISION, "--", *SOURCE],
                       cwd=ROOT, check=True)
        source = folder / "source"
        with tarfile.open(archive) as bundle:
            bundle.extractall(source, filter="data")

        legacy = folder / "legacy"
        (legacy / "Imported").mkdir(parents=True)
        (legacy / "WorldMaps.json").write_text('["RustboroCity_Gym"]', encoding="utf-8")
        subprocess.run(["dotnet", importer, source, "RustboroCity_Gym",
                        legacy / "Imported" / "RustboroCity_Gym"], cwd=ROOT, check=True)
        project = folder / "project"
        subprocess.run(["dotnet", forge, "project", "import-legacy", "MAP_RUSTBORO_CITY_GYM",
                        "--legacy", legacy, "--output", project, "--json"], cwd=ROOT, check=True)
        data = verify(project / ATLAS)

    directory.mkdir(parents=True, exist_ok=True)
    with target.open("xb") as output:
        output.write(data)
    return target


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=ROOT / "content/authored/maps/RustboroGym",
                        help="Destination directory for the atlas only.")
    try:
        print(f"Verified {materialize(parser.parse_args().output.resolve())}")
    except (OSError, ValueError, subprocess.CalledProcessError, tarfile.TarError) as error:
        parser.error(str(error))
