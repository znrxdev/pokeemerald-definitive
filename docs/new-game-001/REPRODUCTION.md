# Reproducción y recuperación

Canónico: `C:\Users\PC\Documents\Codex\2026-10-17\fase-experimental-integraci-n-de-pokeemerald\csharp\game`. Staging: `C:\Users\PC\Documents\Codex\new-game-legal-start-001\game`. Evidencia: `C:\Users\PC\Documents\Codex\new-game-legal-start-001\evidence`. No utilizar saves del propietario. SDK10.0.402,targetNET8,Godot4.7.2Mono y pwsh existentes;sin dependencias nuevas. Restore usa el feed Godot local `ROOT/csharp/toolchains/nuget/godot-4.7.2` y caché NuGet ya existente. Source completo no se regenera para jugar;los scripts/mapas se distribuyen como recursos y los datasets como recursos de los proyectos existentes.

```powershell
dotnet build PokemonEmeraldDefinitive.slnx --no-restore -p:UseSharedCompilation=false
dotnet test PokemonEmeraldDefinitive.slnx --no-build --no-restore --logger trx --results-directory NUEVA_RUTA
```

Para runtime usar los wrappers `tools/run.py`, `run_new_game_validation.py`, `verify_new_game.py`, `verify_cross_process.py` y `verify_new_game_cross_host.py` en el workspace externo. Los receipts registran args,cwd,duración,desktop privado switched=false/fallback=false y salida. Para otra ejecución cambiar labels/directorios/ID de export: los helpers rechazan colisiones. No ejecutar scripts que ya completaron con sus mismos labels. `run_new_game_validation.py --kind windows --game CANONICAL --exe EXE --label LABEL_NUEVO --may --treecko --nickname` crea3 procesos con save privado. La secuencia ordinaria del producto no requiere esos argumentos ni --trainer-start/--gamesave-proof.

Export nueva verificada: `C:\Users\PC\Documents\Codex\2026-10-17\fase-experimental-integraci-n-de-pokeemerald\csharp\releases\051\ng001-active\EmeraldDefinitive051.exe`,SHA EXE `16e0ec3cfd398b938f514de95ff2474b532b5061ada78f92226dba3f7584d55d`. El manifest de todos los199 archivos identifica también DLL/PCK,no solo el apphost. Se produjo mediante `tools/project.py export --run-id ng001 --attempt active --no-portable-copy` en desktop privado;no volver a usar el ID existente ni duplicar el payload.

Recuperación: checkpoint de código canónico `e485d3f08cd6e9e9961616d39a1ef3115b009e05`,staging c1be20c17cfa10c7049cbf89e8dee489b162e017. Baseline anterior809707 y build bt001-active permanecen intactos. Para examinar otra revisión crear una copia independiente;no reset/clean/stash/rebase ni sustituir saves reales. Las variantes de dominio V1/V2 son explícitas y no intercambiables por renombrar. No se migró ningún save del propietario. La build anterior sigue conservada;no se ha borrado nada para liberar espacio.

Reportes externos FINAL-REPORT.json,CODEX-HANDOFF.md,NEXT_EXACT_TASK.md y SOURCE-MANIFEST.json registran después del commit documental el HEAD final y hashes. No se necesita ZIP en esta entrega.
