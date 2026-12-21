# Hito 02 · Medalla Puño

## Alcance permanente · campaña single-player

- Pokémon Esmeralda Edición Definitiva es una experiencia exclusivamente single-player.
- Cable Club, Sala Unión, Regalo Misterioso mediante conectividad, intercambios entre jugadores y combates entre jugadores quedan fuera del alcance del proyecto.
- Todos los Centros Pokémon de campaña deben conservar el científico de mantenimiento bloqueando físicamente la escalera de acceso a la segunda planta. Reutiliza `PokemonCenterMaintenance`, su actor y su diálogo. Comprueba el bloqueo desde las casillas accesibles, la curación y el regreso al campo.
- Estas exclusiones son decisiones deliberadas de diseño y no constituyen deuda técnica ni pendientes de fidelidad. Los intercambios con NPC en la campaña single-player siguen dentro del alcance.

## Alcance de cierre y deuda diferida

La campaña principal termina en la Medalla Puño y permite volver a Cueva Granito para usar Destello. La entrega de la carta y la victoria en el gimnasio siguen siendo independientes. El acceso anticipado a Portual corresponde al trayecto que el jugador puede abrir al entregar la carta, antes de cualquier misión de esa ciudad.

| Excepción aceptada | Causa y contenido afectado | Condición para retomarla |
| --- | --- | --- |
| Perfiles de especies y movimientos | Los perfiles congelados carecen de datos y efectos para algunas especies y movimientos. Afecta a los conjuntos exactos de los catálogos salvajes y de entrenadores. | Incorporar los perfiles y los efectos en Emerald.Battle en un incremento autorizado. Validar el arranque y el retorno de cada clase de encuentro. |
| Encuentros exactos de Cueva Granito | Las tablas locales están identificadas. Algunos niveles y especies producen movimientos iniciales incompatibles con el runtime actual. | Ejecutar el conjunto original de especies, intervalos y pesos en los tres pisos cuando todos los perfiles y movimientos puedan completar el ciclo. |
| Combates dobles | El ciclo de presentación, controles y retorno de campaña para dobles sigue pendiente. | Validar dobles de principio a fin antes de habilitar los actores de parejas. |
| Equipos de entrenadores adaptados | El gimnasio de Azuliza utiliza la variante documentada para los ataques sin perfiles o efectos completos, incluidos Patada Baja y Puño Certero. | Restaurar la selección exacta cuando sus requisitos de combate estén soportados. Comparar equipos, recompensas y estados de derrota y victoria. |
| Bicicletas sobre los suelos agrietados | B1F y B2F admiten la regla actual de carrera a pie y caída. El sistema de bicicletas todavía no está implementado. | Incorporar bicicletas y probar la velocidad, las detenciones y el cambio de planta con la regla específica de cada terreno. |

### Pendientes al inicio del incremento de cierre

- La primera vivienda de Azuliza se integra con los dos portales y sus tres habitantes. La segunda vivienda requiere el efecto equipado de Silk Scarf. La Casa de la Playa requiere derrotar a sus tres entrenadores y entregar seis Soda Pop antes de abrir la venta. La curación de Soda Pop en bolsa y en combate comparte el servicio de Emerald.Battle, que todavía excluye ese consumible.
- El piso superior del Centro Pokémon de Azuliza está excluido por decisión permanente single-player. En Férrica, la Escuela Pokémon, Flats2 y las viviendas originales con entradas ocupadas por extensiones necesitan entradas adicionales compatibles con la topología aprobada. Se conserva el acceso a los interiores de las extensiones. Los tres premios ocultos ejecutables de Ruta 109 requieren una interacción invisible y transitable. Los demás dependen también de las definiciones ejecutables de Escama Corazón, Más PP y Arena Fina.
- El paquete de acceso anticipado permite desembarcar en Ruta 109, caminar a Portual y volver con el Sr. Arenque. Conserva la geometría y los identificadores originales de las rutas marítimas y limita la llegada al exterior. El puerto, el astillero, la entrega de las mercancías y la salida de la ciudad que continúa la campaña quedan para el siguiente hito. La referencia del puerto en (40, 7) sigue requiriendo revisión cuando se abra ese tramo.
- El PokéNav admite el mapa de Hoenn y Match Call. El catálogo se abre con el tutorial de Devon y usa las condiciones de registro de los contactos disponibles. Las fichas de condición de concurso requieren el modelo de condición y sus servicios de Pokécubos. Quedan por enlazar los registros de la madre, el profesor Abedul, el rival y los entrenadores que usan las tablas de revancha. También falta la llamada entrante de Petra tras vencer a Marcial y recorrer 250 pasos en exteriores. El sistema necesita encolar la llamada respetando la propiedad de entrada del mundo y persistir el contador hasta que la llamada termine.



### Integración local de la entrega anterior

Añadir `--dewford-house --slateport --pokenav-source <raíz autorizada>` a la receta privada de costa con Devon y Cueva Granito. La raíz explícita de PokéNav debe contener los scripts y dependencias del tutorial de Férrica, incluida la definición compartida de gráficos del rival. La receta verifica la huella del mapa y el callback de estado 6, compila ambos programas con el importador histórico y monta sus documentos junto al paquete de Forge. La casa usa el materializador de actores con `--dewford-house`. El catálogo de música incluye `MUS_SLATEPORT`.

El científico instala Match Call al salir de Devon y guía al jugador hasta la llamada al Sr. Peñas. El menú consume las entradas mientras está abierto y vuelve al punto del campo al salir. La primera llamada y los contactos utilizan banderas persistentes de campaña. Las respuestas del menú son textos de esta adaptación y varían según el progreso representado. Cada registro que sigue pendiente es independiente de la aceptación del tutorial. El mapa de Hoenn reutiliza el visor de campo y obtiene del mapa actual la sección donde coloca el marcador.

La Poción de Ruta 109 se obtiene de la cápsula visible en su casilla original. Usa la entrega genérica de Forge y conserva la cápsula si falta espacio. El recibo oculta la cápsula tras recogerla.


La candidata de Windows completó la audiencia en Devon, la selección guiada de PokéNav, la llamada al Sr. Peñas y el guardado. La recarga en otro proceso verificó el registro, el mapa y el regreso al control de campo. Se comprobó la casa de Azuliza desde su puerta con sus dos diálogos y el grito de Zigzagoon, y la entrega de la Poción desde el mapa de Ruta 109. La distribución habitual repitió PokéNav tras recargar y el trayecto de ida y vuelta a Portual. El recorrido del barco partió de guardados privados preparados, comprobó el rechazo antes de la entrega, entregó la carta a Máximo en su evento y llegó a Portual sin la segunda medalla. Forge Studio y la CLI instalados verificaron edición y empaquetado sobre una copia de autoría. Se conservaron las huellas de Emerald.Battle del juego, Studio y CLI.

El recorrido principal está verificado. En este punto del historial permanecían pendientes la cobertura individual de Match Call y los servicios descritos arriba. La campaña de Portual del tercer hito queda intacta.


## Cierre de servicios y dependencias del segundo hito

### Completados y verificados

- Match Call usa un contador de pasos exteriores completados y un umbral persistente de 250 después de la Medalla Puño. Un valor en el umbral es una llamada pendiente. Se entrega por el ejecutor de eventos cuando el campo recupera el control tras menús, combates, cambios de mapa y animaciones. La bandera de registro se confirma después del diálogo y la fanfarria. El mismo evento no vuelve a tomar la entrada en el mismo paso si falla. Se verificaron 249 pasos, recarga, entrega y nueva recarga sin duplicados. El recorrido gráfico usa un guardado privado preparado al paso 248 y controles habituales desde entonces.
- Se registran la madre y el profesor Abedul mediante sus conversaciones de campaña. La primera inscripción y su presencia en Match Call se comprobaron en la exportación de Windows. Calvin, Haley, Winston, Cindy y James disponen de ramas de registro condicionadas por la derrota legítima del entrenador. Se incorporan Jerry y Karen con esa misma condición en Ruta 116. El registro del rival conserva su evento de campaña.
- Las cápsulas invisibles de Ruta 109 entregan Revivir, Super Ball y Éter. Forge usa puntos de interacción que no ocupan terreno. Se comprobó el movimiento sobre la casilla, la recogida única y la ausencia de premio duplicado. La prueba de Application cubre mochila llena, reintento y recarga.
- Segunda vivienda de Azuliza montada con geometría, actores y diálogos disponibles. La planta superior del Centro que se había abierto en este incremento queda retirada del paquete activo por la política single-player.
- Férrica incorpora Casa del Cortador, viviendas 2 y 3 y las tres plantas de Flat2. El recorrido gráfico entró a los originales, comprobó el acceso alternativo a Canal House, recibió una Honor Ball una sola vez y cruzó las escaleras de las tres plantas. La Casa del Cortador conserva la bandera compartida de obtención de Corte. Se conservaron las extensiones.
- Los paquetes privados se generan con las opciones adicionales `--dewford-interiors-source` y `--rustboro-interiors-source`, ambas con raíz aportada por el propietario, además de `--pokenav-source`. El materializador de actores debe incluir los interiores secundarios y el de música la fanfarria MUS_REGISTER_MATCH_CALL. Los catálogos, atlas y diálogos generados quedan fuera de Git.

