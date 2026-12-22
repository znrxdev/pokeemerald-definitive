# Recuperación y punto de reanudación

## Código y estado de campaña

1. Clona `https://github.com/znrxdev/pokeemerald-definitive.git` y lee [AGENTS.md](../../AGENTS.md), [BUILD-AND-RUN.md](../../BUILD-AND-RUN.md) y [ROADMAP.md](../../ROADMAP.md). Las skills se versionan bajo `.agents/skills`.
2. La revisión jugable es `5a4262f5d` en `main`. Incluye la Medalla Dinamo, el Centro Pokémon de Malvalona y pesca y Surf en Ruta 110 y Ciudad Portual. Consulta la [continuidad de Milestone 03](milestone-dynamo-badge.md) para las comprobaciones y el contenido pendiente.
3. Recupera el trabajo siguiente con `git switch --create resume/milestone03 --track origin/codex/backup-post-format-milestone03-wip`. El punto de respaldo es `a667336f50571c41f47c1617c4add55190419a48`. Compiló el host de Godot. La receta de integración todavía falla antes de validar el proyecto completo. Mantén el trabajo en una rama de desarrollo hasta probarlo en la campaña ordinaria.
4. `feature/options-tabs` y `feature/audio-volume-controls` conservan sus commits locales. `experiment/visual-lab`, `content/route104-petalburg-woods` y `feature/forge-content-tooling` conservan su historial publicado. Las ramas `codex/backup-post-format-desktop-checkout`, `codex/backup-post-format-options-tabs-worktree` y `codex/backup-post-format-volume-controls-worktree` guardan también los ajustes locales de Godot de esos worktrees.

## Datos locales para reconstruir Windows

GitHub conserva el código y las recetas. La copia privada `Emerald-Respaldo` conserva la distribución y las dependencias autorizadas que se cargan localmente. La versión publicada en Git es suficiente para reanudar el código. La verificación de la campaña completa también necesita los datos de esa copia.

| Ruta dentro de la copia | Uso |
| --- | --- |
| `build/windows-x64/` | Distribución habitual. Ejecuta `PokemonEmeraldDefinitive.exe` desde esa carpeta con el PCK, los ensamblados y las carpetas de recursos contiguas. |
| `build/forge-studio/windows-x64/` | Emerald Forge Studio y su CLI en `cli/`. |
| `campaign/project/project.json` | Proyecto activo editable de 35 mapas. Ábrelo en Forge Studio. Conserva juntos el documento y sus atlas. |
| `campaign/host-overlay/` | Registros, mapas importados, eventos y paquetes nativos de la revisión jugable. Para exportar, copia `src/Emerald.Godot` a un espacio privado, aplica este overlay y ajusta las referencias del proyecto a las rutas del checkout nuevo. El catálogo de actores y los demás recursos auxiliares se conservan junto al ejecutable de Windows. |
| `campaign/owner-input/` y `owner-zips/` | Fuente combinada, importaciones verificadas y ZIP con procedencia de los hitos 02 y 03. Las recetas de `tools/forge` reciben las rutas actuales explícitamente. |
| `campaign/historical-source/` | Copia local de trabajo de la revisión `e3ecd96adac04644015918cc891cd3261617b74e`. Los ZIP conservan el manifiesto de la revisión para operaciones que verifican procedencia. |
| `authoring/ForgeStudioSmokeTest/` | Proyecto local de autoría, preservado fuera de Git. |

Instala el SDK .NET 10 estable, el runtime .NET 8 y Godot 4.7.2 .NET. Si necesitas depurar, regenera el perfil aislado con el [procedimiento de Visual Studio](README.md#depurar-desde-visual-studio). Las partidas personales quedan fuera de la copia por decisión del propietario.

## Primer incremento pendiente

- **Guardería de Ruta 117.** El trabajo en curso incluye dominio de entrenamiento, dos plazas, EXP por pasos, retiro de pago, persistencia y el evento `dayCare` de Forge. Aún hay que verificar el portal desde Malvalona, el acceso desde el mostrador, depósito, cancelación, cobro, guardado, recarga y salida. La cría, los huevos y su eclosión quedan pendientes de los contratos de origen, compatibilidad y progresión. El código de entrenamiento conserva la retirada cuando el siguiente movimiento carece de soporte.
- **Entrenadores secundarios.** La receta intenta montar a Alyssa y Joseph con los equipos suministrados. El primer fallo reproducido es `KeyError: TRAINER_CLASS_TRIATHLETE` en la resolución de la recompensa de Alyssa. Revisa la clase de origen y su catálogo antes de cambiar la fórmula. El motor admite sus equipos y los de Anthony, Abigail y Benjamin. Estos tres últimos requieren los portales y la elevación de la Senda de Bicis. Conserva la tabla de equipos de la [continuidad](milestone-dynamo-badge.md) y las dependencias concretas del [registro de Battle](campaign-battle-backlog.md).
- **Verificación.** Ejecuta primero Forge CLI sobre una copia privada y prueba la edición y el empaquetado con Studio. Después usa el ejecutable de Windows con partidas temporales en el escritorio Win32 privado. Para cada entrenador confirma el resultado, el retorno al campo y la persistencia de la victoria tras recargar. Mantén `Emerald.Battle` congelado y Milestone 04 fuera del alcance.

```powershell
$backup = 'D:/Emerald-Respaldo'
python -B tools/forge/stage_dynamo_secondary.py --base "$backup/campaign/project" --source "$backup/campaign/owner-input/combined-source" --imported "$backup/campaign/owner-input/rechecked-imports" --manifest "$backup/campaign/host-overlay/NativeCampaign/campaign-packages.json" --output "$env:LOCALAPPDATA/EmeraldForge/secondary-resume" --day-care
```

Ejecuta ese comando desde la rama de respaldo después de corregir la resolución de recompensas. El directorio de salida debe ser nuevo. Desde esa rama puedes volver a leer esta guía con `git show origin/main:docs/development/recovery.md`.
