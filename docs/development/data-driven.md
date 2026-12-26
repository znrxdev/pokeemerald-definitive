# Editar la campaña con Emerald Forge

En este proyecto, **desarrollar mediante datos** significa elegir en JSON qué sucede en un mapa. El contenido define actores, movimiento, condiciones, diálogos, entrenadores y recompensas. El motor en C# comprueba si se puede dar un paso, ejecuta el combate, aplica los límites de la mochila y conserva el progreso. Una conversación nueva puede usar esas capacidades sin recompilar el motor. Una regla de combate nueva sí requiere código y pruebas.

## Inicio del rescate en Ruta 101

Abre [NorthRoutes](../../content/authored/maps/NorthRoutes/project.json) en Studio y elige **Route101 → Events → Route101_EventScript_StartBirchRescue**. La misma secuencia responde a las dos entradas del mapa. `story.step.at` y `additionalTiles` verifican las posiciones y la condición de los disparadores heredados sin registrar otros nuevos.

Para seguir la ejecución, detente en `NativeWorldAdapter.Lower` y `CompileWalk`. Los grupos se ejecutan en el reloj de campo. Todos los participantes terminan antes de continuar. `campaignMessage` resuelve un ID del catálogo compartido. Tras confirmar el segundo mensaje cambia `VAR_ROUTE101_STATE` de 1 a 2 y se libera la entrada. La interacción con la mochila sigue siendo independiente.

`HistoricalCampaign.Load` excluye el programa de los lotes en memoria y del catálogo combinado cuando se instala NorthRoutes. El archivo compartido `rescue-events-066.json` conserva textos, eventos vecinos y el respaldo para proyectos anteriores. `NativeRescueTests` compara los movimientos con ese respaldo y recorre ambas entradas desde partida nueva con el programa anterior excluido del mundo jugable.

## Primera edición en Oldale

