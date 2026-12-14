# Puertas y transferencias en escenas

Una entrada visual de un actor y una transferencia de mapa son acciones independientes. Un recorrido de evento puede terminar en una puerta animada abierta por esa misma ejecución. Mientras la escena tiene el control, ni ese paso ni la ocultación del protagonista inician una salida automática. El juego ordinario sigue usando el flujo de puertas y warps existente.

## Autoría en Studio y CLI

Abre **Oldale — Visita a la casa**. En **Events → Edit events… → visit-house**, elige la acción que quieras cambiar. **Place actor** coloca al jugador en terreno transitable. Un NPC registrado puede aparecer en una casilla local representada durante el evento, incluso si tiene colisión. La casilla de llegada de su siguiente movimiento se valida con la navegación y la ocupación ordinarias. **At open doorway** permite colocar un actor en un umbral abierto y libre. **Animate door** usa las coordenadas de una puerta animada de la campaña. En una caminata, **End at an open doorway** exige que el último paso entre por el umbral abierto. Con **Set actor visibility** puedes ocultar al jugador y liberar el umbral para el siguiente participante.

**Fade screen** espera al fundido. **Transfer to map** termina la rama de origen y abre **Arrival** con los actores del mapa de destino. El destino debe estar en el mismo proyecto, en una casilla caminable fuera de una puerta. El motor prepara mapa, definiciones de actores y recursos con el servicio normal de transferencias. Conserva la oscuridad y la visibilidad del jugador hasta que el autor las cambie. La rama de llegada continúa bajo el mismo dueño de entrada. Los callbacks históricos de entrada que requieren ejecutar su propio evento se encolan y se ejecutan al terminar la escena, antes de devolver el control al campo.

Para reproducir la copia de demostración desde el repositorio, usa la CLI compilada y una carpeta nueva.

```powershell
python -B tools/forge_house_demo.py --forge $forge --output .artifacts/oldale-visit
$project = (Resolve-Path .artifacts/oldale-visit/project.json).Path
& $forge map event MAP_OLDALE_TOWN visit-house --project $project
& $forge catalog contracts
& $forge world validate --project $project
& $forge content build --project $project --output .artifacts/oldale-visit-package
```

`map put-event` acepta los mismos contratos. Para editar una línea en el interior con `map set-dialogue`, usa el segmento `arrival` en la ruta relativa de acciones. Comprueba el índice con `map event`. La validación del documento comprueba casillas, actores y ramas. El montaje y la ejecución comprueban la puerta registrada, los recursos y la ocupación que puede cambiar. Un traslado rechazado conserva el mapa y devuelve la entrada, la posición guionizada, la visibilidad y el fundido. Los efectos de historia anteriores e independientes conservan su semántica habitual.

En el juego, da un paso hacia arriba desde la posición inicial y elige **Enter together**. Observa cómo entran los tres antes del fundido. **Watch the doorway** muestra a un NPC salir y regresar mientras el jugador permanece fuera. Sal y vuelve a entrar en una visita en grupo para comprobar que el portal ordinario sigue operativo. Una visita completada deja su propio progreso en una partida aislada.

El mismo proyecto incluye una escena que desplaza la cámara, sigue a Zigzagoon y devuelve el control al jugador. [Cámara, actores y regalos Pokémon](cinematic-actors.md)

## Dependencias del rescate

La selección inicial sigue vinculada al servicio de rescate. La preparación histórica de la Ruta 101 sitúa a Birch y Zigzagoon en el borde y coordina su persecución. El compilador de la persecución todavía usa movimientos de origen con sus propios permisos. El regreso al laboratorio comprueba su estado de entrada y la entrega del inicial y apodo. Para retirar esos programas hace falta integrar el laboratorio y representar la colocación de esos actores heredados y la activación del destino con su orden original. La primera prueba de puertas usa una copia de Oldale. Ninguna escena de campaña cambia por instalarla.

Puntos de interrupción útiles en `NativeMovementScheduler.ValidateStep`, `SourceDoorService.Start`, `TraversalSession.RequestTransfer` y `EventScriptExecutor.RunUntilSuspendedOrComplete`. Para diagnosticar un final incompleto, sigue el propietario de `WorldEventSession` y el estado de `MapLifecycleSession`. Estas acciones no cambian los contratos de guardado ni el motor de combate.
