# Condiciones y autoría compartida

Studio y la CLI abren el mismo proyecto. Los dos usan `ForgeWorkspace`, `NativeContentJson` y el validador de Emerald.Content. En la CLI, `--json` devuelve `ok` y `result` con código 0 o `ok: false` y `diagnostics` con código 2. Cada diagnóstico identifica código, ubicación y mensaje. Con PowerShell 7, desde la raíz del checkout, usa una carpeta nueva.

```powershell
dotnet build tools/Emerald.Forge.Cli
$forge = (Resolve-Path tools/Emerald.Forge.Cli/bin/Debug/net8.0/forge.exe).Path
& $forge catalog contracts --json
& $forge catalog items Potion --json
& $forge catalog trainers ROUTE_103 --json
python -B tools/forge_conditions_demo.py --forge $forge --output .artifacts/delivery --draft
$p = (Resolve-Path .artifacts/delivery/project.json).Path
$m = 'MAP_FORGE_CREEK'
& $forge project inspect --project $p --json
& $forge project trainer ranger-vale --project $p --json
& $forge map event $m guide --project $p --json
& $forge map event $m ranger-trial --project $p --json
```

`catalog contracts` consulta los discriminadores y campos serializables del contrato real. `catalog trainers` enumera los símbolos de campaña. Los entrenadores propios se consultan con `project inspect` y se crean o sustituyen por ID con `project put-trainer TRAINER.json`. Usa `map inspect MAP` para leer el detalle de los actores. Los comandos `map put-actor` y `map put-event` reciben definiciones completas. Conserva las propiedades ajenas a la edición. Usa una revisión reciente y una huella de escritura para detectar conflictos.

## De la CLI a Studio y de vuelta

La opción `--draft` deja dos requisitos en 2 para practicar. Sin ella se crea directamente el resultado jugable. El generador parte de `demo ranger-trial`, asigna una identidad propia a la copia nueva e instala [la entrega](../../content/authored/events/creekside-delivery.json) y [la restricción](../../content/authored/events/creekside-access.json) sobre [la prueba de Vale](../../content/authored/events/creekside-first-aid.json) mediante la CLI.

1. Abre el proyecto en Studio. En **Events → Edit events… → guide**, abre la rama **Otherwise** de la primera condición. Cambia el mínimo de Potion a 1. En la rama **Then**, abre la opción **yes** de la pregunta y cambia el diálogo de entrega a «A POTION! Thank you!». Comprueba **Undo** y **Redo**.
2. En **ranger-trial** cambia el mínimo de medallas a 1 dentro de **Not → All**. Conserva los requisitos de Great Ball y entrega. Aplica los eventos, guarda, reabre y valida.
3. Inspecciona el documento desde la CLI. Para editar otra rama sin sustituir el evento usa su ruta de índices desde cero. Esta prueba previa no escribe cambios.

```powershell
& $forge map event $m guide --project $p --json
$rev = (& $forge project inspect --project $p --json | ConvertFrom-Json).result.fingerprint
& $forge map set-dialogue $m guide '0/otherwise/0/then/0/option:yes/2/ifInsufficient/0' 'Please bring a POTION.' --project $p --dry-run --expected-hash $rev
& $forge world validate --project $p
& $forge content build --project $p --output .artifacts/delivery-package
```

Para una prueba manual usa `map playtest MAP_FORGE_CREEK --project $p --game $game` con la ruta del ejecutable en `$game`. Para automatización usa [el escritorio privado](../../BUILD-AND-RUN.md) y el paquete compilado. Al recargar omite la posición forzada.

En Creekside entra al taller por (6,3) y habla con el encargado para conseguir una Potion. Habla con la guía en (5,6) y responde **Yes** para entregar una Potion y obtener una Great Ball. **No** y cancelar conservan el objeto y la bandera de progreso. Si falta sitio se registra `reward-pending` y puedes volver a reclamar la recompensa sin entregar otra Potion. Una entrega completada no se repite. El acceso a la prueba de Vale en (7,6) y (8,6) exige la entrega, una medalla y una Great Ball. La comprobación no consume la bola. El rechazo hace retroceder al jugador antes de activar la prueba.

