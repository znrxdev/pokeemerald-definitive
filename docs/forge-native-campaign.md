# Campaña nativa en Emerald Forge

Los campos de este incremento son opcionales en `schemaVersion: 1`. Los proyectos existentes se pueden abrir sin migración. Usa la misma revisión de Emerald.Content en Forge CLI, Studio y el juego para compilar y ejecutar proyectos que usen los campos nuevos. Conserva por defecto los IDs de paquete, mapas, actores, entrenadores, banderas y variables según la [política de identidad de contenido](../AGENTS.md#identificadores-de-contenido).

## Escenas y presencia de actores

`stepTriggers` se evalúa al completar un paso normal. Dos casillas pueden iniciar eventos distintos o compartir un evento. Cada disparador elige el evento con la variable y el valor exacto. El evento conserva la entrada del jugador hasta que se agotan sus acciones.

```json
{
  "id": "west-approach",
  "at": { "x": 3, "y": 4 },
  "event": "trial",
  "variable": "garden-stage",
  "value": 0
}
```

`actors[*].visibleWhen` compara una bandera con `value`. Las banderas comienzan apagadas. Una condición con `value: true` permite preparar un actor que aparece a mitad de la escena. El cambio permanente se expresa con `setFlag` y sobrevive al regreso al mapa y a la recarga.

```json
{
  "id": "ranger",
  "at": { "x": 8, "y": 3 },
  "facing": "left",
  "tile": "keeper",
  "event": "notice",
  "visibleWhen": { "flag": "ranger-on-duty", "value": true }
}
```

`setActorVisible` modifica la presencia del NPC durante el evento. Al terminar se vuelve a evaluar `visibleWhen`. Al mostrar un actor se requiere una casilla de inicio libre. Si ocultas temporalmente a un actor que reaparecerá al cerrar, deja libre su casilla inicial.

`move` ejecuta entre 1 y 64 pasos de una casilla, en orden, con `up`, `down`, `left` o `right`. En autoría nueva usa `path` con una dirección cardinal y una distancia positiva por tramo. El lector admite `steps` para proyectos anteriores. Usa un solo formato por acción. `move` acepta `PLAYER` o un actor visible del mismo mapa y espera el último paso antes de pasar a la acción siguiente. Respeta terreno, altura y ocupación. Los pasos de la escena siguen dentro del mapa y el evento conserva el control de las transiciones. Un paso bloqueado aborta la escena, restaura las posiciones de movimiento registradas y devuelve el control después de soltar la dirección. Los efectos persistentes que ya se ejecutaron conservan su estado.

```json
[
  { "action": "setActorVisible", "actor": "ranger", "visible": true },
  { "action": "move", "actor": "ranger", "path": [{ "direction": "left", "tiles": 1 }, { "direction": "down", "tiles": 1 }] },
  { "action": "move", "actor": "PLAYER", "path": [{ "direction": "up", "tiles": 1 }] },
  { "action": "face", "actor": "ranger", "direction": "left" },
  { "action": "say", "text": "Let's test your team." }
]
```


### Interacción en una casilla sin actor

`interactPoints` enlaza una casilla transitable con un evento nativo del mismo mapa. Se activa al pulsar el botón de interacción mirando hacia la casilla desde una altura compatible. El punto carece de gráficos y ocupación. La acción de caminar sobre la casilla conserva las reglas del terreno. `hideWhenFlag` es opcional y usa el identificador de una bandera del mismo paquete.

```json
{
  "interactPoints": [
    {
      "id": "buried-supply",
      "at": { "x": 4, "y": 3 },
      "event": "collect-supply",
      "hideWhenFlag": "supply-collected"
    }
  ]
}
```

El inspector de casillas de Studio y `map cell MAP X Y` muestran el enlace. Edita el evento en **Events** y las coordenadas en el proyecto o con `map apply`. Define `hideWhenFlag` mediante **Set flag** después de una entrega exitosa. Usa la rama de mochila llena y **End** para conservar el punto si falla la entrega. Las reglas de guardado de las banderas nativas preservan el recibo.

Marca `detectableHiddenItem: true` y declara `hideWhenFlag` para un objeto enterrado que pueda localizar el Buscaobjetos. El motor busca estos puntos visibles en el marco de campo y excluye los ya recogidos. Las señales ordinarias y otros puntos de interacción conservan su semántica. La búsqueda orienta y avisa al jugador; la recogida sigue siendo una interacción independiente. La propiedad se puede editar mediante JSON o `map apply`.


## Movimiento ambiental de actores

`actors[*].movement` define el comportamiento de campo del actor. Un actor sin este campo o con `stationary` mantiene su posición y parte de `facing`. Los patrones de giro mantienen la misma casilla. Los de caminata toman `at` como origen.

```json
{
  "id": "florist",
  "at": { "x": 8, "y": 19 },
  "facing": "left",
  "tile": null,
  "campaignGraphics": "OBJ_EVENT_GFX_WOMAN_5",
  "event": "florist-talk",
  "movement": { "kind": "wanderHorizontal", "rangeX": 1 }
}
```

| `kind` | Comportamiento | Rango |
| --- | --- | --- |
| `stationary`, `lookAround` | Permanece quieto o mira periódicamente en las cuatro direcciones | Cero en ambos ejes |
| `faceDownAndUp`, `faceLeftAndRight`, `faceUpAndLeft`, `faceUpAndRight`, `faceDownAndLeft`, `faceDownAndRight`, `faceDownLeftAndRight`, `faceDownUpAndRight` | Elige periódicamente una de las direcciones indicadas | Cero en ambos ejes |
| `rotateClockwise`, `rotateCounterclockwise` | Gira un cuarto de vuelta a intervalos regulares | Cero en ambos ejes |
| `wanderAround` | Camina dentro de los límites en ambos ejes | Positivo en al menos un eje |
| `wanderHorizontal`, `wanderVertical` | Camina en su fila o columna | Positivo en el eje que recorre |
| `walkSequenceDownRightUpLeft`, `walkSequenceDownLeftUpRight` | Recorre un rectángulo desde el origen y vuelve a él | Positivo en ambos ejes |

`rangeX` y `rangeY` aceptan de 0 a 15 casillas y comienzan en cero. Por ejemplo, `walkSequenceDownRightUpLeft` con rango `(5, 6)` recorre seis casillas hacia abajo y cinco hacia la derecha antes de volver por los otros dos lados. El motor usa sus reglas de colisión, elevación y ocupación por cada paso. Un actor que camina ocupa la casilla de salida hasta que termina su paso. Si una casilla de patrulla está bloqueada, el actor espera y reintenta. El movimiento funciona cerca de la cámara y se suspende mientras el diálogo, la escena, el combate o el cambio de mapa controlan el juego.

La visión de entrenador sigue la dirección actual. La interacción y el acercamiento por visión esperan a que termine el paso si el actor está caminando. Al cargar una partida anterior se conserva la posición del actor y se aplica la configuración del paquete, salvo que un evento haya guardado un tipo de movimiento explícito.

## Entrenadores

Declara `trainers` al nivel del proyecto. Cada entrenador acepta de uno a seis miembros a nivel 1–100. Los identificadores de especie, movimiento, habilidad y objeto son los números de sus catálogos. Puedes omitir `moves` para cargar el conjunto ejecutable del nivel, `ability` para usar la primera habilidad de la especie y `heldItem` para dejar el espacio libre. `battleType` admite `single`. `rewardMoney` se concede al confirmar la victoria y respeta el máximo de la cartera. El equipo del entrenador usa naturaleza neutra, IV y EV a cero y una identidad de combate fija.

```json
{
  "id": "garden-ranger",
  "name": "Vale",
  "className": "Ranger",
  "battleType": "single",
  "party": [{ "species": 261, "level": 3, "moves": [33] }],
  "rewardMoney": 120
}
```

`trainerBattle` suspende el evento y abre el combate individual del juego. `intro` es opcional. `defeat` es el diálogo del rival al perder. El evento continúa después de ganar, confirmar el texto y resolver EXP, aprendizaje y evolución cuando correspondan. Si el jugador pierde, la campaña usa su recuperación ordinaria y cancela las acciones pendientes. La derrota confirmada del rival queda guardada por ID de paquete y entrenador.

Para canjear objetos usa `exchangeItem` con `outgoingItem`, `outgoingQuantity`, `incomingItem` e `incomingQuantity`. El canje comprueba las cantidades y las reglas de la Bolsa. Si falla, restaura el inventario, ejecuta `ifUnavailable` y termina el evento. Si se agota el objeto registrado en SELECT, el registro pasa al objeto recibido cuando es un objeto clave o se limpia en otro caso. En Studio se edita con **Exchange items** y su rama **If unavailable**.

`payMoney` cobra `amount` de la cartera cuando hay fondos suficientes. Si el saldo no alcanza, conserva el importe completo, ejecuta `ifInsufficient` y termina el evento. La rama puede rechazar la entrada o conceder una excepción de campaña. En Studio usa **Charge money** y en CLI consulta `catalog contracts`.

`awardBadge` concede la medalla canónica indicada por un número del 1 al 8 si el guardado registra la victoria contra el entrenador de ese paquete. Puede ir después de `trainerBattle` o en un diálogo posterior. El evento puede usar `giveItem` y su rama de Bolsa llena para manejar la MT como recompensa separada.

```json
{ "action": "awardBadge", "trainer": "gym-leader", "badge": 1 }
```

Si el rival ya está vencido, `trainerBattle` avanza a la acción siguiente. Usa `ifTrainerDefeated` con `then` y `otherwise` para distinguir una repetición deliberada. Usa además un estado de historia en el disparador o una condición alrededor de la escena para evitar que se repita un regalo.

```json
[
  {
    "action": "trainerBattle",
    "trainer": "garden-ranger",
    "intro": "Let's test your team.",
    "defeat": "Well done, trainer."
  },
  {
    "action": "giveItem",
    "item": 2,
    "quantity": 1,
    "ifFull": [{ "action": "say", "text": "Your Bag is full." }]
  },
  { "action": "setVariable", "variable": "garden-stage", "value": 1 }
]
```

### Encuentros por visión

En `actors`, añade `trainerSight` al NPC que inicia el combate al ver al jugador. `trainer` debe identificar un entrenador individual del mismo paquete. `range` mide de 1 a 8 casillas en la dirección actual del actor. `defeat` es la frase del rival al perder. `intro` puede omitirse para entrar directamente al combate.

```json
{
  "id": "lookout",
  "at": { "x": 4, "y": 2 },
  "facing": "down",
  "tile": null,
  "campaignGraphics": "OBJ_EVENT_GFX_MAN_2",
  "event": "lookout-revisit",
  "trainerSight": {
    "trainer": "garden-ranger",
    "range": 3,
    "intro": "The trail is a good place to practice.",
    "defeat": "That was a good battle."
  }
}
```

Con un Pokémon activo apto para combatir, entra en una línea despejada de terreno transitable desde el entrenador. El acercamiento comprueba la elevación, la dirección y la ocupación de las casillas. El NPC emite el aviso, camina hasta quedar a una casilla y el juego toma el control durante el encuentro. También puedes hablarle de lado. Tras la victoria, vuelve a hablarle para ejecutar el evento `lookout-revisit`, que debe estar definido en el mismo mapa. La derrota guardada impide repetir el acercamiento o el pago.

El radio sigue la orientación que determinan el movimiento ambiental o el evento activo. El contrato admite encuentros individuales. Quedan por añadir las revanchas, los retratos por clase y los combates dobles nativos. Comprueba en el juego las combinaciones de movimientos, habilidades y objetos de cada equipo.

## Encuentros de tierra y agua

Un mapa puede declarar una tabla `land` y una tabla `water` en `encounters`. La tabla terrestre se consulta al caminar por hierba transitable. La acuática se consulta al completar pasos de Surf sobre agua ordinaria. `rate` usa la escala del motor de 1 a 180. Cada tabla admite hasta 32 entradas ordenadas. Los pesos enteros positivos deben sumar 100 y los rangos de nivel son inclusivos. Conserva entradas repetidas al trasladar un perfil existente. La inmunidad después de un encuentro, los modificadores de guía revisados y Repel se resuelven en el mismo servicio que usa la campaña. `campaignRegion` puede indicar un `MAPSEC_…` del catálogo para la ficha de captura.

Para preparar un mapa de agua, indica `campaignMapType` con `route`, `town` o `city`, y deja un acceso entre una orilla transitable a elevación 3 y una casilla de agua a una elevación compatible con Surf, como 1. `water` usa fondo de estanque en el combate. `deepWater` y `oceanWater` usan fondo de mar abierto. El jugador sigue necesitando la medalla de campo y un Pokémon que conozca Surf. El siguiente ejemplo muestra los campos de mapa para ambas tablas.

```json
{
  "campaignMapType": "route",
  "encounters": [
    {
      "method": "land",
      "rate": 20,
      "slots": [
        { "species": 261, "minLevel": 4, "maxLevel": 5, "weight": 70 },
        { "species": 263, "minLevel": 4, "maxLevel": 5, "weight": 30 }
      ]
    },
    {
      "method": "water",
      "rate": 10,
      "slots": [
        { "species": 72, "minLevel": 5, "maxLevel": 7, "weight": 100 }
      ]
    }
  ]
}
```

La validación comprueba los movimientos iniciales y el perfil de EXP y EV de cada especie. Los perfiles de objetos salvajes ya revisados siguen disponibles. La pesca requiere integrar el uso de cañas como objetos de campo, la espera y la entrada al picar, y las tablas por tipo de caña.

## Navegación por cornisas

Los valores de terreno `ledgeRight`, `ledgeLeft`, `ledgeUp` y `ledgeDown` indican por dónde se puede saltar una cornisa. Desde la casilla anterior, caminar en esa dirección realiza el salto habitual de dos casillas. La validación requiere una entrada y una caída dentro del mapa sobre suelo transitable a una altura compatible. El motor comprueba la ocupación al aterrizar. El salto consume un paso de campo y usa el tránsito del seguidor.

```json
{
  "width": 3,
  "height": 3,
  "terrain": [
    "blocked", "walk", "blocked",
    "blocked", "ledgeDown", "blocked",
    "blocked", "walk", "blocked"
  ]
}
```

## Tableros de puente

Usa `bridgeDeck` en las casillas transitables del tablero y conserva su elevación `3` en `elevations`. El motor aplica la comprobación normal de altura y ocupación entre cada casilla y sus accesos. El importador convierte las casillas históricas `0x2B` con colisión `0` y elevación `3` y mantiene sus capas gráficas. Las corrientes, el tránsito bajo el puente y las barreras de Cut requieren reglas propias.

## Recorrido reproducible

**Creekside Ranger Trial** usa la composición de Creekside Survey y los sprites direccionales del juego. El lanzador local de Windows lleva a la prueba junto al estanque. Camina hacia arriba para empezar, confirma el combate y sigue el camino hasta Orchard Lookout. El taller y los cruces de Creekside se conservan en el paquete. Para generar la variante editable y su paquete local, ejecuta lo siguiente desde el checkout con sus recursos integrados.

```powershell
$forge = 'build/forge-studio/windows-x64/cli/forge.exe'
$trial = '.artifacts/creekside-ranger'
& $forge demo ranger-trial --legacy . --output $trial
$project = Join-Path $trial 'project.json'
& $forge world validate --project $project
& $forge content build --project $project --output '.artifacts/creekside-ranger-package'
& $forge map playtest MAP_FORGE_CREEK --project $project
```

La [entrada mínima de regresión](../tests/fixtures/forge/survey-garden/native-campaign.json) comparte las mismas acciones y sirve para probar la lógica con arte original simple. El recorrido automatizado acepta `sequence-left`, `sequence-right` y `sequence-reload` en cualquiera de los dos paquetes mediante el [escritorio privado](../BUILD-AND-RUN.md#pruebas-gráficas-automatizadas). Prueba ambos lados con guardados nuevos. La recarga usa el identificador de sesión de la primera prueba.


### Curación en un mostrador

`healParty` restaura al equipo. Si incluye `nurse`, el ID tiene que corresponder a un actor enfermera del mismo mapa. El motor ancla el monitor y las Poké Balls al mostrador y espera la secuencia y la fanfarria antes de restaurar al equipo. Mantén la confirmación y su rama de cancelación fuera de la acción para controlar cuándo empieza el servicio. Studio ofrece la enfermera en **Healing animation**. CLI conserva `nurse` al editar y empaquetar el evento.


### Edición de la frase de moda

`editTrend` abre Easy Chat para dos palabras usando la tendencia guardada. El campo `resultVariable` recibe 0 al cancelar, 1 al adoptar la propuesta como tendencia principal o 2 cuando no alcanza el primer puesto. Una propuesta nueva usa la clasificación y RNG del estado diario. `{DEWFORD_TREND}` en un diálogo nativo muestra la tendencia principal. El editor de eventos de Studio permite seleccionar la acción y escribir la variable de resultado. CLI la conserva al guardar y generar el paquete.

## Variantes de terreno y enlaces de campaña

`cellVariants` define una alternativa de colisión y arte para una casilla ordinaria del mapa. Cada entrada incluye `at`, `flag`, `whenSet`, `terrain` (`walk` o `blocked`) y `tiles` (un ID o `null` por capa visual, en su orden). La bandera se evalúa durante la navegación y la presentación, y se conserva en el guardado. Studio ofrece **Variants** en Maps. CLI permite `map cell-variants MAP`, `map cell-variants MAP VARIANTS.json` y `map cell-variants MAP clear`. Los eventos utilizan `setFlag` para modificar la variante. En una casilla con varias alternativas, se aplica la primera cuya bandera coincide, tanto en la colisión como en el arte. Se rechazan condiciones idénticas, entradas y puntos de interacción. Una casilla con actor o disparador admite cambios de arte cuando todos sus estados siguen siendo transitables. Un punto de interacción puede ocupar una casilla bloqueada, como una estatua, y se activa desde la casilla contigua sin alterar su colisión.

Los terrenos específicos de Acro Bike son `bumpySlope`, `verticalBikeRail`, `horizontalBikeRail`, `isolatedVerticalBikeRail` e `isolatedHorizontalBikeRail`. Se configuran con los mismos editores de terreno y respetan la colisión, elevación y el permiso `allowCycling`. En la versión actual las pendientes verticales y las barandillas aisladas requieren mantener el salto de Acro. Las barandillas restringen el desplazamiento a su eje.

En el manifiesto de campaña, `connections[].separateView: true` conserva el cruce recíproco validado pero excluye ese enlace de la composición espacial continua. Se reserva para uniones entre disposiciones incompatibles ya integradas; el cambio de encuadre conserva el control de transición. Las conexiones ordinarias siguen rechazando intersecciones y posiciones contradictorias.

`ifVariable` admite `$starterChoice` como lectura de la selección inicial de campaña: 0, 1 o 2. Se conserva directamente el valor histórico `VAR_STARTER_MON`, sin crear otra variable de progreso.
