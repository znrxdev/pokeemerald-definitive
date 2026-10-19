# Expansion native Windows port: progress record

Status date: 2026-10-18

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

## Native runtime milestone

`make native-windows` now builds `pokeemerald-native.exe` from the real
Expansion engine.  The current artifact is PE32+ x86-64, 45,014,387 bytes,
has 14 PE sections, and has SHA-256
`F54EC45786D6197031A0840D8149B2E4DC21E63FD98A868837ECB627A253DBB1`.
SDL2 and its support libraries are statically linked; the import table contains
only Windows system/UCRT DLLs.

The port preserves pointer-sized values in Expansion's generated scripts and
tables instead of truncating host pointers to GBA `u32`.  A small PE linker
script also groups the thousands of compound-literal read-only sections emitted
by current binutils; without it Windows rejects the image before entry point.

Verified on Windows:

| Check | Result | Evidence/limit |
| --- | --- | --- |
| Native x64 compile and link | PASS | `native-runtime-build-68.txt` (source objects rebuilt; final link completed) |
| Real window starts | PASS | SDL window captured while the intro/title animation was running |
| Copyright, Expansion intro and Emerald title render | PASS | deterministic PNG frames under `headless-title-r6-shots` |
| Keyboard START/input path | PASS | title transitions to `NEW GAME / OPTION` |
| New Game/Birch/name screens | PASS | entered the name `Haaaaaa` and completed confirmation |
| First overworld maps | PASS | moving truck `[25,40]` to Littleroot `[0,9]`; player input caused the transition |
| Expansion physical/special split | PASS (isolated engine test) | Waterfall selects Attack; Shadow Ball selects Sp. Attack |
| Audio mixer produces changing output | PASS (pipeline only) | deterministic WAV/audio hashes change during intro and music |
| Deterministic regression | PASS | two 9,106-frame exploration runs have identical SHA-256 `44407DDE5804BAD837B6A9213A635F096EBD5D910E1D2ED0734A6983D8DFFF6D` |
| In-game battle demonstrating physical/special | PASS (wild runtime) | Native fixture executes Waterfall (physical) and Shadow Ball (special) through the production controllers; trainer AI remains pending |
| Save to native flash file | PASS | `headless-save-r30.sav`, 131072 bytes, 56403 non-FF bytes; no process error |
| Restart and load saved map | PASS | `headless-load-r31.state.txt` starts at saved map `[1,0]`, position `[8,7]` |
| Audio heard and judged in a normal session | PENDING | generated samples/hashes are verified, subjective playback is not |
| Mega Evolution | PENDING | do not start until battle and save/load baselines pass |
| Followers and day/night | PENDING | evaluation follows the core runtime baseline |

Native-specific failures found and fixed during this milestone:

- active-low GBA key input made every frame look like the soft-reset chord;
- RTC and mGBA logging touched GBA hardware addresses;
- RFU detection initialized an absent wireless adapter and hardware timers;
- a new-game front-sprite animation dereferenced a null battle allocation;
- naming-screen sprites outlived their freed screen state for one host frame;
- a synchronous background-DMA wait could never progress in the monothreaded
  host loop;
- the PE linker created more than 9,000 orphan sections until they were grouped.

## Runtime port backlog

| Subsystem | State | Main dependency/risk |
| --- | --- | --- |
| x64 build graph and PE link | Verified for current tree | warning cleanup and packaging remain |
| GBA memory/register model, BIOS and DMA | Partially verified | more screens may expose hardware-only wait paths |
| SDL renderer, input and real game main loop | Verified through initial overworld | broader map/UI regression pending |
| Expansion script data on x64 | Verified through startup and initial map scripts | battle/contest/late-game scripts pending |
| RTC | Verified at startup with deterministic test clock | day/night behavior pending |
| Save storage | Verified for normal save/restart | corruption handling and link-save variants remain pending |
| Audio | Pipeline verified | audible playback and broader song/SFX coverage |
| Headless regression harness | Operational | add battle, save/load and feature scenarios |
| Battle regression | Pending | first mandatory gate before Mega Evolution |

## Phase 2.1 validation checkpoint (2026-10-18)

The native save path now survives a normal save/restart cycle.  Additional
negative probes were run against a valid save: an 8 KiB truncation returned to
the new-game state with exit code 0, while controlled byte changes were rejected
or ignored without a crash (exit code 0).  These probes are safety checks, not a
claim that corruption recovery semantics match the GBA implementation.

The full Expansion battle test runner was also invoked with controlled move
filters.  It began compiling the ARM test image, but it is an mGBA/GBA test
artifact rather than the native Windows executable.  A separate
`NATIVE_BATTLE_TEST` fixture now uses the production warp and
`BattleSetup_StartWildBattle` paths in a test-only executable.  Evidence
`../evidence-phase2/native-wild-battle-r13.state.txt` reaches Route 102 with
`battle: 1` after the transition and no access violation.  The transition
callback lifetime bug that caused the earlier `0xC0000005` was fixed by
clearing native VBlank/HBlank callbacks before releasing transition state.
Selection of a move, HP change, battle completion and return to the overworld
are still pending; physical/special behavior therefore remains verified only
by the isolated engine test at this checkpoint.

Audio hashes and generated WAV samples remain reproducible.  Manual listening
through a normal Windows session is still pending.

## Phase 2.2 native battle runtime checkpoint (2026-10-18)

