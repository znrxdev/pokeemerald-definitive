# Emerald Engine · Pokémon Esmeralda Edición Definitiva

Emerald Engine reúne los sistemas de exploración, eventos, combate y guardado en C# y Godot .NET. Pokémon Esmeralda Edición Definitiva es su primera campaña para Windows x64. Conserva el tramo implementado de Hoenn y sus extensiones. Emerald Forge Studio y la CLI permiten crear contenido nativo y probarlo con ese mismo motor.

## Estado y punto de entrada

La rama de integración activa reúne las versiones validadas del juego y de Forge. Las ramas anteriores conservan el desarrollo y las entregas de referencia. El documento de continuidad registra el recorrido aceptado hasta Scott en Petalburg y las extensiones del Sendero del Estuario, Férrica, Survey Trail y Survey Camp. [Rama main](https://github.com/znrxdev/pokeemerald-definitive/tree/main) · [Continuidad](docs/continuity/2026-11-28/README.md)

La entrada normal es `src/Emerald.Godot/project.godot`, que inicia `BootHost.tscn`. Desde el frontend se puede iniciar una partida o continuar una compatible. El juego existente integra gráficos y audio, mapas, eventos, combate, Pokédex, inventario, tiendas, centros Pokémon y guardado. La distribución local se genera en `build/windows-x64/`. [Guía de compilación](BUILD-AND-RUN.md) · [Hoja de ruta](ROADMAP.md)

Para llevar un acompañante, abre el menú del equipo, elige un Pokémon con gráficos de campo compatibles y selecciona **FOLLOW**. La distribución incluye los de Zigzagoon normal. Aparece tras el siguiente paso seguro. Gira hacia el acompañante y pulsa el botón de acción para que se vuelva hacia ti y dé un salto corto. **STOP FOLLOW** desactiva el seguimiento. El guardado recuerda la elección por identidad y las partidas anteriores se cargan con el seguimiento desactivado. [Catálogo de seguidores e importación local](tools/followers/README.md)

## Introducción y título

En el arranque normal, pulsa **Intro** o **Z** para saltar la película. En **PRESS START**, confirma para abrir el menú o pulsa **X** para volver a verla. Se respetan las teclas configuradas. La opción de lanzamiento `-- --opening=classic` permite comparar la apertura anterior. [Guía del montaje y la música](docs/development/intro.md)

## Modo de desarrollo

Desde el ejecutable habitual, abre **OPTION → Enter Code**, escribe `DEVMODE` y confirma con Intro. **DEV OPTIONS** aparece debajo de **OPTION** y se abre sobre la partida activa. El acceso dura hasta cerrar el juego o elegir **System → Disable Developer Mode**. **F10** abre el mismo menú mientras el acceso siga habilitado.

Las herramientas operan sobre la partida activa. **Pokémon** prepara el equipo, **Team** cura y entrena, y **Battle → Configure Opponent** prepara encuentros individuales. Pulsa **/** en las listas con buscador. **Scenarios** abre sesiones con sus propios guardados y preferencias. **Return to Personal Play** reanuda la campaña que quedó en memoria. `Jugar-desarrollo.cmd` sigue abriendo directamente el acceso a escenarios.

## Código

Para recorrer el código desde Visual Studio, empieza por la [guía de desarrollo](docs/development/README.md).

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

Para editar una conversación de la campaña, sigue la [guía de Oldale y Creekside](docs/development/data-driven.md). **Open project…** abre el proyecto editable de Oldale con dos casas, la tienda y la planta baja del Centro Pokémon. **Build & Play** permite probar los cambios en el juego con un guardado del proyecto. La exportación de Windows incorpora la revisión compilada de la campaña en el PCK.

`build/windows-x64/Jugar-Forge.cmd` abre **Creekside Survey**, un proyecto de mapas nuevos con arte integrado de Petalburg, Ruta 102 y un interior de Oldale. Se juega con la presentación normal de la campaña y tiene guardados propios. [Comandos y recorrido de prueba](BUILD-AND-RUN.md#emerald-forge-studio-y-cli)

## Contenido y continuidad

Para contenido de autoría nueva usa los proyectos nativos de Forge. Las extensiones integradas conservan sus especificaciones en `content/authored` y el adaptador histórico de planos de Tiled y cuadrículas de texto. [Importación opcional](BUILD-AND-RUN.md#mapas-de-proyecto-con-forge)

El runtime anterior C/SDL está en la rama `phase2/native-runtime`. Los archivos usados para compilar y probar en local se preparan según sus condiciones de uso. Antes de publicar recursos, revisa los permisos de redistribución y conserva sus atribuciones. Las partidas, cachés y distribuciones de desarrollo están fuera del control de versiones. [Licencias y procedencia](docs/licenses/ASSET-PROVENANCE.md)
