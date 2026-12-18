# Hito 02 Â· Medalla PuÃ±o

## Inventario previo a producciÃ³n

Este corte distingue lo que permite la referencia de lo que se puede jugar en la campaÃ±a integrada al finalizar el hito 01. Una entrada de catÃ¡logo no acredita que el evento funcione. SegÃºn [AGENTS.md](../../AGENTS.md), en desarrollo prima la fidelidad del contenido sobre la compatibilidad con guardados anteriores. Se comprueba la persistencia de una partida nueva del mismo incremento.

Fuentes consultadas en la copia local de referencia `e3ecd96a`, bajo `data/maps/<zona>/`, en particular `map.json` y `scripts.inc`. Se contrastaron con `src/Emerald.Godot/WorldMaps.json`, `WorldExtensions.json`, `content/authored/hoenn.json` y los proyectos de Forge. Los recuentos incluyen objetos de mapa completos, incluso los inaccesibles en esta etapa. No son recuentos de combates obligatorios.

| Zona | Estado inicial | Acceso, trabajo y comprobaciÃ³n |
| --- | --- | --- |
| Rustboro Gym | DiseÃ±o corregido en el primer hito. Continuidad incompleta | Conservar el interior de 11 Ã— 20. Verificar victoria, Medalla Piedra, MT39, diÃ¡logo al repetir y salida al estado 1. Distinguir la recompensa ya cobrada del disparador de la calle. |
| Rustboro exterior | Existente e incompleto | Robo al salir, solicitud del empleado, regreso tras recuperar el paquete, acompaÃ±amiento a Devon, cientÃ­fico y encuentro opcional con el rival. Validar las dos direcciones de paso y la salida sin repetir escenas. |
| Rustboro, servicios y viviendas | Centro 1F y Flat1 1F/2F integrados, servicios por verificar. Otros interiores visualmente distintos o sin integrar | Tienda, escuela con Garra RÃ¡pida y Scott, taller con MO01, House1 con intercambio por Seedot, House2 y House3, Flat2 1Fâ€“3F con Honor Ball en 2F. Revisar el acceso a la planta superior del centro y las restricciones de servicios de enlace. Las extensiones bajo los mismos IDs no acreditan la geometrÃ­a de referencia. |
| Devon | 1F sustituida por RustboroSurveyHall. 2F y 3F sin integrar | Separar vestÃ­bulo, personal de investigaciÃ³n y presidencia. Comprobar la escolta y el acceso posterior libre. No anticipar servicios que requieren fÃ³siles. |
| Ruta 115 | SustituciÃ³n visual por RustboroQuarryRidge | Revisitar la playa desde Rustboro. Distinguir el tramo a pie de la costa tras Surf y la salida desde Cascada Meteoro. |
| Ruta 116 y casa de los excavadores | RustboroSurveyTrail conduce a SurveyCamp. Ruta de referencia y casa sin integrar | Comprobar la salida este, hierba, encuentros, bayas, objetos visibles y ocultos, entrenadores y entrada oeste del tÃºnel. Hay cinco Ã¡rboles de Corte y diez actores con tipo de entrenador en el mapa completo. Separar el sector de las Gafas de Sol del recorrido directo. Las dos conexiones registradas a Terra Cave son posteriores al hito y no deben estar abiertas. |
| TÃºnel Fervergal | Referencia disponible, pendiente de integraciÃ³n | Desde el oeste, resolver el enfrentamiento con Aqua, Peeko, el paquete y el regreso. No atravesar las rocas hacia Verdanturf ni conceder Fuerza en esta fase. Comprobar accesos laterales por conectividad. |
| Bosque Petalia y Ruta 104 | Mapas existentes, revisita con Corte pendiente | Dos Ã¡rboles en el bosque y uno en la ruta. Revisar los ramales, objetos, regalos y retorno sin quedar atrapado. Conservar la floristerÃ­a y verificar casa, muelle y posiciÃ³n de Briney y Peeko. |
| TravesÃ­a 104â€“105â€“106â€“Dewford | Pendiente de producir | Embarque tras Devon, cancelaciÃ³n, trayecto, desembarco, regreso y segundo viaje. El paso del barco no concede libre navegaciÃ³n por las islas. |
| Dewford | Referencias exteriores e interiores sin integrar | Muelle, centro, Hall y moda local, House1 y House2, PaÃ±uelo Seda, CaÃ±a Vieja, pesca y gimnasio. Comprobar entregas Ãºnicas y diÃ¡logo posterior. |
| Ruta 106 | Sin integrar | Recorrer la playa hasta la cueva, pescadores, objetos ocultos y pesca. Distinguir los cuatro actores de entrenador del mapa completo de los encuentros accesibles a pie. |
| Cueva Granito | Sin integrar | 1F con MO05, B1F, B2F y sala de Steven. Mantener oscuridad, escaleras, encuentros y objetos. Reservar los desniveles de bicicleta para cuando corresponda. La carta se puede entregar antes de vencer al lÃ­der. |
| Dewford Gym | Sin integrar | Seis actores de entrenador ademÃ¡s del lÃ­der. Verificar campo de visiÃ³n, ampliaciÃ³n al ganar, derrota, salida y reentrada, victoria sobre Brawly, medalla y MT08. |
| Ruta 109 y Slateport | Rama anticipada pendiente | Tras entregar la carta, comprobar destino marÃ­timo, desembarco en la playa, regreso y entrega separada de los bienes. No condicionar el barco a la segunda medalla ni incluir la producciÃ³n integral del tercer gimnasio. |

