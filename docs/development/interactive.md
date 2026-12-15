# Escenas interactivas y rescate

## Preguntas en Forge

En **Events → Edit events…**, añade **Choice** y escribe la pregunta. Cada opción tiene un ID estable, una etiqueta y su propia lista de acciones. Se permiten de dos a cinco opciones. La primera aparece seleccionada al abrirse el menú. Asigna **Cancel option** a la respuesta de rechazo o déjala vacía para una selección obligatoria. Tras elegir, el evento ejecuta solo esa rama y continúa con la acción siguiente. La elección es temporal. Una acción explícita de la rama puede guardar progreso.

Creekside usa la elección dentro del requisito de posesión de una poción. **Yes** intenta retirar la unidad y concede la recompensa. **No** y **Cancel** mantienen el inventario y el progreso. Si la recompensa no cabe, queda pendiente para un diálogo posterior. La CLI usa rutas `option:<id>` para editar ramas aunque se reordenen. Véase [autoría compartida](cli-conditions.md).

Para depurar, sigue `NativeWorldAdapter.LowerChoice`, `WorldEventSession.SelectAuthoredChoice` y la reanudación de `EventOpCode.Choice`. El texto se confirma antes de ceder el control al menú. La revisión invalida las confirmaciones anteriores. La ventana pertenece al mismo evento y bloquea movimiento y guardado hasta resolverlo.

## Selección y combate para escenas propias

En **Events → Edit events…**, añade **Choose Pokémon**. Configura entre uno y tres candidatos con especie y nivel. Cada candidato tiene un ID para su rama. La selección no cambia el equipo ni crea un encuentro. Puedes usar la rama para llamar a **Give Pokémon**, preparar un **Wild battle**, mostrar diálogo o continuar otro recorrido. Activa **Allow cancellation** para ejecutar una rama al salir del selector. En JSON, una rama `ifCancelled: []` permite cancelar y continuar.

**Wild battle** solicita un combate individual en el motor habitual. Configura especie, nivel, permisos de captura y escape. La escena espera hasta que concluyen los resultados, la experiencia y los cambios de equipo que correspondan. Entra en las ramas **Victory**, **Escape** o **Capture** para continuar el evento. Por defecto, la derrota solicita la recuperación normal del juego. Desactiva **Use standard defeat recovery** para definir una rama **Defeat** y preparar la recuperación que corresponda a tu escena. La captura respeta los requisitos de campaña cuando están activos.

En CLI usa `catalog contracts` para consultar los campos, `map put-event` para editar la definición y `map event` para comprobarla. Para editar diálogos de ramas usa `option:<id>`, `ifCancelled`, `onWin`, `onLoss`, `onEscape`, `onOpponentFlee` y `onCapture` en la ruta de acciones.

Al depurar, sigue `EventPokemonSelectionSession.Submit`, `EventWildBattlePlan.ContinueAt` y `TraversalSession.FinishAuthoredWildBattle`. La selección es temporal. Un Pokémon entregado por un recibo existente sigue siendo el mismo miembro del equipo al combatir y recibir un apodo desde ese recibo.

## Persecución y mochila de Ruta 101

Abre [NorthRoutes](../../content/authored/maps/NorthRoutes/project.json) y elige **Route101 → Events → Edit events…**. Los dos eventos son programas nativos. La [persecución](data-driven.md) conserva los dos disparadores, coordina las rutas y deja el estado en 2.

En `Route101_EventScript_BirchsBag`, la condición de estado, el equipo vacío y el recibo protegen la entrega. **Choose Pokémon** abre la opción central (`initialSelection` empieza en cero). Sin `ifCancelled` se permite rechazar la confirmación y volver a elegir. Las ramas asignan 0, 1 o 2 a `VAR_STARTER_MON` para Treecko, Torchic y Mudkip respectivamente. Cada rama usa **Give Pokémon** con el mismo recibo `first-partner`. La personalidad guardada permite identificar al miembro del equipo durante el encuentro y después de cargar.

**Wild battle** usa las recompensas ordinarias. `firstBattle` conserva el perfil inicial de críticos y la elección aleatoria de movimiento. `fleeOnLowPlayerHp` comprueba el umbral de PS del jugador antes del ataque. Los permisos `allowBag`, `allowPartySwitch`, `allowCapture` y `allowEscape` son independientes salvo que capturar requiere mochila. El cambio forzoso conserva la prioridad. Si se omite `onOpponentFlee`, la huida del oponente usa `onEscape`. Una lista vacía permite seguir sin ejecutar esa rama compartida.

En la mochila, `onLoss: []` devuelve la derrota a la misma continuación que la victoria y la huida del oponente. La escena recupera al equipo, actualiza las variables y termina con `campaignWarp`. Esta salida de campaña usa el traslado y la espera existentes para entregar el control al mapa del laboratorio. NorthRoutes aporta los programas de llegada y progresión.

Para depurar, sigue `NativeWorldAdapter.LowerPokemonSelection`, `PartyAcquisition`, `TraversalSession.AuthoredWildBattle` y `EventWildBattlePlan.ContinueAt`. La carga integrada descarta ambos programas anteriores de los lotes en memoria. Los proyectos que aún especifican `chooseStarter` o la escena vinculada conservan su adaptador y la presentación anterior.

## Laboratorio

