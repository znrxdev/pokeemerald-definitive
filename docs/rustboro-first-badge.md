# Rustboro y la primera medalla

`MAP_RUSTBORO_CITY_GYM` resuelve a **RustboroQuarryGym**, el gimnasio propio de 15 × 17 con GUIDE, Timo e Iria. Su combate final concede `FLAG_BADGE01_GET` y `FLAG_DEFEATED_RUSTBORO_GYM`. Sus puertas enlazan con la ciudad. El historial local también contiene una composición histórica distinta con cinco actores y dos extremos de puerta. Una celda de una composición no identifica la posición equivalente en la otra.

| Estrategia | Consecuencia para la campaña |
| --- | --- |
| Conservar el ID de Quarry Gym y asignar un ID estable distinto a un nuevo gimnasio nativo | Los guardados conservan la sala y su casilla. El gimnasio nuevo puede ensayarse en su propio paquete. Hace falta acordar su entrada y el papel del gimnasio actual. |
| Reasignar el ID al otro gimnasio y migrar Quarry Gym a un ID nuevo | Hace falta una migración inequívoca de todos los guardados anteriores que reconocen `MAP_RUSTBORO_CITY_GYM`. La migración debe preservar coordenadas, estado de entrenadores y salida desde ambos lados. |

La preparación sigue la primera estrategia para los contratos y las pruebas independientes. Las identidades, puertas y composición de la campaña requieren la decisión del propietario. Los guardados que ya tienen la medalla conservan el hito global. El estado de cada entrenador nativo se guarda por paquete y entrenador.

## Progresión nativa

El motor admite `awardBadge` después de un combate nativo. El acto verifica la victoria registrada del entrenador indicado y concede la bandera canónica de la medalla. El paquete puede usar `giveItem` para la MT de Rock Tomb (`620`) con un indicador de entrega propio y un diálogo de Bolsa llena, de modo que la medalla y el reintento de la MT sigan su propio flujo. El formato permite trabajar en el evento dentro de un paquete aislado. [Contrato de campaña nativa](forge-native-campaign.md#entrenadores)

El taller `MAP_RUSTBORO_CITY_CUTTERS_HOUSE` conserva el diálogo de STONEWORKER. Para hacerlo jugable como acceso a Cut faltan la entrega, la validación de medalla y movimiento, y la transición de cada árbol con persistencia. La escuela (`MAP_RUSTBORO_CITY_POKEMON_SCHOOL`), el vestíbulo Devon (`MAP_RUSTBORO_CITY_DEVON_CORP_1F`) y Supply Co-op (`MAP_RUSTBORO_CITY_MART`) ya tienen sus propias composiciones y retornos. El trabajo de sus diálogos y servicios puede hacerse conservando esos IDs y entradas.
