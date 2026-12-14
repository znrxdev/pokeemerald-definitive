# De un proyecto de Forge a un mapa jugable

Un `NativeProject` agrupa mapas y recursos. Cada mapa define identidad, tamaño, terreno, elevaciones y capas de dibujo. Los actores enlazan con eventos o entrenadores, y las tablas de encuentros describen la aparición de Pokémon. Las capas son la presentación. El terreno y la elevación se usan para resolver la navegación. [Contrato de contenido](../../src/Emerald.Content/NativeContent.cs)

[ForgeWorkspace](../../src/Emerald.Forge.Core/ForgeWorkspace.cs) es la entrada compartida por la [CLI](../../tools/Emerald.Forge.Cli/Program.cs) y [Studio](../../src/Emerald.Forge.Studio/StudioMain.cs). Para entender un pincel, sigue `Paint` desde cualquiera de las dos entradas. Para un NPC, sigue `PutActor`. Al pulsar guardar, Studio conserva el proyecto editable. Al construir un paquete, [ForgeWorkspace.Compile](../../src/Emerald.Forge.Core/ForgeAuthoringCompiler.cs) materializa las operaciones de autoría. `NativeContentValidation` verifica las referencias y `NativePackage.Build` escribe el manifiesto y sus recursos.

El host abre paquetes con `ForgeLaunch` para pruebas aisladas. Para paquetes instalados en campaña, `NativeCampaignWorld.Mount` valida las identidades y los enlaces. `NativeWorldAdapter.Adapt` convierte mapas y eventos en los objetos que ya usan las sesiones. En campaña, las variables y banderas propias del paquete reciben un prefijo estable. [Carga en campaña](../native-campaign-deployment.md)

## Probar una reacción en Creekside

Abre **Creekside-Reacciones** y elige **Events → Edit events… → ranger-trial**. Selecciona **Actor expression**. Cambia el actor entre `trail-keeper` y `PLAYER`, ajusta **Wait for completion** y reordena la acción. Guarda con **Apply event → Save**. Reabre, valida y usa **Build & Play**. En una partida nueva, desde (8,7) da un paso hacia arriba. Para comprobar una partida guardada, omite cualquier posición forzada de inicio.

Esta escena corta se puede usar en una copia del evento. En el ejemplo instalado, el encuentro con Vale continúa después de la última frase.

```json
{
  "id": "ranger-trial",
  "actions": [
    {"action":"facePlayer","actor":"trail-keeper"},
    {"action":"emote","actor":"trail-keeper","expression":"exclamation","waitForCompletion":true},
    {"action":"say","text":"Stay close!"},
    {"action":"closeDialogue"},
    {"action":"parallelMovement","movements":[
      {"actor":"trail-keeper","path":[{"direction":"right","tiles":1},{"direction":"up","tiles":1}]},
      {"actor":"PLAYER","startDelayTicks":4,"path":[{"direction":"up","tiles":1}]}
    ]},
    {"action":"wait","ticks":12},
    {"action":"emote","actor":"PLAYER","expression":"exclamation"},
    {"action":"say","text":"We made it!"}
  ]
}
```

En **Oldale-Rival**, selecciona el evento del rival y la ruta de salida. **Connected map** permite elegir un vecino registrado. Para conexiones externas del mapa adaptado escribe `MAP_ROUTE101`. La vista previa local no certifica las casillas del mapa vecino. Compruébalas en el juego. Para girar sin caminar, establece la orientación final, limpia la conexión y elimina el último segmento. El disparador automático requiere el estado de campaña posterior al encuentro de Ruta 103. Abrir el proyecto no modifica ese progreso.

## Control del mundo

Edita la puerta, los actores y el fundido antes de **Transfer to map**. Continúa la escena en **Arrival**. En mapas adaptados, los selectores de actor incluyen los IDs heredados registrados en el mapa de la acción. En CLI, `project inspect` muestra `inheritedActors` con su script y motivo. Puedes dirigir esos actores en eventos y usar **Preview start** para estimar una posición que depende de la escena. Su definición e interacción siguen perteneciendo al mapa de origen. El [ejemplo de Oldale](world-control.md) reproduce el flujo desde CLI y Studio.

## Editar decisiones

Usa **Choice** en el editor de eventos para definir la pregunta, sus opciones y la respuesta al cancelar. Entra en una opción para editar su rama. Consulta el [recorrido interactivo](interactive.md) para probar la entrega y la selección del inicial.

## Editar requisitos, entregas y entradas

En **Events → Edit events…** añade **If condition**. Los grupos **All**, **Any** y **Not** combinan requisitos. Usa **Remove item** para consumir un objeto y **Not enough items** para la respuesta si falta cantidad. Esa rama termina el evento antes de continuar con una recompensa. El ejemplo de Creekside protege el encuentro con Vale mediante una insignia, una Great Ball y la entrega registrada. La ruta sigue abierta para la exploración.

En un mapa adaptado, **Events → Map entry…** permite editar la visita, las posiciones de actores, las variables condicionadas por banderas y el gráfico según el protagonista. La partida restaurada conserva sus posiciones. Los callbacks vinculados siguen formando parte de la integración. Consulta los comandos equivalentes y la [matriz de autoría](cli-conditions.md).

## Elegir la tarea

**Maps** reúne terreno, conexiones y música. **Actors** permite localizar y editar personajes. **Events** muestra guiones y disparadores. **Battles** agrupa entrenadores y encuentros. **Services** aparece en mapas con servicios o escenas vinculadas. Los espacios comparten el documento y su historial. Guarda, valida y construye desde la barra superior.

