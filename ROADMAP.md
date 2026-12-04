# Hoja de ruta

La recuperación usa como base la versión existente de Pokémon Esmeralda Edición Definitiva y su entrada `BootHost.tscn`. Conserva el recorrido aceptado hasta Scott en Petalburg y las extensiones del Sendero del Estuario, Férrica, Survey Trail y Survey Camp. [Commit de referencia](https://github.com/znrxdev/pokeemerald-definitive/commit/4909f2599851fcdfd382c232ae1a6cc70e5e42cf) · [Continuidad](docs/continuity/2026-11-28/README.md)

## Pendientes del proyecto

- **Mapas y eventos.** Forge audita los 39 mapas integrados. El catálogo declara cuatro destinos de puerta ausentes, una conexión a un mapa ausente y huecos de atlas en Villa Raíz. Queda ampliar el proceso de importación y distinguir el acceso efectivo por eventos y flags del recorrido que admite el grafo estático.
- **Progresión.** Treecko ya puede evolucionar a Grovyle al nivel 16 con el retrato existente. Queda ampliar los perfiles de animación y las interacciones de Pursuit con movimientos de pivote.
- **Seguidores.** La primera versión usa el sprite de campo de Zigzagoon normal. Ampliar cobertura con recursos disponibles y añadir interacción directa y presentaciones para salto, Surf y otras situaciones de campo. Mantener la selección por identidad al modificar el equipo.
- **Combate.** Hay 839 movimientos catalogados, 399 ejecutables y 440 con datos registrados. La auditoría de `MoveParityAuditScenario` agrupa los movimientos etiquetados por efecto. Las etiquetas describen datos y los casos ejecutables requieren verificación de interacciones. Priorizar familias de efectos compartidos, dobles e IA. El diseño de transformaciones temporales de combate sigue pendiente.
- **Campaña y calidad de vida.** Continuidad de Hoenn, conservación de las extensiones ya integradas, compatibilidad de partidas y mejoras de uso. Los cambios de estructura de campaña requieren acordar el diseño con el propietario.
- **Distribución.** Verificar el tramo afectado en `build/windows-x64/` cuando cambien el contenido, la navegación o el guardado. Mantener una sola distribución local del juego.
