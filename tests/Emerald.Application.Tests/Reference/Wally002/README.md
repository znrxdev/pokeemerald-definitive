# Independent Wally tutorial reference

Standard-library Python only. Copy both scripts to a new private directory.
Run `python oracle.py`, then `python oracle-initial-order.py`. Both reject an
existing output; no C or C# is executed. The second output must match the
SHA-256 of Corpus/wally-tutorial-turns002.json. Preserve exact script bytes.

The first generator preserves the old initial-order divergence as evidence.
The second prepares the first tie before the Ralts move selection, as source
battle_main.c:3475 does. Seed1 demonstrates identical final RNG but different
actions/HP/PP with the old ordering. The output includes each labeled draw and
an independent counterexample (seed12): the source-level randomized stats can
permit Ralts to faint before the throw. There is no source tutorial survival
clamp; the candidate explicitly rejects that unsupported terminal scene.

These are bounded generation/shared-turn contracts. They do not certify every
native scene entropy draw, audiovisual callback, ABI or gameplay autonomy.