## Condiciones de historia

La referencia usa `VAR_RUSTBORO_CITY_STATE` junto con las banderas e inventario. La siguiente tabla orienta la autorÃ­a y las pruebas. No se deben escribir estos estados en bloque para simular el avance.

| Estado al terminar | Hecho y condiciones que se deben conservar |
| --- | --- |
| 1 | Victoria en el gimnasio y `FLAG_BADGE01_GET`. La MT39 tiene su propio control de entrega. |
| 2â€“3 | Robo con `FLAG_DEVON_GOODS_STOLEN`, estado 2 del tÃºnel y solicitud del empleado. Distinguir si el jugador ya hablÃ³ con Ã©l. |
| 4 | Aqua derrotado, `ITEM_DEVON_PARTS`, `FLAG_RECOVERED_DEVON_GOODS` y `VAR_BRINEY_HOUSE_STATE` en 1. Recuperar no equivale a entregar. |
| 5â€“6 | Super Ball del empleado, entrada a Devon y audiencia. El presidente da `ITEM_LETTER`, activa `FLAG_RECEIVED_POKENAV` y sitÃºa `VAR_BRINEY_LOCATION` en 1. |
| 7â€“8 | InstalaciÃ³n de Match Call al salir, registro y encuentro con el rival. La casa de Briney tambiÃ©n contempla que se haya omitido el encuentro. |

Antes de entregar la carta, el barco de Dewford ofrece volver hacia Petalia. Steven consume la carta, entrega MT47 y queda registrado en PokÃ©Nav. Con `FLAG_DELIVERED_STEVEN_LETTER` se puede volver a Devon por Repartir Experiencia una sola vez y viajar hacia Ruta 109. `FLAG_DELIVERED_DEVON_GOODS` representa otro encargo. En el gimnasio, separar `FLAG_BADGE02_GET` de `FLAG_RECEIVED_TM_BULK_UP` para poder recuperar la recompensa si falla la entrega.

## Capacidades y verificaciÃ³n pendientes

- **Corte y Destello.** Verificar en el motor la compatibilidad de aprendizaje, el movimiento conocido por el equipo y el permiso de medalla por separado. Bloquean la revisita de Ã¡rboles y la iluminaciÃ³n voluntaria. Probar denegaciÃ³n, cancelaciÃ³n, animaciÃ³n, cambio de mapa y restauraciÃ³n. La oscuridad del gimnasio progresa por victorias.
- **Pesca y transporte.** Verificar terreno y tabla local, falta de picada y combate con devoluciÃ³n del control. El barco necesita coordinar actores, entrada, mapas y persistencia del destino. No asumir soporte solo porque exista un objeto o una ruta.
- **Forge.** Revisar los contratos de condiciones, entregas, movimientos coordinados, disparadores, visibilidad y conexiones en Studio, CLI y juego. Identificar las carencias por caso antes de aÃ±adir contratos. No modificar Emerald.Battle.
- **Cierre.** Comprobar partida nueva, guardado y reanudaciÃ³n en ambos extremos del viaje, orden alternativo de carta y gimnasio, derrotas y recompensas Ãºnicas. Registrar mapas recuperados, creados y corregidos, diferencias deliberadas, pruebas desde BootHost, evidencias grÃ¡ficas aisladas y comparaciÃ³n de huellas de Emerald.Battle al cerrar la integraciÃ³n.

Este inventario es una revisiÃ³n estÃ¡tica inicial. No certifica nuevas capacidades, mapas instalados ni una partida completada del hito 02.

## Incremento de autorÃ­a Â· MO01

En el taller actual de Rustboro, hablar con el artesano entrega MO01 Corte incluso antes de conseguir la Medalla Piedra. La medalla regula su uso en el campo. El proyecto de Forge `RustboroWorkshopCampaign` conserva el actor, su presentaciÃ³n, la introducciÃ³n del taller y las dos salidas a la ciudad. La incorporaciÃ³n del evento no corrige el diseÃ±o visual del interior, que sigue pendiente de comparaciÃ³n.

La acciÃ³n nativa `giveItem` usa el ID 682 y el recibo `story:rustboro-workshop-hm01`. Si no cabe el objeto, termina el evento sin marcar `FLAG_RECEIVED_HM_CUT`. Al obtenerlo, la visita siguiente explica el uso de Corte. La presentaciÃ³n de entregas con recibo admite el bolsillo de MT y MO.