The test-only `NATIVE_BATTLE_TEST` fixture was corrected to prepare the player
party after the production map-load path and to populate the opponent through
the production `CreateWildMon` constructor. `CreateMon` is followed by
`CalculateMonStats`, because the former intentionally leaves HP/stat fields
uninitialized. Evidence `../evidence-phase2/native-wild-battle-r27.*` was run
with `pokeemerald-native-battle-test.exe` (SHA-256
  `1FD34AFA9A0394E415CB89036311B08ED63B894CA98579E584C68A8C508AD46A`).

Observed in the native executable:

- PASS: production warp and `BattleSetup_StartWildBattle` reach a real battle;
  player Mudkip is `50/50`, opponent Zigzagoon is `19/19`.
- PASS: the player controller reaches the action menu and emits `FIGHT`.
- PASS: the move controller selects slot 0, move `127` (Waterfall), category
  `1` (`DAMAGE_CATEGORY_PHYSICAL`).
- PASS: the battle engine applies real damage (`gBattleMons[0].hp` `50 -> 47`
  and opponent `19 -> 0`) and completes the faint/return sequence.
- PASS: `gMain.inBattle` clears and the production callback returns to the
  overworld at map `[0,17]` without an access violation.
- PARTIAL: the post-battle fixture logs HP/level/EXP/money (`50 -> 47` HP,
  EXP `5477` in evidence `native-wild-battle-r27.stderr.txt`), but a separate
  restart-and-load assertion for this exact post-combat save is still pending.
- PENDING: Shadow Ball must be selected and executed in a second real turn;
  trainer battles, status effects, switching and multi-session persistence are
  not claimed by this checkpoint.

The controller trace is compiled only into the test executable under
`NATIVE_BATTLE_TEST`; production objects and the production executable remain
unmodified by these diagnostics.

The r30 multi-turn run additionally records PP and status fields. Shadow Ball
was selected twice as slot 1 and the battle consumed PP (`15 -> 14`) while the
opponent's HP progressed through `102 -> 51 -> 35 -> 17 -> 0`. This is an
integrated controller/engine result, not an isolated damage-function probe.

## Phase 2.3 advanced native battle validation (2026-10-18)

The deterministic target was raised to level 50 so the opponent survives
multiple turns. Evidence `../evidence-phase2/native-wild-battle-r30.*` uses
`pokeemerald-native-battle-test.exe` SHA-256
`7DA20B58EDEBD2E7C9C8DB7D40C6773F7EE34F516D3EAF8F565FC18B89EC9F93`.

- PASS: Shadow Ball is selected by the real player controller as slot 1,
  move `247`, category `2` (`DAMAGE_CATEGORY_SPECIAL`).
- PASS: the rival survives several turns; HP traces show `102 -> 51 -> 35 ->
  17 -> 0` while the battle callback remains active.
- PASS: PP is consumed by the engine (`PP1 15 -> 14`) and the battle returns
  to the overworld without an access violation.
- PASS: the scenario executes repeated production turns and records status
  fields (`0` in this no-status case).
- PENDING: a two-Pokémon party with a forced in-battle switch has not yet
  been validated.
- PENDING: trainer battle initialization through a script/approaching-trainer
  route, AI decisions, reward money and event flags remain to be implemented.
- PENDING: exact post-combat persistence requires a second process to load the
  generated save and compare party HP/EXP/PP/progress; the current fixture
  only proves the save is written after the battle.

This checkpoint deliberately leaves Mega Evolution, followers and day/night
untouched. The Shadow Ball and multi-turn results are automated traces; no
manual audiovisual validation is claimed here.

## Follow-up audit: trainer and persistence gates (2026-10-19)

The trainer path was audited without introducing a shortcut. `BattleSetup_StartTrainerBattle`
does not construct a battle from only a trainer ID: it requires a populated
`TrainerBattleParameter`, script-return pointers, approaching-trainer state and
the normal script context. Calling it from the current overworld fixture with
zeroed parameters would be an invalid production context, so no trainer PASS
is claimed. A dedicated script-driven fixture is still required.

Likewise, the current fixture writes a save after combat but reinitializes its
party on startup. It cannot be used as the second-process persistence oracle
without first adding a load-only test mode that observes the loaded party
before any fixture mutation. Exact post-combat persistence therefore remains
PENDING rather than being inferred from file size or process exit status.

## Interim base recommendation

Keep `pokeemerald-expansion` as the definitive base.  This is now supported by
more than the isolated probe: the real Expansion engine reaches its title,
main menu, new-game flow and initial overworld maps as a native Windows x64
process.  Native remains the reference for platform behavior, while the 109
whole-tree merge conflicts show why moving Expansion mechanics back into Native
is the higher-risk direction.  The recommendation remains provisional only
because battle and save/load have not yet passed their required regressions.

## Native save inspection and script-driven trainer fixture (2026-10-19)

The test executable now has two mutually separate persistence roles.  With
`--battle-save-snapshot`, process 1 waits for the production battle callbacks
to return to the field, saves through `TrySavingData(SAVE_NORMAL)`, writes a
structured snapshot and exits.  With `--inspect-save`, process 2 disables
`NativeBattleTest_Tick`, follows the normal Continue/load path, waits for
`CB2_Overworld`, and only then observes the loaded save.  It never calls
`PrepareBattleParty` or changes the loaded party, bag, money or flags.

`tools/native/run_postbattle_persistence.ps1` creates an isolated directory,
starts both processes independently, checks the 128 KiB save, removes only the
nonpersistent frame counter, and compares the complete JSON snapshots.  The
snapshot uses the production decryption accessors for money and bag quantities;
an initial raw-field implementation was rejected when it exposed different
ciphertexts across loads.

