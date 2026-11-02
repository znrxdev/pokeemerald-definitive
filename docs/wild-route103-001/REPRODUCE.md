# Reproducción acotada

Desde el canónico `C:\Users\PC\Documents\Codex\2026-10-17\fase-experimental-integraci-n-de-pokeemerald\csharp\game`: `dotnet build PokemonEmeraldDefinitive.slnx --no-restore -p:UseSharedCompilation=false`; `dotnet test PokemonEmeraldDefinitive.slnx --no-build --no-restore` con resultados en una carpeta nueva privada. SDK10.0.402, targetnet8.0, Godot4.7.2Mono y sus plantillas existentes. No se añadieron dependencias.

Los oráculos independientes se ejecutan con Python3.12/stdlib desde cualquier CWD, usando rutas explícitas:

```powershell
python -B tools/wild_route103_validation/verify_wild_runtime.py "C:\Users\PC\Documents\Codex\wild-encounters-route103-001\evidence\route103-windows-normal\wild-result.json" "C:\Users\PC\Documents\Codex\2026-10-17\fase-experimental-integraci-n-de-pokeemerald\work\pokeemerald-expansion" "RUTA-NUEVA-PRIVADA.json" --route103 --loaded "C:\Users\PC\Documents\Codex\wild-encounters-route103-001\evidence\centered-final-windows-continue\wild-result.json"
python -B tools/wild_route103_validation/verify_route103_map.py "C:\Users\PC\Documents\Codex\2026-10-17\fase-experimental-integraci-n-de-pokeemerald\csharp\game\src\Emerald.Godot\Imported\Route103\map.json" "C:\Users\PC\Documents\Codex\2026-10-17\fase-experimental-integraci-n-de-pokeemerald\work\pokeemerald-expansion" "OTRA-RUTA-NUEVA-PRIVADA.json"
```

Estos comandos solo leen C. No ejecutan ni compilan C. Cada output debe ser nuevo. El oráculo reconstruye tablas, SFC, PID/IV/item, perfil semánticoCRC y drawOTID desde bytes fuente; no consulta el generador C# para calcular expectativas.

Para runtime, reutilizar `C:\Users\PC\Documents\Codex\wild-encounters-route103-001\tools\run.py` y su helper de escritorio privado. Las recetas exactas están en receipts `route103-godot-normal-r2.json`, `route103-windows-normal.json`, `centered-final-windows-continue.json` y las cuatro galerías `opponent-center-*`. No copiar un comando de GUI al escritorio activo. Usar save-dir/evidence-dir nuevos, nunca saves del propietario. Las flags de validación solo accionan controles: no equivalen a gameplay autónomo.
