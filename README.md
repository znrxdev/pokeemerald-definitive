# Pokémon Esmeralda Edición Definitiva

Pokémon Esmeralda Edición Definitiva es un videojuego para Windows x64 desarrollado en C# y Godot .NET. El proyecto conserva el tramo implementado de la campaña de Hoenn, sus Pokémon, escenarios, personajes y mecánicas, junto con las extensiones integradas. Su referencia principal es [pokeemerald-expansion](https://github.com/rh-hideout/pokeemerald-expansion).

## Estado y punto de entrada

La rama de desarrollo es [feature/campaign002-route102-petalburg-scott](https://github.com/znrxdev/pokeemerald-definitive/tree/feature/campaign002-route102-petalburg-scott). El último commit anterior a la reanudación fue [4909f259](https://github.com/znrxdev/pokeemerald-definitive/commit/4909f2599851fcdfd382c232ae1a6cc70e5e42cf). El [documento de continuidad del 28 de noviembre](docs/continuity/2026-11-28/README.md) registra la aceptación del recorrido desde la apertura hasta el encuentro con Scott en Petalburg. Registra también pruebas dirigidas de las extensiones posteriores en el Sendero del Estuario, Férrica, Survey Trail y Survey Camp. Esa parte seguía en desarrollo.

La entrada normal es `src/Emerald.Godot/project.godot`, que inicia `BootHost.tscn`. Desde el frontend se puede iniciar una partida o continuar una compatible. El juego existente integra gráficos y audio, mapas, eventos, combate, Pokédex, inventario, tiendas, centros Pokémon y guardado. La distribución local se genera en `build/windows-x64/`. [Guía de compilación](BUILD-AND-RUN.md) · [Hoja de ruta](ROADMAP.md)

Para llevar un acompañante, abre el menú del equipo, elige un Pokémon con gráficos de campo compatibles y selecciona **FOLLOW**. La distribución incluye los de Zigzagoon normal. Aparece tras el siguiente paso seguro. Gira hacia el acompañante y pulsa el botón de acción para que se vuelva hacia ti y dé un salto corto. **STOP FOLLOW** desactiva el seguimiento. El guardado recuerda la elección por identidad y las partidas anteriores se cargan con el seguimiento desactivado. [Catálogo de seguidores e importación local](tools/followers/README.md)

## Modo de desarrollo

Desde el ejecutable habitual, abre **OPTION → Enter Code**, escribe `DEVMODE` y confirma con Intro. **DEV OPTIONS** aparece debajo de **OPTION** en la pausa. Guarda tu progreso personal antes de confirmar la salida al selector. Los escenarios tienen sus propias partidas y preferencias. **Return to Personal Play** vuelve al título para continuar tu partida habitual.

Dentro de un escenario, abre **DEV OPTIONS** desde la pausa o con **F10**. **Team** gestiona el equipo y sus suministros, **Map** permite viajar a mapas integrados, y **Battle** inicia combates individuales. **Followers** elige al acompañante y **Scenario** permite guardar, restaurar o cambiar de escenario. En **Evolution**, vence al Zigzagoon de nivel 6 desde **Battle → Start a singles battle** para que Treecko alcance el nivel 16 y evolucione. **Team → Use Rare Candy** prueba la evolución desde el campo. `Jugar-desarrollo.cmd` sigue abriendo directamente el acceso a los escenarios.

## Código

| Módulo | Responsabilidad |
| --- | --- |
| `Emerald.Core` | Modelos, inventario, equipo y RNG. |
| `Emerald.Battle` | Resolución de combates. |
| `Emerald.World` | Mapas, desplazamiento y eventos. |
| `Emerald.Application` | Sesiones, progresión y guardado. |
| `Emerald.MapImport` | Contrato neutral de mapas e importación. |
| `Emerald.Godot` | Entrada, controles y presentación. |

## Contenido y continuidad

Los mapas y catálogos ya integrados son parte de la versión existente. `content/authored` contiene las especificaciones editables de las extensiones del proyecto. Forge produce el contrato que consumen Application y Godot. Admite planos de Tiled y las cuadrículas de texto existentes. La comprobación en lote localiza borradores y problemas de conexión antes de preparar los recursos.

El runtime anterior C/SDL está en la rama `phase2/native-runtime`. Los archivos usados para compilar y probar en local se preparan según sus condiciones de uso. Antes de publicar recursos, revisa los permisos de redistribución y conserva sus atribuciones. Las partidas, cachés y distribuciones de desarrollo están fuera del control de versiones. [Licencias y procedencia](docs/licenses/ASSET-PROVENANCE.md)