The trainer scenario does not call `BattleSetup_StartTrainerBattle` itself. It
warps through the normal map loader to Route 102 at `(33,17)`, inside the sight
line of the existing Calvin object event. Field control detects the trainer,
runs `Route102_EventScript_Calvin`, and that script supplies the trainer battle
parameters and return context. Evidence is under
`../evidence-phase2/native-trainer-r49/`.

| Check | Result | Evidence |
| --- | --- | --- |
| Load-only inspector avoids party fixture | PASS | process 2 reaches frame 1143 with no `NATIVE_BATTLE` fixture trace |
| Process 1 battle, production save, exit | PASS | `process1.stderr.txt`: save status 1; `postbattle.sav`: 131072 bytes |
| Independent process 2 load | PASS | `process2.stdout.txt` reads flash sectors; `process2-loaded.json` emitted after overworld |
| Exact semantic comparison after restart | PASS | `result.json`; map, position, money, party, HP/status/EXP/PP, inventory and selected flags match |
| Existing trainer event/script initialization | PASS | Calvin sight event; battle starts at frame 7232 and returns at 9800 |
| Trainer victory effects | PASS | EXP `5460 -> 5477`, money `2840 -> 3080`, PP `15 -> 14`, Calvin flag `0 -> 1` |
| Trainer state persistence | PASS | both snapshots contain EXP 5477, money 3080, PP 14 and `trainerCalvin:1` |
| Opponent controller/AI participation | PARTIAL | opponent controller is active, but the level-5 Poochyena is defeated before a damaging AI action is observed |
| Multi-Pokemon voluntary/forced switching | PENDING | not implemented by this checkpoint |

Reproduction commands (PowerShell from the repository root):

```powershell
& C:\msys64\usr\bin\bash.exe -lc 'export PATH=/ucrt64/bin:/usr/bin:$PATH; make native-battle-test -j2'
.\tools\native\run_postbattle_persistence.ps1 `
  -Executable .\pokeemerald-battle-test-native.exe `
  -OutputDirectory ..\evidence-phase2\native-trainer-r49 `
  -Scenario trainer