Usa la raíz del checkout que contiene [el proyecto de Oldale](../../content/authored/maps/OldaleCampaign/project.json). En una copia nueva, prepara los atlas con el primer comando de [exportación local](../../BUILD-AND-RUN.md#exportación-local). Las imágenes se reconstruyen a partir de los recursos del proyecto y quedan fuera de Git.

1. En Studio usa **Open project…** y selecciona `content/authored/maps/OldaleCampaign/project.json`. Elige `MAP_OLDALE_TOWN`.
2. Abre **Actors**, selecciona la chica en `(16, 11)`, abre el editor del NPC y cambia el diálogo a `I saved my progress here in OLDALE TOWN.`. Pulsa **Apply**.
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

[LegacyWorkspace.AdaptCampaign](../../src/Emerald.Forge.Core/LegacyCampaignImport.cs) convierte el pueblo, dos casas, la tienda y el Centro. De los 14 actores, siete usan conversación sencilla, dos tienen respuestas condicionales vinculadas, dos ofrecen servicios, tres usan secuencias nativas, incluido el rival. [Las pruebas de equivalencia](../../tests/Emerald.Application.Tests/OldaleCampaignTests.cs) contrastan casillas, actores, música, puertas y conexiones.

### Movimientos y escenas de Oldale

En [Creekside](../../content/authored/events/creekside-first-aid.json) Vale se desplaza cuatro casillas a la izquierda y una hacia abajo.

```json
{"action":"move","actor":"ranger-vale","path":[{"direction":"left","tiles":4},{"direction":"down","tiles":1}]}
```

Cada tramo usa una dirección cardinal absoluta y una distancia entera positiva. El límite de la acción es 64 casillas en total. Girar para caminar no consume una casilla. El último paso determina la orientación. Para girar en el sitio usa la acción de orientación. El lector admite también `steps` con una dirección por paso. Mezclar los dos formatos es un error. Ambos pasan por el mismo programador temporal, que comprueba los obstáculos al avanzar. Consulta [la edición por segmentos](forge.md#elegir-la-tarea).

### Coordinación y progreso

En Creekside sustituye los dos primeros movimientos de `ranger-trial` por el grupo y la espera. Conserva el diálogo siguiente una sola vez.

```json
[
  {
    "action": "parallelMovement",
    "movements": [
      {"actor":"trail-keeper","path":[{"direction":"right","tiles":1},{"direction":"up","tiles":1}]},
      {"actor":"PLAYER","startDelayTicks":4,"path":[{"direction":"up","tiles":1}]}
    ]
  },
  {"action":"wait","ticks":12},
  {"action":"say","text":"Wait here by the path. Ranger Vale is coming."}
]
```

La simulación avanza a 60 Hz. Un grupo registra de dos a ocho participantes distintos en el mismo reloj. Los pasos duran 8, 16 o 31 pulsos según el ritmo rápido, normal o lento. La orientación final opcional añade cuatro. El grupo espera a todos. Una espera explícita admite de 1 a 3.600 pulsos.

El planificador permite entrar en una casilla si su ocupante la habrá dejado a tiempo. Rechaza destinos simultáneos iguales, intercambios directos y obstáculos intermedios. Al fallar se cancelan las solicitudes y termina la ejecución antes de las recompensas posteriores. Los efectos anteriores independientes no se deshacen automáticamente. Para depurar revisa `LastActionSource`, `ProgramCounter`, `Context.Phase` y `NativeMovementScheduler.PrepareDepartures`. El diagnóstico identifica evento, rama, participante, segmento y paso.

En [Oldale](../../content/authored/maps/OldaleCampaign/project.json) **Events** ofrece las acciones del empleado, el investigador y el rival. `story.flags` enumera las referencias a la campaña. Las demás banderas siguen en el espacio del paquete. `$playerFacing` lee la orientación inicial. Los tres accesos del empleado usan caminos distintos. Si el jugador mira hacia abajo espera 64 pulsos para dejar paso al guía.

La marca temporal se activa después de caminar. La entrega usa `giveItem` con `receipt` y el registro existente `story:oldale-potion`. Si la mochila está llena, se muestra el aviso y se ejecuta `ifFull` sin registrar el regalo. Con espacio, se esperan la fanfarria y los mensajes normales. La bandera permanente se activa tras la explicación. El investigador consulta `FLAG_ADVENTURE_STARTED` y recupera su orientación original antes de la aventura.

### Dependencias de campaña

- Con la historia nativa instalada, `HistoricalCampaign.Load` omite `oldale-employee008.json`. La secuencia ya no pasa por `BindScene` ni por la rama del empleado de `AddSourceGift008`. Los proyectos antiguos, el importador y las pruebas de compatibilidad aún necesitan el recurso. El investigador tampoco copia las operaciones de `BindConversation`. Su lote compartido conserva otros consumidores.
- El rival usa las acciones de `OldaleTown_EventScript_Rival` y sus tres variantes `RivalTrigger1` a `RivalTrigger3`. Cada `story.step` comprueba casilla, guion y condición contra el disparador integrado. Al pisar (8,19), (9,19) o (10,19) con `VAR_OLDALE_RIVAL_STATE` en 1, se ejecuta el programa nativo correspondiente. La geometría sigue decidiendo cuándo se dispara. `story.variables` conserva los identificadores de guardado. `$playerGender` consulta el protagonista mediante `CheckPlayerGender`. La retirada acaba con la variable en 2 y `FLAG_HIDE_OLDALE_TOWN_RIVAL`.
- La retirada sustituye `BindScene` y los cuatro programas anteriores del rival de Oldale. El giro del jugador comienza tras 12 pulsos. El rival camina seis casillas reales hacia Ruta 101. Una vez fuera de cámara se oculta y espera 96 pulsos, la duración del segundo tramo histórico. Su séptimo paso atravesaría una casilla bloqueada. La espera conserva el tiempo sin ignorar la colisión.
- [Rutas 101 y 103](../../content/authored/maps/NorthRoutes/project.json) conservan nueve disparadores, dos señales y 21 actores heredados. Tres conversaciones usan ahora `facePlayer`, `say` y `closeDialogue` con sus IDs originales. La mochila combina el selector, la adquisición y el combate salvaje nativos. El [rival de Ruta 103](route103.md) selecciona un equipo del catálogo según el inicial y el protagonista, y la victoria habilita la visita del rival en Oldale. Varios actores carecen de guion ejecutable.
- `NativeMap.OnTransition` establece gráficos según el protagonista en Oldale y Ruta 103. En Oldale también registra la visita, coloca al investigador y al empleado según las banderas y actualiza el estado del pueblo. Para editarlo usa `onTransition` en el JSON. [CompileEntry](../../src/Emerald.World/Campaign/NativeWorldAdapter.Entry.cs) genera operaciones con el nombre de callback existente. El guardado estable recupera posiciones sin volver a ejecutar la entrada.
- `HistoricalCampaign.Load` valida los lotes compartidos y excluye del catálogo combinado los programas sustituidos. `route103-events-001.json` conserva los diálogos, la carga de Ruta 103 y el respaldo para proyectos antiguos. El montaje integrado excluye las operaciones sustituidas tanto del catálogo como de los lotes retenidos en memoria. Se conservan sus textos, el importador y el respaldo para paquetes antiguos. `MapLifecycleSession` sigue utilizando las tablas históricas de callbacks. Las celdas, conexiones, puertas, señales y encuentros originales siguen siendo necesarios.

### Expresiones y cruces

`EmoteAction` admite `exclamation`, la expresión identificada en los guiones integrados. Dura 60 pulsos. [SourceFieldEffectSession](../../src/Emerald.Application/Traversal/SourceFieldEffectSession.cs) comparte reloj y reglas con la detección de entrenadores. Con `waitForCompletion` activado por defecto, el ejecutor consulta `IsActive`. Al desactivarlo continúa inmediatamente y la expresión puede terminar tras el evento. Repetirla sobre el mismo actor reinicia el icono. La cancelación, el cambio de mapa y la desaparición del actor retiran el efecto. No se guarda. Para diagnosticar un icono ausente, revisa `Show`, `Tick` y `TraversalHost.PresentEmotes`.

En un movimiento de NPC, `connectedMap` autoriza una conexión concreta. [ValidateConnectedStep](../../src/Emerald.World/Movement/NativeMovementScheduler.Connected.cs) proyecta la casilla al mapa vecino y comprueba terreno, elevación, ocupación y puertas. El actor conserva su registro de origen. Puede volver caminando durante el evento o salir de cámara y ocultarse con `setActorVisible`. Una bandera de campaña decide su ausencia posterior. No se crea un actor independiente al otro lado. El jugador continúa bajo control del evento en el mapa inicial. Para un giro sincronizado sin avanzar usa `path: []` con `finishFacing` y, opcionalmente, `startDelayTicks`.

[RustboroServices](../../content/authored/maps/RustboroServices/project.json) convierte `RustboroSupplyCoop` y `RustboroCity_PokemonCenter_1F`. La tienda conserva `MAP_RUSTBORO_CITY_MART`. El Centro requiere el enlace de enfermera y reaparición de `ProjectPokemonCenters` con el exterior. Los programas de venta y curación siguen compartidos.

## Servicios y progreso en Studio

Selecciona la tienda o el Centro y abre **Services → Map services…**. Usa **Apply → Save → Validate** después de editar. En un proyecto anterior a los servicios, prueba primero una copia recién convertida.

**Shop.** Selecciona **Default inventory** o `FLAG_ADVENTURE_STARTED`. Añade `ITEM_REPEL` con **Add item** a ambas listas, una por vez. Las líneas se pueden borrar o reordenar. Con **Build & Play** habla con el vendedor y revisa **Buy**. La tienda de Oldale vende Potion, Antidote, Paralyze Heal y Awakening. Tras iniciar la aventura añade Poké Ball. [NativeShop](../../src/Emerald.Content/NativeShop.cs) comprueba los artículos, el orden de las condiciones y la fila final sin condición. [WorldMap.StockForStage](../../src/Emerald.World/Navigation/WorldMapData.cs) devuelve los identificadores resueltos al montar el mapa. En [SourceSceneSpecials](../../src/Emerald.Application/Events/SourceSceneSpecials.cs) inspecciona `stage` y `stock`. El vendedor conserva su saludo y el programa que elige la fase. El menú habitual resuelve precios, cantidades, compra y venta.

La CLI permite revisar y sustituir las listas completas en la copia del primer ejemplo. Guarda el JSON en UTF-8 y edita solo `items`. Retira `--dry-run` para aplicar el cambio.

```powershell
$p = '.artifacts/oldale-copy/project.json'
& $forge map shop MAP_OLDALE_TOWN_MART --project $p
& $forge map shop MAP_OLDALE_TOWN_MART .artifacts/stock.json --project $p --dry-run
```

**Nurse.** Edita el saludo y la pregunta en `pokemonCenter.prompt`. Conserva `\n` y `\p` para líneas y páginas. [BindPokemonCenter](../../src/Emerald.World/Campaign/NativeWorldAdapter.Campaign.cs) vincula la enfermera original con la secuencia de Petalburg. Si cambias su texto, crea una clave de diálogo local. Sigue la elección y la espera de `StartPokemonCenterHeal`. Al rechazar se conserva el equipo. Al aceptar se recuperan HP, PP y estado con la animación y la música del Centro. `healParty` mantiene la curación directa para otros eventos. El punto de reaparición sigue bajo las reglas de campaña.

**Story 1.** Edita **Before** y **After**. La clienta de la tienda consulta `FLAG_ADVENTURE_STARTED` y la chica del Centro consulta `FLAG_SYS_POKEDEX_GET`. [BindConversation](../../src/Emerald.World/Campaign/NativeWorldAdapter.Conversations.cs) conserva las claves de los mensajes y la condición de la partida. Pon un punto de interrupción en el salto `BranchIfFlagSet`. `LastActionSource` permite distinguir `/before` y `/after`. El conversor solo reconoce la forma revisada de dos respuestas sin efectos adicionales.

## Convertir otro grupo

El [proyecto de servicios de Petalburg](../../content/authored/maps/PetalburgServices/project.json) reutiliza ambos servicios. Puedes reproducirlo en una carpeta nueva.

```powershell
& $forge project adapt-campaign PetalburgCity_Mart PetalburgCity_PokemonCenter_1F --legacy . --output .artifacts/petalburg-copy
```

Revisa `shops`, `centers`, `conditionalDialogues` y `linkedScenes` antes de integrar. La última lista incluye al vendedor porque su programa abre el menú. Las conexiones y portales externos conservan los índices históricos. Los mapas base, carteles, disparadores, entradas, gráficos dinámicos y acceso a la planta superior dependen aún del mundo registrado. La plantilla de enfermería y los programas condicionales siguen en el catálogo para conservar secuencias, referencias y compatibilidad. Consulta el [inventario histórico](historical-content.md).

Para repetir la prueba privada desde la partida del laboratorio usa `--native-campaign-proof=oldale-services` y en el mismo ID temporal `--native-campaign-proof=oldale-services-reload`. La prueba lesiona al inicial solo en esa sesión y verifica las dos respuestas, la compra de dos pociones, la venta de una y el saldo tras recargar. La prueba `--forge-studio-services-proof=<ruta absoluta a project.json>` crea una copia, añade Repel y deja `shop-package/forge-package.json` para `--developer-mode --forge-package=<manifiesto absoluto> --forge-proof=oldale-shop`.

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
| Probar | [PreparePlaytest](../../src/Emerald.Forge.Core/ForgePlaytest.cs) comprueba la revisión guardada y el punto de aparición. [ForgeLaunch.Open](../../src/Emerald.Godot/Hosting/ForgeLaunch.cs) reconoce `--forge-package` y carga el manifiesto externo desde disco. |
| Integrar | [CampaignBuild.Stage](../../src/Emerald.Forge.Core/CampaignBuild.cs) recorre la receta [hoenn.json](../../content/authored/hoenn.json), valida el lote con el lector del juego y sustituye la salida una vez verificada. Con `--legacy .` también contrasta los enlaces de campaña y recupera atlas ausentes si coincide su huella. |
| Iniciar | `BootHost.StartFrontend` llama a [ResolveNativeCampaign](../../src/Emerald.Godot/Hosting/OverworldSessionOwner.cs). [InstalledNativeCampaign.Open](../../src/Emerald.Content/NativeCampaignManifest.cs) y `NativePackage.Open` comprueban versiones, rutas y huellas con el mismo lector para disco y PCK. Godot aporta los bytes mediante `FileAccess`. |
| Montar | [LoadCampaignResources](../../src/Emerald.Godot/Traversal/TraversalHost.WorldLoading.cs) reúne [los lotes históricos](historical-content.md) y los servicios de los centros. `NativeCampaignWorld.Mount` adapta los mapas declarados en `adaptMaps`. [NativeWorldAdapter](../../src/Emerald.World/Campaign/NativeWorldAdapter.cs) convierte las acciones en instrucciones al montar el mundo. |

**Identidad del contenido y de las partidas.** Conserva por defecto los IDs de mapas, actores, entrenadores, banderas y variables y el orden de los portales. Si el diseño exige un cambio, aplica la [política de identidad y de guardados de desarrollo](../../AGENTS.md#identificadores-de-contenido). [La adaptación de campaña](../../src/Emerald.World/Campaign/NativeWorldAdapter.Campaign.cs) comprueba las referencias y enlaza una conversación simple con su script original. El texto puede cambiar sin renombrar el evento. [ResolveForge](../../src/Emerald.Application/Persistence/GameLaunchStorage.cs) separa los guardados y preferencias de prueba por ID de proyecto. Dos copias con el mismo ID comparten esa ranura aunque sus carpetas sean distintas. Para un ensayo independiente, asigna a la copia un `id` raíz nuevo antes de la primera prueba.

## Seguir una acción en el depurador

1. En `NativeWorldAdapter.Lower` mira `map.Id`, `eventKey`, `location` y `operations`. Una acción de movimiento produce una orden y una espera. El índice de la acción y el contador de programa pueden diferir.
2. En [EventContentCatalog.GetExecutable](../../src/Emerald.World/Campaign/EventContentCatalog.cs) inspecciona `program.SourcePath`, `program.Operations` y `world`. El catálogo reutiliza el programa preparado y los movimientos decodificados. Las condiciones de entrada se evalúan con el estado actual de la partida.
3. En [EventScriptExecutor.RunUntilSuspendedOrComplete](../../src/Emerald.World/Events/EventScriptExecutor.cs) observa `_pc`, `_operations[_pc]` mientras el contador esté en rango y `Context.Phase`. Sigue el rastro de instrucciones y las banderas y variables del mundo. Si se espera un movimiento, examina `Context.MovementTokens` y `NativeMovementScheduler`.
4. En [WorldEventSession.Resume](../../src/Emerald.Application/Events/WorldEventSession.cs) examina `_eventId`, `_executor` y `_services`. El evento cede el control al diálogo, al movimiento o al combate y continúa cuando el servicio termina. Para el ejemplo de Vale sigue `StartTrainerBattle`, `AuthoredHealParty` y `AuthoredGiveItem`.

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

### Grupos y rutas de Hoenn en Release

Ocho aperturas por versión con la misma partida del laboratorio, alternando ejecutables e invirtiendo el orden después de cuatro pares. Cada prueba abre un proceso nuevo con la caché del sistema disponible. Las medianas de los relojes de contenido y campo se cuentan desde el mismo origen.

| Medida | Antes | Con grupos y rutas |
|---|---:|---:|
| Preparación de contenido | 1.040 ms | 1.050 ms |
| Campo listo | 3.322 ms | 3.085 ms |
| Inicio hasta el laboratorio | 5.193 ms | 5.029 ms |
| Memoria residente | 700,85 MiB | 725,07 MiB |
| Memoria administrada | 57,94 MiB | 52,33 MiB |

El inicio varió entre 4,66 y 7,39 s antes y entre 4,62 y 6,05 s después. Las diferencias no demuestran una aceleración. La memoria residente subió 24,22 MiB de mediana. En una ejecución aparte por versión, la memoria administrada retenida tras recolección pasó de 41,54 a 42,00 MiB. El PCK creció 259.328 bytes. Las cuatro adaptaciones reutilizaron las capas existentes. Falta aislar la variación de memoria nativa.

Con los mapas preparados y siete repeticiones después del calentamiento, las medianas fueron 18,35 ms para abrir y verificar paquetes, 38,16 ms para preparar catálogo y Centros, 3,12 ms para montar y 2,21 ms para ejecutar la lógica de la escolta. Estas medidas del motor excluyen renderizado y tiempo de lectura humana.

En una pasada independiente desde la introducción, 4.110 pasos promediaron 0,080 ms y 2.686 bytes por paso. La mediana de 11 transiciones fue 0,874 ms. La referencia anterior tuvo 4.092 pasos, 0,115 ms, 2.690 bytes y 1,203 ms. Las cargas simultáneas y el número de pasos difieren. Estas dos pasadas no aíslan el coste de DDG.

### Recorridos, escenas y Rustboro en Release

Cuatro pares de arranques alternados en Windows con la misma partida de laboratorio, un proceso nuevo por intento y sin vaciar cachés. Son medianas de la distribución anterior y la de recorridos. Los relojes de contenido y campo parten del mismo instante.

| Medida | Anterior | Con recorridos |
|---|---:|---:|
| Contenido cargado | 2.158 ms | 1.846 ms |
| Campo listo | 6.436 ms | 6.359 ms |
| Inicio hasta el laboratorio | 9.119 ms | 9.059 ms |
| Memoria residente | 694,49 MiB | 700,24 MiB |
| Memoria administrada | 57,74 MiB | 57,94 MiB |

Los tiempos totales se solapan ampliamente (8,17–10,69 s y 7,70–10,98 s). La diferencia de medianas no demuestra una mejora. En otra apertura con recolección forzada quedaron 41,56 MiB administrados. La campaña preparada ocupa 289.518 bytes y el PCK creció 61.424 bytes.

Para separar costes se midieron los tres paquetes en disco con el código Release, los mapas ya cargados y siete repeticiones después de calentar. Medianas de apertura y verificación 17,73 ms, preparación del catálogo histórico y Centros 41,94 ms, montaje 2,93 ms y conversación completa con escolta desde el sur 3,69 ms. La última cifra mide lógica con confirmaciones de prueba. Excluye presentación y espera humana. Estos tiempos de proceso caliente no se suman al arranque de Godot.

En una pasada de historia de 4.092 pasos, la simulación registró 0,115 ms y 2.690 bytes por paso frente a 0,062 ms y 2.691 bytes en la pasada anterior. La mediana de 11 cambios de mapa pasó de 0,734 a 1,203 ms. Las pasadas de historia no se alternaron y hubo trabajo concurrente. Conviene repetirlas con carga estable antes de atribuir el aumento al contenido. Las asignaciones por paso se mantuvieron estables.

### Servicios de Oldale y Petalburg en Release

Se comparó la exportación anterior de Oldale (`d357fdfcc`) con la de los dos grupos (`40bbc95f9`). Ambas abrieron el mismo guardado temporal con `--new-game-validation=loaded-starter --content-review`. Se hicieron ocho aperturas por versión, las cuatro últimas alternadas. Se inició un proceso nuevo cada vez sin vaciar la caché del sistema.

| Mediana al continuar | Oldale anterior | Con servicios y Petalburg |
| --- | ---: | ---: |
| Carga del campo | 1.184 ms | 1.669 ms |
| Proceso hasta el laboratorio | 6.539 ms | 7.290 ms |
| Memoria residente | 692,86 MiB | 693,25 MiB |
| Memoria administrada antes de forzar ninguna recolección | 57,65 MiB | 57,92 MiB |

La mediana del arranque subió 751 ms. Las dos series cambiaron de ritmo durante la prueba. En las primeras cuatro aperturas la carga del campo rondó 0,9 s en ambas versiones. En las cuatro alternadas pasó a 1,41–2,24 s y 2,14–2,71 s, respectivamente. La demora del segundo grupo merece repetirse con carga de máquina estable. `CONTENT_LOAD` incluye el montaje y excluye la lectura inicial del PCK. Una pasada de historia por versión registró 2.691 bytes por paso en ambas y medianas de 0,823 y 0,734 ms en los 11 cambios de mapa.

En tres procesos separados con `--content-memory` añadido, [BootHost](../../src/Emerald.Godot/Frontend/BootHost.cs) midió el cambio de memoria administrada al abrir la campaña entre dos recolecciones. La apertura asignó unos 3,46 MiB y retuvo 1,40 MiB, incluidas las cachés inicializadas en ese intervalo. El campo retuvo unos 41,45 MiB en total tras recoger temporales. Esta prueba altera los tiempos y queda fuera de la tabla.

El paquete integrado suma 228.552 bytes antes de empaquetarlo, incluidos 29.593 bytes de imágenes. El PCK creció 62.700 bytes. [BuildForgeLayers](../../src/Emerald.Godot/Traversal/TraversalHost.Forge.cs) registró cero mapas con capas gráficas adicionales en ambos paquetes. El juego conserva las definiciones y los PNG verificados para poder reconstruir el mundo. [AdaptCampaignMap](../../src/Emerald.World/Campaign/NativeWorldAdapter.Campaign.cs) reutiliza las casillas originales y solo las copia cuando hay cambios de navegación. La medición de Release no reproduce por sí sola la diferencia de memoria observada en Debug y no permite atribuirla a una única causa.

### Referencia anterior en Debug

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


### Medición de las escenas y entradas nativas

Se alternaron tres pares de arranques Release con la misma partida temporal del laboratorio, audio Dummy y `--content-review`. Las medianas comparan con la distribución de orquestación anterior.

| Medida | Anterior | Con expresiones y conexiones |
| --- | ---: | ---: |
| Montaje de contenido | 904,6 ms | 888,8 ms |
| Preparación del campo | 2.901,9 ms | 2.664,3 ms |
| Arranque | 4.662 ms | 4.545 ms |
| Memoria residente | 744,69 MiB | 697,96 MiB |
| Heap administrado | 46,15 MiB | 59,54 MiB |

Los intervalos de memoria residente se solapan (704–748 y 697–745 MiB). La variación dentro de una misma versión supera los 24 MiB observados antes. En una pareja aparte con `--content-memory`, la memoria administrada retenida en campo pasó de 44.013.144 a 44.289.440 bytes. El montaje de paquetes pasó de 2.012.040 a 2.194.648 bytes retenidos. El PCK creció 14.032 bytes. Estas medidas no permiten atribuir la variación residente a texturas, al motor gráfico ni al recolector. No se concluye una mejora general.


### Condiciones y coste de arranque

En la comparación Release se alternaron tres pares de arranques desde la misma partida temporal del laboratorio. Se usaron audio Dummy y el escritorio privado. Las cifras corresponden a la build con condiciones y la migración de Ruta 103.

| Mediana | Versión anterior | Versión con condiciones |
| --- | ---: | ---: |
| Montaje de contenido | 1.274,9 ms | 1.215,7 ms |
| Preparación del campo | 3.975,5 ms | 3.913,4 ms |
| Arranque total | 6.168 ms | 6.254 ms |
| Memoria residente | 695,9 MiB | 690,3 MiB |
| Heap administrado | 59,6 MiB | 59,8 MiB |

La memoria residente osciló entre 695,8 y 737,9 MiB en la versión anterior y entre 678,8 y 694,6 MiB en esta. La muestra no permite atribuir las diferencias a un sistema concreto. El evaluador consulta solo el estado que necesita la condición alcanzada. Las ramas del evento no se evalúan en cada pulso.