En Creekside abre **Events**, elige el evento `ranger-trial` y selecciona el movimiento de `ranger-vale`. Cambia dirección y distancia, añade o quita tramos y usa las flechas para reordenarlos. El amarillo indica el tramo seleccionado y el rojo señala posibles obstáculos. La vista estima la salida desde la posición inicial y los movimientos previos de la rama. No calcula desvíos ni permite dibujar con el ratón. Aplica los cambios y prueba **Build & Play** para comprobar actores móviles y colisiones reales.

## Coordinar una escena

Abre **Events** en **OldaleTown** y selecciona `OldaleTown_EventScript_MartEmployee`. En la condición **Player faces · Up**, entra en **Then** y abre **Coordinated movement**. **Edit route** cambia el participante. **Pace**, **Delay** y **End facing** modifican su movimiento. Para probar un retraso de ocho pulsos en la salida, aplica el mismo valor al empleado y a PLAYER. El grupo espera al último participante.

**Preview start** solo cambia la estimación del editor. En esta rama el empleado empieza en (13, 14) y el jugador en (13, 15). La posición del empleado depende del progreso al entrar al pueblo. Edita también el saludo. Pulsa **Apply event → Save → Validate → Build & Play** y háblale desde abajo antes de recoger el regalo. Una partida que ya obtuvo la poción conserva ese progreso.

Para crear un grupo en Creekside selecciona dos movimientos consecutivos mediante **Group next move** en el primero. También puedes añadir **Coordinated movement** y elegir participantes distintos. **Split** los convierte en movimientos secuenciales. Inserta **Wait** para dejar una pausa después del grupo. Consulta [el ejemplo y las reglas](data-driven.md#coordinación-y-progreso).

## Cambiar un diálogo y jugarlo

En **Open project…**, abre el `project.json` editable. Con **Inspect**, selecciona una casilla ocupada y abre **NPC at selected cell…**. Si ese NPC tiene un diálogo sencillo y exclusivo, modifica su texto ahí mismo. Para un evento compartido o con varias acciones, abre **Events…**, selecciona la acción **Dialogue** y pulsa **Apply event** después de editarla. Un renglón vacío separa páginas. En textos enlazados con la campaña, conserva `\l` donde quieras desplazar una línea. Los programas de campaña con servicios propios se identifican como enlaces de solo lectura.

Pulsa **Save**, **Validate** y **Build & Play**. Studio construye el paquete del proyecto guardado, abre el mapa seleccionado en el juego ya compilado y usa la partida de prueba del ID del proyecto. Si la distribución del juego está fuera de su ubicación habitual, selecciónala en el diálogo. **Build package…** permite elegir una carpeta de salida sin iniciar el juego.

Este ejemplo de la CLI crea una copia de Creekside y cambia la frase anterior a la llegada del guardabosques. Ejecútalo desde la raíz con una carpeta de proyecto nueva y los recursos locales de Hoenn.

```powershell
$forge = 'build/forge-studio/windows-x64/cli/forge.exe'
$project = '.artifacts/forge/creek-dialogue/project.json'
& $forge demo ranger-trial --legacy . --output (Split-Path $project)
& $forge map set-dialogue MAP_FORGE_CREEK ranger-trial 2 'By the creek, wait here for Ranger Vale.' --project $project
& $forge world validate --project $project
& $forge map playtest MAP_FORGE_CREEK --project $project
```

Avanza hacia el norte desde el punto inicial. El diálogo aparece antes del combate. Para repetirlo usa un guardado de prueba en el que el evento siga pendiente.

La ruta de la acción empieza en cero y coincide con el diagnóstico. `2` es la tercera acción del evento y `9/ifFull/0` es la primera acción de la rama de bolsa llena del décimo paso. También existen `then` y `otherwise`. Puedes ensayar con `--dry-run` y usar `--expected-hash` con la huella de `map inspect` para evitar sobrescribir otra revisión.

Para depurar, pon un punto de interrupción en [ForgeWorkspace.ReplaceDialogue](../../src/Emerald.Forge.Core/ForgeEventActions.cs) y observa `actions[index]`. La edición copia los antecesores de la acción para conservar las otras ramas y permitir **Undo**. [ForgeWorkspace.PreparePlaytest](../../src/Emerald.Forge.Core/ForgePlaytest.cs) comprueba la revisión guardada y prepara el mapa, las coordenadas y el manifiesto. `ForgePlaytest.Launch` entrega esos datos al ejecutable.

## Recorrido para probar una edición de mapa

Abre una copia editable de Ruta 104 con sus atlas locales. Cambia una casilla o la orientación de un actor, guarda, cierra y abre de nuevo. Construye el paquete y pruébalo en el juego con su ranura aislada. Para una edición de conectividad, realiza el cruce en los dos sentidos y después recarga la partida.

```powershell
$forge = 'build/forge-studio/windows-x64/cli/forge.exe'
$project = 'content/authored/maps/Route104Campaign/project.json'
& $forge world validate --project $project
& $forge content build --project $project --output '.artifacts/forge/ruta104'
& $forge map playtest MAP_ROUTE104 --project $project
```

Pon un breakpoint en `ForgeWorkspace.Validate` para seguir un diagnóstico, en `Build` para inspeccionar el proyecto compilado y en `NativeWorldAdapter.Adapt` para ver qué recibe el juego. [Preparar los recursos de Ruta 104](../../content/authored/maps/Route104Campaign/README.md) · [Flujo de CLI y Studio](../../BUILD-AND-RUN.md#emerald-forge-studio-y-cli)