Abre **NorthRoutes → LittlerootTown_ProfessorBirchsLab → Events**. El campo **Activation** de cada evento vincula una fase y una igualdad sobre una variable declarada. En la CLI, lee el evento con `map event`, modifica `story.activation` y guarda con `map put-event`. La campaña conserva el orden de los demás disparadores. Al restaurar una entrada ya asentada se omite la cola de llegada.

| Fase | VAR_BIRCH_LAB_STATE | Programa y resultado |
| --- | --- | --- |
| `warp` | 2 | `SetPlayerPosForReceiveStarter` orienta al jugador tras el traslado. |
| `frame` | 2 | `GiveStarterEvent` reconoce al inicial, ofrece el apodo y espera la aceptación de la visita al rival. Avanza a 3. |
| `frame` | 4 | `GivePokedexEvent` incluye la secuencia interna `GivePokedex`. Conserva los registros previos y entrega cinco Poké Balls con el recibo `story:birch-poke-balls`. Avanza a 5. |

El rival de Ruta 103 habilita el estado 4. La transición del laboratorio escoge los gráficos del rival según el protagonista. El ayudante y el rival conservan sus interacciones vinculadas.

- `givePokemon` emite recibos locales. `campaignMessage.speciesReceipt`, `nicknamePokemon.receipt` y `hasReceivedPokemon.receipt` admiten un ID local o `proyecto:recibo`. El laboratorio lee `campaign-route101:first-partner`. El mensaje prepara `STR_VAR_1` con la especie del miembro identificado por personalidad. Para partidas antiguas, `recoverSoleMember` permite recuperar un recibo ausente únicamente con un miembro propio que no sea huevo.
- En `choice`, `textId` enlaza el catálogo y `yesNo` usa el selector compartido. `repeatOption` vuelve a esperar una decisión con el texto opcional `repeatTextId`. El apodo usa la misma sesión de entrada de nombre de la campaña.
- `fanfare` toma un ID de pista registrado y `waitFanfare` espera su fin. `unlockPokedex` reutiliza la adquisición de campaña. Una rama `ifFull` que comienza con `campaignMessage` sustituye el aviso genérico del regalo.

Para reproducir en el escritorio privado, añade `--lab-events` a `--forge-studio-starter-proof=<project.json absoluto>`. La copia cambia el disparador de 4 a 6 y compila tras reabrir. En el juego, usa `--wild-campaign-validation=lab` desde una partida temporal de Ruta 103 en estado 4 sin Poké Balls y después `--wild-campaign-validation=loaded` con la misma sesión.

## Dependencias de Campaign Ready

Ejecuta `python -B tools/forge/campaign_capabilities.py` para listar las operaciones de los lotes declarados por `Events/campaign.json`. Identifica 204 programas preparados y 16 entradas sin programa en esta revisión. El inventario cuenta el programa efectivo de cada ID antes del montaje. Distingue instrucciones sin implementar y operaciones especiales. Para comprobar equivalencia aún hacen falta el montaje y una prueba jugable.

| Familia | Situación comprobada |
| --- | --- |
| Preguntas y ramas | Elecciones nativas con varias opciones. Condiciones, entregas de objetos y acciones posteriores usan las mismas ramas. |
| Selección de Pokémon | El selector nativo admite hasta tres candidatos configurables y espera una rama. NorthRoutes usa el selector genérico, sus ramas y un encuentro configurable. |
| Entrega, apodo y equipo | Acciones nativas para regalar y apodar por recibo. Condiciones para tamaño del equipo, especie y entrega previa. |
| Cámara y actores | Panorámica con duración, encuadre o seguimiento de actor y retorno al protagonista. Las acciones admiten actores editables y actores heredados registrados en el mapa de la acción o en el de llegada. |
| Bordes | Colocación en terreno local representado o en la franja transitable de una conexión directa. El arranque nativo de Zigzagoon utiliza una casilla bloqueada y el mapa conserva su colisión. |
| Ciclo de mapa | Transferencia nativa con rama de llegada y callbacks históricos encolados. Las fases nativas de llegada y fotograma comparten la cola de campaña. |
| Combate y progresión | Forge invoca combates salvajes individuales con ramas de resultado, combates de entrenador y campañas compatibles. El rescate utiliza el encuentro salvaje compartido. Forge coordina la entrega de la Pokédex, las fanfarrias y los regalos con recibo. |
| Retiro histórico | El apodo de origen y el nativo comparten una sola sesión de entrada. El montaje excluye la transición y los tres programas sustituidos del laboratorio. Los programas anteriores de persecución y mochila sirven de respaldo para paquetes antiguos. |
| Recursos | Catalogar nuevas hojas direccionales conforme se prepare cada zona. |

NorthRoutes conserva los actores de escena de Ruta 101 como actores heredados. Forge puede referenciarlos por su ID sin cambiar su definición ni asumir que están visibles. La entrada del evento sigue vinculada a los disparadores de coordenadas del mapa; la fase de rescate consulta su variable original. NorthRoutes incluye Ruta 101, Ruta 103 y el laboratorio. La campaña vigente conserva la secuencia de Ruta 101 y la activación del laboratorio. El primer combate de la campaña tiene reglas de encuentro propias. El servicio de campaña ya incorpora al inicial con su identidad y entrenador original antes de la batalla. El laboratorio continúa con esa misma criatura. [Cámara, actores y regalos Pokémon](cinematic-actors.md)
