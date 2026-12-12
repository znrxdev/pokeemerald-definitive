# Guardar, cargar y aislar una partida

`WorldState` conserva posición, orientación, variables y banderas del mundo. `ApplicationGameState` reúne el equipo, inventario, cartera, identidad del entrenador y datos de campaña. `TraversalSession` coordina ambos. En Godot, `OverworldSessionOwner` mantiene la sesión activa y puede aparcar la partida al entrar deliberadamente en un escenario.

Al guardar, [TraversalSession.Persistence.cs](../../src/Emerald.Application/TraversalSession.Persistence.cs) comprueba `SaveBlockedReason` y `CaptureGameSave` toma el estado estable. [GameSaveStore.Save](../../src/Emerald.Application/GameSaveStore.cs) codifica y comprueba los datos antes de publicar el archivo mediante un temporal. El guardado de campaña incluye su identidad y datos de servicios en el sobre versionado. La ranura habitual se llama `gamesave-v1.json`. [Formato y validación](../../src/Emerald.Application/GameSaveV2Identity.cs) · [Reglas del guardado](../../src/Emerald.Application/GameSaveValidation.cs)

Desde **Continue**, [BootHost.StartContinue](../../src/Emerald.Godot/BootHost.cs) transfiere la solicitud al host de campo. `GameSaveStore.Load` lee el sobre, valida sus datos y pide a `CreateGameSaveCandidate` que construya una sesión compatible. Observa `GameLoadResult.Reason` en caso de rechazo y la posición del `Candidate` cuando la carga se acepta.

## Elegir el espacio de guardado

| Entrada | Dónde se resuelve |
| --- | --- |
| Juego normal | `GameLaunchStorage.Resolve` usa `user://saves` y `user://config`. |
| Perfil local de Visual Studio | `--save-dir` y `--preferences-dir` apuntan al espacio `EmeraldDebug` del checkout. |
| Escenarios y Forge | El modo de desarrollo usa su subdirectorio. `ResolveForge` además incluye el ID del paquete y usa `world.json`. |
| Automatización | `tools/run_private_godot.py` asigna un directorio temporal y permite reutilizarlo para una recarga. |

Pon breakpoints en [GameLaunchStorage.Resolve](../../src/Emerald.Application/GameLaunchStorage.cs), `GameSaveStore.Save` y `CreateGameSaveCandidate`. Comprueba las rutas de guardado y preferencias antes de cambiar datos. Developer Mode vive en el dueño de la sesión durante el proceso. El guardado mantiene las versiones, los IDs de mapa y las claves que necesita una sesión posterior.
