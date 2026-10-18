# Expansion native Windows port: progress record

Status date: 2026-10-17

This document separates verified results from work that is still only planned
or under investigation.  A successful title probe is not treated as a
successful game-runtime port.

## Source revisions and branches

| Repository | Revision used | Working branch | Purpose |
| --- | --- | --- | --- |
| `rh-hideout/pokeemerald-expansion` | `73b3fbeb574327cd9420c89e56bef5aa3c08fead` | `phase2/native-runtime` | Definitive Phase 2 base |
| `fuddlesworth/pokeemerald-native` | `a5589b181c0ecab001ac5554079cab1f076fe832` | read-only `native-local/vanilla` reference | Portable runtime reference |
| Phase 1 native experiment | `e428eccbf9829efde46e533080def1cff07c8dfe` and `716283ebc...` | preserved in the separate Native checkout | Windows build and physical/special experiment; not overwritten |

Both histories contain the common commit
`83df84e40623b79281f2397faa611cbf044170bd` (2026-06-27).  This makes
three-way comparison reliable, but does not make a whole-tree merge safe.

## Toolchain snapshot

- MSYS2 UCRT64 host GCC 16.2.0.
- `arm-none-eabi-gcc` 16.2.0, GNU binutils 2.47 and newlib 4.6 from the
  MSYS2 UCRT64 packages.
- SDL2 2.32.10 and libpng 1.6.59 for the host-side probe.
- Expansion still uses its ARM/GBA GNU17 build for the reference ROM.

Expansion's Windows documentation states that WSL is the supported route and
that MSYS2 is not supported.  WSL is not installed on this host, so the minimum
host-tool portability fixes below were made and kept independent from gameplay
changes.

## Architecture findings

Expansion is larger and structurally newer than Native: this revision contains
384 C translation units under `src`, compared with 322 in Native.  Native's
portable layer has 10 platform files and about 3,120 lines of C plus pervasive
changes for pointer width, GBA register emulation, DMA/BIOS calls, renderer,
audio, input, clock and save storage.

A dry three-way merge from the shared ancestor reports 109 conflicts.  They
span scripts, battle data, save structures, audio, generated data and core C
files.  The result confirms that merging the projects wholesale would risk
replacing Expansion mechanics and data.  The selected strategy is therefore:

1. keep Expansion as the authoritative tree;
2. port host build and platform interfaces first;
3. adapt pointer-width/script encodings against Expansion's current formats;
4. bring up renderer/input, then save/clock, then audio;
5. use Expansion's existing mechanics instead of re-porting them from Native.

## Reference GBA build

The untouched revision was attempted first and failed in host tools before any
game object linked:

1. `tools/preproc/c_file.cpp` used `%ld` for a Windows `size_t` and failed under
   `-Werror` on LLP64.
2. `mapjson.exe` exceeded Windows' command-line limit when passed every map JSON
   path.
3. two Python learnset generators decoded UTF-8 source as the active Windows
   code page.

The fixes are deliberately narrow: `%zu`, an `@response-file` accepted by
`mapjson`, and explicit UTF-8 file I/O.  The final ARM/GBA build result will be
recorded here after the first full asset generation completes.

## Native title bootstrap

`make native-title-probe` builds
`pokeemerald-expansion-native-probe.exe` directly in the Expansion checkout.
It is a PE32+ x86-64 SDL2 executable and statically links SDL2, libpng and zlib;
only Windows system DLLs remain.  It loads the title assets owned by this
Expansion revision, renders at the GBA logical resolution, blinks the prompt,
and accepts keyboard input.

Verified on Windows:

| Check | Result |
| --- | --- |
| Compiles with warnings as errors | PASS |
| PE32+ x86-64 executable | PASS |
| Starts from a clean directory without MSYS2 DLLs | PASS |
| Renders Expansion title assets | PASS |
| Right-arrow input changes the scene and window reports `INPUT OK` | PASS |
| Game runtime, exploration, battle, save/load and sound | NOT IMPLEMENTED by this probe |

This bootstrap proves the native compiler/SDL/asset/input path only.  It must
not be described as a playable native build.

## Runtime port backlog

| Subsystem | State | Main dependency/risk |
| --- | --- | --- |
| x64 build graph and assembled-data response files | In progress | command length and pointer-sized relocations |
| GBA memory/register model, BIOS and DMA | Pending | integrate Native platform files with current Expansion globals |
| SDL renderer and real game main loop | Pending | GBA RAM sections, callbacks, palette/OAM compatibility |
| Expansion script data on x64 | Pending | pointer-sized encodings and alignment in newer macros |
| Saves and RTC | Pending | keep GBA-compatible serialized layout despite host pointers |
| Audio | Pending | newer Expansion music tables and 64-bit alignment |
| Headless regression harness | Pending | adapt Native scenarios to Expansion startup/configuration |
| Battle, exploration, save/load, sound regression | Pending | requires the real runtime, not the title probe |

## Interim base recommendation

Keep `pokeemerald-expansion` as the definitive base.  The shared ancestor and
the isolated SDL milestone show that Native's host layer can be used as a
reference, while the 109 whole-tree merge conflicts show why moving Expansion
features back into Native is the higher-risk direction.  This recommendation
remains interim until the real Expansion main loop reaches title/gameplay and
save/load has passed regression tests.
