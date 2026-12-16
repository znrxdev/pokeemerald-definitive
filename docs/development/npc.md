# Actores, patrullas y visión

[NativeContent.cs](../../src/Emerald.Content/NativeContent.cs) declara los actores nativos por mapa. El actor tiene un ID local, casilla inicial, orientación, evento y una referencia a su gráfico. `NativeActorMovement` añade un patrón y rango por eje. `NativeWorldAdapter.AdaptMap` lo proyecta sobre `WorldObject`. Los mapas importados proporcionan sus propias definiciones de objeto. [Adaptación de contenido](../../src/Emerald.World/Campaign/NativeWorldAdapter.cs)

En `TraversalSession.EnterMap`, `ObjectDefinitions` prepara las definiciones y `NativeObjectRegistry.EnterMap` registra los objetos del mapa. La definición describe el punto inicial. El objeto activo guarda su posición actual, orientación y visibilidad. El registro publica la ocupación en `WorldState`. [Registro de actores](../../src/Emerald.World/Objects/SourceObjectEvents.cs)

[TraversalSession.Ambient008.cs](../../src/Emerald.Application/Traversal/TraversalSession.Ambient.cs) contiene `AdvanceAmbientActors`. Comprueba si el campo puede avanzar y recorre los actores cercanos. Los giros cambian la orientación. Las patrullas comprueban sus rangos, el terreno y la ocupación antes de iniciar un paso. Durante un movimiento se reserva también su origen hasta que termina la animación. La regla de orientación se comparte con [SourceNpcFacing.cs](../../src/Emerald.World/Objects/SourceNpcFacing.cs).

Las escenas usan [NativeMovementScheduler.Timed.cs](../../src/Emerald.World/Movement/NativeMovementScheduler.Timed.cs) y sus poses temporales. El evento decide cuándo espera movimiento o transfiere el control. Para seguir un diálogo desde su ejecución, pasa por `WorldEventSession.Tick` hasta `EventScriptExecutor.RunUntilSuspendedOrComplete`. [Intérprete de eventos](../../src/Emerald.World/Events/EventScriptExecutor.cs)

## Seguir a un entrenador con el depurador

1. Pon un breakpoint en `AdvanceAmbientActors`. Compara la definición del actor con `_session.Actors` y `_session.Occupants` desde el host.
2. En `TryTrainerSight`, inspecciona la orientación actual, el radio, la distancia, si el actor está caminando y su bandera de derrota. Una detección válida prepara el aviso y el acercamiento antes de abrir el combate. [Visión de entrenadores](../../src/Emerald.Application/Events/WorldEventSession.TrainerSight.cs)
3. Para investigar un choque, entra en `WorldState.Move` y compara la celda que se intenta pisar con las reservas de ocupación.
