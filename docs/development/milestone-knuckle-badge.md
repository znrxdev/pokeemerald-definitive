# Hito 02 Ã‚Â· Medalla PuÃƒÂ±o

## Inventario previo a producciÃƒÂ³n

Este corte distingue lo que permite la referencia de lo que se puede jugar en la campaÃƒÂ±a integrada al finalizar el hito 01. Una entrada de catÃƒÂ¡logo no acredita que el evento funcione. SegÃƒÂºn [AGENTS.md](../../AGENTS.md), en desarrollo prima la fidelidad del contenido sobre la compatibilidad con guardados anteriores. Se comprueba la persistencia de una partida nueva del mismo incremento.

Fuentes consultadas en la copia local de referencia `e3ecd96a`, bajo `data/maps/<zona>/`, en particular `map.json` y `scripts.inc`. Se contrastaron con `src/Emerald.Godot/WorldMaps.json`, `WorldExtensions.json`, `content/authored/hoenn.json` y los proyectos de Forge. Los recuentos incluyen objetos de mapa completos, incluso los inaccesibles en esta etapa. No son recuentos de combates obligatorios.

| Zona | Estado inicial | Acceso, trabajo y comprobaciÃƒÂ³n |
| --- | --- | --- |
| Rustboro Gym | DiseÃƒÂ±o corregido en el primer hito. Continuidad incompleta | Conservar el interior de 11 Ãƒâ€” 20. Verificar victoria, Medalla Piedra, MT39, diÃƒÂ¡logo al repetir y salida al estado 1. Distinguir la recompensa ya cobrada del disparador de la calle. |
| Rustboro exterior | Existente e incompleto | Robo al salir, solicitud del empleado, regreso tras recuperar el paquete, acompaÃƒÂ±amiento a Devon, cientÃƒÂ­fico y encuentro opcional con el rival. Validar las dos direcciones de paso y la salida sin repetir escenas. |
| Rustboro, servicios y viviendas | Centro 1F y Flat1 1F/2F integrados, servicios por verificar. Otros interiores visualmente distintos o sin integrar | Tienda, escuela con Garra RÃƒÂ¡pida y Scott, taller con MO01, House1 con intercambio por Seedot, House2 y House3, Flat2 1FÃ¢â‚¬â€œ3F con Honor Ball en 2F. Revisar el acceso a la planta superior del centro y las restricciones de servicios de enlace. Las extensiones bajo los mismos IDs no acreditan la geometrÃƒÂ­a de referencia. |
| Devon | 1F sustituida por RustboroSurveyHall. 2F y 3F sin integrar | Separar vestÃƒÂ­bulo, personal de investigaciÃƒÂ³n y presidencia. Comprobar la escolta y el acceso posterior libre. No anticipar servicios que requieren fÃƒÂ³siles. |
| Ruta 115 | SustituciÃƒÂ³n visual por RustboroQuarryRidge | Revisitar la playa desde Rustboro. Distinguir el tramo a pie de la costa tras Surf y la salida desde Cascada Meteoro. |
| Ruta 116 y casa de los excavadores | RustboroSurveyTrail conduce a SurveyCamp. Ruta de referencia y casa sin integrar | Comprobar la salida este, hierba, encuentros, bayas, objetos visibles y ocultos, entrenadores y entrada oeste del tÃƒÂºnel. Hay cinco ÃƒÂ¡rboles de Corte y diez actores con tipo de entrenador en el mapa completo. Separar el sector de las Gafas de Sol del recorrido directo. Las dos conexiones registradas a Terra Cave son posteriores al hito y no deben estar abiertas. |
| TÃƒÂºnel Fervergal | Referencia disponible, pendiente de integraciÃƒÂ³n | Desde el oeste, resolver el enfrentamiento con Aqua, Peeko, el paquete y el regreso. No atravesar las rocas hacia Verdanturf ni conceder Fuerza en esta fase. Comprobar accesos laterales por conectividad. |
| Bosque Petalia y Ruta 104 | Mapas existentes, revisita con Corte pendiente | Dos ÃƒÂ¡rboles en el bosque y uno en la ruta. Revisar los ramales, objetos, regalos y retorno sin quedar atrapado. Conservar la floristerÃƒÂ­a y verificar casa, muelle y posiciÃƒÂ³n de Briney y Peeko. |
| TravesÃƒÂ­a 104Ã¢â‚¬â€œ105Ã¢â‚¬â€œ106Ã¢â‚¬â€œDewford | Pendiente de producir | Embarque tras Devon, cancelaciÃƒÂ³n, trayecto, desembarco, regreso y segundo viaje. El paso del barco no concede libre navegaciÃƒÂ³n por las islas. |
| Dewford | Referencias exteriores e interiores sin integrar | Muelle, centro, Hall y moda local, House1 y House2, PaÃƒÂ±uelo Seda, CaÃƒÂ±a Vieja, pesca y gimnasio. Comprobar entregas ÃƒÂºnicas y diÃƒÂ¡logo posterior. |
| Ruta 106 | Sin integrar | Recorrer la playa hasta la cueva, pescadores, objetos ocultos y pesca. Distinguir los cuatro actores de entrenador del mapa completo de los encuentros accesibles a pie. |
| Cueva Granito | Sin integrar | 1F con MO05, B1F, B2F y sala de Steven. Mantener oscuridad, escaleras, encuentros y objetos. Reservar los desniveles de bicicleta para cuando corresponda. La carta se puede entregar antes de vencer al lÃƒÂ­der. |
| Dewford Gym | Sin integrar | Seis actores de entrenador ademÃƒÂ¡s del lÃƒÂ­der. Verificar campo de visiÃƒÂ³n, ampliaciÃƒÂ³n al ganar, derrota, salida y reentrada, victoria sobre Brawly, medalla y MT08. |
| Ruta 109 y Slateport | Rama anticipada pendiente | Tras entregar la carta, comprobar destino marÃƒÂ­timo, desembarco en la playa, regreso y entrega separada de los bienes. No condicionar el barco a la segunda medalla ni incluir la producciÃƒÂ³n integral del tercer gimnasio. |

