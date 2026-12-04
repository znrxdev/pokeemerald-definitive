# Pokémon Esmeralda Edición Definitiva

Proyecto de desarrollo nativo para Windows x64 con un motor C# y un cliente Godot .NET. La [guía de compilación](BUILD-AND-RUN.md) reúne los comandos vigentes y el flujo para editar y validar mapas propios. La [hoja de ruta](ROADMAP.md) recoge el trabajo pendiente.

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

Las fuentes editables de los mapas propios están en `content/authored`. Forge produce el contrato que consumen Application y Godot. Puedes dibujar los planos con Tiled o mantener las cuadrículas de texto existentes. La comprobación en lote encuentra borradores y problemas de conexión antes de preparar los recursos.

El [documento de continuidad del 28 de noviembre](docs/continuity/2026-11-28/README.md) conserva el alcance del último recorrido histórico. El runtime anterior C/SDL está en la rama `phase2/native-runtime`. Consulta [licencias y procedencia](docs/licenses/ASSET-PROVENANCE.md) antes de distribuir contenido. Las partidas, cachés y distribuciones de desarrollo están fuera del control de versiones.
