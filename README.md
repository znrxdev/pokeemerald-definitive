# Emerald Engine · Pokémon Esmeralda Edición Definitiva

Emerald Engine reúne los sistemas de exploración, eventos, combate y guardado en C# y Godot .NET. Pokémon Esmeralda Edición Definitiva es su primera campaña para Windows x64. Conserva el tramo implementado de Hoenn y sus extensiones. Emerald Forge Studio y la CLI permiten crear contenido nativo y probarlo con ese mismo motor.

## Estado y punto de entrada

La rama de desarrollo es [feature/campaign002-route102-petalburg-scott](https://github.com/znrxdev/pokeemerald-definitive/tree/feature/campaign002-route102-petalburg-scott). El último commit anterior a la reanudación fue [4909f259](https://github.com/znrxdev/pokeemerald-definitive/commit/4909f2599851fcdfd382c232ae1a6cc70e5e42cf). El [documento de continuidad del 28 de noviembre](docs/continuity/2026-11-28/README.md) registra la aceptación del recorrido desde la apertura hasta el encuentro con Scott en Petalburg. Registra también pruebas dirigidas de las extensiones posteriores en el Sendero del Estuario, Férrica, Survey Trail y Survey Camp. Esa parte seguía en desarrollo.

La entrada normal es `src/Emerald.Godot/project.godot`, que inicia `BootHost.tscn`. Desde el frontend se puede iniciar una partida o continuar una compatible. El juego existente integra gráficos y audio, mapas, eventos, combate, Pokédex, inventario, tiendas, centros Pokémon y guardado. La distribución local se genera en `build/windows-x64/`. [Guía de compilación](BUILD-AND-RUN.md) · [Hoja de ruta](ROADMAP.md)

Para llevar un acompañante, abre el menú del equipo, elige un Pokémon con gráficos de campo compatibles y selecciona **FOLLOW**. La distribución incluye los de Zigzagoon normal. Aparece tras el siguiente paso seguro. Gira hacia el acompañante y pulsa el botón de acción para que se vuelva hacia ti y dé un salto corto. **STOP FOLLOW** desactiva el seguimiento. El guardado recuerda la elección por identidad y las partidas anteriores se cargan con el seguimiento desactivado. [Catálogo de seguidores e importación local](tools/followers/README.md)

## Modo de desarrollo

Desde el ejecutable habitual, abre **OPTION → Enter Code**, escribe `DEVMODE` y confirma con Intro. **DEV OPTIONS** aparece debajo de **OPTION** y se abre sobre la partida activa. El acceso dura hasta cerrar el juego o elegir **System → Disable Developer Mode**. **F10** abre el mismo menú mientras el acceso siga habilitado.

Las herramientas operan sobre la partida activa. **Pokémon** prepara el equipo, **Team** cura y entrena, y **Battle → Configure Opponent** prepara encuentros individuales. Pulsa **/** en las listas con buscador. **Scenarios** abre sesiones con sus propios guardados y preferencias. **Return to Personal Play** reanuda la campaña que quedó en memoria. `Jugar-desarrollo.cmd` sigue abriendo directamente el acceso a escenarios.

## Código

| Módulo | Responsabilidad |
| --- | --- |
| `Emerald.Core` | Modelos, inventario, equipo y RNG. |
| `Emerald.Battle` | Resolución de combates. |
| `Emerald.World` | Mapas, desplazamiento y eventos. |
| `Emerald.Application` | Sesiones, progresión y guardado. |
| `Emerald.Content` | Fuentes nativas, validación y paquetes externos versionados. |
| `Emerald.Forge.Core` | Operaciones de autoría y previsualización compartidas entre Forge Studio y la CLI. |
| `Emerald.MapImport` | Adaptador de mapas históricos. |
| `Emerald.Godot` | Entrada, controles y presentación. |

## Emerald Forge Studio

Abre `build/forge-studio/windows-x64/EmeraldForgeStudio.exe`. **Open legacy…** abre el catálogo integrado para inspeccionar sus capas, entidades, colisiones y elevaciones. **New project using this tileset…** prepara una paleta para pintar con esos mismos recursos en un proyecto local. Studio y la CLI editan, validan y construyen el mismo formato.

`build/windows-x64/Jugar-Forge.cmd` abre **Creekside Survey**, un proyecto de mapas nuevos con arte integrado de Petalburg, Ruta 102 y un interior de Oldale. Se juega con la presentación normal de la campaña y tiene guardados propios. [Comandos y recorrido de prueba](BUILD-AND-RUN.md#emerald-forge-studio-y-cli)

## Contenido y continuidad

Para contenido de autoría nueva usa los proyectos nativos de Forge. Las extensiones integradas conservan sus especificaciones en `content/authored` y el adaptador histórico de planos de Tiled y cuadrículas de texto. [Importación opcional](BUILD-AND-RUN.md#mapas-de-proyecto-con-forge)

El runtime anterior C/SDL está en la rama `phase2/native-runtime`. Los archivos usados para compilar y probar en local se preparan según sus condiciones de uso. Antes de publicar recursos, revisa los permisos de redistribución y conserva sus atribuciones. Las partidas, cachés y distribuciones de desarrollo están fuera del control de versiones. [Licencias y procedencia](docs/licenses/ASSET-PROVENANCE.md)
