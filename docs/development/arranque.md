# Del título a la partida

Abre la solución con el perfil **Godot aislado** y coloca un punto de interrupción en `BootHost._Ready`. Godot carga [BootHost.tscn](../../src/Emerald.Godot/BootHost.tscn) y ejecuta ese método al entrar en la escena. El arranque habitual continúa en `StartFrontend`. [BootHost.cs](../../src/Emerald.Godot/BootHost.cs)

## Cómo aparece Continue

1. `OverworldSessionOwner.ForTree` recupera el dueño de la sesión. `InitializeDeveloperAccess` lee la opción de lanzamiento una sola vez por proceso. El código introducido desde **OPTION** modifica el acceso que la sesión consulta en memoria.
2. `GameLaunchStorage.Resolve` elige la ranura y los directorios de guardado y configuración. En `StartFrontend`, inspecciona `storage` y después `summary`. El resumen permite decidir si se ofrece **Continue** antes de construir la sesión de campo.
3. `FrontendSession` dirige la introducción y el menú. `FrontendCanvas001` los dibuja. Prueba a pulsar una dirección en el menú principal con un punto de interrupción en `FrontendSession.Navigate`. Observa el cambio de `Snapshot.MenuSelection` al avanzar una línea. [FrontendSession.cs](../../src/Emerald.Application/FrontendSession.cs)

## Seguir una tecla

Desde `BootHost._Input`, compara la tecla física `code` con la acción devuelta por `ResolveFrontendAction`. En **OPTION**, pasa por `HandleOptions` y `ConfirmOption`. Al reasignar una tecla, `CaptureBinding` necesita el código físico. Mientras se escribe un código de desarrollo, el campo de texto recibe el teclado. [BootHost.Input.cs](../../src/Emerald.Godot/BootHost.Input.cs)

## Paso a la exploración

Al confirmar una entrada, sigue `FrontendSession.Confirm` y observa `Snapshot.Phase` en `BootHost._PhysicsProcess`. La fase `ContinueRequested` lleva a `StartContinue`. En una partida nueva, `ReadyForTruck` permite llamar a `StartCampaign` cuando termina la presentación inicial. Ambos métodos preparan `OverworldSessionOwner` y solicitan el cambio de escena. El siguiente punto de interrupción es `TraversalHost._Ready`. [TraversalHost.cs](../../src/Emerald.Godot/TraversalHost.cs) · [Guardado y restauración](guardado.md)

Al depurar un paquete de Forge, sigue `OpenForgePackage` desde el arranque. Para una prueba automatizada, `TryRunStandaloneDiagnostic` identifica las galerías y herramientas de ejecución directa. Los recorridos que pasan por el menú usan `ConfigureFrontendReplay` y `DriveFrontendPlaytests`. [Pruebas de arranque](../../src/Emerald.Godot/Playtests/BootHost.Playtests.cs)
