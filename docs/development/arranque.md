# Del título a la partida

Abre la solución con el perfil **Godot aislado** y coloca un punto de interrupción en `BootHost._Ready`. Godot carga [BootHost.tscn](../../src/Emerald.Godot/BootHost.tscn) y ejecuta ese método al entrar en la escena. El arranque habitual continúa en `StartFrontend`. [BootHost.cs](../../src/Emerald.Godot/Frontend/BootHost.cs)

Para seguir la película, el salto y la entrega del control al menú, consulta [Introducción y título](intro.md).

## Cómo aparece Continue

1. `OverworldSessionOwner.ForTree` recupera el dueño de la sesión. `InitializeDeveloperAccess` lee la opción de lanzamiento una sola vez por proceso. El código introducido desde **OPTION** modifica el acceso que la sesión consulta en memoria.
2. `GameLaunchStorage.Resolve` elige la ranura y los directorios de guardado y configuración. En `StartFrontend`, inspecciona `storage` y después `summary`. El resumen permite decidir si se ofrece **Continue** antes de construir la sesión de campo.
3. `FrontendSession` dirige la introducción y el menú. `FrontendCanvas` los dibuja. Prueba a pulsar una dirección en el menú principal con un punto de interrupción en `FrontendSession.Navigate`. Observa el cambio de `Snapshot.MenuSelection` al avanzar una línea. [FrontendSession.cs](../../src/Emerald.Application/Frontend/FrontendSession.cs)

## Seguir una tecla

Desde `BootHost._Input`, compara la tecla física `code` con la acción devuelta por `ResolveFrontendAction`. En **OPTION**, pasa por `HandleOptions` y `ConfirmOption`. Al reasignar una tecla, `CaptureBinding` necesita el código físico. Mientras se escribe un código de desarrollo, el campo de texto recibe el teclado. [BootHost.Input.cs](../../src/Emerald.Godot/Frontend/BootHost.Input.cs)

## Paso a la exploración

Al confirmar una entrada, sigue `FrontendSession.Confirm` y observa `Snapshot.Phase` en `BootHost._PhysicsProcess`. La fase `ContinueRequested` lleva a `StartContinue`. En una partida nueva, `ReadyForTruck` permite llamar a `StartCampaign` cuando termina la presentación inicial. Ambos métodos preparan `OverworldSessionOwner` y solicitan el cambio de escena. El siguiente punto de interrupción es `TraversalHost._Ready`. [TraversalHost.cs](../../src/Emerald.Godot/Traversal/TraversalHost.cs) · [Guardado y restauración](guardado.md)

## Cómo decide el juego qué sesión abrir

En Visual Studio, pon un punto de interrupción en [SelectFieldEntry](../../src/Emerald.Godot/Traversal/TraversalHost.SessionStart.cs) y otro en `BindActiveSession`. Empieza por **Continue**. Al llegar al primero, inspecciona `_saveSlot`, `_overworldOwner.RequestedContinue` y `_overworldOwner.Session`. Con el foco en el depurador, pulsa **F10** para avanzar una instrucción o **F11** para entrar en una llamada. Al llegar al segundo, examina `_session.WorldSnapshot.Position` y `_session.Party`.

| Valor de `FieldEntry` | Qué hace el host |
| --- | --- |
| `NewGame` | Crea la partida con el perfil que eligió el jugador. El primer mapa es el camión. |
| `LoadSave` | Prepara los servicios de la sesión y valida el archivo. Se usa también al continuar un escenario o un paquete de Forge. |
| `Resume` | Recupera la instancia en memoria al volver del selector o de un escenario. Conserva los pasos que aún no has guardado. |
| `CreateScenario` | Prepara el escenario elegido al iniciarlo por primera vez o al confirmar la restauración. |
| `NewForgeSession` | Inicia el paquete en su punto de aparición con la ranura propia de Forge. |
| `Standalone` | Abre un recorrido de diagnóstico con los mapas y eventos que necesita. |

Para comparar `LoadSave` con `Resume`, camina una casilla sin guardar, entra en **DEV OPTIONS → Scenarios → Open scenario selection** y elige **Return to Personal Play**. Observa que en `BindActiveSession` la variable `_session` conserva la misma instancia que tenías antes del cambio de escena. Al pulsar **F9** en el juego, `_session` pasa a contener el candidato leído del archivo.

## Del mapa lógico a la pantalla

1. En [LoadFieldMaps](../../src/Emerald.Godot/Traversal/TraversalHost.WorldLoading.cs), `_maps` conserva los recursos importados para dibujar. Cada llamada a `ImportedWorldAdapter.Adapt` produce el mapa lógico que usa World. Revisa `map.Id` y `map.Connections`.
2. `LoadCampaignResources` combina los eventos, los servicios de los centros y los programas de entrada al mapa. Si dos archivos de campaña declaran el mismo evento, gana la última definición. Un paquete abierto desde `BootHost.OpenForgePackage` entra aquí antes de crear la sesión. [Paquetes de Forge](forge.md)
3. Después de `StartCampaignSession`, `PlaceFieldMaps` calcula dónde dibujar los mapas conectados. En `StartFieldPresentation`, observa cómo aparecen `_viewport`, `_nodes` y `_avatar`. La posición lógica del jugador ya pertenece a la sesión.

Los recorridos históricos tienen una [entrada independiente](../../src/Emerald.Godot/Playtests/TraversalHost.Standalone.cs). Las [herramientas de arranque](../../src/Emerald.Godot/Playtests/TraversalHost.StartupTools.cs) pueden construir un solo mapa antes de leer el catálogo completo. Los recorridos que pasan por el menú usan `ConfigureFrontendReplay` y `DriveFrontendPlaytests`. [Pruebas del frontend](../../src/Emerald.Godot/Playtests/BootHost.Playtests.cs)
