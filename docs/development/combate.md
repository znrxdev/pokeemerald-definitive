# De un encuentro al regreso al campo

En hierba o en agua, `TryWildOnCompletedStep` evalúa encuentros cuando termina un paso. Si se inicia uno, [EncounterBattleSession067](../../src/Emerald.Application/EncounterBattleSession067.cs) administra las acciones y usa [PartyBattleSession](../../src/Emerald.Battle/PartyBattleSession.cs) para el equipo activo. Un evento de entrenador abre [TrainerBattleSession](../../src/Emerald.Battle/TrainerBattleSession.cs) por medio del coordinador de entrenadores. [Encuentros de campo](../../src/Emerald.Application/TraversalSession.WildEncounters.cs) · [Combates desde un evento](../../src/Emerald.Application/WorldEventSession.TrainerBattle.cs)

Al confirmar un movimiento, la vista entrega el comando a la sesión. Empieza en `EncounterBattleSession067.Submit` o `WorldEventSession.SubmitTrainerMove098`. La sesión deja a [BattleState.ResolveTurn](../../src/Emerald.Battle/BattleState.cs) resolver el orden, precisión, daño, efectos, reacciones y cambios de estado usando el RNG del combate. `BattleState` mantiene PS, PP y efectos temporales. La sesión sincroniza el equipo de campaña.

El drenaje es un buen caso para aprender a seguir el turno. Pon un breakpoint en `ValidateHpDrainTurn` y otro en `ApplyHpDrain`. El primero comprueba la combinación de habilidad y objeto antes de modificar el turno. El segundo recibe los PS que el objetivo perdió y aplica curación, Big Root o Liquid Ooze. Un `BattleMoveRejectedException` recuperable devuelve una elección al jugador y deja activo el encuentro. [Drenaje de PS](../../src/Emerald.Battle/BattleState.HpDrain.cs)

## Resultados y transiciones

- En un encuentro salvaje, mira `Outcome` para distinguir victoria, derrota, huida, captura y acciones pendientes como cambiar o elegir una ubicación para la captura.
- La victoria pasa por la EXP y las posibles decisiones de aprendizaje. Una evolución puede tomar el control al terminar la presentación del combate. `FinishWildReturn105` o el retorno del evento de entrenador cierran el ciclo de campo.
- En Godot, `AdvanceBattleVisual003` consume la presentación y sus confirmaciones. Una animación pendiente y una acción de combate son estados distintos. Tras el resultado, prueba un paso y una interacción para comprobar quién volvió a recibir el teclado.

En un combate de entrenador, observa `TrainerBattleSession.LastResolvedTurn`. En uno salvaje, sigue `TraversalSession.LastWildResults`. Compara los PS, PP y el `RandomState` de `TurnResult` con lo que esperas del movimiento. [Pruebas de drenaje](../../tests/Emerald.Battle.Tests/HpDrainEffectsTests.cs)