& C:\msys64\usr\bin\bash.exe -lc 'export PATH=/ucrt64/bin:/usr/bin:$PATH; make tidy-native; make native-windows -j2'
```

Artifacts from the final builds:

- `pokeemerald-battle-test-native.exe`: SHA-256
  `656A52CFDCA0EBAAE3B1CAD7500FA39C2A5F7416C677A03C8317CD7D83A816E7`.
- `pokeemerald-native.exe`: clean PE32+ x86-64 production build, SHA-256
  `4A3302ABC1C624CE62DB2D56AD7A9CA7453396A6DEA61D1362986D7537F89706`.
- Production string/symbol inspection finds none of `--inspect-save`,
  `--battle-save-snapshot`, `--battle-scenario`, `NATIVE_BATTLE`,
  `NativeBattleTest` or `WriteSaveInspection`.
- The production load regression exits 0 and retains saved map `[1,0]`,
  position `[8,7]` (`production-load-regression-r49.state.txt`).

Mega Evolution, followers and day/night remain intentionally untouched.

## Phase 2.8: observable trainer AI offense (2026-10-19)

The Calvin event fixture now uses a level-8 Mudkip with Tackle so the real
level-5 Poochyena survives long enough to act.  No HP or status is changed by
the fixture after battle initialization.  Test-only instrumentation records
the AI's final move slot and target at `SetFinalChosenTarget`, then observes the
resulting production HP/status transition.  Only damaging moves can satisfy
the automatic offense assertion, preventing battle cleanup from masquerading
as damage.

Evidence `../evidence-phase2/native-ai-offense-r51/` verifies:

- PASS: Calvin starts through `Route102_EventScript_Calvin` and the normal
  approaching-trainer path.
- PASS: AI turn 1 selects slot 0, Tackle (`move=33`, physical), target 0, with
  35 PP; the engine applies `26 -> 23` HP.
- PASS: AI turn 2 selects the same legal move with 34 PP and applies
  `23 -> 20` HP.
- PASS: player input continues, Tackle PP changes `35 -> 32`, Calvin is
  defeated, and the battle returns to Route 102.
- PASS: EXP changes `314 -> 354`, money `3000 -> 3080`, and Calvin's flag is
  set.
- PASS: process 2 loads the saved HP 20, EXP 354, money 3080, PP and flag
  exactly; `result.json` reports PASS.

Test executable SHA-256:
`9D681BC94C2A530995953DDC5D7A16BEA684214DE97FCB4E4F7C3AED14470011`.

## Phase 2.8: three-member party and voluntary switch (2026-10-19)

The `trainer-switch` scenario constructs Mudkip, Treecko and Torchic through
the production Pokemon constructors. Test-only input automation is invoked
only from the real action-menu and party-menu handlers: it presses Down/A to
emit `B_ACTION_SWITCH`, selects party slot 1 and accepts the normal `SHIFT`
action. It does not call the switch callback directly and does not write
battle HP, party order or the selected-mon result.

Evidence `../evidence-phase2/native-voluntary-switch-r55/` verifies:

- PASS: the initial saved-party count is 3 and Mudkip is the initial active
  species (`258`).
- PASS: the production menus switch to Treecko (`252`), whose battle HP and
  moves are loaded normally; the trace records `voluntary-switch from=258
  to=252`.
- PASS: after the switch, the player controller selects a real Treecko move;
  Pound PP changes `35 -> 32` during the completed trainer battle.
- PASS: the pending AI target baseline follows the real switch from Mudkip to
  Treecko, then observes Tackle reducing Treecko from 24 to 20 HP; Treecko
  eventually reaches 9/24 HP without fixture writes to HP.
- PASS: victory returns to Route 102, awards EXP to Mudkip and Treecko, awards
  money, and sets Calvin's trainer flag.
- PASS: an independent second process loads all three members with exact
  species, level, HP, status, EXP and PP equality. Map, money, inventory and
  selected flags also match; `result.json` reports PASS.
- PENDING: forced switching after a faint and complete player defeat are not
  covered by this scenario.

The test executable used for this evidence has SHA-256
`96726B4550375E817A125A09ADE47405FF492EEDB255A43190A926AD42CEA876`.

## Phase 2.8: forced switch after production faint (2026-10-19)

The independent `trainer-forced-switch` fixture starts with a legal level-1
Wurmple whose only useful action is Growl, followed by level-8 Mudkip and
Torchic. Calvin's unmodified Poochyena therefore supplies all HP loss. The
test-side party-menu driver observes the real `PARTY_ACTION_SEND_OUT` state,
navigates to a living member, and confirms the existing `SEND OUT` callback.

Evidence `../evidence-phase2/native-forced-switch-r57/` verifies:

- PASS: AI Tackle reduces Wurmple `11 -> 3 -> 0`; the fixture never writes
  battle HP after initialization.
- PASS: the normal faint sequence opens the mandatory party menu; production
  code sends Mudkip (`258`) out with 26 HP.
- PASS: Mudkip receives another real AI Tackle (`26 -> 23`), then selects and
  executes moves; its Tackle PP reaches 33.
- PASS: the battle finishes normally, sets Calvin's flag, awards money and
  raises Mudkip EXP `314 -> 354` while fainted Wurmple remains at 0 HP.
- PASS: a separate process reloads the three-member party, including exact
  fainted HP, replacement HP, PP, EXP, money, map and flag values.
- PENDING: a complete team defeat and its whiteout/recovery path remain to be
  exercised.

Test executable SHA-256:
`22BA992C141A3EA4D0B15B96650BB6B0A331C73B9896190615D8CAFD035E5057`.

## Phase 2.8: complete defeat and whiteout recovery (2026-10-19)

The `trainer-defeat` fixture uses three distinct level-1 Pokemon with their
legal non-damaging Splash move: Hoppip, Magikarp and Feebas. It drives both
mandatory replacements through the production party menu and lets Calvin's
AI supply all damage. This avoids direct HP writes and prevents the fixture
from defeating the trainer accidentally.

Evidence `../evidence-phase2/native-defeat-r59/` verifies:

- PASS: Hoppip falls `11 -> 2 -> 0`; the mandatory menu sends Magikarp.
- PASS: Magikarp falls `11 -> 5 -> 0`; a second mandatory menu sends Feebas.
- PASS: Feebas falls `11 -> 2 -> 0`; before recovery, all three persistent
  party HP values are 0 and `gBattleOutcome` is `B_OUTCOME_LOST` (`2`).
- PASS: the normal whiteout returns to map `[0,0]` at `[10,19]`, heals all
  three members to 11 HP, deducts money `3000 -> 2992`, and leaves Calvin's
  flag clear so the trainer remains available.
- PASS: the process exits without an access violation, saves through the
  production serializer, and an independent process reloads the exact healed
  party, money, map, PP, inventory and flags.

Test executable SHA-256:
`521D582716E5FE7EE5E42A6ADAF269B5BAC72BC15253E6A794D719A6A350AF35`.

## Phase 2.8: poison and burn behavior (2026-10-19)

Two script-driven Calvin scenarios use a level-20 Gengar and legal status
moves. They execute the normal accuracy/effect scripts repeatedly; the fixture
does not write status bits or opponent HP. The acceptance gate requires both a
nonzero engine status and a later HP reduction while that status remains.

- PASS (`native-status-poison-r61`): Toxic (`move=92`) applies toxic poison
  (`status=0x80`) at 18 HP, and the end-of-turn engine reduces HP `18 -> 17`.
  The increasing toxic counter bits are deliberately masked when tracking the
  persistent poison bit.
- PASS (`native-status-burn-r62`): Will-O-Wisp (`move=261`) applies burn
  (`status=0x10`) at 18 HP, and burn damage reduces HP `18 -> 17`.
- PASS: both residual effects eventually defeat Poochyena through production
  scripts, return to Route 102, award money, set Calvin's flag and save/load
  exactly in an independent process.
- PARTIAL: Calvin's Yawn also produced observable sleep counters on Gengar and
  the resulting persistent sleep value survives save/load, but this scenario
  does not yet assert prevented actions and wake-up duration as a dedicated
  sleep test.
- INVESTIGATE: Gengar's total EXP remains 5460 when Poochyena faints solely
  from poison or burn, although money and trainer progress are awarded. This
  is recorded rather than treated as an EXP PASS.
- PENDING: dedicated paralysis, sleep, freeze and confusion behavior tests.

Both final status runs use test executable SHA-256
`92233A3280CB5BF7D43FF2A38C2694A9A644CC6E0F0C88034A3FB4077DF82D72`.

## Phase 2.8: paralysis, sleep, confusion and freeze attempt (2026-10-19)

Test-only probes were placed at the exact production canceler branches in
`battle_move_resolution.c`. They report only when paralysis, sleep, freeze or
confusion actually prevents an action (or when freeze recovers); they do not
change RNG, status, damage or the active battle script. Once the behavior is
observed, test-only button input selects the fixture's second legal move so the
normal battle can finish.

- PASS (`native-status-paralysis-r69`): Pikachu's Nuzzle sets `0x40`; the
  opponent enters `CancelerParalyzed`, loses an action, then the real move menu
  selects Quick Attack. HP, PP, EXP, money and flag persist after restart.
- PASS (`native-status-sleep-r63`): Breloom's Spore sets a four-turn sleep
  counter; `CancelerSleep` blocks an action at counter 3, then Mach Punch is
  selected and the battle completes. The final player status is clear.
- PASS (`native-status-confusion-r63`): Confuse Ray creates confusion counter
  3 and `CancelerConfused` takes the self-damage/action-prevention branch at
  counter 2. Shadow Ball then completes the trainer battle. Confusion is
  volatile and is absent from the post-battle snapshot as expected.
- FAIL/PENDING (`native-status-freeze-r64`, `r65`, `r68`): repeated legal
  Powder Snow attempts did not reach a verified `STATUS1_FREEZE` plus freeze
  canceler/recovery pair before the player party was defeated or input ended.
  An unrelated `0x40` status was intentionally rejected after the assertion
  was tightened to require the status bit appropriate to each scenario.
- FAIL (`native-status-freeze-r67`): adding Leftovers to extend the sampling
  window produced exception `0xC0000005` at module offset `0x1322d5`, inside
  `Cmd_playanimation`; that experimental item was removed. This remains a
  concrete native animation/item-path defect to diagnose, not a freeze PASS.

The final regression run `native-status-paralysis-r69` uses test executable
SHA-256 `4C795C80D18C0F3598DCB334967092554186809B6E710C097697922A7798F2BC`.
Dedicated freeze validation remains the only missing requested status among
poison, burn, paralysis, sleep, freeze and confusion.

## Phase 2.8: level-up, learned move and ordinary evolution (2026-10-19)

The `trainer-level-evolution` fixture creates a valid level-6 Wurmple and,
before battle initialization, sets its total EXP to one point below the normal
level-7 table threshold. No EXP, level, species, stats or moves are changed by
the fixture after the battle starts.

Evidence `../evidence-phase2/native-level-evolution-r72/` verifies:

- PASS: initial Wurmple state is level 6, EXP 342, HP 21/21, Tackle with 35 PP.
- PASS: four production Tackle selections consume PP `35 -> 31` and defeat
  Calvin's Poochyena.
- PASS: awarded EXP raises the total `342 -> 392`, crosses the normal threshold
  and raises Wurmple to level 7.
- PASS: the production evolution sequence selects Cascoon (`species=268`) from
  the fixed personality, recalculates max HP `21 -> 24`, and learns Harden
  (`move=106`, 30 PP) in the second move slot.
- PASS: victory money and Calvin's flag are applied, the game returns to Route
  102, and a separate process reloads exact species, level, HP, EXP, moves, PP,
  money, map, inventory and flags.
- PENDING: a four-move replacement prompt was not exercised because this
  fixture had an empty move slot.

The structured save inspector now exports move IDs as well as PP. Test
executable SHA-256:
`A2DA2A705D44D471CAF0DEDFE35CA527EFDA67A6CA6643F0A9675B4EBF007DC2`.

## Phase 2.9: repeatable native battle regression suite (2026-10-19)

`tools/native/run_native_regression.ps1` now runs the independently restartable
post-battle persistence test across the validated battle matrix.  `make
native-test` builds the instrumented executable and invokes that runner, while
the ordinary `native-windows` target remains separate.  The SHA-256 helper uses
the .NET cryptography API so the runner also works in the Windows PowerShell 5
environment supplied by the MSYS toolchain.

Evidence `../evidence-phase2/native-regression-r76/` verifies in one run:

- PASS: all 11 scenarios completed: wild, trainer victory, voluntary switch,
  forced switch, complete defeat/whiteout, poison, burn, paralysis, sleep,
  confusion, and level-up/evolution.
- PASS: every scenario created a real 128 KiB save, terminated process 1,
  loaded the save in a newly created process 2, and compared map, position,
  money, party species/level/HP/status/EXP/moves/PP, inventory and selected
  flags.
- PASS: `summary.json` reports `PASS` and records a distinct save SHA-256 for
  every scenario.  The instrumented executable SHA-256 was
  `A2DA2A705D44D471CAF0DEDFE35CA527EFDA67A6CA6643F0A9675B4EBF007DC2`.
- PENDING: freeze is deliberately excluded because the preceding attempts did
  not produce a verified freeze/canceler pair.  The Leftovers animation crash
  also remains open and prevents calling the entire battle surface stable.

Failed harness attempts `native-regression-r73/` through `r75/` are retained:
they document Windows PowerShell 5 returning a null cached `ExitCode` and the
MSYS host lacking `Get-FileHash`.  Both runner portability defects are fixed in
the r76 result; no game-state assertion was weakened.

## Phase 2.9: corrupt-save safety and backup recovery (2026-10-19)

The first exit-code-correct negative run (`native-save-corruption-r80`) exposed
a real production crash: an 8 KiB save terminated with Windows exception
`0xC0000005`.  The instrumented executable placed the fault at
`LoadGameSave+0x252`, where an erased sector id (`0xFFFF`) was used to index
`gRamSaveSectorLocations`.

Two related native safety defects were corrected:

- `Platform_ReadFlash` now reads the emulated flash buffer initialized by
  `ReadSaveFile`; missing host-file bytes therefore have the erased-flash value
  `0xFF` instead of leaving the destination buffer uninitialized.
- `GetSaveValidStatus` and `CopySaveSlotData` validate every disk-supplied
  section id before indexing the 14-entry location table.

`tools/native/run_native_save_corruption.ps1` generates all mutations in an
isolated output directory and retains the exact files, state streams, stdout,
stderr and structured summary. Evidence
`../evidence-phase2/native-save-corruption-r87/` verifies:

- PASS: valid 128 KiB save loads normally.
- PASS/process safety: 8 KiB truncation, 64 KiB partial write, invalid section
  checksum and a cleared section all fall back without an access violation.
- PASS: 131071-byte and 135168-byte size variants do not crash; their intact
  128 KiB flash content remains readable where applicable.
- PASS/backup recovery: a separate fixture run produced two complete slots
  with counters 1 and 2.  After corrupting section 0 of counter 2, the clean
  production executable loaded the older counter-1 slot at Route 102
  `[0,17]`, position `[33,17]` and reached an unlocked overworld.
- PASS: every r87 process returned exit code 0 and emitted no stderr.

The PowerShell runners now materialize the child process handle before waiting.
This is required for Windows PowerShell 5 to retain the exit code of these
short-lived GUI-subsystem executables; negative tests no longer accept a null
exit code.

Post-fix evidence `../evidence-phase2/native-regression-r88/` repeats all 11
battle/persistence scenarios with real exit-code enforcement. All report PASS.
The executable hashes for this run are:

- production `pokeemerald-native.exe`:
  `6906C31266CF40E562DD8627C24565BCB07A9FF074DC8583BB3E6490A7BD05F9`;
- instrumented `pokeemerald-battle-test-native.exe`:
  `49B766CD2584BFD4859F207E06C54A5A519F02C4B12FFA8E40E4FC555CAE8600`.

The clean production binary remains PE32+ x86-64.  String inspection finds none
of `--inspect-save`, `--battle-save-snapshot`, `--battle-scenario`,
`NATIVE_BATTLE`, `NativeBattleTest` or `WriteSaveInspection`.

## Phase 2.9: native animation argument safety and Leftovers (2026-10-19)

The retained `native-status-freeze-r67` crash was traced to
`PlayAnimation`: several legitimate battle scripts pass a null animation
argument pointer.  The GBA address space permits the historical dereference of
address zero, but Windows raises `0xC0000005`.  Portable builds now translate a
null animation argument to the same zero value before sending the existing
controller command; non-portable builds retain the original operation.

The dedicated `wild-leftovers` fixture equips the player before battle setup
and otherwise leaves held-item activation and HP updates to the production
battle engine.  Test instrumentation observes the existing `TryLeftovers`
success path without changing its result. Evidence
`../evidence-phase2/native-leftovers-r89/scenario/` verifies:

- PASS: the battle reaches the real held-item end-of-turn handler without an
  access violation; Leftovers activates three times while the player is
  damaged and requests 3 HP per activation.
- PASS: the battle returns to the overworld and saves through
  `TrySavingData(SAVE_NORMAL)`.
- PASS: an independent second process loads the save and produces the same
  structured state as process 1, including species, level, HP, status, EXP,
  moves, PP, money, inventory, flags and held item (`472`).
- PASS: the save inspector now exports `heldItem`, and the common persistence
  runner compares it automatically for every scenario.
- PENDING: the earlier freeze fixture still has not produced a deterministic
  freeze plus canceler/recovery pair; fixing the animation crash does not turn
  that unobserved mechanic into a PASS.

The instrumented executable used by the isolated Leftovers run has SHA-256
`BD51045860E5991666F5B5F096799588F767D74ED42F8B9A7E7A6DB1330B7463`;
its generated save has SHA-256
`D7072A2A963F4FB94EBA2A4311765D296BF98BEFB1E76DDC829329F8AB2DA1F2`.

The expanded regression evidence
`../evidence-phase2/native-regression-r90/summary.json` reports PASS for all
12 enabled scenarios: the previous 11-scenario matrix plus
`wild-leftovers`. Every scenario again completed a save/restart/load cycle in
two independent processes, now also comparing the held item. The test
executable SHA-256 is
`BD51045860E5991666F5B5F096799588F767D74ED42F8B9A7E7A6DB1330B7463`.

## Phase 2.9 release-candidate production verification (2026-10-19)

A `make tidy-native` followed by `make native-windows -j2` rebuilt the
production target from an empty native object directory. Evidence
`../evidence-phase2/native-production-r91/` verifies:

- PASS: the output is a 45,015,349-byte PE32+ x86-64 executable with SHA-256
  `E454563F90CB8C718CC50CBB4B5A63C2BB875787D5C12D5EE8F0248122208CCC`.
- PASS: binary string inspection finds none of `--inspect-save`,
  `--battle-save-snapshot`, `--battle-scenario`, `NATIVE_BATTLE`,
  `NativeBattleTest` or `WriteSaveInspection`.
- PASS: the clean executable loads a trainer-test save in an independent
  process, reaches Route 102 `[0,17]` at `[33,17]`, returns to unlocked
  overworld control, keeps exploration BGM `359` active, writes a 48,851,332
  byte audio capture and exits with code 0.
- AUTOMATED PASS / MANUAL PENDING: audio samples were produced by the Windows
  mixer and state tracing observed active BGM; human listening quality is not
  claimed by this automated run.

Fresh corruption evidence
`../evidence-phase2/native-save-corruption-r92/summary.json` exercises this
exact production executable. All eight cases return exit code 0 with empty
stderr: valid, 8 KiB truncation, 131071-byte size, 64 KiB partial write,
invalid checksum, cleared section, 135168-byte oversized file and two-slot
backup recovery. The valid/size-tolerated cases load Route 102, invalid saves
fall back safely, and the damaged newest slot recovers the older valid slot.

The remaining fundamental limitation is deterministic freeze behavior
coverage; it remains PENDING and is not represented as a runtime failure.

## Phase 3.0: first authentic native Mega Evolution (2026-10-19)

The `wild-mega` fixture prepares a level-50 Blaziken with Blazikenite and adds
the Mega Ring to the normal key-item pocket before invoking the existing wild
battle setup. It does not change form, battle stats, ability, type, PP, EXP or
outcome. The player controller receives a real START press on the production
move menu followed by an A press on Waterfall. Expansion's own gimmick,
form-change, battle-script, animation and end-battle reversion paths perform
the transformation.

Evidence `../evidence-phase2/native-mega-r95/` verifies:

- PASS: `CanMegaEvolve` and `AssignUsableGimmicks` recognize base Blaziken
  (`257`) holding Blazikenite (`314`) with the Mega Ring (`703`).
- PASS: the controller selects Mega Evolution and the production engine
  transforms the active battler to Mega Blaziken (`928`). Attack changes
  `125 -> 165`, ability changes Blaze (`66`) -> Speed Boost (`3`), and its
  Fire/Fighting types remain `11/2` as defined by the species data.
- PASS: Mega Blaziken executes Waterfall through the normal turn engine; PP
  changes `15 -> 14`, the wild opponent is defeated and total EXP changes
  `117360 -> 117430`.
- PASS: end-battle form handling restores species `928 -> 257` before the
  overworld save. The persistent object remains Blazikenite.
- PASS: an independent second process reloads exactly the base species, level,
  HP, EXP, moves, PP, held item, Mega Ring, inventory, money, flags and Route
  102 position from the 128 KiB save.

The instrumented executable SHA-256 is
`90539772393F235A6AB11ED4B6521C69F747D3A4167A94AA1E5ADCD33A8EAF26`;
the save SHA-256 is
`0EA8BD82C8F8AB9210D504451820691882207922ACFA4EE03157CBA97D030660`.
This validates one item-driven species and one normal single wild battle; the
wrong-item/no-item restrictions, post-Mega switching and other Mega species
remain PENDING rather than implied by this result.

Post-Mega evidence `../evidence-phase2/native-regression-r96/summary.json`
reports PASS for all 13 enabled scenarios. This repeats wild battle,
Leftovers, trainer AI/victory, voluntary and forced switches, complete defeat,
five validated status behaviors and level/evolution, while adding the authentic
Mega scenario. Every case includes save, process termination, independent
reload and structured comparison. The suite executable SHA-256 is
`90539772393F235A6AB11ED4B6521C69F747D3A4167A94AA1E5ADCD33A8EAF26`.

The production executable remains the clean r91 artifact with SHA-256
`E454563F90CB8C718CC50CBB4B5A63C2BB875787D5C12D5EE8F0248122208CCC`:
all Mega fixture code and command-line selection are guarded by
`NATIVE_BATTLE_TEST`, and no production source changed after that clean build.

Audiovisual evidence `../evidence-phase2/native-mega-av-r97/` adds 31 periodic
frame captures, deterministic frame/audio hashes and a 49,916,852-byte WAV;
the process exits with code 0. Visual inspection of frames 7200, 7500 and 8100
shows the normal Blaziken back sprite and battle UI, the Blazikenite reaction
message, then the distinct Mega Blaziken back sprite and confirmation message.
The background, opponent sprite and HP/name boxes show no evident corruption
in those captures. Graphics for this specific transformation are PASS; human
listening quality remains MANUAL PENDING.
# Fase 3.1 — Respaldo GitHub y restricciones de Mega (en curso)

Fecha: 2026-10-19

Respaldo: se añadió el remoto privado `definitive` apuntando a `https://github.com/znrxdev/pokeemerald-definitive.git`. La rama remota `main` (commit `ec53dc56de0a43396cdee3f23524268be294e63c`) se conservó intacta y no comparte historia con este checkout. El primer `git push` de la historia completa fue iniciado, pero se interrumpió al solicitarse detener la ejecución; `git ls-remote` confirmó que todavía no hay una rama de respaldo publicada. Queda pendiente reanudarlo.

