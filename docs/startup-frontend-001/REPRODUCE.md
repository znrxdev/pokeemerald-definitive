# Reproducción y dependencias

SDK10.0.402, targetnet8.0, Godot4.7.2Mono y plantillas ya instaladas en toolchain.local. Sin nuevas librerías/NuGet/parsers generales. Los37assets están versionados; el juego compila/ejecuta sin regenerar arte ni acceder al checkout C.

Desde `C:\Users\PC\Documents\Codex\2026-10-17\fase-experimental-integraci-n-de-pokeemerald\csharp\game`: `dotnet build PokemonEmeraldDefinitive.slnx --no-restore -p:UseSharedCompilation=false`; `dotnet test PokemonEmeraldDefinitive.slnx --no-build --no-restore --logger trx --results-directory RUTA-PRIVADA-NUEVA`. Los harnesses afectados usan las recetas en `C:\Users\PC\Documents\Codex\startup-frontend-presentation-001\evidence\FRONTEND-HARNESS-RESULTS.json` y sus logs. Reutilizar4workers aislados.

Runtime se lanzó con `C:\Users\PC\Documents\Codex\startup-frontend-presentation-001\tools\run.py` y su helper de escritorio privado/inactivo, sin fallback ni cambios de foco. Receipts: frontend-normal-ui-r3 (Godot60), frontend-config-reload-godot30, frontend-story-godot30, frontend-windows-full (Windows30), frontend-windows-config-read (Windows60), frontend-windows-remapped-world-write/read, native-heroes-gallery y frontend-windows-art. Reproducir con save-dir/preferences-dir/evidence-dir privados nuevos; nunca usar saves del propietario.

Oráculos portables:

```powershell
python -B tools/startup_validation/verify_preferences.py "C:\Users\PC\Documents\Codex\startup-frontend-presentation-001\evidence\frontend-windows-full\startup-result.json" "C:\Users\PC\Documents\Codex\startup-frontend-presentation-001\evidence\frontend-windows-config-read\startup-result.json" "C:\Users\PC\Documents\Codex\startup-frontend-presentation-001\evidence\frontend-windows-full\new-game-result.json" "OUTPUT-NUEVO.json"
./tools/startup_validation/verify_hero_pixels.ps1 -WorkspaceRoot "C:\Users\PC\Documents\Codex\startup-frontend-presentation-001" -ReportPath "OUTPUT-ARTE-NUEVO.json"
```

El segundo solo lee PNG/paletas fuente estáticas; no compila/ejecuta C. Para regenerar arte en un staging limpio se usa el builder existente de Godot con `--build-startup-assets=RUTA-FUENTE`, nunca un checkout C ejecutado. No regenerar por rutina: los recursos/manifest ya están guardados.

Rollback: conservar597b2d7 de código y el export sf001; el checkpoint de campaña d32d638 y wr002 quedan intactos. Si se requiere volver, preparar otra copia/worktree desde el commit aprobado o aplicar una reversión revisada; no hacer reset/clean ni sustituir originales automáticamente. Las preferencias schema1 no se mezclan con GameSaveV1/V2; no borrar/migrar saves o config del propietario.
