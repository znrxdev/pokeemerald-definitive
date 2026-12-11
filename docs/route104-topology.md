# Propuesta de enlaces para Ruta 104

El recorrido propuesto va de Petalburg a Rustboro por Ruta 104 y Petalburg Woods. Estuary Trail se incorpora como desvío con acceso permanente al tramo sur y un segundo acceso después de la escena de Aqua. La activación en la campaña normal queda pendiente de la aprobación del propietario.

## Cruces y accesos candidatos

| Tramo | Cruce propuesto | Condición |
| --- | --- | --- |
| Petalburg oeste ↔ Ruta 104 sur | Borde oeste de `MAP_PETALBURG_CITY` ↔ borde este de `MAP_ROUTE104`. Desfase `-50` desde Petalburg y `+50` al regreso. Casillas probadas `(0,12)` y `(0,13)` ↔ `(39,62)` y `(39,63)`. | Disponible desde el acceso normal a Petalburg. |
| Ruta 104 sur ↔ Woods ↔ Ruta 104 norte | Puertas del paquete publicado. Las dos entradas de la escena de Aqua están en `(26,23)` y `(27,23)` de `MAP_PETALBURG_WOODS`. | La escena se activa con el estado inicial `0`. |
| Ruta 104 norte ↔ Rustboro sur | Borde norte de `MAP_ROUTE104` ↔ borde sur de `MAP_RUSTBORO_CITY`. Desfase `0` en ambos sentidos. Casillas probadas en `x = 12…19` y `x = 33`, entre `y = 0` de la ruta y `y = 59` de Rustboro. | El recorrido desde Woods cruza el puente recuperado. |
| Estuary Trail ↔ Ruta 104 sur | Portal recíproco candidato entre `(29,17)` de `MAP_ESTUARY_TRAIL` y `(36,63)` de `MAP_ROUTE104`. | Disponible con cualquier estado de Aqua. Es la salida para las partidas anteriores guardadas en Estuary Trail. |
| Estuary Trail ↔ Ruta 104 norte | Portal recíproco candidato entre `(17,1)` de `MAP_ESTUARY_TRAIL` y `(15,2)` de `MAP_ROUTE104`. | Habilitado en ambos sentidos con el estado de historia `1`. |
| Ruta 104 ↔ Ruta 105 | Conexión exterior al sur de Ruta 104. | Integrar cuando estén listos ambos extremos y se puedan probar las condiciones de Surf o ferry. |

Al montar el paquete en la partida normal, el estado de Aqua queda en `VAR_FORGE_legacy-route104:VAR_PETALBURG_WOODS_STATE`. La escena pone ese estado en `1` al concluir y lo conserva al guardar. Usar ese dato para el acceso norte permite abrirlo también cuando el jugador completa la escena con la Bolsa llena.

## Condiciones para montar el recorrido

1. **Traspasar los bordes como una sola operación.** El manifiesto candidato usa `replacedConnections` para el par Petalburg izquierda → Estuary Trail de desplazamiento `-4` y el par Estuary Trail arriba → Rustboro de desplazamiento `0`. El motor comprueba ambos recíprocos antes de retirarlos. El manifiesto añade después los bordes canónicos de Petalburg y Rustboro. [Enlaces vigentes](../src/Emerald.Godot/WorldExtensions.json) · [Contrato de montaje](native-campaign-deployment.md)
2. **Condicionar el portal norte.** Los extremos norte comparten `condition` para el paquete `legacy-route104`, la variable `VAR_PETALBURG_WOODS_STATE` y el valor `1`. El jugador puede salir de una casilla de portal que venga de un guardado anterior. El motor vuelve a evaluar la condición al confirmar el cruce.
3. **Cruzar el puente.** El paquete de Ruta 104 ya usa `bridgeDeck` para las 38 casillas con comportamiento histórico `0x2B`, colisión `0` y elevación `3`. Se verificó la caminata entre `(30,22)` y `(24,8)`, el regreso y la recarga en la parte elevada. Las orillas de agua conservan su colisión para el jugador a pie. [Contrato del tablero](forge-native-campaign.md#tableros-de-puente)
4. **Completar el despliegue normal.** `Jugar-Ruta104.cmd` abre el paquete con su guardado aislado. La distribución local incluye `MUS_ROUTE104` y `MUS_PETALBURG_WOODS`. Los dos interiores declaran `MUS_PETALBURG`. Validar una partida nueva y la restauración de partidas anteriores con los enlaces aprobados y el paquete montado desde el inicio normal. [Handoff de mapas y alcance](https://github.com/znrxdev/pokeemerald-definitive/tree/content/route104-petalburg-woods)

## Guardados y verificación

La prueba con el manifiesto candidato y el paquete de Ruta 104 comprobó los cruces cardinales en ambos sentidos. El análisis cubrió las 381 casillas a pie accesibles desde las entradas antiguas de Estuary Trail. Cuatro guardados representativos restauraron sus coordenadas y salieron por el portal sur. Antes de Aqua se alcanzan ambos disparadores del bosque y el portal norte permanece cerrado. Después de Aqua, el camino por el puente llega a Rustboro y el portal norte funciona en ambos sentidos. Queda verificar el recorrido completo desde la entrada normal una vez aprobados los enlaces.

- **Partida nueva.** Desde la entrada normal, llegar a Ruta 104 por Petalburg, entrar y volver de Estuary Trail por el sur, y comprobar que el portal norte permanece cerrado antes de Aqua. Probar victoria por ambas entradas, repetir después de una derrota y confirmar que la Bolsa llena permite concluir la escena. Cruzar el puente hasta Rustboro, probar el desvío norte y regresar a Petalburg.
- **Continue con un guardado anterior.** Probar Estuary Trail cerca de los cruces antiguos, en el interior y sobre las futuras casillas de portal. Restaurar las coordenadas y salir por el sur con el estado de Aqua pendiente. Probar también un guardado anterior que ya esté en Rustboro y su regreso por la ruta canónica. Cualquier excepción para esos guardados requiere un hito preexistente verificable y una decisión explícita de integración.
- **Continue después de Aqua.** Guardar y recargar a ambos lados del bosque y en Estuary Trail. Comprobar ambos sentidos de los accesos, el regreso de los interiores, el seguidor, la música de campo y la devolución del control. Usar exportaciones y partidas de prueba en el escritorio Win32 privado.
