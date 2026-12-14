# El rival de la Ruta 103

En [NorthRoutes](../../content/authored/maps/NorthRoutes/project.json) abre `MAP_ROUTE103` y edita `Route103_EventScript_Rival` en **Events**. El encuentro necesita la partida posterior al rescate y a la entrega del inicial. Para probarlo en campaña, empieza una partida de prueba, obtén el inicial, entrena y cura al equipo antes de hablar con el rival al norte de Oldale.

## Selección del combate

`$playerGender` elige los diálogos y la música del rival. `VAR_STARTER_MON` se declara en `story.variables` para consultar el valor de la campaña. Cada rama llama a `campaignBattle` con el entrenador y el ID de su frase de derrota. La última alternativa termina el evento si el valor del inicial es desconocido.

| Valor | Inicial del jugador | Rival |
| --- | --- | --- |
| 0 | Treecko | Torchic |
| 1 | Torchic | Mudkip |
| 2 | Mudkip | Treecko |

Por ejemplo, la rama de May contra un jugador con Treecko contiene esta acción.

```json
{"action":"campaignBattle","trainer":"TRAINER_MAY_ROUTE_103_TREECKO","defeat":"Route103_Text_MayDefeated"}
```

El catálogo de entrenadores determina el equipo y las reglas originales. El nombre final del entrenador identifica al inicial del jugador. El motor utiliza la entrada sin introducción de combate porque el diálogo previo ya forma parte del evento. La derrota entrega el control a la recuperación habitual y evita ejecutar la salida de victoria. Para depurar, sigue `NativeWorldAdapter.Lower`, `TrainerCampaignSession098.Update` y `NativeMovementScheduler.AdvanceProgram`.

## Retirada y progreso

La orientación al iniciar la conversación decide el recorrido. `jumpLedge` solicita el sonido del salto y emplea el movimiento de dos casillas del reloj de campo. Exige una cornisa en la dirección elegida y un aterrizaje válido. Para un NPC, `turnPlayerAfterTicks` permite que el jugador mire en la dirección del salto tras una demora. La música de encuentro se mantiene durante el combate con `sceneMusic.persist`. La misma opción sin pista borra la música guardada y recupera la del mapa.

Al terminar se oculta el rival, se registra `FLAG_DEFEATED_RIVAL_ROUTE103`, se actualiza `VAR_BIRCH_LAB_STATE` a 4 y se habilita el encuentro de Oldale con `VAR_OLDALE_RIVAL_STATE` en 1. [Las pruebas](../../tests/Emerald.Application.Tests/Route103Campaign001Tests.cs) recorren la apertura, el combate real y la recarga. Incluyen una partida del adaptador histórico restaurada antes del combate, una derrota y un nuevo intento.

## Compatibilidad

El encuentro integrado ya no ejecuta el programa de control histórico ni pasa por `BindScene`. Después de comprobar las referencias, `HistoricalCampaign.Load` retira los programas sustituidos del catálogo y de los lotes conservados en memoria. El archivo `route103-events-001.json` sigue aportando textos y `Route103_OnLoad`. Los proyectos anteriores y el importador todavía pueden requerir su programa original.

La mochila de la Ruta 101 conserva su escena vinculada. El rescate aún necesita la elección interactiva del inicial, la constitución del equipo, el combate de rescate y el traspaso al laboratorio. Las condiciones y los combates de entrenador de este ejemplo no sustituyen esos servicios.