### Diferidos por dependencia explícita

| Contenido | Dependencia y condición de retorno |
| --- | --- |
| Pañuelo Seda en la segunda vivienda de Azuliza | El objeto equipado requiere su efecto en Emerald.Battle. El NPC informa de que la entrega no está disponible. Habilitar el objeto y verificar entrega única y multiplicador en combate. |
| Casa de la Playa | El equipo de Simón necesita Azurill y la recompensa de seis Refrescos necesita el servicio de curación compartido por bolsa y Battle, que no reconoce Refresco. Habilitar estos requisitos y comprobar los tres combates, la entrega única y la compra posterior. |
| Otros objetos ocultos de Ruta 109 | Escama Corazón, Más PP y Arena Fina necesitan representación ejecutable y efectos correspondientes. Mantener sus referencias sin simular recompensas. |
| Escuela de Férrica | Garra Rápida depende del efecto equipado de Battle y la pizarra precisa un menú de cuadrícula. El evento de Scott también requiere su operación histórica de incremento y coordinación. |
| Casa 1 de Férrica | El intercambio interno necesita el sistema de intercambio NPC con identidad, validación de especie y propiedad. |
| PokéNav | Condiciones de concurso, Pokécubos y revanchas completas se difieren hasta los sistemas correspondientes. |

### Dependencias de contenido y verificación que siguen abiertas

Se incorporan los programas editables de Jerry y Karen a Ruta 116 mediante `tools/forge/stage_route116_contacts.py`. La receta comprueba la procedencia de los actores y diálogos y usa el combate nativo, la bandera de derrota y la condición de disponibilidad de Match Call. Jerry conserva su Ralts de nivel 9. Karen conserva su Shroomish de nivel 9 con Placaje, Absorber y Paralizador. Drenadoras (73) requiere una mecánica de Battle todavía ausente y se difiere explícitamente hasta que se descongele ese proyecto. La revisión incorporada permite que Forge ejecute la interacción tras una victoria ordinaria. Las revanchas completas siguen diferidas.

Para reproducir la integración privada, después de generar el paquete de Devon, ejecutar `python -B tools/forge/stage_route116_contacts.py --base "$private/devon" --source $source --imported "$private/verified" --output "$private/route116-contacts"`. Usar el manifiesto `route116-contacts/overlay/NativeCampaign/campaign-packages.json` para generar el paquete de costa. Componer la instalación aplicando primero `route116-contacts/overlay` y después el paquete de costa. De esta forma se conservan el documento de diálogos de Ruta 116 y las revisiones posteriores del manifiesto combinado.

El Centro de Azuliza adapta ahora el mapa importado de la primera planta y reutiliza el científico de `PokemonCenterMaintenance`. En Godot se comprobaron las dos aproximaciones accesibles, el diálogo, la recuperación de la entrada y el bloqueo en Pueblo Escaso, Ciudad Petalia, Ciudad Férrica y Pueblo Azuliza. La prueba de la clínica entró por la puerta, rechazó una curación, completó la animación y la fanfarria en la siguiente visita y salió al exterior. La segunda planta ya no pertenece al catálogo activo. Se conservan las fuentes y los proyectos privados originales.

Se verificaron individualmente los siete contactos, su aparición única, la realización de la llamada y su persistencia en otro proceso. Calvin partió de una partida privada donde ya había sido derrotado legítimamente. Haley, Winston, Cindy, James, Jerry y Karen completaron sus combates con un equipo preparado para la prueba. Los recorridos de Jerry, Karen, Cindy y Winston se repitieron en la candidata exportada de Windows. Las inscripciones se produjeron mediante las interacciones de juego. Los perfiles incompatibles y las operaciones de sistemas todavía ausentes se mantienen en el registro de excepciones.

### Estado del cierre

Milestone 02 queda cerrado dentro del alcance vigente, con la ruta hasta la Medalla Puño y el acceso anticipado a Portual comprobados en los incrementos de campaña y las correcciones finales de los Centros Pokémon, Match Call, autoría y empaquetado comprobadas en este incremento. El registro de dependencias recoge las funcionalidades pendientes de los sistemas de Battle, bicicletas, intercambio con NPC, pizarra y evento de Scott, condiciones de concurso, Pokécubos y revanchas. Esos servicios conservan su deuda explícita y deben verificarse cuando se completen sus capacidades. La exclusión multijugador y el bloqueo de las segundas plantas son decisiones permanentes de alcance. Las fuentes aportadas permiten reproducir los paquetes de las funcionalidades entregadas. No queda una dependencia de recursos sin identificar que impida su ejecución. Milestone 03 permanece sin iniciar.

La distribución habitual del juego repitió la curación desde su ejecutable instalado. Studio instalado verificó pintura, deshacer, rehacer, guardar y reabrir una copia privada del Centro de Azuliza. La CLI instalada recompiló Ruta 116. Las huellas de Emerald.Battle coinciden en los tres productos con las versiones anteriores, y las partidas personales y el proyecto personal de autoría conservan sus huellas. Las pruebas gráficas utilizaron escritorios Win32 privados, preferencias y partidas temporales, y audio Dummy.



La instalación habitual de Windows pasó las tres fases de Petra, con la fanfarria reproducida mediante audio Dummy. Studio instalado editó y volvió a abrir una copia de Ruta 109, y la CLI instalada recompiló el proyecto. Se verificó por separado la huella SHA-256 de Emerald.Battle en cada producto y la conservación del proyecto personal. Las pruebas de aplicación y del importador pasaron. La escucha manual del audio permanece pendiente.

## Reimportación privada y recorrido de prueba

El ZIP aportado contiene 397 fuentes y resultados previos. El informe inicial se generó con más dependencias disponibles. La repetición solo usa el directorio de fuentes del ZIP y, para mensajes compartidos de objetos, los catálogos integrados identificados por SHA-256. Los documentos anteriores se conservan separados. Los dos recuentos reflejan corpus distintos.

| Etapa | Informe aportado | Repetición |
| --- | ---: | ---: |
| Geometría | 34 | 46, incluidas 11 con gráficos base |
| Callbacks completos | 43 | 38 |
| Mapas con todos los eventos admitidos | 11 | 7 |
| Diagnósticos agrupados | 50 | 60 |

La repetición informa de 11 animaciones incompletas, 8 tablas o referencias de callbacks, 39 grupos de eventos, una conexión de buceo y un destino de puerta fuera de límites. Cada evento parcial queda separado del resultado estricto. La matriz privada por mapa y el desglose por operación acompañan al informe local. Las clases principales se interpretan así.

1. **Traducción existente.** Los árboles temporales con el guion conocido se convierten en ocho actores y eventos editables de Corte en Bosque Petalia y rutas 104 y 116. Los dos sótanos de Cueva Granito usan iluminación con Destello. Las entregas literales compatibles usan el inventario de campaña, la comprobación de espacio, el resultado y los textos compartidos. Se conservan los dos recibos históricos.
2. **Ampliación.** El parser admite índice local o directo y desplazamiento absoluto o relativo al banco secundario. El tile 791 de la escuela pertenece al relleno transparente de la última fila. Solo se admite con banco estático, fila presente y todo el sufijo a cero. Quedan pendientes la progresión y animación de la luz del gimnasio, gritos sin recurso integrado y objetos sin identidad ejecutable.
3. **Ausente.** Siguen pendientes servicios como la rotura de rocas y determinadas operaciones temporales. El importador conserva los errores.
4. **Dependencia de fuente.** Faltan los fotogramas 0 a 3 de las carpetas de bandera, lava y globos, movimientos comunes, diálogos de entrenadores, scripts compartidos y las definiciones de dirección, menú y preparación de combates. El puerto de Portual apunta a (40,7), fuera del plano aportado. Se conserva su geometría sin renumerar las puertas.
5. **Fuera de la ruta inmediata.** Buceo de Ruta 105, servicios del club de cable, intercambios y revanchas opcionales quedan separados.

