# Editar la campaña con Emerald Forge

En este proyecto, **desarrollar mediante datos** significa elegir en JSON qué sucede en un mapa. El contenido define actores, movimiento, condiciones, diálogos, entrenadores y recompensas. El motor en C# comprueba si se puede dar un paso, ejecuta el combate, aplica los límites de la mochila y conserva el progreso. Una conversación nueva puede usar esas capacidades sin recompilar el motor. Una regla de combate nueva sí requiere código y pruebas.

## Primera edición en Oldale

Usa la raíz del checkout que contiene [el proyecto de Oldale](../../content/authored/maps/OldaleCampaign/project.json). En una copia nueva, prepara los atlas con el primer comando de [exportación local](../../BUILD-AND-RUN.md#exportación-local). Las imágenes se reconstruyen a partir de los recursos del proyecto y quedan fuera de Git.

1. En Studio usa **Open project…** y selecciona `content/authored/maps/OldaleCampaign/project.json`. Elige `MAP_OLDALE_TOWN`.
2. Con **Inspect**, selecciona la chica en `(16, 11)`. En **NPC at selected cell…** cambia el diálogo a `I saved my progress here in OLDALE TOWN.` y pulsa **Apply**.
3. Pulsa **Save** y **Validate**. Usa **Build & Play** para probarlo en el ejecutable actual. Si Studio solicita la ubicación del juego, elige `PokemonEmeraldDefinitive.exe`. Para conservar el paquete por separado usa **Build package…**.
4. Habla con la chica desde `(15, 11)` mirando a la derecha. Entra en la tienda, habla con el vendedor, guarda y vuelve a cargar. El guardado de Forge está separado de la campaña personal. El ejecutable normal conserva el texto de su última exportación.

Para experimentar en una carpeta nueva o repetir la edición con la CLI, usa los comandos siguientes. Ajusta las dos rutas de los ejecutables si la distribución está en otro checkout.

```powershell
$forge = 'build/forge-studio/windows-x64/cli/forge.exe'
$game = 'build/windows-x64/PokemonEmeraldDefinitive.exe'
& $forge project adapt-campaign OldaleTown OldaleTown_House1 OldaleTown_House2 OldaleTown_Mart OldaleTown_PokemonCenter_1F --legacy . --output .artifacts/oldale-copy
$p = '.artifacts/oldale-copy/project.json'
& $forge map set-dialogue MAP_OLDALE_TOWN OldaleTown_EventScript_Girl 0 'I saved my progress here in OLDALE TOWN.' --project $p
& $forge world validate --project $p
& $forge map playtest MAP_OLDALE_TOWN --project $p --game $game --spawn 14,11
```

[LegacyWorkspace.AdaptCampaign](../../src/Emerald.Forge.Core/LegacyCampaignImport.cs) convierte en lote el pueblo, dos casas, la tienda y la planta baja del Centro Pokémon. `campaignBase` identifica el original. De los 14 actores se pueden editar directamente siete conversaciones simples. Otros siete programas, entre ellos los del rival, el vendedor y la enfermera, permanecen enlazados y son de solo lectura en Studio. Los disparadores de historia, los carteles, las conexiones exteriores y la restricción de la planta superior siguen en el mapa registrado. [Las pruebas de equivalencia](../../tests/Emerald.Application.Tests/OldaleCampaignTests.cs) contrastan casillas, actores, música, puertas y conexiones.

## Un evento completo en Creekside

El [evento de primeros auxilios](../../content/authored/events/creekside-first-aid.json) se puede instalar sobre una copia nueva de la prueba del guardabosques. Usa las variables `$forge` y `$game` del ejemplo anterior.

```powershell
& $forge demo ranger-trial --legacy . --output .artifacts/first-aid
$p = '.artifacts/first-aid/project.json'
```

Abre el JSON nuevo y cambia solo el `id` de la raíz de `forge-creekside-ranger` a `forge-creekside-first-aid`. Así tendrás una ranura independiente aunque ya hayas completado el desafío original. Guarda y ejecuta lo siguiente.

```powershell
& $forge map put-event MAP_FORGE_CREEK content/authored/events/creekside-first-aid.json --project $p
& $forge world validate --project $p
& $forge map playtest MAP_FORGE_CREEK --project $p --game $game
```

Empieza con la prueba pendiente. Da un paso al norte. El guía se aparta, llega Vale y empieza un combate de entrenador. Al ganar, `ifTrainerDefeated` permite curar al equipo y entregar una Great Ball. `ifFull` avisa si la mochila está llena y revierte la marca de entrega. El evento termina incluso en ese caso. La variable `creekside-trial-stage` deja de valer cero y el disparador se desactiva. Guarda y vuelve a atravesar la zona para comprobarlo.

## Del proyecto al juego

| Etapa | Dónde seguirla en Visual Studio |
| --- | --- |
| Abrir y editar | `ForgeWorkspace.Open` lee `project.json` con sus mapas y referencias a atlas. [ReplaceDialogue](../../src/Emerald.Forge.Core/ForgeEventActions.cs) modifica la acción elegida. El índice empieza en cero. Las rutas anidadas admiten `then`, `otherwise` e `ifFull`. |
| Validar y compilar | [ForgeWorkspace.Compile](../../src/Emerald.Forge.Core/ForgeAuthoringCompiler.cs) materializa prefabs y terreno. [NativeContentValidation](../../src/Emerald.Content/NativeContentValidation.cs) comprueba límites, identidades, referencias y acciones. Revisa `code`, `location` y `message` antes de construir. |
| Construir | [NativePackage.Build](../../src/Emerald.Content/NativePackage.cs) genera `forge-package.json` y los atlas de `assets` con sus huellas. El formato de ejecución conserva JSON legible. El juego recibe las casillas resueltas y prescinde de las operaciones de edición. |
| Probar | [PreparePlaytest](../../src/Emerald.Forge.Core/ForgePlaytest.cs) comprueba la revisión guardada y el punto de aparición. [ForgeLaunch.Open](../../src/Emerald.Godot/ForgeLaunch.cs) reconoce `--forge-package` y carga el manifiesto externo desde disco. |
| Integrar | [CampaignBuild.Stage](../../src/Emerald.Forge.Core/CampaignBuild.cs) recorre la receta [hoenn.json](../../content/authored/hoenn.json), valida el lote con el lector del juego y sustituye la salida una vez verificada. Con `--legacy .` también contrasta los enlaces de campaña y recupera atlas ausentes si coincide su huella. |
| Iniciar | `BootHost.StartFrontend` llama a [ResolveNativeCampaign](../../src/Emerald.Godot/OverworldSessionOwner.cs). [InstalledNativeCampaign.Open](../../src/Emerald.Content/NativeCampaignManifest.cs) y `NativePackage.Open` comprueban versiones, rutas y huellas con el mismo lector para disco y PCK. Godot aporta los bytes mediante `FileAccess`. |
| Montar | [LoadCampaignResources](../../src/Emerald.Godot/TraversalHost.WorldLoading.cs) reúne [los lotes históricos](historical-content.md) y los servicios de los centros. `NativeCampaignWorld.Mount` adapta los mapas declarados en `adaptMaps`. [NativeWorldAdapter](../../src/Emerald.World/NativeWorldAdapter.cs) convierte las acciones en instrucciones al montar el mundo. |

**Identidad de las partidas.** Mantén los IDs de mapas, actores, entrenadores, banderas y variables y el orden de los portales. [La adaptación de campaña](../../src/Emerald.World/NativeWorldAdapter.Campaign.cs) comprueba las referencias y enlaza una conversación simple con su script original. El texto puede cambiar sin renombrar el evento. [ResolveForge](../../src/Emerald.Application/GameLaunchStorage.cs) separa los guardados y preferencias de prueba por ID de proyecto. Dos copias con el mismo ID comparten esa ranura aunque sus carpetas sean distintas. Para un ensayo independiente, asigna a la copia un `id` raíz nuevo antes de la primera prueba.

## Seguir una acción en el depurador

1. En `NativeWorldAdapter.Lower` mira `map.Id`, `eventKey`, `location` y `operations`. Una acción de movimiento produce una orden y una espera. El índice de la acción y el contador de programa pueden diferir.
2. En [EventContentCatalog.GetExecutable](../../src/Emerald.World/EventContentCatalog.cs) inspecciona `program.SourcePath`, `program.Operations` y `world`. El catálogo reutiliza el programa preparado y los movimientos decodificados. Las condiciones de entrada se evalúan con el estado actual de la partida.
3. En [EventScriptExecutor.RunUntilSuspendedOrComplete](../../src/Emerald.World/EventScript.cs) observa `_pc`, `_operations[_pc]` mientras el contador esté en rango y `Context.Phase`. Sigue el rastro de instrucciones y las banderas y variables del mundo. Si se espera un movimiento, examina `Context.MovementTokens` y `NativeMovementScheduler`.
4. En [WorldEventSession.Resume](../../src/Emerald.Application/WorldEventSession.cs) examina `_eventId`, `_executor` y `_services`. El evento cede el control al diálogo, al movimiento o al combate y continúa cuando el servicio termina. Para el ejemplo de Vale sigue `StartTrainerBattle`, `AuthoredHealParty` y `AuthoredGiveItem`.

**Volver del error al JSON.** `LastActionSource` identifica la última acción nativa ejecutada, incluso si la pausa adelantó el contador. `program.ActionSource(pc)` permite consultar otra posición de la traza. Por ejemplo, en [la prueba de movimiento bloqueado](../../tests/Emerald.Application.Tests/ForgeNativeCampaignTests.cs) aparece `forge://forge-native-campaign-lab/MAP_FORGE_NATIVE_SEQUENCE/trial/5` en `Snapshot.LastResult`. Busca el evento `trial` y su sexta acción. Una ruta como `9/ifFull/0` señala la primera acción de la rama de mochila llena. Estas rutas se crean al montar los programas de Forge y quedan fuera del guardado.

## Verificar la exportación

Sigue [Compilar y ejecutar](../../BUILD-AND-RUN.md#exportación-local) desde la raíz. `campaign build` genera `src/Emerald.Godot/NativeCampaign/campaign-packages.json` y un directorio por paquete. El [preset de Windows](../../src/Emerald.Godot/export_presets.cfg) incluye los JSON y los atlas `.png.bytes` para conservar los bytes originales. El juego abre `res://NativeCampaign/` directamente en el PCK. Si falta el manifiesto en una exportación marcada `built_in_campaign`, el arranque falla con diagnóstico.

Para comprobar el paquete, copia el EXE, el PCK y `data_Emerald.Godot_windows_x86_64` a una carpeta vacía fuera del repositorio. Usa el [lanzador privado](../../tools/run_private_godot.py) con `--executable` apuntando a esa copia y `--timeout 185`. Reutiliza `--session` con el ID temporal de la primera ejecución. Pasa estos argumentos después de `--` en ejecuciones sucesivas.

| Argumentos del juego | Qué comprobar |
| --- | --- |
| `--new-game-validation=opening --player-identity-seed=1` | Inicio y llegada en el camión |
| `--new-game-validation=story` | Rescate y entrega del inicial |
| `--new-game-validation=loaded-starter` | Continuar en el laboratorio |
| `--native-campaign-proof=oldale-visit` | Ruta 101, conversación de Oldale, comercio y guardado en la tienda |
| `--native-campaign-proof=oldale-reload` | Recarga, salida al pueblo y nueva conversación |

En la prueba privada de Studio, `--forge-studio-dialogue-proof` con `--game` pulsa **Build & Play** y deja `playtest-arguments.json` en las evidencias. El lanzador privado recibe esos argumentos para ejecutar el juego con su propio escritorio, audio Dummy y guardado temporal. De esta forma se prueba el paquete y el punto de aparición que eligió Studio.

### Medición de referencia

Con `--content-review` y evidencias privadas se midió el mismo recorrido en Godot .NET 4.7.2, compilación Debug, antes y después de integrar el paquete.

| Medida | Base | Con Oldale |
| --- | ---: | ---: |
| Carga de contenido del campo al continuar | 1.335 ms | 1.084 ms |
| Arranque hasta el laboratorio al continuar | 7.095 ms | 5.443 ms |
| Memoria residente en ese punto | 790,2 MiB | 806,6 MiB |
| Memoria administrada en ese punto | 153,6 MiB | 162,8 MiB |
| Mediana del paso que confirma un cambio de mapa, 11 cruces | 0,730 ms | 0,708 ms |
| Tiempo medio del paso de simulación en la historia | 0,1284 ms | 0,0587 ms |
| Asignación media por paso en el hilo de simulación | 2.697 B | 2.627 B |

Son dos pasadas locales con distinta carga de máquina y cachés. La memoria residente subió unos 16 MiB. Estos tiempos sirven para detectar regresiones grandes. La medida de campo empieza después de abrir el paquete y el paso de simulación excluye el dibujo y las entradas de prueba. [Instrumentación](../../src/Emerald.Godot/Playtests/TraversalHost.ContentReview.cs) · [Más operaciones de Forge](forge.md)