En una comprobación posterior se confirmó que Windows sí dispone de MSYS2 UCRT64: `C:\msys64\ucrt64\bin` contiene GCC, CPP, pkg-config y arm-none-eabi-gcc. El build reproducible debe iniciar MSYS2 con `export PATH=/ucrt64/bin:/usr/bin:$PATH`.

El target `native-battle-test` compiló localmente tras corregir el PATH. Ejecutable generado: `pokeemerald-battle-test-native.exe`, SHA-256 `A9152316EF85872BA461202F50DE30FDF1CA953DDD3B1D75F3B9BA59BC250F20`.

Resultados actuales: `wild-mega-no-stone`, `wild-mega-wrong-item` y `wild-mega-no-ring` **PASS** con cierre/reinicio y comparación exacta de snapshots. Todos usaron el ejecutable SHA-256 `A9152316EF85872BA461202F50DE30FDF1CA953DDD3B1D75F3B9BA59BC250F20`; los saves de evidencia fueron `059B54ADAD3A3A2831993DBB1FDD622F837DB1110AB45AD7AD905E10A105DA74`, `87418201DE99458A57EB081736A556207974C0CEB4FD0B7D171B14601C811FC7` y `56C6CDAD8CDC3EA6075CCEBFCA5139C0376ED04422274D6C9FEB697A114F96F2`. `wild-mega-switch` quedó **FAIL/PENDING**: el fixture no completa el combate antes de agotar la secuencia de entradas y permanece en el menú/turno posterior al cambio. No se alteraron HP, especies ni flags artificialmente.

