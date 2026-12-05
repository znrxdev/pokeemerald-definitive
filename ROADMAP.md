# Hoja de ruta

La recuperación usa como base la versión existente de Pokémon Esmeralda Edición Definitiva y su entrada `BootHost.tscn`. Conserva el recorrido aceptado hasta Scott en Petalburg y las extensiones del Sendero del Estuario, Férrica, Survey Trail y Survey Camp. [Commit de referencia](https://github.com/znrxdev/pokeemerald-definitive/commit/4909f2599851fcdfd382c232ae1a6cc70e5e42cf) · [Continuidad](docs/continuity/2026-11-28/README.md)

## Pendientes del proyecto

- **Mapas y eventos.** Forge compila mapas en lote, construye sus escenas de Godot y prepara un parche validado para integrarlos. Los 39 mapas existentes conservan cuatro destinos de puerta ausentes, una conexión sin destino y huecos de atlas en Villa Raíz. Las dependencias de Ruta 104 y los comandos de eventos pendientes están detallados en la [guía de compilación](BUILD-AND-RUN.md#revisar-el-catálogo-integrado).
- **Progresión.** Treecko ya puede evolucionar a Grovyle al nivel 16 con el retrato existente. Queda ampliar los perfiles de animación y las interacciones de Pursuit con movimientos de pivote.
- **Seguidores.** El desplazamiento continúa al invertir la marcha y al cruzar entre mapas conectados. El acompañante reacciona al botón de acción y repite los saltos de desnivel. El [catálogo](tools/followers/README.md) admite paquetes locales de hojas por apariencia. Zigzagoon normal tiene gráficos incluidos. Quedan pendientes más hojas direccionales y la presentación del acompañante en el agua.
- **Combate.** Hay 839 movimientos catalogados, 469 ejecutables y 370 registrados solo como datos. El menú de movimientos puede activar una megaevolución cuando el juego tiene un perfil y un retrato válidos, y el Pokémon lleva su piedra. La distribución todavía requiere una hoja autorizada para habilitar Mega Manectric. Quedan pendientes los pivotes y la presentación jugable de dobles.
- **Modo de desarrollo.** El lanzador abre escenarios preparados con guardados independientes. Añade escenarios conforme lleguen mecánicas nuevas y amplía las herramientas F10 sobre los servicios existentes.
- **Campaña y calidad de vida.** Continuidad de Hoenn, conservación de las extensiones ya integradas, compatibilidad de partidas y mejoras de uso. Los cambios de estructura de campaña requieren acordar el diseño con el propietario.
- **Distribución.** Verificar el tramo afectado en `build/windows-x64/` cuando cambien el contenido, la navegación o el guardado. Mantener una sola distribución local del juego.
