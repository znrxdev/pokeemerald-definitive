# Guía de desarrollo de Emerald

Para recuperar el proyecto en otro equipo o continuar desde un chat nuevo, empieza por [Recuperación y punto de reanudación](recovery.md). Allí están la revisión jugable, la rama de trabajo en curso y las rutas de los recursos que requiere una reconstrucción.

Abre [PokemonEmeraldDefinitive.slnx](../../PokemonEmeraldDefinitive.slnx) en Visual Studio. Elige el proyecto según la pregunta que quieras investigar.

| Qué quieres entender | Proyecto |
| --- | --- |
| Controles, ventana, cámara y animación | [Emerald.Godot, escenas y sesiones](godot-audit.md) |
| Quién tiene el control durante un paso, una conversación o un combate | [Emerald.Application](application-audit.md) |
| Si se puede ocupar una casilla y qué hace un evento | [Emerald.World](world-audit.md) |
| En qué orden se ejecutan las acciones de combate y qué efecto tienen | [Emerald.Battle y determinismo](battle-audit.md) |
| Reglas de Pokémon, equipo, objetos y RNG | [Emerald.Core](core-audit.md) y [recursos de datos](core-data.md) |
| Cómo se describe y valida contenido nativo | `Emerald.Content` |
| Edición de proyectos y construcción de paquetes | `Emerald.Forge.Core`, `Emerald.Forge.Studio` y `tools/Emerald.Forge.Cli` |
| Importación de mapas, animaciones y eventos históricos | [Emerald.MapImport y las dos CLI](map-import-audit.md) |

El juego llama a Application. MapImport convierte los contratos históricos en mapas de World antes de entregarlos a Application. Application coordina Battle y World, que usan modelos de Core. World consume el contrato de Content para incorporar mapas nativos. Forge Studio y la CLI comparten operaciones de Forge Core y el mismo contrato de Content. `tests/` contiene xUnit y arneses de consola. Las pruebas que necesitan un viewport o controles de Godot tienen su entrada en las carpetas `Playtests` de ambos hosts.

## Depurar desde Visual Studio

El juego requiere el SDK .NET 10, el runtime .NET 8 y Godot **4.7.2 .NET**. Abre [project.godot](../../src/Emerald.Godot/project.godot) con Godot una vez para importar los recursos del checkout. En el editor, F5 inicia la escena principal [BootHost.tscn](../../src/Emerald.Godot/BootHost.tscn). `BootHost` pone en marcha el frontend y abre `TraversalHost` al empezar o continuar una partida.

Desde PowerShell 7, ejecuta el siguiente comando con la ruta local de Godot. También puedes definir `EMERALD_GODOT_EXE` y omitir el parámetro.

```powershell
./tools/windows/New-GodotDebugProfile.ps1 -GodotExecutable 'C:/ruta/Godot_v4.7.2-stable_mono_win64.exe'
```

Establece **Emerald.Godot** como proyecto de inicio, selecciona **Godot aislado** y pulsa **F5** en Visual Studio. El script agrega un perfil de tipo **Ejecutable** en `src/Emerald.Godot/Properties/launchSettings.json`. El archivo es local. Si ya usas ese nombre para un perfil distinto, el argumento `-ProfileName` permite elegir otro.

El perfil ejecuta Godot con `--path` hacia `src/Emerald.Godot` y pasa `--save-dir` y `--preferences-dir` después de `--`. Ambos directorios viven bajo `%LOCALAPPDATA%\EmeraldDebug` y cada checkout recibe su propia carpeta. El primer arranque de ese perfil empieza con sus datos de prueba. Desde ese perfil también puedes desbloquear Developer Mode y usar sus escenarios.

## Recorridos y comprobaciones

- [Introducción, música, título y montaje clásico](intro.md)
- [Arranque, teclado, elección de sesión y carga de mapas](arranque.md)
- [Movimiento del jugador y portales](movimiento.md)
- [Actores, movimiento ambiental y visión de entrenadores](npc.md)
- [Interacciones, diálogos y ejecución de eventos](eventos.md)
- [Ciclo de combate](combate.md) · [Dependencias de combate de la campaña](campaign-battle-backlog.md)
- [Editar Oldale, depurar un evento y exportar la campaña en el PCK](data-driven.md)
- [Campaña nativa y Forge](forge.md)
- [Guardado y restauración](guardado.md) · [GameSave canónico y migración V1–V17](game-save.md)
- [Convenciones y deuda técnica](mantenibilidad.md)

```powershell
dotnet build PokemonEmeraldDefinitive.slnx -c Debug
dotnet test tests/Emerald.Application.Tests/Emerald.Application.Tests.csproj --filter 'FullyQualifiedName~ConnectedMovementTests'
dotnet test tests/Emerald.Application.Tests/Emerald.Application.Tests.csproj --filter 'FullyQualifiedName~SaveBlockingTests|FullyQualifiedName~BattleMenuGrid001Tests'
dotnet test tests/Emerald.Battle.Tests/Emerald.Battle.Tests.csproj --filter 'FullyQualifiedName~HpDrain'
```

Reproduce primero el caso pequeño que quieras cambiar. Conserva los identificadores del guardado, separa el formato de las modificaciones lógicas y revisa el diff antes de integrar en `main`. La automatización gráfica usa el escritorio Win32 privado con audio Dummy y sus propias partidas. [Compilación, exportación y lanzador privado](../../BUILD-AND-RUN.md)
