# Recuperación y punto de reanudación

## Código y estado de campaña

1. Clona `https://github.com/znrxdev/pokeemerald-definitive.git` y lee [AGENTS.md](../../AGENTS.md), [BUILD-AND-RUN.md](../../BUILD-AND-RUN.md) y [ROADMAP.md](../../ROADMAP.md). Las skills se versionan bajo `.agents/skills`.
2. El paquete jugable local de 37 mapas se integró en `main` con `eb9e7080e7`. La distribución de Windows añade sobre ese paquete la reacción del Buscaobjetos, la consulta de compatibilidad en la Guardería y los dos saltos de Acro Bike hasta `3a6d88b090`. Consulta la [continuidad de Milestone 03](milestone-dynamo-badge.md) para las comprobaciones y el contenido pendiente.
3. El respaldo `a667336f50571c41f47c1617c4add55190419a48` se retomó en `resume/milestone03` junto con la documentación refinada de `main`. El proyecto inicial ya compilaba y la receta de integración tenía pendiente la recompensa de Alyssa. Consulta la continuidad actual antes de retomar el trabajo desde ese respaldo.
4. `feature/options-tabs` y `feature/audio-volume-controls` conservan sus commits locales. `experiment/visual-lab`, `content/route104-petalburg-woods` y `feature/forge-content-tooling` conservan su historial publicado. Las ramas `codex/backup-post-format-desktop-checkout`, `codex/backup-post-format-options-tabs-worktree` y `codex/backup-post-format-volume-controls-worktree` guardan también los ajustes locales de Godot de esos worktrees.

## Datos locales para reconstruir Windows

En la reanudación actual, el propietario aportó una carpeta histórica hermana del checkout (`../pokeemerald-definitive-historical`). El PCK de `pokeemerald-definitive/build/windows-x64` de esa carpeta contiene el paquete Dinamo de 35 mapas. Se verificaron sus manifiestos y 33 atlas. La fuente local `emerald-historic-source` proporciona los insumos para Ruta 117 y las clases de entrenador. No es necesario repetir las importaciones del paquete aceptado.

Activa las herramientas locales con `& "$env:LOCALAPPDATA/Programs/EmeraldDev/Enter-EmeraldDev.ps1"`. El proyecto recuperado está bajo `%LOCALAPPDATA%/EmeraldForge/milestone03-recovery/project` y la candidata de 37 mapas bajo `secondary-final/project`. Ambos permanecen privados. Para repetir la extracción desde el PCK, usa `tools/forge/recover_dynamo_project.py PCK DIRECTORIO_NUEVO`. El comando recupera los atlas por huella y los JSON/paquetes de la instalación. Las escenas y texturas de mapas importados recuperadas mediante Godot del mismo PCK están conservadas en `host-overlay/Imported`. Para reproducir la distribución de 37 mapas se aplica también `secondary-final/NativeCampaign` y se mantienen los recursos auxiliares del host privado.

La tabla siguiente conserva la estructura de la copia prevista al registrar la recuperación inicial.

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

## Incremento recuperado y continuidad

- **Guardería de Ruta 117.** El trabajo en curso incluye dominio de entrenamiento, dos plazas, EXP por pasos, retiro de pago, persistencia y el evento `dayCare` de Forge. Se verificaron el enlace desde Malvalona, el acceso desde el mostrador, depósito, cobro, guardado, recarga y salida en la distribución de Windows. La cancelación y los rechazos del servicio se comprobaron en pruebas de Application. La cría, los huevos y su eclosión quedan pendientes de los contratos de origen, compatibilidad y progresión. El código de entrenamiento conserva la retirada cuando el siguiente movimiento carece de soporte.
- **Entrenadores secundarios.** La receta resolvió `TRAINER_CLASS_TRIATHLETE` mediante los metadatos de la fuente local, con la fórmula de pago individual ordinario. Alyssa entrega 600 y Joseph 448. Los equipos de Anthony, Abigail y Benjamin requieren aún los portales y la elevación de la Senda de Bicis. Consulta la [continuidad](milestone-dynamo-badge.md) y el [registro de Battle](campaign-battle-backlog.md).
- **Verificación.** Ejecuta primero Forge CLI sobre una copia privada y prueba la edición y el empaquetado con Studio. Después usa el ejecutable de Windows con partidas temporales en el escritorio Win32 privado. Para cada entrenador confirma el resultado, el retorno al campo y la persistencia de la victoria tras recargar. Mantén `Emerald.Battle` congelado y Milestone 04 fuera del alcance.

```powershell
$backup = 'D:/Emerald-Respaldo'
python -B tools/forge/stage_dynamo_secondary.py --base "$backup/campaign/project" --source "$backup/campaign/owner-input/combined-source" --imported "$backup/campaign/owner-input/rechecked-imports" --manifest "$backup/campaign/host-overlay/NativeCampaign/campaign-packages.json" --output "$env:LOCALAPPDATA/EmeraldForge/secondary-resume" --day-care
```

Este comando corresponde al diseño inicial del respaldo. En la instalación actual, `--base` apunta al proyecto recuperado, `--source` al árbol local autorizado, `--imported` a `route117-reviewed` y `--manifest` a `host-overlay/NativeCampaign/campaign-packages.json`. Si la raíz de mapas no contiene las tablas de entrenadores y recompensas, pasa `--trainer-source` con la raíz autorizada. Usa un directorio de salida nuevo.
