# Del botón de acción al final de una escena

Para seguir una conversación en Visual Studio, coloca un punto de interrupción en `EventProductCommands.Activate` y pulsa la tecla de confirmar frente a un personaje. Si hay texto en pantalla, el comando confirma la revisión visible del diálogo. Si el campo está libre, llama a `TraversalSession.Interact`. [Entrada de Godot](../../src/Emerald.Godot/Traversal/TraversalHost.cs) · [Comando de acción](../../src/Emerald.Application/Events/EventProductCommands.cs)

## Qué evento se ejecuta

1. `TraversalSession.Interact` comprueba la visión de entrenadores y si el campo está ocupado. En `WorldEventSession.Interact`, observa `cell` y `npc`. Un mostrador permite alcanzar al actor situado una casilla más lejos. En mapas importados, el cartel y el comportamiento del terreno se consultan en la casilla adyacente, en ese orden. [Interacción de campo](../../src/Emerald.Application/Events/WorldEventSession.Interaction.cs)
2. Al caminar, `FinishMovementPhase` comprueba primero la visión de entrenadores. Después, `PositionEntered` usa el identificador del paso para evaluar una sola vez el evento de coordenadas. Una entrada posterior en la misma casilla puede volver a activarlo. [Fin del paso](../../src/Emerald.Application/Traversal/TraversalSession.Movement.cs)
3. Ambas rutas llegan a `WorldEventSession.Begin`. Inspecciona `id`, `program` y `selected`. El actor seleccionado, las variables y las banderas pasan a `EventContext`. Si el entrenador se acerca, la ejecución empieza en los movimientos añadidos al final del programa para conservar las direcciones de salto del contenido original. [Coordinador](../../src/Emerald.Application/Events/WorldEventSession.cs)

## Quién puede continuar

`Resume` llama a `EventScriptExecutor.RunUntilSuspendedOrComplete`. En el depurador, mira `ProgramCounter`, `Context.Phase` y `Context.Trace` para ver qué instrucción se está esperando y cómo llegó ahí. [Intérprete de World](../../src/Emerald.World/Events/EventScriptExecutor.cs)

| Observación | Siguiente punto de interrupción |
| --- | --- |
| La escena espera un movimiento, una puerta, sonido o texto en impresión | `AdvanceEventClock` actualiza los servicios. `WaitsForClock` identifica qué fases vuelven al intérprete en cada tick. |
| El cuadro muestra texto o una pregunta | `Confirm` revela o avanza una página. `SelectChoice` consume la respuesta de una pregunta. Ambos comprueban el identificador de ejecución y la revisión para descartar entradas antiguas. [Diálogos y opciones](../../src/Emerald.Application/Events/WorldEventSession.Dialogue.cs) |
| Un entrenador espera su turno | `SubmitTrainerMove` envía la acción al combate. Tras la victoria, observa su diálogo final y, si procede, `CompleteTrainerEvolution`. [Combate de entrenador](../../src/Emerald.Application/Events/WorldEventSession.TrainerBattle.cs) |

En `Finish`, observa `IsActive` y `RequiresNeutralInput`. Al finalizar un diálogo, soltar la dirección permite que el siguiente tick devuelva el control al jugador. Un callback de mapa que termina de inmediato y conserva el mismo bloqueo recupera el estado de entrada anterior. Para distinguir ambos casos, sigue `BeginFieldCallback` y compara `Snapshot.LastResult` con las entradas de `Signals`.