El proyecto combinado contiene los 45 mapas restantes. Los siete grupos estrictos son Route116_TunnelersRestHouse, RustboroCity_CuttersHouse, RustboroCity_DevonCorp_1F, RustboroCity_Flat1_1F, RustboroCity_Flat2_3F, RustboroCity_House2 y SlateportCity_SternsShipyard_2F. La exportación de eventos sigue separada de la composición de mapas. Una compilación válida no instala esos eventos.

Se verificaron las cinco entradas del robo con estado inicial 1 en TraversalSession, con diálogo, movimientos, bandera de robo, estado 2 y liberación del evento. En el proyecto privado de prueba se adaptó la interacción directa del Sr. Arenque. Studio cargó los seis actores de Ruta 116. Godot arrancó por BootHost en escritorio privado, permitió hablar con él, confirmó el valor local 2 y entró a pie al Túnel Fervergal en (4,10). La prueba usa una variable de Forge independiente. Siguen pendientes la activación automática desde la primera medalla, el rescate, Devon y el trayecto posterior. La distribución personal permanece intacta.

Las regresiones cubren la gramática de las animaciones y sus límites, los píxeles del atlas, los objetos y el flujo de entrega, Corte, posición de actores y paquetes parciales. La DLL instalada de Emerald.Battle conserva el SHA-256 `7403DA33BF747A5241F485B64A5B6A7EBA26DB9F58341464D89FCB0376371111`. Los recursos y las pruebas con datos privados quedan fuera del repositorio.


## Continuidad desde a8d483919