Forge validÃ³ el proyecto y empaquetÃ³ la receta `hoenn.json` en una salida aislada. La prueba `CampaignSceneTests.WorkshopGivesCutOnceWithoutBadgeAndAllowsRetry` interactuÃ³ con el actor sin medalla, comprobÃ³ la mochila llena, el reintento, el guardado, la recarga y la conversaciÃ³n posterior sin duplicar el objeto. La prueba empieza dentro del taller. La entrada desde la calle y el recorrido grÃ¡fico requieren comprobaciÃ³n por separado.

## Entrega parcial de mÃ¡quinas y Corte

Completados los puntos 1, 2 y 6. El punto 7 cubre los dos Ã¡rboles del Bosque Petalia. No se ha creado un mapa nuevo. Se adaptÃ³ el taller existente a Forge. El atlas sigue siendo local. La historia de la salida del gimnasio, los interiores de referencia y los demÃ¡s encuentros y recompensas del inventario siguen pendientes. El prÃ³ximo paso narrativo es resolver la convivencia de las extensiones con los accesos de referencia y comprobar la salida tras la primera medalla. El jugador todavÃ­a no puede llegar a la segunda.

Se consultÃ³ [pret/pokeemerald en 6794a61](https://github.com/pret/pokeemerald/tree/6794a61d4d2d1efdc5a8002bd0fd05ac2a06f516) en un clon parcial externo. Se revisaron los metadatos de mapas, los directorios de layouts, tilesets, grÃ¡ficos, audio y constantes, y las reglas de `src/scrcmd.c`, `src/data/pokemon/tmhm_learnsets.h`, `src/data/wild_encounters.json` y `src/field_player_avatar.c`. No se incorporaron grÃ¡ficos, mÃºsica ni diÃ¡logos del clon. Se mantienen MapImporter, SourceMapScriptImporter, SourceDialogueImporter y la adaptaciÃ³n de campaÃ±a existente.

La referencia incluye un Ã¡rbol en Ruta 104 y cinco en Ruta 116 aÃºn sin integrar. La CaÃ±a Vieja requiere una pulsaciÃ³n a tiempo y no basta con que la zona tenga una tabla de pesca. Verificar orillas y accesos en Petalia, las rutas 102 a 109, la 115 y Azuliza antes de habilitarlos. La pesca, el transporte, la iluminaciÃ³n, la entrega y uso en campo de Destello y el gimnasio de Azuliza estÃ¡n pendientes.

El catÃ¡logo embebido `move-machines.json` conserva la revisiÃ³n local de procedencia. Se contrastaron los tres iniciales, Zigzagoon y Ralts con la referencia. La mochila conserva las MO01 y MO05 y consume MT39 al completar la lecciÃ³n. Las MO aprendidas estÃ¡n protegidas en el selector de sustituciÃ³n. El uso de Corte frente al Ã¡rbol comprueba la Medalla Piedra y el primer integrante que conoce el movimiento, excluyendo huevos y admitiendo cero HP o PP. La presentaciÃ³n actual muestra el nombre y un parpadeo del Ã¡rbol. Faltan el efecto audiovisual completo y la activaciÃ³n desde el menÃº de equipo.

En Studio se usa **Place Cut tree** al editar una casilla vacÃ­a. En una copia de OldaleCampaign se comprobÃ³ la misma operaciÃ³n con `forge map place-cut-tree MAP_OLDALE_TOWN proof-tree --at 11,12 --project project.json`. La casilla 10,10 se rechazÃ³ por ser insegura. El prefab genera un actor con `visibleWhen.resetOnExit`, una condiciÃ³n `fieldMove`, una comprobaciÃ³n de medalla, una elecciÃ³n cancelable y acciones editables. La bandera temporal sobrevive a la recarga estable. Se probÃ³ la restauraciÃ³n al cruzar una conexiÃ³n de ida y vuelta conservando las recompensas.

### VerificaciÃ³n y continuidad

Pasaron Debug y Release, con una prueba histÃ³rica de paridad de daÃ±o omitida, y los seis arneses de consola. La compilaciÃ³n nueva de Battle produjo una huella distinta. Se mantuvo la DLL instalada y se repitieron con ella las pruebas de Battle y Application en Release. SHA-256 de Emerald.Battle.dll del juego antes y despuÃ©s `7403DA33BF747A5241F485B64A5B6A7EBA26DB9F58341464D89FCB0376371111`.

Godot en escritorio privado con audio Dummy abriÃ³ una copia posterior a la victoria desde BootHost y enseÃ±Ã³ MT39. Otra copia preparada con la MO01 y entrada directa al bosque enseÃ±Ã³ Corte y cruzÃ³ de (18,10) a (25,10). Evidencias locales en `.artifacts/m2/` con nombres `tm39.png`, `cut-choice.png`, `cut-pass.png` y `studio-cut.png`. La distribuciÃ³n instalada de Windows pasÃ³ la recarga desde el gimnasio, Studio editÃ³ y reabriÃ³ el Ã¡rbol y la CLI instalada construyÃ³ la campaÃ±a. La entrega del taller tiene prueba de integraciÃ³n independiente. Falta verificar el trayecto continuo desde la calle y completar el hito.