Respaldo verificado: `definitive/phase2/native-runtime` apunta a `0c2265b425e98471811cbecdead872dd989eb242`; `main` remoto permanece en `ec53dc56de0a43396cdee3f23524268be294e63c`. Se publicaron sin sobrescritura los tags `native-runtime-v0.1.0-rc1` y `phase3/native-mega-blaziken`.

- Implementados en el target exclusivo `native-battle-test` tres escenarios de rechazo legítimo: `wild-mega-no-stone`, `wild-mega-wrong-item` y `wild-mega-no-ring`.
- Cada escenario reutiliza `CanMegaEvolve`, `AssignUsableGimmicks` y el menú de combate de producción; no se alteran HP, especies ni flags para fabricar un resultado.
- El fixture registra `mega-rejected` y la compuerta de finalización exige que no haya transformación.
- Los scripts de persistencia y regresión ya aceptan y asertan los tres escenarios.
- Estado de verificación: **PENDING**. La compilación no pudo ejecutarse en este entorno porque faltan `gcc`, `cpp`, `pkg-config` y `arm-none-eabi-gcc` en el runtime MSYS2 disponible. El intento reproducible fue `make native-battle-test -j2`.
- El cambio de equipo después de Mega queda pendiente de una compilación válida del fixture para ajustar la temporización de menús sin introducir atajos.
- Añadido el escenario `wild-mega-switch`, que combina el menú legítimo de Mega con el equipo de tres Pokémon y exige cambio voluntario y movimiento posterior; queda **PENDING** hasta compilarlo y ejecutarlo.