La [preparación local](knuckle-resources.md#preparación-local-para-material-propio-o-autorizado) valida las entradas desde una raíz explícita. Se comprobaron 359 entradas de los 46 mapas del inventario. La prueba sintética recorrió los tres ejecutables, generó el proyecto y el paquete y detectó un callback inválido sin perder la geometría editable. La campaña comercial completa no se ha generado ni instalado.

Cuando el catálogo de mapas importados contiene los destinos originales de las rutas 115 y 116, caminar hacia el norte o el este conserva la conexión original. En el borde de Férrica, confirmar hacia fuera en (20,0) abre Quarry Ridge y en (39,11) abre Survey Trail. Para volver, confirmar en sentido inverso en (7,17) y (0,8) respectivamente. La llegada a Survey Camp se conserva. Con el interior original cargado, caminar por su puerta lo mantiene accesible. Confirmar mirando a la puerta desde la casilla inferior da acceso a la extensión. Se verificaron ambas puertas de Devon y las dos rutas con destinos sintéticos. Sin esos mapas en el catálogo se conserva el funcionamiento previo de las extensiones. Las pruebas de montaje no constituyen un recorrido de la historia.

El panel **Light…** de Studio y `forge map lighting MAP LIGHTING.json` comparten la operación de edición. El archivo admite `{"radius":34,"allowFlash":true,"pixelsPerVictory":0}`. Se usa `clear` para volver a la luz normal. El radio admite de 8 a 112 píxeles y el incremento por entrenador de vista derrotado de 0 a 64. Cada identidad local cuenta una vez. FLASH desde el equipo requiere la segunda medalla, un integrante que conozca el movimiento y un mapa compatible. El efecto se conserva al recargar y al pasar entre zonas compatibles. Salir a una zona normal lo limpia. No se modificó la iluminación del bosque en la campaña.

Pasaron las pruebas de Application en Release. Se comprobó la recarga del gimnasio en el ejecutable instalado y la edición de luz en Studio instalado. La CLI instalada reconstruyó el mismo manifiesto de campaña. La DLL distribuida de Battle conserva su huella. Se construyó una campaña privada con la CLI para la prueba de campo. Godot Debug en escritorio aislado verificó la oscuridad y la activación por menú con medalla y movimiento preparados solo en la sesión de prueba. Capturas locales en `.artifacts/m2/field/0056.png` y `0154.png`. No se obtuvo la segunda medalla mediante la historia. Siguen pendientes el trayecto narrativo desde Férrica, el rescate, Devon, barco, pesca, Azuliza, la cueva, el gimnasio, las recompensas y el recorrido integral. La siguiente dependencia es una selección de contenido autorizado integrada con sus eventos y destinos.

## Continuidad desde 31f4458

El hito sigue abierto. La siguiente dependencia narrativa es la salida del gimnasio y el acceso a Ruta 116. El [inventario local](knuckle-resources.md) detalla por mapa las fuentes disponibles, los recursos pendientes de integrar y los comandos de importación. No se han incorporado mapas sustitutivos ni se ha concedido progreso.

- Se liberaron `MAP_ROUTE115` y `MAP_ROUTE116`. Los accesos norte y este de Férrica conducen a `MAP_RUSTBORO_QUARRY_RIDGE` y `MAP_RUSTBORO_SURVEY_TRAIL`. Este último mantiene acceso a Survey Camp. Al integrar las rutas habrá que conservar caminos independientes hacia las extensiones.
- Los nueve interiores personalizados tienen identificadores propios. En WorldExtensions, `ReplacesInterior` valida el destino anterior de las puertas exteriores mediante los índices de retorno. Se conservan los datos originales de Férrica. La puerta del gimnasio mantiene el interior de 11 × 20. No hay migraciones para las partidas de desarrollo.
- En el Bosque Petalia, **POKéMON → integrante → CUT** reutiliza el evento de Forge y respeta al usuario elegido. El efecto propio dura 20 ticks y usa el sonido existente `SE_M_SCRATCH`. Se corrigió la apertura de la Pokédex en mapas sin metadatos de luz o región.
- Pasaron las pruebas de Application en Release, incluidos enlaces recíprocos, puertas dobles, tienda y taller. Godot Debug privado verificó el menú, la animación, el canal de sonido con Dummy y el cruce de (18,10) a (25,10) en una partida preparada. Se verificó además abrir y cerrar la Pokédex en el bosque. Capturas en `.artifacts/m2/party-cut-menu.png` y `.artifacts/m2/party-cut-effect.png`.
- El juego instalado cargó una copia de la partida del gimnasio desde BootHost. Studio verificó servicios y autoría de árboles. La CLI instalada reconstruyó el mismo manifiesto de campaña. La DLL de Battle del juego conserva la huella de la entrega inicial.
- Quedan pendientes los árboles de las rutas 104 y 116, el rescate, Devon, transporte, pesca, la cueva, el gimnasio, Destello en campo y la segunda medalla. La existencia de materiales históricos en disco se documenta separadamente de los permisos y de su integración jugable.

## Inventario previo a producción

Este corte distingue lo que permite la referencia de lo que se puede jugar en la campaña integrada al finalizar el hito 01. Una entrada de catálogo no acredita que el evento funcione. Según [AGENTS.md](../../AGENTS.md), en desarrollo prima la fidelidad del contenido sobre la compatibilidad con guardados anteriores. Se comprueba la persistencia de una partida nueva del mismo incremento.

Fuentes consultadas en la copia local de referencia `e3ecd96a`, bajo `data/maps/<zona>/`, en particular `map.json` y `scripts.inc`. Se contrastaron con `src/Emerald.Godot/WorldMaps.json`, `WorldExtensions.json`, `content/authored/hoenn.json` y los proyectos de Forge. Los recuentos incluyen objetos de mapa completos, incluso los inaccesibles en esta etapa. No son recuentos de combates obligatorios.

| Zona | Estado inicial | Acceso, trabajo y comprobación |
| --- | --- | --- |
| Rustboro Gym | Diseño corregido en el primer hito. Continuidad incompleta | Conservar el interior de 11 × 20. Verificar victoria, Medalla Piedra, MT39, diálogo al repetir y salida al estado 1. Distinguir la recompensa ya cobrada del disparador de la calle. |
| Rustboro exterior | Existente e incompleto | Robo al salir, solicitud del empleado, regreso tras recuperar el paquete, acompañamiento a Devon, científico y encuentro opcional con el rival. Validar las dos direcciones de paso y la salida sin repetir escenas. |
| Rustboro, servicios y viviendas | Centro 1F y Flat1 1F/2F integrados, servicios por verificar. Otros interiores visualmente distintos o sin integrar | Tienda, escuela con Garra Rápida y Scott, taller con MO01, House1 con intercambio por Seedot, House2 y House3, Flat2 1F–3F con Honor Ball en 2F. Revisar el acceso a la planta superior del centro y las restricciones de servicios de enlace. Las extensiones bajo los mismos IDs no acreditan la geometría de referencia. |
| Devon | 1F sustituida por RustboroSurveyHall. 2F y 3F sin integrar | Separar vestíbulo, personal de investigación y presidencia. Comprobar la escolta y el acceso posterior libre. No anticipar servicios que requieren fósiles. |
| Ruta 115 | Sustitución visual por RustboroQuarryRidge | Revisitar la playa desde Rustboro. Distinguir el tramo a pie de la costa tras Surf y la salida desde Cascada Meteoro. |
| Ruta 116 y casa de los excavadores | RustboroSurveyTrail conduce a SurveyCamp. Ruta de referencia y casa sin integrar | Comprobar la salida este, hierba, encuentros, bayas, objetos visibles y ocultos, entrenadores y entrada oeste del túnel. Hay cinco árboles de Corte y diez actores con tipo de entrenador en el mapa completo. Separar el sector de las Gafas de Sol del recorrido directo. Las dos conexiones registradas a Terra Cave son posteriores al hito y no deben estar abiertas. |
| Túnel Fervergal | Referencia disponible, pendiente de integración | Desde el oeste, resolver el enfrentamiento con Aqua, Peeko, el paquete y el regreso. No atravesar las rocas hacia Verdanturf ni conceder Fuerza en esta fase. Comprobar accesos laterales por conectividad. |
| Bosque Petalia y Ruta 104 | Mapas existentes, revisita con Corte pendiente | Dos árboles en el bosque y uno en la ruta. Revisar los ramales, objetos, regalos y retorno sin quedar atrapado. Conservar la floristería y verificar casa, muelle y posición de Briney y Peeko. |
| Travesía 104–105–106–Dewford | Pendiente de producir | Embarque tras Devon, cancelación, trayecto, desembarco, regreso y segundo viaje. El paso del barco no concede libre navegación por las islas. |
| Dewford | Referencias exteriores e interiores sin integrar | Muelle, centro, Hall y moda local, House1 y House2, Pañuelo Seda, Caña Vieja, pesca y gimnasio. Comprobar entregas únicas y diálogo posterior. |
| Ruta 106 | Sin integrar | Recorrer la playa hasta la cueva, pescadores, objetos ocultos y pesca. Distinguir los cuatro actores de entrenador del mapa completo de los encuentros accesibles a pie. |
| Cueva Granito | Sin integrar | 1F con MO05, B1F, B2F y sala de Steven. Mantener oscuridad, escaleras, encuentros y objetos. Reservar los desniveles de bicicleta para cuando corresponda. La carta se puede entregar antes de vencer al líder. |
| Dewford Gym | Sin integrar | Seis actores de entrenador además del líder. Verificar campo de visión, ampliación al ganar, derrota, salida y reentrada, victoria sobre Brawly, medalla y MT08. |
| Ruta 109 y Slateport | Rama anticipada pendiente | Tras entregar la carta, comprobar destino marítimo, desembarco en la playa, regreso y entrega separada de los bienes. No condicionar el barco a la segunda medalla ni incluir la producción integral del tercer gimnasio. |

## Condiciones de historia

La referencia usa `VAR_RUSTBORO_CITY_STATE` junto con las banderas e inventario. La siguiente tabla orienta la autoría y las pruebas. No se deben escribir estos estados en bloque para simular el avance.

| Estado al terminar | Hecho y condiciones que se deben conservar |
| --- | --- |
| 1 | Victoria en el gimnasio y `FLAG_BADGE01_GET`. La MT39 tiene su propio control de entrega. |
| 2–3 | Robo con `FLAG_DEVON_GOODS_STOLEN`, estado 2 del túnel y solicitud del empleado. Distinguir si el jugador ya habló con él. |
| 4 | Aqua derrotado, `ITEM_DEVON_PARTS`, `FLAG_RECOVERED_DEVON_GOODS` y `VAR_BRINEY_HOUSE_STATE` en 1. Recuperar no equivale a entregar. |
| 5–6 | Super Ball del empleado, entrada a Devon y audiencia. El presidente da `ITEM_LETTER`, activa `FLAG_RECEIVED_POKENAV` y sitúa `VAR_BRINEY_LOCATION` en 1. |
| 7–8 | Instalación de Match Call al salir, registro y encuentro con el rival. La casa de Briney también contempla que se haya omitido el encuentro. |

Antes de entregar la carta, el barco de Dewford ofrece volver hacia Petalia. Steven consume la carta, entrega MT47 y queda registrado en PokéNav. Con `FLAG_DELIVERED_STEVEN_LETTER` se puede volver a Devon por Repartir Experiencia una sola vez y viajar hacia Ruta 109. `FLAG_DELIVERED_DEVON_GOODS` representa otro encargo. En el gimnasio, separar `FLAG_BADGE02_GET` de `FLAG_RECEIVED_TM_BULK_UP` para poder recuperar la recompensa si falla la entrega.

## Capacidades y verificación pendientes

- **Corte y Destello.** Verificar en el motor la compatibilidad de aprendizaje, el movimiento conocido por el equipo y el permiso de medalla por separado. Bloquean la revisita de árboles y la iluminación voluntaria. Probar denegación, cancelación, animación, cambio de mapa y restauración. La oscuridad del gimnasio progresa por victorias.
- **Pesca y transporte.** Verificar terreno y tabla local, falta de picada y combate con devolución del control. El barco necesita coordinar actores, entrada, mapas y persistencia del destino. No asumir soporte solo porque exista un objeto o una ruta.
- **Forge.** Revisar los contratos de condiciones, entregas, movimientos coordinados, disparadores, visibilidad y conexiones en Studio, CLI y juego. Identificar las carencias por caso antes de añadir contratos. No modificar Emerald.Battle.
- **Cierre.** Comprobar partida nueva, guardado y reanudación en ambos extremos del viaje, orden alternativo de carta y gimnasio, derrotas y recompensas únicas. Registrar mapas recuperados, creados y corregidos, diferencias deliberadas, pruebas desde BootHost, evidencias gráficas aisladas y comparación de huellas de Emerald.Battle al cerrar la integración.

Este inventario es una revisión estática inicial. No certifica nuevas capacidades, mapas instalados ni una partida completada del hito 02.

## Incremento de autoría · MO01

En el taller actual de Rustboro, hablar con el artesano entrega MO01 Corte incluso antes de conseguir la Medalla Piedra. La medalla regula su uso en el campo. El proyecto de Forge `RustboroWorkshopCampaign` conserva el actor, su presentación, la introducción del taller y las dos salidas a la ciudad. La incorporación del evento no corrige el diseño visual del interior, que sigue pendiente de comparación.

La acción nativa `giveItem` usa el ID 682 y el recibo `story:rustboro-workshop-hm01`. Si no cabe el objeto, termina el evento sin marcar `FLAG_RECEIVED_HM_CUT`. Al obtenerlo, la visita siguiente explica el uso de Corte. La presentación de entregas con recibo admite el bolsillo de MT y MO.

Forge validó el proyecto y empaquetó la receta `hoenn.json` en una salida aislada. La prueba `CampaignSceneTests.WorkshopGivesCutOnceWithoutBadgeAndAllowsRetry` interactuó con el actor sin medalla, comprobó la mochila llena, el reintento, el guardado, la recarga y la conversación posterior sin duplicar el objeto. La prueba empieza dentro del taller. La entrada desde la calle y el recorrido gráfico requieren comprobación por separado.

## Entrega inicial de máquinas y Corte · 31f4458

Completados los puntos 1, 2 y 6. El punto 7 cubre los dos árboles del Bosque Petalia. No se ha creado un mapa nuevo. Se adaptó el taller existente a Forge. El atlas sigue siendo local. La historia de la salida del gimnasio, los interiores de referencia y los demás encuentros y recompensas del inventario siguen pendientes. El próximo paso narrativo es resolver la convivencia de las extensiones con los accesos de referencia y comprobar la salida tras la primera medalla. El jugador todavía no puede llegar a la segunda.

Se consultó [pret/pokeemerald en 6794a61](https://github.com/pret/pokeemerald/tree/6794a61d4d2d1efdc5a8002bd0fd05ac2a06f516) en un clon parcial externo. Se revisaron los metadatos de mapas, los directorios de layouts, tilesets, gráficos, audio y constantes, y las reglas de `src/scrcmd.c`, `src/data/pokemon/tmhm_learnsets.h`, `src/data/wild_encounters.json` y `src/field_player_avatar.c`. No se incorporaron gráficos, música ni diálogos del clon. Se mantienen MapImporter, SourceMapScriptImporter, SourceDialogueImporter y la adaptación de campaña existente.

La referencia incluye un árbol en Ruta 104 y cinco en Ruta 116 aún sin integrar. La Caña Vieja requiere una pulsación a tiempo y no basta con que la zona tenga una tabla de pesca. Verificar orillas y accesos en Petalia, las rutas 102 a 109, la 115 y Azuliza antes de habilitarlos. La pesca, el transporte, la iluminación, la entrega y uso en campo de Destello y el gimnasio de Azuliza están pendientes.

El catálogo embebido `move-machines.json` conserva la revisión local de procedencia. Se contrastaron los tres iniciales, Zigzagoon y Ralts con la referencia. La mochila conserva las MO01 y MO05 y consume MT39 al completar la lección. Las MO aprendidas están protegidas en el selector de sustitución. El uso de Corte frente al árbol comprueba la Medalla Piedra y el primer integrante que conoce el movimiento, excluyendo huevos y admitiendo cero HP o PP. La presentación actual muestra el nombre y un parpadeo del árbol. Faltan el efecto audiovisual completo y la activación desde el menú de equipo.

En Studio se usa **Place Cut tree** al editar una casilla vacía. En una copia de OldaleCampaign se comprobó la misma operación con `forge map place-cut-tree MAP_OLDALE_TOWN proof-tree --at 11,12 --project project.json`. La casilla 10,10 se rechazó por ser insegura. El prefab genera un actor con `visibleWhen.resetOnExit`, una condición `fieldMove`, una comprobación de medalla, una elección cancelable y acciones editables. La bandera temporal sobrevive a la recarga estable. Se probó la restauración al cruzar una conexión de ida y vuelta conservando las recompensas.

### Verificación y continuidad

Pasaron Debug y Release, con una prueba histórica de paridad de daño omitida, y los seis arneses de consola. La compilación nueva de Battle produjo una huella distinta. Se mantuvo la DLL instalada y se repitieron con ella las pruebas de Battle y Application en Release. SHA-256 de Emerald.Battle.dll del juego antes y después `7403DA33BF747A5241F485B64A5B6A7EBA26DB9F58341464D89FCB0376371111`.

Godot en escritorio privado con audio Dummy abrió una copia posterior a la victoria desde BootHost y enseñó MT39. Otra copia preparada con la MO01 y entrada directa al bosque enseñó Corte y cruzó de (18,10) a (25,10). Evidencias locales en `.artifacts/m2/` con nombres `tm39.png`, `cut-choice.png`, `cut-pass.png` y `studio-cut.png`. La distribución instalada de Windows pasó la recarga desde el gimnasio, Studio editó y reabrió el árbol y la CLI instalada construyó la campaña. La entrega del taller tiene prueba de integración independiente. Falta verificar el trayecto continuo desde la calle y completar el hito.

## Persecución y entrega en Devon · integración privada

La revisión fuente de ambos ZIP es `e3ecd96adac04644015918cc891cd3261617b74e`. Se verificaron tamaños y SHA-256 antes de combinar 397 entradas fuente iniciales y 35 adicionales. La copia combinada tiene 432 archivos fuente. Los ZIP, las hojas gráficas, los diálogos y los paquetes de campaña permanecen fuera de Git.

| Material comprobado | Geometrías | Tablas de entrada | Eventos completos | Grupos pendientes |
|---|---:|---:|---:|---:|
| Informe inicial | 34 | 43 | 11 | 50 |
| Suplemento, giros y gritos | 46 | 43 | 14 | 37 |
| Revalidación de las tablas compartidas y textos de objetos | 46 | 44 | 17 | 33 |

La última fila consolida las repeticiones de los mapas afectados. Las 46 geometrías conservan las animaciones. Hay 29 documentos parciales, dos tablas de Cable Club con valores simbólicos sin resolver (`USING_SINGLE_BATTLE` y siguientes), la conexión vertical de Ruta 105 y el warp (40,7) fuera de Portual. El proyecto combinado conserva 45 mapas. El suplemento cubrió los fotogramas faltantes, las definiciones de combate de entrenador y los movimientos compartidos. La tabla compartida del sótano de Cueva Granito ahora registra la huella de `data/scripts/cave_hole.inc`. Se reutilizan los textos de objetos ya integrados cuando no están en la fuente seleccionada.

### Preparación local

Desde la raíz, con `$source` apuntando a la carpeta combinada y `$private` a una carpeta privada externa. Las dos salidas deben ser nuevas. Revisar el informe parcial antes del segundo comando.

```powershell
python -B tools/forge/prepare_local_maps.py --source $source --output "$private/import"
python -B tools/forge/stage_devon_events.py --source $source --imported "$private/import" --output "$private/devon"
```

Abrir `devon/route-author/project.json` en Studio. El proyecto conserva los cinco árboles de Corte, la casa y el túnel. El encuentro con Arenque usa dos entradas nativas con la misma referencia de texto y cambio de estado. El paso por la entrada coordina dos giros sin desplazamiento. La interacción directa orienta al actor hacia el jugador. Los demás eventos revisados se montan con el adaptador existente. `review.json` enumera las exclusiones. El montaje conserva el acceso secundario a Survey Hall.

Para probar el paquete se necesita una copia privada limpia del host con la campaña base compilada, los catálogos locales y las referencias de proyecto resueltas. Superponer el contenido de `devon/overlay` solamente en esa copia. Importar con Godot .NET y ejecutar `-- --build-map=Nombre` en modo headless para cada uno de los seis directorios añadidos en Imported antes de arrancar BootHost. Al exportar, acompañar el ejecutable con campaign-actors, campaign-music y battle-sprites. El paquete de autoría mantiene los PNG y la copia para el PCK utiliza el sufijo .bytes. No distribuir esta salida.

### Recorrido verificado y límites

En escritorio privado, desde una copia de validación de Petalburg previa a la medalla, se completaron el bosque, el gimnasio, el robo al salir, la petición del empleado, la salida este, Arenque, la retirada del recluta y el combate. Hubo derrotas y recargas de guardados normales. La victoria dio EXP, las mercancías y el rescate. Se confirmó la reproducción de CRY_WINGULL. Al volver a Férrica, el empleado llevó al jugador al presidente. Se obtuvo la carta, se activaron las banderas de PokéNav y se curó el equipo. Tras recargar se bajaron las tres plantas y se volvió a entrar desde la calle. El ejecutable de depuración de Windows repitió la recarga, comprobó carta, mercancías y bandera de PokéNav, y verificó la puerta en ambos sentidos. Studio editó y empaquetó una copia del atlas y la CLI compiló el proyecto de tres mapas. La distribución habitual permanece en su versión anterior.

Pendientes principales:

- Falta el servicio del tutorial de PokéNav al salir de Devon, la preparación del rival y las tablas de clima anómalo. Las banderas obtenidas no acreditan una interfaz completa.
- El embarque necesita coordinar visibilidad, prioridades de actores, el barco entre mapas y la llamada de Norman. Faltan las definiciones de menús MULTI_BRINEY_OFF_DEWFORD, MULTI_BRINEY_ON_DEWFORD y MULTI_HOWS_FISHING, además de las tablas de pesca. El inventario ya reconoce la Caña Vieja y conserva su entrega. No se ha verificado el servicio del pescador.
- Quedan las recompensas ITEM_TM_STEEL_WING e ITEM_TM_BULK_UP, el gimnasio, el uso de Destello tras la medalla y los recorridos alternativos. En Ruta 116 faltan las bayas (`include/constants/berry.h`), revanchas y el servicio del hombre de las gafas. En el túnel siguen pendientes Golpe Roca y la escena posterior.
- El registro de Windows y Godot debe distinguir el audio ausente. Durante el combate se detectó MUS_ENCOUNTER_AQUA sin resolver. También faltan MUS_DEWFORD y la ilustración frontal específica del recluta.
- SHA-256 de la DLL instalada de Emerald.Battle antes y después: `7403DA33BF747A5241F485B64A5B6A7EBA26DB9F58341464D89FCB0376371111`. No se modificó el proyecto de combate.

### De Devon a Azuliza por la costa

Con las dos entregas privadas ya combinadas, la importación validada y el manifiesto de Devon, ejecutar en una carpeta de salida nueva fuera del repositorio.

```powershell
python -B tools/forge/stage_coast.py --source "$source" --imported "$private/import" --manifest "$private/devon/overlay/NativeCampaign/campaign-packages.json" --output "$private/coast" --silent-town
```

Abrir `coast/project/project.json` en Studio. Para la prueba, superponer el contenido de `coast/NativeCampaign` en el directorio homónimo del host privado que ya contiene Devon. El manifiesto mantiene los otros paquetes y sustituye la entrada de Ruta 104. El script comprueba las huellas de entradas, atlas y diálogos y compila con la CLI. Studio editó una copia de Azuliza, deshizo y rehízo el cambio y generó el paquete.

La partida temporal de la sección anterior volvió por el bosque hasta la casa de Arenque. Con la carta pudo rechazar, embarcar, recibir la llamada de Norman durante la travesía, desembarcar, obtener la Caña Vieja y curar al equipo (23 a 33 PS) desde el otro lado del mostrador. Tras salir del centro pudo cancelar el regreso, volver a Ruta 104 y viajar de nuevo sin repetir la llamada. El primer desembarco conserva el permiso de viaje. La prueba aislada cubrió también el regreso sin carta, sin adelantar la entrega a Máximo en la partida gráfica.

La cámara sigue los desplazamientos de ida y vuelta por las rutas 105 y 106. Faltan `graphics/object_events/pics/misc/mr_brineys_boat.png` y `graphics/object_events/palettes/npc_3.pal` para mostrar el barco. Faltan MUS_SAILING y MUS_DEWFORD. La opción explícita `--silent-town` registra la pista omitida en `pending-audio.json`. La llamada usa diálogo, sin pantalla del PokéNav. La pregunta posterior del pescador usa una elección provisional hasta disponer de MULTI_HOWS_FISHING. Quedan la pesca, otros destinos, la animación de la máquina, el registro de reaparición y la planta superior del centro. El siguiente tramo es Cueva Granito y el gimnasio, sin imponer un orden entre ambos.

En la exportación privada de depuración para Windows se recargó la partida en Azuliza, se volvió a hablar con el pescador sin duplicar la caña, se regresó a la casa de Arenque, se guardó y se embarcó hasta el muelle de Azuliza otra vez. La sesión terminó con --finish-session. Pasaron las pruebas de cámara, control del mundo, campaña, mostradores, inventario y generación del trayecto. La DLL instalada de Emerald.Battle conserva el SHA-256 anterior.

### Cueva Granito y Medalla Puño

Usar el procedimiento de la costa con una salida nueva y añadir `--cave --gym --level-moves`. Los dos primeros interruptores incorporan por separado las cuatro salas y el gimnasio con sus puertas originales. Se puede acceder al gimnasio sin entregar la carta. La variante de prueba requiere la selección explícita de movimientos disponibles. El equipo del líder conserva Machop 16, Meditite 16 y Makuhita 19 con Baya Zidra. Machop emplea el movimiento 490 en vez de Patada Baja por ausencia del peso en el catálogo de combate. Meditite usa movimientos por nivel por falta de Puño Certero. Los aprendices usan movimientos por nivel compatibles. No hay multiplicadores verificados de dinero para Takao, Brenden y Cristian. No instalar esta variante como definitiva.

Se verificaron las 48 huellas del complemento de costa (revisión e3ecd96adac04644015918cc891cd3261617b74e). Incluye el barco y su paleta, aún sin integrar. Los perfiles de progresión de Machop y Makuhita registran las fuentes numéricas locales y su revisión en hoenn-dewford-species.json. El proyecto compiló en CLI. Studio abrió, editó y empaquetó una copia del gimnasio. Las pruebas de Core cubren el nuevo bolsillo de máquinas y conservan los perfiles anteriores. Los controles de iluminación y de visión permiten asignar la medalla que elimina la oscuridad o los desafíos sin marcar victorias ficticias.

La partida temporal de Petalburg llegó al muelle en el host gráfico anterior. En la misma partida, desde la carga de campaña del host privado antes de la presentación, se ejecutaron comandos de campo, menús y combates sin modificar variables, equipo ni EXP desde fuera del juego. Se atravesaron los dos sótanos a oscuras, se obtuvo MO05 y se entregó la carta a Máximo. Se comprobó su retirada, la MT47 y el regreso a Azuliza. Se entrenó en encuentros salvajes y se usó el Centro Pokémon. Tras perder contra el líder al nivel 22 y 26, Grovyle ganó al 30, recibió la segunda medalla y MT08 y salió al muelle. Se recargó el guardado, se enseñó Destello en la mochila y se comprobó la iluminación desde POKéMON en B1F. El recorrido con el renderizador queda pendiente.

El control de gráficos del host detecta ausencia de OBJ_EVENT_GFX_HIKER. También faltan STEVEN, BRAWLY, BLACK_BELT y SAILOR en los catálogos de actores disponibles. Falta la verificación gráfica en Windows, la enseñanza de las dos MT, las rocas rompibles, los suelos agrietados, encuentros de la cueva, dobles, registro completo del PokéNav y servicios opcionales. El ejecutable habitual no se sustituyó. Emerald.Battle sigue sin cambios y la DLL instalada conserva el SHA-256 anterior.


### Integración gráfica de Azuliza y distribución local

El complemento de Azuliza pasó la comprobación de las 79 entradas contra su manifiesto. La revisión e3ecd96adac04644015918cc891cd3261617b74e coincide con la entrega de costa. Generar la variante local a partir de los dos ZIP y una copia privada del directorio battle-sprites de la instalación. Conservar las fuentes y las salidas fuera del repositorio.

```powershell
python -B -m tools.windows.materialize_route104_actors "$candidate/campaign-actors" --base "$live/campaign-actors" --supplement "$azulizaZip" --supplement "$coastZip" --battle-sprites "$candidate/battle-sprites"
python -B tools/forge/stage_coast.py --source "$source" --imported "$private/verified" --manifest "$private/devon/overlay/NativeCampaign/campaign-packages.json" --output "$private/coastal-build" --silent-town --boat --cave --gym --level-moves --fishing-zip "$coastZip"
```

Aplicar el manifiesto y legacy-route104 sobre el host con Devon antes de exportar. Las hojas direccionales usan paletas y tablas de fotogramas del material aportado. La cámara muestra el barco con subjectGraphics. Los tres rivales del líder usan el primer fotograma verificado de anim_front.png en la ranura frontal. Grovyle mantiene el recurso trasero de la distribución. La MT08 y la MT47 se enseñan según las compatibilidades del material aportado y se consumen al confirmar. Las tablas de Caña Vieja de la Ruta 104, Ruta 105, Ruta 106 y Azuliza se pueden editar en Forge. En la orilla, USAR o el acceso registrado inician el encuentro directamente. Falta la presentación del lanzamiento y el minijuego de picada.

Se repitió la campaña con una partida de prueba desde Petalburg. Durante el entrenamiento y el primer tramo se ejecutó la lógica de campo con entradas de prueba. Desde el guardado del túnel, Godot recorrió con imagen el combate de Aqua, Devon, navegación, cueva, entrega, gimnasio, victoria de Grovyle al 31 y regreso al muelle. Se volvió a probar el combate con los recursos direccionales instalados en la candidata. El control privado --native-campaign-proof=dewford-badge verificó CONTINUE con las dos medallas, las dos MT, MO05, carta retirada y desplazamiento en el muelle desde el ejecutable instalado. Studio editó y volvió a abrir una copia del gimnasio y la CLI generó el paquete. Se conservó la DLL anterior de Emerald.Battle con su SHA-256 intacto.

La instalación usa la variante de equipos indicada arriba. El audio de la ciudad, navegación y encuentro de Aqua sigue pendiente de renderizar con sus bancos de instrumentos. Faltan los encuentros de cueva, el suelo agrietado y obstáculos de Golpe Roca, los dobles, la interfaz de PokéNav y los servicios opcionales. La prueba de Caña Vieja abarca la mochila, el uso registrado, el combate y la vuelta a la orilla en Application. Queda pendiente verificar la pesca con imagen.


### Pesca y deuda de cierre

La Caña Vieja usa la tabla local de cada mapa y comprueba la casilla de agua que tiene delante. Al lanzar, la sesión reserva los controles y bloquea guardado y carga hasta resolver la acción. En la espera decide si hay picada con la tasa del mapa. Confirmar durante la picada abre el combate salvaje. Confirmar antes de tiempo o dejar vencer el plazo permite que se escape. Cancelar devuelve el control en la misma casilla. El lanzamiento usa una línea animada y un aviso propio del motor. El gesto del personaje, la temporización exacta y los sonidos de la pesca de referencia quedan pendientes. Los guardados conservan las reglas existentes.

| Deuda de combate | Estado |
| --- | --- |
| Marcial, Machop | Patada Baja (67) se sustituye por Puntapié (490) con la opción de compatibilidad. La resolución de Patada Baja necesita el peso que falta en el catálogo de combate. |
| Marcial, Meditite | Puño Certero (264) se sustituye al tomar el conjunto ejecutable por nivel. |
| Takao, Jocelyn, Laura, Brenden, Cristian y Lilith | La variante calcula conjuntos ejecutables por nivel. Faltan handlers o datos de peso para recuperar todos los movimientos que corresponderían. Los filtros actuales están en coast_gym.py. |
| Dobles | Queda pendiente la ejecución del combate doble y su retorno a campaña. |
| Dinero | Faltan los multiplicadores verificados de las clases Black Belt y Sailor que usan Takao, Cristian y Brenden. |

El cierre también requiere validar las combinaciones de especie, nivel y movimientos iniciales para las tablas de Cueva Granito. El material local incluye las tablas, y cada conjunto debe poder iniciar y terminar el ciclo de combate antes de publicarse. Quedan por integrar el terreno agrietado, los obstáculos de Golpe Roca, el acceso a servicios secundarios, los contactos y llamadas del PokéNav y la curación audiovisual. Las pistas MUS_DEWFORD, MUS_SAILING y MUS_ENCOUNTER_AQUA cuentan con MIDI aportados. Para la renderización con el método actual todavía se necesita fijar la selección de bancos de voz, sus inclusiones y las muestras referenciadas por cada banco. La entrega de pesca se validó posteriormente en la distribución de Windows actualizada.

La prueba aislada de pesca en Godot registró la Caña Vieja desde la mochila y verificó lanzamiento, cancelación, reintentos, picada, combate, huida y regreso al mismo punto. La prueba se prepara con un guardado temporal y una posición de orilla. Los comandos posteriores usan las entradas habituales. El motor admite también la condición RockSmash y la selección de la acción desde el equipo. La autorización exige la tercera medalla. Una prueba de Forge con geometría sintética comprobó la visibilidad y la ocupación del obstáculo antes y después de la autorización. Studio y CLI pueden editar esta condición como cualquier otra condición de movimiento de campo. Queda pendiente la colocación de obstáculos en la campaña y su presentación gráfica específica.

La candidata de Windows y la instalación habitual repitieron el recorrido de pesca desde CONTINUE con el guardado temporal preparado, obteniendo FISHING_PASS. Studio y CLI instalados empaquetaron una copia del gimnasio. Se verificaron 63 pruebas de pesca, escenas y servicios compartidos y 25 pruebas de campaña nativa (incluida la autorización del nuevo movimiento de campo). La DLL instalada de Emerald.Battle conserva su SHA-256 7403DA33BF747A5241F485B64A5B6A7EBA26DB9F58341464D89FCB0376371111. La rotación dejó un respaldo por producto y 1,647 GiB en .artifacts. La validación es focalizada y el cierre integral de Milestone 02 sigue pendiente.

### Encuentros de cueva, suelo frágil y obstáculos de roca

La herramienta local lee el JSON de encuentros del ZIP, verifica su huella y conserva el orden, los niveles y los pesos de las 48 entradas atribuidas a las cuatro áreas de Cueva Granito. El terreno EncounterGround permite encuentros terrestres sin activar los efectos de hierba. Forge valida cada tabla completa antes de montar contenido. La prueba de la cueva generó 40 diagnósticos. Zubat (41), Abra (63) y Sableye (302) carecen del perfil jugable exigido. Aron (304) y Geodude (74) carecen de progresión ejecutable. Makuhita (296) a niveles 10 y 11 aprende Sorpresa (252), que carece de handler. Las cuatro tablas permanecen fuera del paquete instalado. No se cambiaron especies, movimientos, niveles ni probabilidades para ocultar las incompatibilidades.

`floorDrops` permite configurar una casilla frágil, un mapa y una casilla de llegada. En Studio se edita desde Map links → Fragile floor drop. CLI ofrece `map place-floor-drop MAP TARGET --at X,Y --to X,Y` y `map remove-floor-drop MAP --at X,Y`. La opción `--allow-running` permite cruzar con una carrera continua. La caída usa el dueño de transferencia existente, bloquea guardado y entradas de campo y vuelve a la última casilla sólida si el destino no puede cargarse. El contrato es reutilizable y no implementa el comportamiento histórico de la bicicleta, el cambio visual de metatile ni la secuencia exacta de caída. La receta de B1F conserva la geometría importada y ofrece el enlace de descenso con las reglas de movimiento de Emerald Engine.

`map place-rock MAP ACTOR --at X,Y --graphics ID|--tile ID` y Place rock obstacle en Studio crean un actor, una interacción declarativa de Golpe Roca y un permiso de tercera medalla. La roca se restablece al salir del mapa. Las siete referencias importadas de B2F apuntan a OBJ_EVENT_GFX_BREAKABLE_ROCK, ausente del catálogo gráfico instalado y de los complementos aportados. La referencia aportada apunta a graphics/object_events/pics/misc/breakable_rock.png. El catálogo declara npc_1.pal, ya disponible en el complemento de Azuliza. La integración depende de contar con el gráfico autorizado. Prepare-B2FRockSupplement.ps1 reutiliza el empaquetador existente y valida el archivo requerido antes de iniciar. Se verificó el ciclo de autoría con un gráfico sintético y se conserva la configuración de campaña publicada.

CLI verificó la creación y eliminación del suelo frágil y compiló el proyecto intermedio. Studio verificó visualmente la creación, deshacer, rehacer y reapertura de un obstáculo sintético. Las pruebas de Application cubrieron la caída, cruce, parada, recuperación con recursos ausentes, autorización y retorno al campo. Godot y Studio compilaron. La instalación del paquete de suelo frágil se verificó posteriormente desde el ejecutable de Windows.



### Suelo frágil en B1F y complemento de roca

Añadir `--fragile-floor` junto a `--cave` en la receta privada de costa. La opción parte de la geometría verificada y enlaza 62 casillas transitables de tipo 210 con la misma coordenada del mapa inferior, que en todos los casos es transitable. Las dos marcas de tipo 208 quedan excluidas. Las casillas correspondientes en B2F están bloqueadas. La elección de una llegada alineada se comprueba durante la generación y el paquete pasa la validación de Forge. La versión aplica la carrera continua y la transferencia de Emerald Engine. El gráfico de suelo ya presente se conserva.

Para preparar el complemento local de B2F, ejecutar desde la raíz del checkout con la carpeta fuente autorizada.

```powershell
& ./tools/windows/Prepare-B2FRockSupplement.ps1 -Source "C:\Users\PC\Desktop\emerald-historic-source"
```

El script imprime la ruta del ZIP y guarda el manifiesto con la revisión y huellas en el paquete. La paleta npc_1.pal y las definiciones de fotogramas proceden del complemento anterior. La herramienta se probó con una imagen sintética en una carpeta temporal independiente y comprobó su huella en el ZIP. El gráfico sintético solo se utilizó para probar el empaquetador.

La candidata y la instalación habitual pasaron las pruebas privadas granite-floor y granite-floor-reload. Tras cargar un guardado temporal y preparar la posición de la prueba, los controles normales completaron una caída de B1F a B2F, un paso en B2F, el guardado y el movimiento tras recargar. Studio abrió y empaquetó una copia de B1F. El SHA-256 de Emerald.Battle se mantuvo y la rotación dejó 1,647 GiB en .artifacts.

### Rocas de Cueva Granito B2F

La receta privada de costa acepta --rock-zip junto a --cave y comprueba que el manifiesto, el gráfico aportado y la revisión del mapa coinciden con la importación. Añade el mismo ZIP a los argumentos --supplement del materializador de actores, junto a los complementos de costa y Azuliza. El catálogo resultante usa breakable_rock.png y npc_1.pal. El gráfico y los paquetes generados permanecen en almacenamiento local privado.

Forge incorpora siete obstáculos de Golpe Roca con permiso de la tercera medalla, un Pokémon que conozca el movimiento y confirmación del jugador. El trayecto entre las escaleras principales sigue disponible con las siete rocas presentes. Las dos pruebas de campaña usan guardados privados preparados para comprobar ambos lados del permiso, sin recorrer el tercer hito. Se confirma el mensaje de bloqueo, la cancelación, la selección de Golpe Roca en el menú del equipo y el paso por la casilla que ocupaba la roca.


### Animación del suelo frágil

El mismo enlace `floorDrops` activa dos fases de la transferencia. En el piso superior se abre el suelo con polvo y se ocultan los pies del personaje mientras desciende. La cámara conserva la casilla de referencia durante el fundido. En el piso inferior, el personaje cae sobre la casilla definida por Forge, muestra el impacto y devuelve el control tras soltar las entradas mantenidas. La iluminación de cueva acompaña la caída y el motor reutiliza el efecto sonoro SE_FALL de la instalación. La presentación usa efectos propios de Emerald Engine y la geometría ya integrada. La carrera continua y la recuperación en la casilla anterior conservan sus reglas.

La verificación gráfica usa el arranque habitual, dos procesos del ejecutable y un guardado privado. Prepara la posición en B1F y usa los controles normales para activar la caída, avanzar tras el aterrizaje, guardar y recargar en B2F. Las pruebas de Application comprueban la propiedad de entrada y del guardado durante ambas fases, además del cruce en carrera y la recuperación si faltan recursos del destino.


### Servicios y recompensas al cerrar el recorrido

El Centro Pokémon de Azuliza usa la fanfarria de curación y espera a que termine antes de restaurar al equipo. La respuesta negativa mantiene el equipo intacto. El ciclo se comprobó con entradas normales y audio Dummy. La animación de las Poké Balls sigue pendiente para este interior.

El gimnasio toma los multiplicadores de Black Belt y Sailor de la tabla local gTrainerClasses en la revisión e3ecd96adac04644015918cc891cd3261617b74e. Takao, Cristian y Brenden tienen una recompensa de 416. Los siete importes se verificaron en el paquete generado por Forge.

Cuando la receta de costa incluye la cueva, el manifiesto de Devon debe conservar la estructura `overlay/NativeCampaign` y su directorio hermano `Events`. Además del paquete Forge, aplicar `Events/campaign.json` y `Events/east-events.json` sobre la misma revisión de la base histórica. La receta comprueba la huella del bundle y enlaza únicamente la condición del presidente con el recibo de la carta que escribe Forge. El programa de entrega, su comprobación de bolsa y su marca de recompensa única siguen siendo los de la campaña integrada. La configuración local I_EXP_SHARE_ITEM=GEN5 clasifica Repartir Experiencia como objeto equipado. Su entrada se añade al final del perfil de mochila y los perfiles anteriores conservan sus huellas y límites.

El recorrido principal hasta la Medalla Puño y Destello está disponible. El cierre de fidelidad conserva explícitamente las tablas salvajes de Cueva Granito y los movimientos exactos de algunos equipos como deuda de perfiles y efectos del combate congelado. Los servicios del Salón de Azuliza requieren el arte de los actores GIRL_2 y PSYCHIC_M y las operaciones de tendencia y cuadros de Easy Chat. Quedan por completar la presentación visual de curación, las pistas de Azuliza, navegación y Aqua con sus bancos correspondientes, los servicios opcionales de PokéNav, otros interiores secundarios y la rama anticipada de Ruta 109–Portual. No se abre el tercer gimnasio.


La distribución instalada de Windows volvió a pasar la caída, el movimiento y el guardado y recarga en B2F. La prueba de Devon comenzó desde Continuar, abrió la audiencia al subir al tercer piso, recibió la carta, la entregó a Máximo y comprobó la negativa antes de la entrega, la recompensa única al regresar y el equipamiento. La prueba preparó la posición de los tramos separados en una partida privada. Studio validó la edición, deshacer, rehacer, guardado, reapertura y empaquetado de una copia de B1F. La CLI instalada reconstruyó el proyecto. Se conservaron las DLL previas de Emerald.Battle en cada distribución.


### Curación animada en Azuliza

El Centro Pokémon configura la enfermera local en la acción `healParty`. Al aceptar, el motor coloca una Poké Ball por integrante elegible, reproduce la fanfarria, hace parpadear el monitor y espera a que termine la secuencia antes de recuperar al equipo. La presentación se ancla al mostrador del mapa. Cancelar deja los PS y la escena intactos. Los Centros históricos conservan sus guiones y la acción sin enfermera mantiene la curación directa.

El recorrido privado entra desde la puerta habitual de Azuliza, cancela una vez, comprueba las dos fases visibles y la restauración de PS, y sale de nuevo a Azuliza. Se verificó la edición y el empaquetado de una copia del mapa en Forge Studio y el empaquetado desde CLI.


### Salón de Azuliza

La receta local acepta `--hall-source` con la raíz de referencia aportada. Compila el mapa y los once programas de interacción mediante los importadores existentes y conserva los actores, sus desplazamientos, el orden de los portales y la geometría. El paquete adapta la sala registrada y permite la conexión bidireccional explícita al pueblo nativo, comprobando el índice de cada portal original. Los gráficos se materializan localmente con las tablas y paletas verificadas. Se reutiliza el estado diario persistente de tendencias, con lectura de la frase y selección de las conversaciones y del cuadro.

Se comprobó la entrada desde el pueblo, dos conversaciones, la lectura del cuadro y la salida por el portal direccional. La MT36 conserva su condición de acceso posterior a la quinta medalla. Su programa queda disponible y el objeto se incluye en el catálogo de MT, pero el actor permanece oculto durante este hito. El editor exterior y las pistas musicales se incorporan en el incremento descrito en la sección siguiente.

Las pruebas privadas de Salón y Centro pasaron también desde Continuar en la distribución instalada de Windows. Se actualizó Forge Studio y la CLI, se verificó la edición y compilación de una copia del Salón y se mantuvo el SHA-256 de Emerald.Battle. La rotación de ambos productos dejó 1,647 GiB en .artifacts.


### Frase de moda y audio de campaña

El actor exterior de Azuliza abre Easy Chat mediante `editTrend`. La acción usa los dos términos del registro diario persistido, conserva la primera propuesta como tendencia principal cuando corresponde y clasifica las demás usando los campos y el RNG del motor existente. El jugador puede cancelar y proponer una frase nueva. El Salón y su pintura consultan el mismo estado diario. La primera propuesta, el rechazo de duplicados y la clasificación posterior se comprueban en pruebas enfocadas. El recorrido privado entra por Continuar, cancela, selecciona dos palabras por el editor, confirma, entra al Salón, comprueba la misma frase, guarda y recarga.

El materializador musical admite los cinco temas de costa desde la revisión local autorizada. Las tres pistas nuevas son MUS_DEWFORD, MUS_SAILING y MUS_ENCOUNTER_AQUA. Sus bucles se extraen del secuenciador a 44,1 kHz; los dos WAV previos permanecen idénticos. La receta omite `--silent-town` cuando se han preparado las pistas, añade música durante los dos viajes y restaura el fondo en destino. El recorrido privado de Briney comprueba ambas travesías y el de Aqua parte de una partida de prueba situada tras la primera medalla, dispara el robo mediante el movimiento normal y comprueba la restauración musical. Los recursos resultantes permanecen fuera de Git.

El recorrido principal de la segunda medalla está disponible desde la campaña habitual. La deuda de fidelidad no resuelta se mantiene identificada: tablas de encuentros de Cueva Granito y perfiles de equipos que dependen de Emerald.Battle, ejecución de dobles, interfaces completas de contactos y llamadas PokéNav, servicios secundarios de interiores y la rama anticipada de Portual. El material de la cueva no se modifica para simular combates compatibles. No se inicia la tercera medalla.

La distribución habitual de Windows pasó dewford-trend y dewford-trend-reload desde Continuar, y dewford-music y aqua-music con los guardados privados preparados para cada recorrido. Se verificaron la propuesta y su persistencia, ambas travesías, los bucles musicales y la restauración del tema de mapa tras Aqua. Las pruebas usaron un escritorio Win32 privado y audio Dummy. La escucha por los altavoces queda pendiente de una prueba manual. Studio completó la edición y reapertura de una copia del Salón y la CLI instalada volvió a empaquetarla. Se mantuvo el SHA-256 de Emerald.Battle y la rotación de respaldos dejó 1,648 GiB en .artifacts.