## Condiciones de historia

La referencia usa `VAR_RUSTBORO_CITY_STATE` junto con las banderas e inventario. La siguiente tabla orienta la autorÃƒÂ­a y las pruebas. No se deben escribir estos estados en bloque para simular el avance.

| Estado al terminar | Hecho y condiciones que se deben conservar |
| --- | --- |
| 1 | Victoria en el gimnasio y `FLAG_BADGE01_GET`. La MT39 tiene su propio control de entrega. |
| 2Ã¢â‚¬â€œ3 | Robo con `FLAG_DEVON_GOODS_STOLEN`, estado 2 del tÃƒÂºnel y solicitud del empleado. Distinguir si el jugador ya hablÃƒÂ³ con ÃƒÂ©l. |
| 4 | Aqua derrotado, `ITEM_DEVON_PARTS`, `FLAG_RECOVERED_DEVON_GOODS` y `VAR_BRINEY_HOUSE_STATE` en 1. Recuperar no equivale a entregar. |
| 5Ã¢â‚¬â€œ6 | Super Ball del empleado, entrada a Devon y audiencia. El presidente da `ITEM_LETTER`, activa `FLAG_RECEIVED_POKENAV` y sitÃƒÂºa `VAR_BRINEY_LOCATION` en 1. |
| 7Ã¢â‚¬â€œ8 | InstalaciÃƒÂ³n de Match Call al salir, registro y encuentro con el rival. La casa de Briney tambiÃƒÂ©n contempla que se haya omitido el encuentro. |

Antes de entregar la carta, el barco de Dewford ofrece volver hacia Petalia. Steven consume la carta, entrega MT47 y queda registrado en PokÃƒÂ©Nav. Con `FLAG_DELIVERED_STEVEN_LETTER` se puede volver a Devon por Repartir Experiencia una sola vez y viajar hacia Ruta 109. `FLAG_DELIVERED_DEVON_GOODS` representa otro encargo. En el gimnasio, separar `FLAG_BADGE02_GET` de `FLAG_RECEIVED_TM_BULK_UP` para poder recuperar la recompensa si falla la entrega.

## Capacidades y verificaciÃƒÂ³n pendientes