## Fase 3.1 — cambio de equipo tras Mega y regresión (2026-10-19)

Se completó la automatización exclusiva de `native-battle-test` para continuar
por los menús de producción después de una transformación Mega. El fixture ahora
selecciona FIGHT antes de Mega, deja que Expansion transforme la especie y luego
selecciona POKÉMON, confirma el reemplazo y ejecuta un movimiento real con el
segundo Pokémon. El cambio de Mega (`257 -> 928`) no se cuenta erróneamente como
el cambio voluntario; el registro exige el cambio posterior (`928 -> 252`) y un
movimiento de Treecko.

Resultado **PASS** en `evidence-phase3.1-r13/wild-mega-switch`: se observaron
`mega-transformed`, `voluntary-switch count=2 from=928 to=252`, movimientos
posteriores, victoria, guardado, cierre y recarga en un segundo proceso. La
comparación post-reinicio cubrió mapa, posición, dinero, especies, niveles, HP,
estados, experiencia, objetos, movimientos, PP, inventario y flags.

Ejecutable de pruebas: `pokeemerald-battle-test-native.exe`, SHA-256
`628927C5CBBE7519AAFD01BC071B42E307B147A93F142A4E5D6B317D6780B760`.
Guardado de la prueba: SHA-256 `DC170754C520D1A4F9C88ED637B46926F6E7D0CC4870298DE448B885AEBB6F15`.