## Definir una pregunta en un evento

Envía el documento de evento completo con `map put-event MAP EVENT.json`. Cada opción tiene un ID, texto de menú y acciones de evento. `cancelOption` referencia el ID de una opción. Si se omite, la pregunta requiere una selección. Para editar un diálogo existente usa un segmento `option:<id>` en la ruta de `map set-dialogue`. La rama se identifica por ID incluso tras cambiar el orden de las opciones. `catalog contracts --json` muestra los campos y límites actuales.

```json
{
  "id": "trail-directions",
  "actions": [
    {
      "action": "choice",
      "prompt": "Which trail?",
      "cancelOption": "stay",
      "options": [
        {"id": "pond", "text": "Pond", "actions": [{"action": "say", "text": "Follow the water."}]},
        {"id": "forest", "text": "Forest", "actions": [{"action": "say", "text": "Follow the trees."}]},
        {"id": "stay", "text": "Stay here", "actions": []}
      ]
    }
  ]
}
```

## Editar la entrada de Oldale

En una copia de Oldale con sus atlas, define `$p` con la ruta del proyecto y ejecuta lo siguiente. Cambia la marca de visita solo en una copia de prueba. En Studio vuelve a seleccionar `FLAG_VISITED_OLDALE_TOWN` antes de usar el contenido de campaña.

```powershell
$entry = (& $forge map entry MAP_OLDALE_TOWN --project $p --json | ConvertFrom-Json).result
$entry.onTransition.visitedFlag = 'FLAG_VISITED_OLDALE_TOWN_DEMO'
$entry.onTransition | ConvertTo-Json -Depth 20 | Set-Content .artifacts/entry.json -Encoding utf8NoBOM
& $forge map entry MAP_OLDALE_TOWN .artifacts/entry.json --project $p --expected-hash $entry.fingerprint
& $forge world validate --project $p
```

`map entry MAP clear` retira la configuración nativa de esa copia. Para reconstruir la campaña integrada usa `campaign build --project content/authored/hoenn.json --legacy . --output src/Emerald.Godot/NativeCampaign`. El montaje, las partidas antiguas y las pruebas del juego siguen siendo necesarios para comprobar las referencias históricas.

## Cobertura de autoría

Todas las filas admiten JSON directo. La columna **Studio** indica los controles de autoría disponibles y la columna **CLI** muestra los comandos de inspección o escritura. `map put-event` acepta el evento en JSON. El alcance de la edición visual figura en su propia columna. La validación compartida controla el documento antes de escribir. El montaje y la ejecución comprueban también los recursos y el estado real.