- **Corte y Destello.** Verificar en el motor la compatibilidad de aprendizaje, el movimiento conocido por el equipo y el permiso de medalla por separado. Bloquean la revisita de ÃƒÂ¡rboles y la iluminaciÃƒÂ³n voluntaria. Probar denegaciÃƒÂ³n, cancelaciÃƒÂ³n, animaciÃƒÂ³n, cambio de mapa y restauraciÃƒÂ³n. La oscuridad del gimnasio progresa por victorias.
- **Pesca y transporte.** Verificar terreno y tabla local, falta de picada y combate con devoluciÃƒÂ³n del control. El barco necesita coordinar actores, entrada, mapas y persistencia del destino. No asumir soporte solo porque exista un objeto o una ruta.
- **Forge.** Revisar los contratos de condiciones, entregas, movimientos coordinados, disparadores, visibilidad y conexiones en Studio, CLI y juego. Identificar las carencias por caso antes de aÃƒÂ±adir contratos. No modificar Emerald.Battle.
- **Cierre.** Comprobar partida nueva, guardado y reanudaciÃƒÂ³n en ambos extremos del viaje, orden alternativo de carta y gimnasio, derrotas y recompensas ÃƒÂºnicas. Registrar mapas recuperados, creados y corregidos, diferencias deliberadas, pruebas desde BootHost, evidencias grÃƒÂ¡ficas aisladas y comparaciÃƒÂ³n de huellas de Emerald.Battle al cerrar la integraciÃƒÂ³n.

Este inventario es una revisiÃƒÂ³n estÃƒÂ¡tica inicial. No certifica nuevas capacidades, mapas instalados ni una partida completada del hito 02.

## Incremento de autorÃƒÂ­a Ã‚Â· MO01

En el taller actual de Rustboro, hablar con el artesano entrega MO01 Corte incluso antes de conseguir la Medalla Piedra. La medalla regula su uso en el campo. El proyecto de Forge `RustboroWorkshopCampaign` conserva el actor, su presentaciÃƒÂ³n, la introducciÃƒÂ³n del taller y las dos salidas a la ciudad. La incorporaciÃƒÂ³n del evento no corrige el diseÃƒÂ±o visual del interior, que sigue pendiente de comparaciÃƒÂ³n.

La acciÃƒÂ³n nativa `giveItem` usa el ID 682 y el recibo `story:rustboro-workshop-hm01`. Si no cabe el objeto, termina el evento sin marcar `FLAG_RECEIVED_HM_CUT`. Al obtenerlo, la visita siguiente explica el uso de Corte. La presentaciÃƒÂ³n de entregas con recibo admite el bolsillo de MT y MO.

Forge validÃƒÂ³ el proyecto y empaquetÃƒÂ³ la receta `hoenn.json` en una salida aislada. La prueba `CampaignSceneTests.WorkshopGivesCutOnceWithoutBadgeAndAllowsRetry` interactuÃƒÂ³ con el actor sin medalla, comprobÃƒÂ³ la mochila llena, el reintento, el guardado, la recarga y la conversaciÃƒÂ³n posterior sin duplicar el objeto. La prueba empieza dentro del taller. La entrada desde la calle y el recorrido grÃƒÂ¡fico requieren comprobaciÃƒÂ³n por separado.

## Entrega parcial de mÃƒÂ¡quinas y Corte

Completados los puntos 1, 2 y 6. El punto 7 cubre los dos ÃƒÂ¡rboles del Bosque Petalia. No se ha creado un mapa nuevo. Se adaptÃƒÂ³ el taller existente a Forge. El atlas sigue siendo local. La historia de la salida del gimnasio, los interiores de referencia y los demÃƒÂ¡s encuentros y recompensas del inventario siguen pendientes. El prÃƒÂ³ximo paso narrativo es resolver la convivencia de las extensiones con los accesos de referencia y comprobar la salida tras la primera medalla. El jugador todavÃƒÂ­a no puede llegar a la segunda.

