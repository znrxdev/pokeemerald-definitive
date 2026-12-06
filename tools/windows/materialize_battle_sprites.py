"""Copy previously stored GBA back frames from this checkout's Git history."""

import argparse
import hashlib
import json
from pathlib import Path
import subprocess


REVISION = "e3ecd96adac04644015918cc891cd3261617b74e"
FRAMES = (
    (129, "magikarp", "85bf3408fe2c700b76b52618a5c58ad9aac2cf8a154dcbe337852f85faf5b924"),
    (130, "gyarados", "64a2e2399317eb6dda208e8722c4dffe3d7e3dc9e0369392ea3c755b8d0f1f10"),
    (253, "grovyle", "2837b375cea61ee9ce5cb49abd77fa40ff4c3b64bacee43108bd6507da47bdbc"),
    (287, "slakoth", "dc37bead1956c79d010042a76172464fedf488ad39e488ef127dae16e89b2103"),
    (288, "vigoroth", "9c1f63cafdc0d71bbd669dc9f33b176b69792073d0a74715ba99b58feb334cb6"),
    (289, "slaking", "682f192e919dec1efbc5bdaadd2f372fcb6d256e2a74def64da1be79cb6c62ab"),
    (290, "nincada", "f89a9803bace154987b0ed6266f1e5412a41f960ad06cc0e5257fe29dbcf8fcc"),
    (291, "ninjask", "22f41b29b70e88ffbe9c5d876838f06dde80815c938dac368adce7a64cb06f82"),
)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path, help="New or empty local battle-sprites directory")
    args = parser.parse_args()
    checkout = Path(__file__).resolve().parents[2]
    assets = []
    for species, name, expected in FRAMES:
        source = f"graphics/pokemon/{name}/back_gba.png"
        data = subprocess.check_output(
            ["git", "show", f"{REVISION}:{source}"], cwd=checkout
        )
        if hashlib.sha256(data).hexdigest() != expected:
            raise ValueError(f"The local source frame differs for {name}.")
        entry = {
            "Species": species,
            "Direction": "back",
            "Shiny": False,
            "Image": f"{name}-back.png",
            "Provenance": f"Repository history {REVISION}, {source}, SHA-256 {expected}",
        }
        assets.append((data, entry))

    output = args.output.resolve()
    if output.exists() and any(output.iterdir()):
        raise FileExistsError("Select a new or empty battle-sprites directory.")
    output.mkdir(parents=True, exist_ok=True)
    for data, entry in assets:
        with (output / entry["Image"]).open("xb") as target:
            target.write(data)
    catalog = {"Schema": 1, "Sprites": [entry for _, entry in assets]}
    with (output / "catalog.json").open("x", encoding="utf-8") as target:
        json.dump(catalog, target, indent=2)
        target.write("\n")


if __name__ == "__main__":
    main()