| Contrato | Motor | Studio | CLI | Validación y límites |
| --- | --- | --- | --- | --- |
| Diálogo, cierre, fin, música, orientación, visibilidad y expresión | Sí | Events | map put-event, map set-dialogue | Actor y texto, solo exclamación |
| Caminata, grupo, giro, espera, salto y conexión | Sí | Events | map put-event | `path` para nuevas caminatas y lectura de `steps` por compatibilidad. Trayecto, tiempos, terreno y ocupación en juego |
| if, all, any, not, inventario, medallas, bandera, variable y entrenador derrotado | Sí | Events | map put-event | 8 niveles, 64 nodos por condición, grupos no vacíos |
| ifFlag, ifVariable, ifTrainerDefeated, setFlag, setVariable | Sí | Events | map put-event | Se conservan los formatos anteriores |
| giveItem, removeItem | Sí | Events | map put-event | Cantidad positiva. La rama de insuficiencia termina el evento |
| healParty | Sí | Events | map put-event | La enfermera opcional activa la presentación del mostrador antes de restaurar el equipo |
| editTrend | Sí | Events | map put-event | Editor de dos palabras. La variable devuelve 0 al cancelar, 1 si la frase lidera y 2 si no lidera. |
| story.activation | Sí | Events → Activation | map put-event | Fase warp o frame, variable declarada y valor. Se rechazan activaciones en conflicto |
| campaignMessage, nicknamePokemon, hasReceivedPokemon | Sí | Events | map put-event | Recibo local o proyecto:recibo. La recuperación de partidas antiguas exige un único miembro propio válido |
| fanfare, waitFanfare | Sí | Events | map put-event, catalog contracts | Pista registrada y espera en el servicio compartido |
| unlockPokedex | Sí | Events | map put-event | Requiere servicios de campaña. Conserva las especies registradas |
| choice | Sí | Events | map put-event, map set-dialogue con option:<id> | De dos a cinco opciones con IDs únicos. Admite yesNo, repeatOption y repeatTextId |
| setActorPosition | Sí | Events | map put-event | NPC del proyecto o heredado registrado en el mapa. Casilla local representada, con salida válida y restitución si queda en terreno bloqueado |
| choosePokemon | Sí | Events | map put-event, map set-dialogue con option:<id> e ifCancelled | De uno a tres candidatos con IDs estables, especie y nivel. La rama determina el efecto |
| wildBattle | Sí | Events | map put-event, map set-dialogue con onWin, onLoss, onEscape, onOpponentFlee y onCapture | Combate individual con equipo utilizable, permisos de huida y captura, resultados después de confirmar la presentación |
| chooseStarter | Sí | Events | map put-event | Compatibilidad con proyectos anteriores. NorthRoutes usa choosePokemon, givePokemon y wildBattle |
| campaignWarp | Sí | Events | map put-event | Última acción de historia. Entrega la llegada al mapa de campaña y sus callbacks |
| trainerBattle, awardBadge, equipo local y detección | Sí | Events, Battles, Actors | project put-trainer, map put-actor, map put-event | Equipo individual. Medalla condicionada a victoria |
| campaignBattle | Sí | Events | map put-event, catalog trainers | Equipo integrado por símbolo, sin redefinirlo |
| onTransition | Sí | Editor de entrada | map entry | Mapas nativos y adaptados, posiciones y símbolos válidos. Un callback por mapa |
| dayCare | Sí | Events → Open Day Care | map put-event | Abre el entrenamiento de la campaña y conserva el control de entrada hasta salir |
| interactPoints.detectableHiddenItem | Sí | Inspección de casilla; edición JSON | map apply | Requiere punto transitable y `hideWhenFlag`; el Buscaobjetos ignora puntos ordinarios y ya recogidos |
| stepTriggers | Sí | Step triggers | map apply con stepTriggers | El arreglo sustituye los disparadores nativos del mapa |
| story, story.step | Sí | Selección de referencias vinculadas, sin edición completa de IDs | map put-event | El montaje verifica la coincidencia con la campaña original |

Al ampliar el contrato compara `catalog contracts` con esta tabla y prueba una edición de ida y vuelta. Para depurar escrituras revisa `ForgeWorkspace.Save`, `ForgeWorkspace.SetDialogue` y `ForgeWorkspace.SetMapEntry`. Para depurar condiciones revisa `NativeWorldAdapter.Lower`, `NativeConditionEvaluator.Matches` y `AuthoredPartyEvents.TryRemoveItem`. Las condiciones leen el estado vivo y los grupos se detienen al decidir el resultado. Un fallo al retirar objetos no deshace acciones previas independientes.

Ejecuta `python -B tools/forge/test_conditions.py` después de compilar la CLI en Debug para verificar el catálogo, las ramas anidadas, el renombrado de actores, la validación y la protección contra cambios simultáneos.

## Giros de campaña

En Studio selecciona **End facing** y configura **Turn in place** y **Repetitions** para cada participante. En la CLI consulta la definición con `map event MAP_ROUTE101 Route101_EventScript_StartBirchRescue --project content/authored/maps/NorthRoutes/project.json --json`. Para editar una copia guarda el objeto `result` y usa `map put-event MAP_ROUTE101 EVENT.json --project RUTA`.

| Campo | Comportamiento |
| --- | --- |
| `finishFacing` | Con `path: []` el actor gira en su sitio. Con segmentos, gira al terminar el trayecto. |
| `finishSpeed` | `fast` dura 8 pulsos y `faster` dura 4. Se aplica solo al giro. |
| `finishCount` | De 1 a 64 repeticiones. Omitir ambos ajustes conserva un giro de 4 pulsos. |
| `campaignMessage.textId` | **Campaign message** usa un texto registrado del mapa sin sustituir su contenido. |
