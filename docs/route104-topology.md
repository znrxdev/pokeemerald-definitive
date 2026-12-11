# Propuesta de enlaces para Ruta 104

El recorrido propuesto va de Petalburg a Rustboro por Ruta 104 y Petalburg Woods. Estuary Trail se incorpora como desvío con acceso permanente al tramo sur y un segundo acceso después de la escena de Aqua. La activación en la campaña normal queda pendiente de la aprobación del propietario y de completar las condiciones de integración.

## Cruces y accesos candidatos

| Tramo | Cruce propuesto | Condición |
| --- | --- | --- |
| Petalburg oeste ↔ Ruta 104 sur | Borde oeste de `MAP_PETALBURG_CITY` ↔ borde este de `MAP_ROUTE104`. Desfase `-50` desde Petalburg y `+50` al regreso. Casillas probadas `(0,12)` y `(0,13)` ↔ `(39,62)` y `(39,63)`. | Disponible desde el acceso normal a Petalburg. |
| Ruta 104 sur ↔ Woods ↔ Ruta 104 norte | Puertas del paquete publicado. Las dos entradas de la escena de Aqua están en `(26,23)` y `(27,23)` de `MAP_PETALBURG_WOODS`. | La escena se activa con el estado inicial `0`. |
| Ruta 104 norte ↔ Rustboro sur | Borde norte de `MAP_ROUTE104` ↔ borde sur de `MAP_RUSTBORO_CITY`. Desfase `0` en ambos sentidos. Casillas probadas en `x = 12…19` y `x = 33`, entre `y = 0` de la ruta y `y = 59` de Rustboro. | Requiere recuperar la travesía del puente de Ruta 104. |
| Estuary Trail ↔ Ruta 104 sur | Portal recíproco candidato entre `(29,17)` de `MAP_ESTUARY_TRAIL` y `(36,63)` de `MAP_ROUTE104`. | Disponible con cualquier estado de Aqua. Es la salida para las partidas anteriores guardadas en Estuary Trail. |
| Estuary Trail ↔ Ruta 104 norte | Portal recíproco candidato entre `(17,1)` de `MAP_ESTUARY_TRAIL` y `(15,2)` de `MAP_ROUTE104`. | Habilitado en ambos sentidos con el estado de historia `1`. |
| Ruta 104 ↔ Ruta 105 | Conexión exterior al sur de Ruta 104. | Integrar cuando estén listos ambos extremos y se puedan probar las condiciones de Surf o ferry. |

Al montar el paquete en la partida normal, el estado de Aqua queda en `VAR_FORGE_legacy-route104:VAR_PETALBURG_WOODS_STATE`. La escena pone ese estado en `1` al concluir y lo conserva al guardar. Usar ese dato para el acceso norte permite abrirlo también cuando el jugador completa la escena con la Bolsa llena.

## Condiciones para montar el recorrido

1. **Traspasar los bordes como una sola operación.** Petalburg oeste y Rustboro sur ya están ocupados por los dos enlaces de Estuary Trail y sus recíprocos. Hay que sustituir esos cuatro extremos de forma explícita y validar el catálogo resultante antes de publicarlo. Quitar únicamente los registros de reemplazo restaura referencias históricas que el cargador de paquetes también detecta. [Enlaces vigentes](../src/Emerald.Godot/WorldExtensions.json) · [Contrato de montaje](native-campaign-deployment.md)
2. **Dar al portal norte una condición persistente.** Los pares de `warps` del manifiesto actual se instalan como cruces incondicionales. La integración requiere evaluar la condición antes de iniciar la transición. El análisis de conectividad llega a Rustboro antes de Aqua si se habilita ese portal desde el inicio.
3. **Actualizar el paquete del puente.** El motor y el importador admiten `bridgeDeck` para las 38 casillas con comportamiento histórico `MB_REFLECTION_UNDER_BRIDGE` (`0x2B`), colisión `0` y elevación `3`. En una prueba con el paquete importado se cruzó de `(30,22)` a `(24,8)` por el giro en `y = 15`, se regresó y se recargó un guardado en el tablero. Los bordes de agua siguen bloqueados para el jugador a pie. El paquete publicado conserva `blocked` en esas casillas. La entrega de contenido debe aplicar `bridgeDeck` conservando las capas y elevaciones. [Contrato del tablero](forge-native-campaign.md#tableros-de-puente)
4. **Completar el despliegue normal.** `Jugar-Ruta104.cmd` abre el paquete con su guardado aislado. La distribución local incluye `MUS_ROUTE104` y `MUS_PETALBURG_WOODS`. Los dos interiores declaran `MUS_PETALBURG`. Validar una partida nueva y la restauración de partidas anteriores con los enlaces aprobados y el paquete montado desde el inicio normal. [Handoff de mapas y alcance](https://github.com/znrxdev/pokeemerald-definitive/tree/content/route104-petalburg-woods)

## Guardados y verificación

La prueba en memoria montó las conexiones candidatas y comprobó los cruces cardinales en ambos sentidos. El análisis de alcance cubrió las 381 casillas a pie que Estuary Trail tenía accesibles desde sus entradas anteriores. Cuatro guardados representativos restauraron sus coordenadas y salieron por el portal sur, incluido un guardado cuya casilla coincide con ese portal. Con el tablero transitable y el portal norte cerrado, la partida alcanza ambos disparadores de Aqua y puede llegar a Rustboro por la ruta canónica después de completar la escena. Un acceso norte incondicional permite el atajo desde el inicio. Quedan el montaje real de la condición y la verificación gráfica del recorrido completo.

- **Partida nueva.** Desde la entrada normal, llegar a Ruta 104 por Petalburg, entrar y volver de Estuary Trail por el sur, y comprobar que el portal norte permanece cerrado antes de Aqua. Probar victoria por ambas entradas, repetir después de una derrota y confirmar que la Bolsa llena permite concluir la escena. Cruzar el puente hasta Rustboro, probar el desvío norte y regresar a Petalburg.
- **Continue con un guardado anterior.** Probar Estuary Trail cerca de los cruces antiguos, en el interior y sobre las futuras casillas de portal. Restaurar las coordenadas y salir por el sur con el estado de Aqua pendiente. Probar también un guardado anterior que ya esté en Rustboro y su regreso por la ruta canónica. Cualquier excepción para esos guardados requiere un hito preexistente verificable y una decisión explícita de integración.
- **Continue después de Aqua.** Guardar y recargar a ambos lados del bosque y en Estuary Trail. Comprobar ambos sentidos de los accesos, el regreso de los interiores, el seguidor, la música de campo y la devolución del control. Usar exportaciones y partidas de prueba en el escritorio Win32 privado.
