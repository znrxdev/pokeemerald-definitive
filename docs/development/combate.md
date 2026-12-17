# De un encuentro al regreso al campo

En hierba o en agua, `TryWildOnCompletedStep` evalúa encuentros cuando termina un paso. Si se inicia uno, [EncounterBattleSession](../../src/Emerald.Application/Battles/EncounterBattleSession.cs) administra las acciones y usa [PartyBattleSession](../../src/Emerald.Battle/Sessions/PartyBattleSession.cs) para el equipo activo. Un evento de entrenador abre [TrainerBattleSession](../../src/Emerald.Battle/Sessions/TrainerBattleSession.cs) por medio del coordinador de entrenadores. [Encuentros de campo](../../src/Emerald.Application/Traversal/TraversalSession.WildEncounters.cs) · [Combates desde un evento](../../src/Emerald.Application/Events/WorldEventSession.TrainerBattle.cs)

## Seguir un turno con el depurador

1. En [TraversalHost._Input](../../src/Emerald.Godot/Traversal/TraversalHost.cs), comprueba `physical` y `code`. La primera variable representa la tecla física y la segunda incorpora la configuración de los controles. Mientras se muestra un mensaje, `HandleBattlePlaybackInput` atiende la confirmación.
2. Con el menú de movimientos abierto, pon un punto de interrupción en [HandleBattleInput](../../src/Emerald.Godot/Traversal/TraversalHost.BattleInput.cs). Inspecciona `before.Phase`, `before.ExecutionId` y `before.Revision`. `FindTurnSource` conserva una referencia al combate para consultar el último turno incluso si al confirmar se cierra su menú.
3. Avanza sobre `DispatchBattleKey`. El valor `handled` indica que la pantalla se hizo cargo de la tecla. Para saber si se resolvió un turno, compara `previousTurn` y `candidate`. Para una huida, compara también `before.Outcome` y `after?.Outcome`. Una huida garantizada puede terminar sin consumir RNG.

Al confirmar un movimiento, la vista entrega el comando a la sesión. Empieza en `EncounterBattleSession.Submit` o `WorldEventSession.SubmitTrainerMove`. La sesión deja a [BattleState.ResolveTurn](../../src/Emerald.Battle/State/BattleState.cs) resolver el orden, precisión, daño, efectos, reacciones y cambios de estado usando el RNG del combate. `BattleState` mantiene PS, PP y efectos temporales. La sesión sincroniza el equipo de campaña.

El drenaje es un buen caso para aprender a seguir el turno. Pon un breakpoint en `ValidateHpDrainTurn` y otro en `ApplyHpDrain`. El primero comprueba la combinación de habilidad y objeto antes de modificar el turno. El segundo recibe los PS que el objetivo perdió y aplica curación, Big Root o Liquid Ooze. Un `BattleMoveRejectedException` recuperable devuelve una elección al jugador y deja activo el encuentro. [Drenaje de PS](../../src/Emerald.Battle/Effects/BattleState.HpDrain.cs)

## Resultados y transiciones

- En un encuentro salvaje, mira `Outcome` para distinguir victoria, derrota, huida, captura y acciones pendientes como cambiar o elegir una ubicación para la captura.
- La victoria pasa por la EXP y las posibles decisiones de aprendizaje. Una evolución puede tomar el control al terminar la presentación del combate. `FinishWildReturn` o el retorno del evento de entrenador cierran el ciclo de campo.
- En Godot, [AdvanceBattlePresentation](../../src/Emerald.Godot/Traversal/TraversalHost.BattleVisual.cs) se ejecuta antes del reloj de campo. Mientras devuelve `true`, el mundo espera. Mira `_battleVisual.Sample.Event?.Kind`, `WaitingForConfirmation` y `PendingCount` en [BattleVisualPlayback](../../src/Emerald.Application/Presentation/Battle/BattleVisual.cs). El RNG debe permanecer estable durante la presentación.
- Después de la última página, observa `_turnSummaryOwner` en `FinishBattlePlayback`. Solo el resumen del turno de esa ejecución se cierra allí. Después pueden tomar el control la evolución o el diálogo final del entrenador. Suelta las teclas, da un paso, interactúa y abre otro combate para comprobar el regreso al campo.

En un combate de entrenador, observa `TrainerBattleSession.LastResolvedTurn`. En uno salvaje, sigue `TraversalSession.LastWildResults`. Compara los PS, PP y el `RandomState` de `TurnResult` con lo que esperas del movimiento. [Pruebas de drenaje](../../tests/Emerald.Battle.Tests/HpDrainEffectsTests.cs)

## Repetir el recorrido

Con el perfil **Godot aislado**, abre **OPTION → Enter Code**, escribe `DEVMODE` y vuelve a la pausa. En **DEV OPTIONS → Battle** puedes iniciar un combate en tu sesión de depuración. La prueba gráfica [VerifyDeveloperBattleLifecycle](../../src/Emerald.Godot/Playtests/TraversalHost.DeveloperBattleLifecyclePlaytest.cs) recorre una victoria, la interacción con un cartel, una subida de nivel con evolución y una huida.

Para estudiar un combate de campaña, [Route103Replay](../../src/Emerald.Application/Playtests/Route103Replay.cs) elige acciones de entrenamiento, curación y combate. [DriveBattleMessagePlaytest](../../src/Emerald.Godot/Playtests/TraversalHost.CampaignControls.cs) envía las confirmaciones de ese recorrido mientras el reloj del campo está detenido. Verifica que cambia el identificador de la página y que se conservan el equipo y el RNG. En una partida manual, la confirmación depende del jugador.
