# Del teclado a una casilla

```mermaid
flowchart LR
    Input["_Input y HeldDirection"] --> Tick["_PhysicsProcess llama a TraversalSession.Tick"]
    Tick --> Command["TryCommand"]
    Command --> World["WorldState.Move valida y confirma la casilla"]
    World --> Snapshot["TraversalSnapshot"]
    Snapshot --> View["_Process interpola en UpdateVisual"]
```

En [TraversalHost.cs](../../src/Emerald.Godot/Traversal/TraversalHost.cs), `_Input` registra y enruta el teclado. `HeldDirection` convierte las teclas mantenidas en un `Facing`. `_PhysicsProcess` entrega al motor un tick de 60 Hz cuando el contexto activo permite explorar. `_Process` usa la fracción entre ticks para dibujar el avatar, la cámara y las poses.

[TraversalSession.Movement.cs](../../src/Emerald.Application/Traversal/TraversalSession.Movement.cs) implementa `TryCommand`. Si primero hace falta girar, la orden puede devolver `true` aunque la casilla sea la misma. Un choque también consume una animación breve. Para saber si empezó un paso, observa `StepId`, `Phase` y `LastOutcome` en `Snapshot`. Caminar toma 16 ticks. Correr toma 8 con las zapatillas y un terreno apto.

La posición lógica vive en `WorldState.Position`. [WorldState.Move](../../src/Emerald.World/State/WorldState.cs) resuelve la celda y el borde, valida suelo, sentido, elevación y ocupantes, y confirma las coordenadas si el destino es válido. Observa `LastMovementBlockReason` cuando la orden no mueve al personaje. [WorldConnectionCoordinates](../../src/Emerald.World/Navigation/WorldConnectionCoordinates.cs) proyecta el borde de un mapa sobre el vecino. Un `MapFramePoint` puede tener coordenadas negativas durante una escena. Un `MapPosition` representa una casilla persistible.

La posición se confirma al empezar el paso. La presentación interpola del `From` al `To` usando `DurationTicks` y `RemainingTicks`. Cuando el contador termina, `FinishMovementPhase` resuelve el seguimiento de campo, registra la llegada y evalúa la visión de entrenadores, los eventos de coordenada, el portal y los encuentros según su orden.

En [TraversalSession.Warps.cs](../../src/Emerald.Application/Traversal/TraversalSession.Warps.cs), `BeginWarp` prepara un portal y `AdvanceWarp` agenda sus transiciones. `TryCommitPendingWarp` comprueba que el destino y sus recursos estén disponibles. El control se devuelve tras la revelación o la recuperación, esperando una entrada neutral. Los enums `MovementPhase` y `WarpPhase` se pueden inspeccionar directamente. Los snapshots exponen los nombres de fase que ya utilizan los recorridos de prueba.

## Puntos de interrupción

- Pon un breakpoint en `HeldDirection` para ver qué tecla y dirección llegaron.
- En `TryCommand`, inspecciona `direction`, `_world.Facing`, `_movementPhase` y `_remaining`.
- En `WorldState.Move`, compara `Position`, `Elevation` y la celda de destino.
- En `FinishMovementPhase`, observa qué ocurre cuando se completa el paso. Si hay un cruce interior, sigue con `BeginWarp` y `TryCommitPendingWarp`.
