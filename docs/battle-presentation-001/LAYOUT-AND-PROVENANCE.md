# Battle Presentation Baseline 001

Task: `EMERALD-CANONICAL-BATTLE-PRESENTATION-BASELINE-001`.

Latest card refinement: see [ORIGINAL-CARD-REFINEMENT.md](ORIGINAL-CARD-REFINEMENT.md), including the owner-requested original layout, live EXP and smaller card typography. The sprite composition approved by the owner is preserved.

Base: canonical GameSave V1 commit `8ddd0eb37672735b1064ea5639b5a040fb4b46a1`.
The approved concept defines environments, frames and composition; it is not a source of Pokémon sprites.

## Coordinate contract

The existing SubViewport remains **240×160**, presented at nearest-neighbour **3×** in the existing host. The battle view is in a CanvasLayer of that SubViewport, independent of the world Camera2D. No global resolution change.

| Region | x | y | width | height |
|---|---:|---:|---:|---:|
| Opponent HUD | 6 | 6 | 112 | 30 |
| Player HUD | 122 | 76 | 112 | 40 |
| Command foreground | 0 | 118 | 240 | 42 |
| Player visible safe area | 8 | 38 | 104 | 80 |
| Opponent safe area | 128 | 4 | 104 | 68 |
| Near platform, partly behind foreground | 12 | 105 | 115 | 22 |
| Far platform | 135 | 58 | 98 | 17 |

### Back sprites are partial artwork

The owner corrected the first staging composition: lifting the whole back-sprite alpha box above the command panel exposes the originally unfinished lower edge. The first staging results are retained as superseded evidence, not claimed as the accepted composition.

The shared back-sprite ink baseline is now `(72,120)`, two pixels behind the foreground boundary at `y=118`. Visible ink is clipped at that boundary, at native scale, before drawing the foreground. The lower two ink rows are intentionally hidden. Opponent sprites keep full visibility on their platform at `(182,66)`.

`FullInk`, `Visible` and `HiddenBottomPixels` distinguish source artwork from the displayed portion. Tests require zero visible ink in the command region, exactly two hidden lower rows for back sprites, zero hidden rows for front sprites and no HUD overlap. There are no per-Treecko offsets, scaling exceptions, generated legs or modified Pokémon PNGs.

The C checkout was read textually only: `src/battle_anim_mons.c`, `sBattlerCoords`, `GetBattlerYDelta` and `GetBattlerSpriteFinal_Y`, show distinct player/opponent positioning and source species offsets. This baseline follows the foreground composition requested by the owner; it does not claim an exact port of every native animation coordinate, species offset or doubles layout.

## Runtime data and controls

The existing `TrainerBattleMenu098` remains the sole controller. Its command handling, turn resolution, item handling, switches, rewards and RNG are unchanged. Snapshot extensions project nickname/species name, primary status and move type from the existing session.

Names, level, numeric HP, HP bar, status, move names, PP, type, choices and messages are runtime data. HP colours are green above half, yellow above one fifth and red otherwise; this is presentation only. Long labels receive an explicit ellipsis without scaling the font. The source bitmap font is unchanged on disk; an in-memory copy removes opaque white cell backgrounds. Unavailable native glyphs display `?`, preserving the full nickname in game state and save data.

## Separated assets and provenance

Production resources are only `src/Emerald.Godot/BattlePresentation001/`: background, near/far platform, HUD frame, command frame and a sorted index of the 28 existing original Pokémon resource paths.

`artwork/battle-presentation-001/PROVENANCE.json` retains the three independent imagegen prompts and approved-reference SHA-256. Raw environment sources and the approved concept stay outside the Godot project resource root. The concept is not exported as a battle background or used to extract Pokémon.

`BattleArtAssets001` implements the deterministic final preparation: nearest resampling, fixed 34-colour palette, binary alpha threshold, trimmed platforms and code-native stepped frames. Newly generated texture imports use lossless compression, no mipmaps, `fix_alpha_border=false`, no premultiplication and nearest rendering. Original Pokémon/font files and import settings are preserved. Existing source licenses/provenance remain applicable; no new ownership of Pokémon artwork is claimed.

All 28 original Pokémon PNGs are compared by SHA-256 with the canonical baseline. Independent alpha bounds are measured using System.Drawing; literal placement vectors in Application tests cover Treecko, Wurmple, Marshtomp, Carvanha, Wingull and Shroomish.

## Reproduction and evidence levels

Build with the existing configured .NET/Godot toolchain:

```powershell
dotnet restore PokemonEmeraldDefinitive.slnx --disable-parallel
dotnet build PokemonEmeraldDefinitive.slnx --no-restore -p:UseSharedCompilation=false
dotnet test PokemonEmeraldDefinitive.slnx --no-build --no-restore --logger trx
```

The compiled production host accepts `--battle-presentation-proof --evidence-dir=NEW_DIRECTORY` after the engine `--` separator. It uses the real view and eight labelled **VISUAL_FIXTURE_NOT_GAMEPLAY** cases, captures geometry/PNGs and checks that party/RNG/money remain unchanged. Run with `--max-fps 30` and `60`. The existing `--gamesave-proof=write/read` independently tests actual NPC/menu/turns, confirmed victory, world return, save, full process exit and a second process loading the file without replaying the battle or reward.

Automated graphical validation uses the retained private-desktop harness in `C:\Users\PC\Documents\Codex\battle-presentation-001\tools`; it never switches desktop or falls back to foreground execution. Receipts and independent cross-process assertions are in that workspace's `evidence/` and `private-saves/`. Tests operate on private saves only.

The art builder is a developer command `--build-battle-art001 --art-source=RAW_SOURCE_DIRECTORY`. Reproduction requires a **new independent source copy with no generated BattlePresentation001 output directory**, retaining Battle066 originals and copying candidate code plus raw artwork. Existing outputs are refused, never overwritten by the builder.

## Scope and recovery

This is one exterior terrestrial battle baseline and the existing single-battle presentation. It does not add all biomes, complete move animations, a doubles HUD, native identity/OTID, GameSave V2, AI parity or autonomous campaign evidence. Battle global remains PARTIAL; autonomous gameplay remains NOT_TESTED.

Keep GameSave baseline `8ddd0eb...` and its `sv001-can` Windows release. Recovery uses a new independent checkout/export of that commit, not reset/clean of the active checkout. No original files, saves or historical builds are removed by this task. No work on frozen C, Forge, 066/068, M136 or D: is authorized here.
