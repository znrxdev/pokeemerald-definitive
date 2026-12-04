# Hoja de ruta

La recuperación usa como base la versión existente de Pokémon Esmeralda Edición Definitiva y su entrada `BootHost.tscn`. Conserva el recorrido aceptado hasta Scott en Petalburg y las extensiones del Sendero del Estuario, Férrica, Survey Trail y Survey Camp. [Commit de referencia](https://github.com/znrxdev/pokeemerald-definitive/commit/4909f2599851fcdfd382c232ae1a6cc70e5e42cf) · [Continuidad](docs/continuity/2026-11-28/README.md)

## Pendientes del proyecto

- **Mapas y eventos.** Automatización de lotes del catálogo de Hoenn, análisis de formatos y recursos compatibles, y validación de conexiones, puertas, referencias y comandos de evento. Conservar identificadores y distinguir mapas de trabajo de las zonas disponibles para jugar.
- **Progresión.** La evolución de Treecko a Grovyle figura como parcial por sus recursos de presentación. Identificar las dependencias y confirmar el estado recuperado de experiencia, equipo, Pokédex y guardado.
- **Seguidores.** Función pendiente. Evaluar el estado de sesión y las transiciones de mapa, con pruebas enfocadas en movimiento, equipo y guardado.
- **Combate.** Documentar la cobertura recuperada de efectos, IA, dobles y presentación con `pokeemerald-expansion` como referencia del proyecto. Las megaevoluciones figuran en el backlog. Mantener separado el estado temporal de batalla del estado persistente.
- **Campaña y calidad de vida.** Continuidad de Hoenn, conservación de las extensiones ya integradas, compatibilidad de partidas y mejoras de uso. Los cambios de estructura de campaña requieren acordar el diseño con el propietario.
- **Distribución.** Verificar el tramo afectado en `build/windows-x64/` cuando cambien el contenido, la navegación o el guardado. Mantener una sola distribución local del juego.