Se consultÃƒÂ³ [pret/pokeemerald en 6794a61](https://github.com/pret/pokeemerald/tree/6794a61d4d2d1efdc5a8002bd0fd05ac2a06f516) en un clon parcial externo. Se revisaron los metadatos de mapas, los directorios de layouts, tilesets, grÃƒÂ¡ficos, audio y constantes, y las reglas de `src/scrcmd.c`, `src/data/pokemon/tmhm_learnsets.h`, `src/data/wild_encounters.json` y `src/field_player_avatar.c`. No se incorporaron grÃƒÂ¡ficos, mÃƒÂºsica ni diÃƒÂ¡logos del clon. Se mantienen MapImporter, SourceMapScriptImporter, SourceDialogueImporter y la adaptaciÃƒÂ³n de campaÃƒÂ±a existente.

La referencia incluye un ÃƒÂ¡rbol en Ruta 104 y cinco en Ruta 116 aÃƒÂºn sin integrar. La CaÃƒÂ±a Vieja requiere una pulsaciÃƒÂ³n a tiempo y no basta con que la zona tenga una tabla de pesca. Verificar orillas y accesos en Petalia, las rutas 102 a 109, la 115 y Azuliza antes de habilitarlos. La pesca, el transporte, la iluminaciÃƒÂ³n, la entrega y uso en campo de Destello y el gimnasio de Azuliza estÃƒÂ¡n pendientes.

El catÃƒÂ¡logo embebido `move-machines.json` conserva la revisiÃƒÂ³n local de procedencia. Se contrastaron los tres iniciales, Zigzagoon y Ralts con la referencia. La mochila conserva las MO01 y MO05 y consume MT39 al completar la lecciÃƒÂ³n. Las MO aprendidas estÃƒÂ¡n protegidas en el selector de sustituciÃƒÂ³n. El uso de Corte frente al ÃƒÂ¡rbol comprueba la Medalla Piedra y el primer integrante que conoce el movimiento, excluyendo huevos y admitiendo cero HP o PP. La presentaciÃƒÂ³n actual muestra el nombre y un parpadeo del ÃƒÂ¡rbol. Faltan el efecto audiovisual completo y la activaciÃƒÂ³n desde el menÃƒÂº de equipo.

En Studio se usa **Place Cut tree** al editar una casilla vacÃƒÂ­a. En una copia de OldaleCampaign se comprobÃƒÂ³ la misma operaciÃƒÂ³n con `forge map place-cut-tree MAP_OLDALE_TOWN proof-tree --at 11,12 --project project.json`. La casilla 10,10 se rechazÃƒÂ³ por ser insegura. El prefab genera un actor con `visibleWhen.resetOnExit`, una condiciÃƒÂ³n `fieldMove`, una comprobaciÃƒÂ³n de medalla, una elecciÃƒÂ³n cancelable y acciones editables. La bandera temporal sobrevive a la recarga estable. Se probÃƒÂ³ la restauraciÃƒÂ³n al cruzar una conexiÃƒÂ³n de ida y vuelta conservando las recompensas.

### VerificaciÃƒÂ³n y continuidad

Pasaron Debug y Release, con una prueba histÃƒÂ³rica de paridad de daÃƒÂ±o omitida, y los seis arneses de consola. La compilaciÃƒÂ³n nueva de Battle produjo una huella distinta. Se mantuvo la DLL instalada y se repitieron con ella las pruebas de Battle y Application en Release. SHA-256 de Emerald.Battle.dll del juego antes y despuÃƒÂ©s `7403DA33BF747A5241F485B64A5B6A7EBA26DB9F58341464D89FCB0376371111`.

Godot en escritorio privado con audio Dummy abriÃƒÂ³ una copia posterior a la victoria desde BootHost y enseÃƒÂ±ÃƒÂ³ MT39. Otra copia preparada con la MO01 y entrada directa al bosque enseÃƒÂ±ÃƒÂ³ Corte y cruzÃƒÂ³ de (18,10) a (25,10). Evidencias locales en `.artifacts/m2/` con nombres `tm39.png`, `cut-choice.png`, `cut-pass.png` y `studio-cut.png`. La distribuciÃƒÂ³n instalada de Windows pasÃƒÂ³ la recarga desde el gimnasio, Studio editÃƒÂ³ y reabriÃƒÂ³ el ÃƒÂ¡rbol y la CLI instalada construyÃƒÂ³ la campaÃƒÂ±a. La entrega del taller tiene prueba de integraciÃƒÂ³n independiente. Falta verificar el trayecto continuo desde la calle y completar el hito.
