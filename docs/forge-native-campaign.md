# Campaña nativa en Emerald Forge

Los campos de este incremento son opcionales en `schemaVersion: 1`. Los proyectos existentes se pueden abrir sin migración. Usa la misma revisión de Emerald.Content en Forge CLI, Studio y el juego para compilar y ejecutar proyectos que usen los campos nuevos. Conserva el ID del paquete, los mapas, los actores, los entrenadores, las banderas y las variables cuando haya guardados que los utilicen.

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

`move` ejecuta entre 1 y 64 pasos de una casilla, en orden, con `up`, `down`, `left` o `right`. Acepta `PLAYER` o un actor visible del mismo mapa y espera el último paso antes de pasar a la acción siguiente. Respeta terreno, altura y ocupación. Los pasos de la escena siguen dentro del mapa y el evento conserva el control de las transiciones. Un paso bloqueado aborta la escena, restaura las posiciones de movimiento registradas y devuelve el control después de soltar la dirección. Los efectos persistentes que ya se ejecutaron conservan su estado.

```json
[
  { "action": "setActorVisible", "actor": "ranger", "visible": true },
  { "action": "move", "actor": "ranger", "steps": ["left", "down"] },
  { "action": "move", "actor": "PLAYER", "steps": ["up"] },
  { "action": "face", "actor": "ranger", "direction": "left" },
  { "action": "say", "text": "Let's test your team." }
]
```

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

Los actores nativos usan la dirección declarada y el radio sigue su orientación si un evento la cambia. El contrato admite encuentros individuales. Quedan por añadir la autoría de patrones de giro ambiental, las revanchas, los retratos por clase y los combates dobles nativos. Comprueba en el juego las combinaciones de movimientos, habilidades y objetos de cada equipo.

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

El contrato de terreno y sus casos de prueba están disponibles para el importador de Forge. Los puentes con tránsito por debajo, las corrientes y las barreras de Cut necesitan sus propias reglas de interacción y presentación.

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
