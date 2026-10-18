# Native port bootstrap

`title_probe.c` is a deliberately small Windows x64/SDL2 bootstrap used to
validate the host compiler, renderer, Expansion-owned title assets and input
before the GBA runtime is replaced subsystem by subsystem.

This probe is not the game runtime and is not evidence that gameplay, saves or
audio have already been ported.  It exists to provide the first independently
testable native milestone while the real platform layer is integrated.

From an MSYS2 UCRT64 shell:

```sh
make native-title-probe
./pokeemerald-expansion-native-probe.exe graphics/title_screen
```

The target statically links SDL2, libpng and zlib, so the generated executable
does not need those toolchain DLLs beside it.

Controls: arrows move Rayquaza; Enter, Space or Z confirms input; Escape exits.
