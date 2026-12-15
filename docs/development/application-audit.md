# Emerald.Application en la solución

Base de comparación [8f07b659d](https://github.com/znrxdev/pokeemerald-definitive/tree/8f07b659d/src/Emerald.Application). Para depurar, abre [la solución](../../PokemonEmeraldDefinitive.slnx) y sigue las carpetas del [proyecto](../../src/Emerald.Application). Se mantiene el espacio de nombres Emerald.Application. Los cambios de nombres de la API C# exigen recompilar los consumidores. El formato de partida conserva sus versiones.

## Inventario reproducible

Se contó el árbol versionado, sin bin ni obj. Las 215 entradas iniciales de primer nivel eran 213 archivos C#, el proyecto y Playtests. El recuento de Roslyn incluye tipos de primer nivel por nombre con sus parciales reunidos. Para métodos se cuentan declaraciones explícitamente públicas, incluidos los tipos internos, sin constructores ni accesores generados.

| Medida | Base | Actual |
| --- | ---: | ---: |
| C# recursivo | 218 | 211 |
| C# en la raíz | 213 | 2 |
| Tipos de primer nivel | 418 | 418 |
| Clases distintas | 144 | 144 |
| Records de referencia / records struct / enums | 217 / 19 / 38 | 217 / 19 / 38 |
| Métodos públicos declarados | 544 | 543 |
| Familias parciales / declaraciones adicionales | 16 / 85 | 16 / 77 |
| JSON generados / manifiestos de presentación | 28 / 4 | 23 / 4 |
| JSON enlazados en Data | 0 | 27 |
| Referencias de proyecto explícitas | 4 | 3 |

La raíz contiene AssemblyInfo y ApplicationData. Se retiró de Application el adaptador de mapas, se incorporó el lector de recursos, se reunieron cinco pares de fragmentos de menú y se integraron los contratos de entrada InteriorStartupState y NewGameInitialization en NewGameSessionFactory. Los dos contratos siguen disponibles. Las propiedades PcItems, CampaignServices y NewGameTrace se declaran junto al estado que las posee. La curación de equipo y cajas permanece con ese estado. Los archivos de servicios, objetos y creación de partida dejaron de declarar fragmentos de ApplicationGameState para esas operaciones.

## Matriz de navegación y responsabilidades

| Carpeta | Archivos | Métodos públicos | Operación y frontera |
| --- | ---: | ---: | --- |
| Campaign | 13 | 32 | Identidad, estado diario, entregas, servicios e inventario. Core aplica las reglas de propiedad y capacidad. |
| Persistence | 23 | 11 | GameLaunchStorage, GameSaveStore, captura y reconstrucción de TraversalSession, validación y códecs. |
| Frontend | 6 | 38 | Preferencias, nueva partida, secuencia de entrada, camión y ajuste del reloj. BootHost crea o recupera la sesión. |
| Menus | 37 | 79 | Selección, confirmación, cantidad, compra, venta, PC, resumen, Pokédex y aprendizaje. La vista entrega datos a Godot. |
| Events | 28 | 87 | Interacción, cámara, servicios de guion, elección y apodo, condiciones de entrenador y ciclo de mapa. |
| Traversal | 28 | 72 | Movimiento, ocupación, seguidores, transferencias, Surf, reloj, encuentros, derrota y enlace con Forge. |
| Battles | 11 | 36 | Comandos de entrenador y salvajes, bolsa, equipo, captura y tutorial. Battle resuelve turnos, efectos y RNG de combate. |
| Evolution | 5 | 23 | Lote posterior al combate, escena, aprendizaje y contratos de presentación. |
| Presentation/Battle y Presentation/Field | 39 y 8 | 111 y 22 | Instantáneas, animaciones, tarjetas, EXP, sonidos solicitados, bayas y curación sin objetos Godot. |
| Development y Playtests | 6 y 5 | 24 y 8 | Preparación y nombres de escenarios, textos y reproducciones de recorridos existentes. |

### Dirección de dependencias

Application referencia Core, Battle y World. Content llega a través de World y se usa directamente en AuthoredTrainerParty, CinematicCameraSession y GameLaunchStorage. Ni Studio ni la CLI participan en el arranque del juego. Forge.Core y Godot consumen Application. En pruebas, Application.Tests, Events.Tests, Movement.Tests, Poc.Tests, Traversal.Tests y Warps.Tests referencian la capa directamente. Studio y CLI la consumen mediante Forge.Core. Los cuatro manifiestos de Godot son entradas de compilación de datos, sin referencia a su ensamblado.

[ImportedWorldAdapter](../../src/Emerald.MapImport/ImportedWorldAdapter.cs) era el único consumidor de ImportedMap en Application. Ahora MapImport depende de Core y World para producir WorldMap y validar parcelas, geometría, identidades y atributos. Forge.Core y los arneses que adaptan mapas declaran su dependencia. Godot ya la tenía. TerrainRules.ParseDirection comparte la interpretación de los cuatro sentidos con ProjectWorldExtensions, que trabaja con WorldMap. Así se evita que una sesión necesite importar un mapa para comprobar una conexión. La extracción del adaptador traslada esas dependencias a las herramientas que distribuyen MapImport.

### Familias parciales

ApplicationGameState pasa de diez declaraciones a siete y CampaignMenuSession de diecinueve a catorce. Se conservan TraversalSession (26), SourceSceneSpecials (11), WorldEventSession (9), CampaignItemServices (4), PokedexSession y DeveloperText (3 cada una). AuthoredPartyEvents, BattleVisualPlayback, CaptureVisual, EncounterBattleSession, EncounterBattleMenu, SourcePcUi, SourcePcVisualRules y SourceWallyPresentation tienen dos cada una. Se cuentan también las declaraciones en archivos compartidos de persistencia, eventos o presentación.

La nomenclatura usa CampaignItemServices, CampaignMenuSession, CampaignPokemonSummary, PokedexSession, BattleExperiencePlayback, EncounterBattleMenu y SourceFieldItemUse. Se quitaron los números de incremento de tipos, métodos, miembros y archivos. Se mantuvieron las versiones de esquema, Route103, SHA-256, símbolos pertenecientes a World, Battle y Core y las cadenas compartidas con scripts, páginas y pruebas. El prefijo Source identifica comportamientos y recursos de la adaptación histórica. No se renombraron las claves de los guiones por coincidencia con nombres C#.

## Propiedad y duración del estado

| Propietario | Quién lo crea y quién lo usa | Límite de restauración |
| --- | --- | --- |
| `TraversalSession` | La creación de partida y la carga construyen la sesión. El host envía órdenes y lee instantáneas. La sesión coordina desplazamientos, transiciones, regreso del combate y bloqueo del guardado. | Reconstruye una sesión candidata con el catálogo de mapas vigente. La entrada estable restaura actores, mundo, escena y ciclo de mapa sin repetir la llegada. |
| `ApplicationGameState` | La sesión comparte equipo, inventario, dinero, identidad y generador aleatorio con los casos de uso. Core conserva las reglas de cada modelo. La propiedad de equipo de la sesión devuelve el mismo equipo. | Para revertir un combate conserva miembros y movimientos, posición activa, RNG, inventario, almacenamiento y adquisiciones. Restaura los contenedores existentes para mantener las referencias de menús y eventos. |
| `CampaignServicesStateOwner` | Los servicios de campaña reúnen el PC, la caja actual, nombres y fondos, Walda, buzón, perfil de frases, cuestionario y adquisiciones. Comparten el equipo de la partida. | El guardado lleva valores y posiciones. Al restaurar se validan dimensiones y metadatos de cajas antes de exponer el servicio. |
| `CampaignAcquisitionState` | La campaña nueva empieza con historial conocido. La entrega de la Pokédex concede acceso y actualiza los indicadores de enlace. | Un historial antiguo desconocido sigue siendo desconocido. La restauración coteja la obtención en el mundo, la Pokédex cuando existe y los indicadores de enlace. |
| `CampaignDailyState` | La inicialización consume el RNG en orden para tendencias, lotería y semilla diaria. Conserva semilla, ciclo de clima y tendencias. | La carga valida los valores recibidos. La televisión tiene contrato propio. El reloj de escena y la última actualización de bayas tienen ciclos distintos. |
| `WorldEventSession` | Vincula la ejecución activa con diálogo, reloj, movimiento programado, cámara, efectos y servicios de campaña. El intérprete de World conserva la fase de la ejecución. | Las confirmaciones identifican ejecución y revisión. Una interacción suspendida conserva el control hasta su continuación o cancelación. El guardado exige una escena asentada. |

Se eliminó del punto de recuperación del combate la copia de cantidades por ID. El único `InventoryCheckpoint` obligatorio incluye el orden y las pilas físicas. Dos pilas del mismo objeto podían dar el mismo total con distribuciones distintas. `CampaignTransactionTests` distingue esas distribuciones y comprueba que se conserve la instancia del inventario.

## Persistencia y compatibilidad

1. `SaveBlockedReason` impide guardar o cargar durante movimiento, cambio de mapa, evento, combate, evolución y devolución pendiente de la entrada. La captura de dominio recoge el mundo, sus actores y el estado de juego. `GameSaveValidation` comprueba su coherencia con el catálogo.
2. La codificación elige la base según los datos disponibles y añade las extensiones opcionales en orden de esquema. Captura la base antes de consultar la marca temporal de las bayas. Así el crecimiento y la marca corresponden a la misma actualización. Equipo y PC se enumeran juntos una vez para V15 y V16. Se valida cada miembro y se exige una personalidad única entre ambos.
3. `GameSaveJson.Digest` calcula SHA-256 sobre la representación tipada de cada estado con las opciones originales de JSON. El cambio concentra el cálculo que repetían los códecs. La versión, la cadena de compatibilidad y los nombres de propiedades persistentes siguen definiendo cómo leer cada archivo.
4. `GameSaveStore` bloquea la ranura y comprueba la revisión confirmada cuando se proporciona. Escribe y vacía un temporal local, vuelve a leer los bytes y construye una candidata sin adelantar las bayas antes de publicar. En Windows el reemplazo se limita a NTFS local.
5. La lectura limita tamaño y profundidad, rechaza claves duplicadas, formas incompatibles y errores de integridad. La conversión reconstruye una candidata independiente. Solo la carga satisfactoria la ofrece al host. Un fallo deja intacta la sesión que pidió la carga.

| Esquema | Datos que justifican conservarlo |
| --- | --- |
| V1 | Equipo, movimientos y PP, estado, objetos, dinero, RNG, mundo y actores. |
| V2 | Dos compatibilidades distinguen identidad del entrenador y campaña con escena, reloj y contrato de RNG. |
| V3 | Procedencia, orden de mochila, posiciones del PC y metadatos de cajas. Se leen las variantes original y con fondo de Walda. |
| V4 y V5 | Historial de adquisiciones e indicadores de enlace, luego pilas físicas. |
| V6 a V9 | Parcelas y reloj de campaña, preferencias de Pokédex, perfil de frases y correo escrito de equipo y buzón. |
| V10 a V14 | Objeto registrado, precisión temporal de bayas, cuestionario, datos diarios y televisión. |
| V15 y V16 | Posición explícita de habilidad y máscara de posiciones conocidas por personalidad. La máscara restaurada debe ser compatible y no puede ampliar las posibilidades ya conocidas. |
| V17 | Personalidad del seguidor sobre una base anterior. Debe corresponder a un miembro del equipo. |

El nombre de ranura `gamesave-v1.json` es independiente de la versión almacenada. Al recuperar la mochila se coteja el orden de campaña con el conjunto de objetos y se suministran perfil y pilas a `InventoryState.FromCheckpoint`. Core conserva los límites de los tres perfiles históricos de 806, 808 y 809 entradas. La ausencia de un dato admitida por un contrato antiguo se distingue de una propiedad arbitraria fuera del esquema.

`GameLaunchStorage` resuelve las rutas personales, el espacio de desarrollo y los paquetes de Forge separados por ID. Las pruebas pueden redirigir guardados y preferencias a directorios temporales. El permiso de desarrollo dura un proceso en Godot. El cambio explícito de escenario conserva la partida personal en memoria. Abrir el menú sobre una partida mantiene sus rutas.

## Menús y operaciones con objetos

Los 19 fragmentos de `CampaignMenuSession` pasan a 14. Los objetos clave se integran con objetos de campo, el buzón con el correo, el acceso de campo con la Pokédex, la salida del almacenamiento con el PC y la retirada con las opciones de caja. Cada par compartía selección o retorno. El movimiento en grupo, los objetos del almacenamiento, la liberación, el resumen y el recordador mantienen recorridos propios.

Las pruebas de cancelación desde cantidad y confirmación vuelven a abrir la compra y rechazan la revisión anterior antes de cobrar una sola unidad. La transacción de objetos reúne acción, posición, máximo y cantidad durante la selección, confirmación y aviso. Volver a la lista descarta la transacción. Compra, venta, depósito, retirada y descarte comparten el ajuste de cantidad y el despacho al servicio. El menú mantiene los textos, el sonido y el regreso a la lista. `CampaignItemServices` comprueba bolsillo, objeto, posición y cantidad antes de descartar una pila. Una selección reemplazada o una cantidad cero dejan la mochila intacta. Las reglas de capacidad y la mutación de pilas siguen en Core.

## Adaptación histórica y autoría nativa

El montaje de Godot obtiene los ID de historias de los paquetes activos y las entradas de transición sustituidas. `HistoricalCampaign.Load` omite el documento marcado con `fallbackForStory` cuando se ha instalado esa historia. También filtra eventos sustituidos por ID en lotes compartidos. El respaldo `oldale-employee008.json` sigue siendo necesario al cargar sin la historia nativa `OldaleTown_EventScript_MartEmployee`. El resto del lote conserva sus consumidores.

`ProjectPokemonCenters.Bind` resuelve las asignaciones de centros y aporta eventos y scripts de mapa. El mantenimiento de plantas superiores aporta otro suplemento. `NativeWorldAdapter` integra los paquetes con el catálogo. Ambas procedencias llegan a `EventContentCatalog` y a operaciones `EventOperation` que ejecuta `EventScriptExecutor` con los servicios de `WorldEventSession`.

| Límite conservado | Consumidor y motivo |
| --- | --- |
| `SourceSceneSpecials` | Los programas históricos solicitan servicios de bayas, regalos, objetos del suelo, frases, cuestionario, mapa regional, repelentes, Surf, televisión y tutorial de Wally. Los fragmentos agrupan las convenciones y continuaciones específicas del guion. |
| `AuthoredPartyEvents` | Los eventos declarativos usan el equipo activo. La entrega y el apodo de un Pokémon comparten la identidad registrada en la variable de recibo. |
| `EventProductCommands` | La activación confirma el diálogo vigente o intenta interactuar. Evita duplicar el sonido de selección cuando el guion ya lo solicita. |
| `ProjectWorldExtensions` | Las extensiones de campaña validan mapas, conexiones recíprocas, desplazamientos y destino sustituido antes de aplicar enlaces. |

Quedan como dependencias específicas de campaña las asignaciones de centros, las excepciones de sonido por ID de guion y los servicios históricos aún invocados. Su traslado a perfiles declarativos requiere cotejar consumidores de paquetes anteriores y recorridos sin sustitución nativa.


## Transiciones, presentación y entrada

[TraversalSession](../../src/Emerald.Application/Traversal/TraversalSession.cs) arbitra entradas de campo y comparte WorldState con WorldEventSession. La navegación y la reserva de casillas siguen en World. La presentación de actores puede conservar un actor de una escena sobre terreno local bloqueado hasta que el scheduler le devuelva una posición ocupable. El movimiento ambiental, las órdenes de escena y la cámara conservan relojes y destinos distintos. MapLifecycleSession controla la entrada al mapa. SourceFieldEffectSession mantiene los efectos pendientes. No se añadió un intérprete paralelo.

La sesión de combate entrega sus resultados a BattleVisualPlayback y espera la confirmación correspondiente. [EvolutionTransition](../../src/Emerald.Application/Traversal/TraversalSession.Evolution.cs) agrupa lote, continuación, procedencia y vista final del encuentro. La propiedad de entrada y la vista salvaje se derivan de la transición pendiente. Un lote ya completo deja continuar de inmediato. Al terminar se libera el control antes de invocar la continuación. Al abortar una batalla de evento se descarta la transición y se restaura el punto de recuperación sin ejecutar la continuación. El entrenamiento de desarrollo conserva la fase de aprendizaje anterior al lote. Las pruebas de batalla nativa comprueban que ni el resultado ni el dueño de entrada sobreviven al cierre.

BattleVisual, CaptureVisual, BattleCardData, BattleExperiencePlayback y los perfiles Source describen secuencias, cuadros, posiciones y solicitudes de sonido que también consumen las pruebas sin GPU. Godot recibe entrada, reproduce audio y dibuja. No se cambiaron tiempos, curvas o velocidades. El nombre Terrain sustituye a Terrain002 en C#. La propiedad JSON de la instantánea sigue siendo `Terrain002` y se omite para hierba. Se declararon las claves de las instantáneas de combate y las claves `abilitySlots105` y `abilityKnowledge107` de V15 y V16 de forma explícita. La prueba de terreno falló en agua y estanque al cambiar el nombre interno, y pasó con el contrato explícito sin cambiar las expectativas.

## Datos y consumidores

[Emerald.Application.csproj](../../src/Emerald.Application/Emerald.Application.csproj) usa un Link por archivo externo en Data, sin subcarpetas. Cada LogicalName combina `Emerald.Application.Data.` y el nombre visible. El [lector común](../../src/Emerald.Application/ApplicationData.cs) resuelve el flujo en el ensamblado de Application. Los lectores particulares conservan las validaciones de esquema, rangos y cobertura. La antigua clave de hábitat bajo Emerald.Core.Data no era una clave de guardado y se sustituyó junto a su consumidor.

| JSON en Data (sin extensión) | Consumidor y decisión |
| --- | --- |
| land-encounters, water-encounters | LandWildEncounter mantiene las tablas de tierra y agua. Unir gráficos de especies no incorpora encuentros. |
| summary-metadata, move-relearner-ui, field-item-text | Resumen, recordador y objetos de campo conservan catálogos separados por contrato. |
| pc-ui, storage-messages, storage-release | Pantallas, sustitución de textos y restricciones de liberación tienen validaciones distintas. |
| region-map-opening, pokedex-habitat | El mapa regional y la distribución de especies dependen de la campaña y del progreso. |
| battle-species, battle-appearance | Especies, sonidos, recursos de vista y variantes. Se usan también al capturar, consultar el resumen y gestionar cajas. |
| wally-presentation, battle-faint, knockout-reactions, front-frame-tracks, trainer-intro, send-out | Tutorial, debilitamiento, reacción, animación frontal, presentación de entrenador y salida se conservan por separado. |
| bounce-presentation, water-intro-presentation, surf-attack | Secuencias específicas de vuelo y agua que reproduce la presentación del combate. |
| whiteout-rules, whiteout-reset | La pérdida económica y la recuperación del mundo tienen propietarios y datos distintos. |
| evolution-scene, evolution-consumers-cocoons, evolution-consumers-adults, ability-popup | Manifiestos vinculados a los árboles EvolutionOriginal105, EvolutionAdults107 y AbilityOriginal106 de Godot. Mantienen su ubicación por las rutas relativas, los importadores y las comprobaciones de integridad. |

Los 23 JSON físicos de data/generated proceden de 28. Veintiún cambios son renombres con los mismos bytes. Para reproducir las dos uniones desde Git se toma el campo Species de cada documento de la base en este orden y se conserva la secuencia de las filas.

- Especies reúne battle-species-002, battle-water-species-002, battle-evolution-species-105 y battle-evolution-species-107. Son 6 + 5 + 2 + 2 filas. La clave es la especie.
- Apariencia reúne battle-appearance-002, battle-evolution-appearance-105 y battle-evolution-appearance-107. Son 49 + 4 + 8 filas. La clave combina especie, lado y variante femenina. Se prefiere la variante específica cuando existe y se conserva la variante general de respaldo.

Sources conserva los metadatos de cada origen, los ID únicos ordenados y OriginalSha256 de los bytes originales. Los dos manifiestos de consumidores apuntan a las nuevas huellas. Se cotejaron las proyecciones públicas con la base, 173 pares de recurso y huella, los dos vínculos al manifiesto base y cuatro entradas de catálogos. [ApplicationDataTests](../../tests/Emerald.Application.Tests/ApplicationDataTests.cs) recorre los nombres reales del ensamblado, abre cada JSON y verifica proyecciones y manifiestos. MSBuild resolvió 27 rutas físicas distintas, todas presentes y con el enlace previsto. Se abrieron las tres copias de Emerald.Application.dll distribuidas con juego, Studio y CLI. Sus 81 flujos coinciden por SHA-256 con los Include de MSBuild. Los ensamblados referencian Core, Battle, World y Content sin referencia a MapImport.

No se encontró un generador o importador versionado que escribiera las rutas retiradas. La reproducción cubre las proyecciones de Git. Los extractores originales desde las fuentes externas no están en el repositorio. La integración no incorpora activos gráficos nuevos. Los archivos de preferencias, las siete ranuras dev-*.json, gamesave-v1.json y world.json de Forge son archivos de usuario. Las rutas data/maps de las instantáneas expresan procedencia. Los mapas, paquetes, guiones, manifiestos de actores y texto de proyecto llegan a través de los contratos del host y World.

## Límites de esta entrega

- Quedan pendientes perfiles por campaña para hábitats, encuentros, centros y recursos de presentación. Las referencias físicas de los cuatro manifiestos mantienen una dependencia de compilación del árbol de recursos del host.
- Las páginas de menú y los identificadores de servicios aún se comparten como cadenas con Godot y los adaptadores. Su tipado completo exigiría cambiar a la vez las entradas, las vistas y las pruebas de esos consumidores.
- TraversalSession y WorldEventSession siguen siendo coordinadores grandes. La siguiente extracción debe demostrar que conserva cancelación, devolución de entrada, guardado y ocupación en los dos orígenes de contenido. No se modificó el motor de resolución de turnos ni se migraron escenas.

## Verificación

**Compilación y pruebas automatizadas.** Con .NET 10 y destino net8.0 se compiló PokemonEmeraldDefinitive.slnx en Release y Debug sin errores ni advertencias. La ejecución de `dotnet test PokemonEmeraldDefinitive.slnx -c Release --no-build` dio 197 casos de Core, 1.838 de Battle y 2.200 de Application correctos. Total de 4.235, cero fallos y la omisión previa de BattleDamageParityTests.MatchesIndependentCReferenceVectors. No se modificó esa expectativa. Los arneses de consola de la solución no forman parte del recuento xUnit.

La cobertura incluye lecturas antiguas, errores de forma e integridad, inventario y PC, adquisición, aprendizaje, evolución, capturas, devoluciones de control, navegación, eventos nativos e históricos y progreso. Route103Campaign001Tests recorre ambos protagonistas y los tres iniciales, con una variante de derrota. Las pruebas de Ruta 102, Petalburg y Scott se ejecutaron en la suite. El alcance gráfico se detalla por separado.

**Sin ventana.** La CLI publicada recompiló hoenn.json con los adaptadores de campaña. Godot .NET 4.7.2 exportó ambos proyectos en modo headless con audio Dummy. La compilación adicional en Debug identificó referencias en bloques condicionales que se actualizaron para las herramientas de diagnóstico. Se cotejó con Roslyn la secuencia de tokens activos de Release de los 43 archivos condicionales antes y después de ese ajuste.

**Ejecutables gráficos.** Se ejecutaron las exportaciones de Windows con tools/run_private_godot.py en escritorios Win32 privados e inactivos, audio Dummy, entrada interna y directorios temporales. Se usaron copias de pruebas de la entrega de Core. Cada recorrido se inició desde la entrada normal del ejecutable.

- Desde copias de guardados anteriores se comprobaron el rescate con Treecko y apodo, la recarga del inicial y la entrega de la Pokédex. En una segunda secuencia se siguió con la misma ranura desde el inicial, pasando por entrenamiento salvaje, curación, rival de Ruta 103 y laboratorio hasta recargar con la Pokédex. El primer intento agotó los 310 segundos durante el entrenamiento. La repetición con un límite de 1.200 segundos completó el recorrido sin alterar el progreso ni omitir combates. En Oldale se probaron negativa y curación, compra de dos pociones, venta de una y recarga. Se usó la partida del rescate con 3.000, porque el estado posterior al rival incluye la recompensa y no cumple el saldo inicial de la prueba. En Férrica se preparó la posición exterior y se recorrieron las puertas, la curación, la tienda, el guardado y la salida tras recargar.
- Developer Mode ignoró la preferencia antigua activada. Con un marco personal distinto al del escenario se verificaron desbloqueo, edición de equipo, progreso sin guardar, apertura y salida del escenario, restauración de la misma sesión, desactivación, reinicio y recuperación ante un escenario ilegible. Con preferencias idénticas la prueba no distingue los dos perfiles.
- En battle-lifecycle se completaron victoria, subida de nivel y huida. evolution-battle comprobó la entrega de control entre los mensajes del resultado y la evolución.
- Studio editó una copia del evento de entrega de la Pokédex en NorthRoutes, guardó, reabrió y compiló. La CLI aplicó a otra copia el mismo cambio de activación a 6. Los archivos forge-package.json resultaron idénticos byte por byte.

La comprobación gráfica fue selectiva en las extensiones y variantes de menú. Esta auditoría tampoco acredita la reproducción de los extractores externos ni la compatibilidad binaria con herramientas ajenas a la solución.
