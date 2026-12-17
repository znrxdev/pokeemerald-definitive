# Guardar, cargar y aislar una partida

`WorldState` conserva posición, orientación, variables y banderas del mundo. `ApplicationGameState` reúne el equipo, inventario, cartera, identidad del entrenador y datos de campaña. `TraversalSession` coordina ambos. En Godot, `OverworldSessionOwner` mantiene la sesión activa y puede aparcar la partida al entrar deliberadamente en un escenario.

## Investigar un bloqueo

Guardar y cargar consultan [TraversalSession.SaveBlockedReason](../../src/Emerald.Application/Persistence/TraversalSession.Persistence.cs). Pon un punto de interrupción en el `return` del mensaje que ves. Si coinciden varias condiciones, gana la primera. Un valor `null` indica que la sesión permite intentar la operación.

Puedes depurar [SaveBlockingTests](../../tests/Emerald.Application.Tests/SaveBlockingTests.cs) para seguir un ejemplo. Al vencer en un combate salvaje, la evolución puede tener el control mientras el combate aún espera el resultado. Primero verás el motivo de evolución. Cuando termine, `WildRequiresNeutralInput` seguirá bloqueando el guardado hasta que el jugador suelte los controles.

## Seguir una partida desde el archivo hasta el mapa

1. Al guardar, `CaptureSaveState` reúne los datos estables. [GameSaveStore.Save](../../src/Emerald.Application/Persistence/GameSaveStore.cs) escribe un temporal, lo vuelve a leer y construye una sesión candidata con `advanceBerryTime: false`. Descarta esa sesión después de verificarla. Solo entonces publica el archivo en la ranura, normalmente `gamesave-v1.json`.
2. Al elegir **Continue**, [BootHost.StartContinue](../../src/Emerald.Godot/Frontend/BootHost.cs) envía la solicitud al host de campo. `GameSaveStore.Load` decodifica el archivo y llama a `CreateGameSaveCandidate` con el estado canónico. Examina `sourceVersion` en `GameSaveStore.Load` para conocer la versión del formato.
3. Dentro del candidato, `RestoreInventory` recupera el orden de la mochila. `RestoreMapEntry` entra en el mapa, repone los actores y restaura la escena. Si la campaña incluye un reloj, la carga aplica en ese momento el tiempo transcurrido para las bayas.
4. En [TraversalHost.ApplyGameSaveStartup](../../src/Emerald.Godot/Traversal/TraversalHost.GameSave.cs), inspecciona `result.Reason` si falló la carga. Si tuvo éxito, compara `result.Candidate.WorldSnapshot.Position` con la posición guardada antes de que el host asigne `_session`. Con **F9**, `HandleGameSaveKey` llama a `ReloadCurrentGame`. Las dos rutas pasan por [BindActiveSession](../../src/Emerald.Godot/Traversal/TraversalHost.SessionStart.cs) para actualizar la referencia del propietario y volver a enlazar el permiso de desarrollo.

[Formato canónico y migración](game-save.md) · [Contrato](../../src/Emerald.Application/Persistence/GameSave.cs) · [Reglas de validación](../../src/Emerald.Application/Persistence/GameSaveValidation.cs)

## Elegir el espacio de guardado

| Entrada | Dónde se resuelve |
| --- | --- |
| Juego normal | `GameLaunchStorage.Resolve` usa `user://saves` y `user://config`. |
| Perfil local de Visual Studio | `--save-dir` y `--preferences-dir` apuntan al espacio `EmeraldDebug` del checkout. |
| Escenarios y Forge | El modo de desarrollo usa su subdirectorio. `ResolveForge` además incluye el ID del paquete y usa `world.json`. |
| Automatización | `tools/run_private_godot.py` asigna un directorio temporal y permite reutilizarlo para una recarga. |

Comprueba las rutas de guardado y preferencias en [GameLaunchStorage.Resolve](../../src/Emerald.Application/Persistence/GameLaunchStorage.cs) antes de cambiar datos. Desbloquear Developer Mode conserva la sesión y sus rutas. El permiso dura hasta que se desactiva o se cierra el proceso.

Si falla la apertura de un escenario con la campaña en pausa, [RecoverPersonalPlayAfterScenarioFailure](../../src/Emerald.Godot/Development/TraversalHost.DeveloperSystem.cs) recupera la sesión personal y muestra un aviso. Para reproducir el caso en el escritorio privado, ejecuta `--developer-unlock-playtest=recovery` en la misma sesión temporal que completó `--developer-unlock-playtest=write`. La prueba bloquea la lectura del archivo de escenario después de mostrar su resumen y comprueba que ambos archivos conservan sus datos. [Prueba de recuperación](../../src/Emerald.Godot/Playtests/DeveloperUnlockPlaytest.cs)

## Distinguir una pérdida de progreso del paso del tiempo

Al volver de un escenario, pon un punto de interrupción en `OverworldSessionOwner.ReturnToPersonalPlay`. Comprueba que `Session` recupera la misma instancia que quedó en pausa. El recorrido [ConfirmReturnToPersonalPlay](../../src/Emerald.Godot/Playtests/DeveloperUnlockPlaytest.cs) compara los datos de `CaptureGameSave` al recibir `SceneChanged`. En el siguiente fotograma ya puede haber cambiado la posición de un NPC.

Al cerrar y volver a abrir el juego, [WorldClock.Restore](../../src/Emerald.Application/Traversal/WorldClock.cs) aplica los segundos transcurridos. En [CampaignFingerprint](../../src/Emerald.Godot/Playtests/TraversalHost.CampaignControls.cs), observa `clock.AbsoluteSeconds - clock.HostUtcSeconds`. Esa diferencia se conserva aunque cambie el minuto visible. El [verificador de recarga](../../tools/wild_route103_validation/verify_new_game.py) compara además el archivo, la identidad, el estado del juego y el RNG entre procesos. Puedes probar el cruce de medianoche sin cambiar la hora del equipo.

```powershell
python -B -m unittest discover -s tools/wild_route103_validation
```
