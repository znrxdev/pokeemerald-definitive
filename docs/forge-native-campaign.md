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

La declaración de un entrenador no añade detección visual automática, revanchas, retratos por clase ni dobles. Las pruebas del próximo paquete deben comprobar sus combinaciones concretas de movimientos, habilidades y objetos.

## Encuentros de tierra

Un mapa puede declarar una tabla `encounters` con `method: "land"` y al menos una casilla transitable `grass`. `rate` usa la escala del motor de 1 a 180. Cada tabla admite hasta 32 entradas ordenadas. Los pesos enteros positivos deben sumar 100 y los rangos de nivel son inclusivos. Conserva entradas repetidas al trasladar un perfil existente. La inmunidad después de un encuentro, los modificadores de guía revisados y Repel se resuelven en el mismo servicio que usa la campaña. `campaignRegion` puede indicar un `MAPSEC_…` del catálogo para la ficha de captura.

```json
{
  "encounters": [
    {
      "method": "land",
      "rate": 20,
      "slots": [
        { "species": 261, "minLevel": 4, "maxLevel": 5, "weight": 70 },
        { "species": 263, "minLevel": 4, "maxLevel": 5, "weight": 30 }
      ]
    }
  ]
}
```

La validación comprueba los movimientos iniciales y el perfil de EXP y EV de cada especie. Los perfiles de objetos salvajes ya revisados siguen disponibles. Los métodos nativos de agua y pesca quedan pendientes.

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