La regresión completa `evidence-phase3.1-r14` terminó **PASS** en los 17
escenarios habilitados, incluyendo `wild-mega-switch`, combates de entrenador,
cambios voluntarios/forzados, estados alterados, evolución y persistencia.
El log de compilación queda en `build/native-battle-test-fcc-switch.log`.

Se recompiló también el target de producción `native-windows` con log en
`build/native-windows-fcc-switch.log`. Su ejecutable limpio
`pokeemerald-native.exe` tiene SHA-256
`511E08C14B5C2ACB9E3C706381DB96C838AF3554BEDB7C575F3604DDA99557F6` y la
inspección de cadenas no encontró `NATIVE_BATTLE`, `NativeBattleTest`,
`wild-mega` ni `--battle-scenario`. La instrumentación permanece restringida a
`NATIVE_BATTLE_TEST`.

## FCC/NVIDIA NIM (verificación de infraestructura, 2026-10-19)

Se verificó el checkout externo de Free Claude Code en commit
`f919f46de3aef9b1602e2dc6c164219d4b87a684`, versión instalada
`6.16.16.dev1+gf919f46de`, fuera del árbol del juego. `fcc-doctor` reportó
`configuration.status=available`, NIM listo, sin errores y sin fallbacks.
El modelo configurado es `nvidia/nemotron-3-super-120b-a12b` mediante
`nvidia_nim`.

Una sesión separada `fcc-codex exec` ejecutó una prueba de herramienta en el
directorio aislado `C:\Users\PC\Documents\Codex\fcc-provider-smoke`: leyó un
archivo, escribió `result.txt` y lo imprimió desde terminal. **PASS**. El log de
FCC registró `provider_id=nvidia_nim`, respuestas HTTP 200 del endpoint NIM y
`outcome=success`; no se observó proveedor alternativo. Esto valida el enrutamiento
real del proceso FCC, pero no migra automáticamente esta conversación de Codex.

