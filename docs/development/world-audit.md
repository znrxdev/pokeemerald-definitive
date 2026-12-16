# Emerald.World · auditoría del motor de campo

La revisión parte de [2851b30f8](https://github.com/znrxdev/pokeemerald-definitive/tree/2851b30f8eaaf1214370e71ceee8dfdf50bce53a/src/Emerald.World). El [proyecto](../../src/Emerald.World/Emerald.World.csproj) depende de Core y Content. Mantiene el espacio de nombres `Emerald.World`. Application coordina las sesiones y el reloj. MapImport adapta datos hacia World. Godot presenta las poses y las señales. Studio y CLI publican el mismo modelo de contenido.

## Inventario y decisiones

Recuento sintáctico con Roslyn sobre los .cs de Git, sin bin ni obj. Los tipos de primer nivel se cuentan una vez por nombre, agrupando las partes. Los métodos cuentan declaraciones, incluidas sobrecargas, sin constructores, accesores ni funciones locales. La columna de métodos públicos cuenta los que llevan el modificador explícito, incluso dentro de tipos internos.

| Medida | Base | Consolidación |
| --- | ---: | ---: |
| Archivos C# totales | 66 | 76 |
| Archivos C# directamente en la raíz | 64 | 0 |
| Líneas físicas de C# | 8.816 | 9.520 |
| Tipos de primer nivel públicos / internos | 152 / 9 | 150 / 9 |
| Métodos totales / públicos explícitos | 511 / 270 | 584 / 265 |
| Tipos repartidos entre varios archivos | 6 | 8 |
| Contratos operativos de escena en World | 2 | 1 |
| Recursos JSON embebidos | 3 | 3 |

La base tenía dos archivos en Navigation y el resto de los C# en la raíz. El aumento de métodos corresponde sobre todo a la extracción de operaciones del intérprete. Se conserva un solo despacho. El inventario final agrupa cada archivo por la responsabilidad principal de su código.

| Carpeta y archivos | Responsabilidad y decisión |
| --- | --- |
| [State](../../src/Emerald.World/State) · 3 | WorldState, parcelas y limpieza temporal. Se integraron los bits de aterrizaje en sus propietarios. |
| [Persistence](../../src/Emerald.World/Persistence) · 3 | Instantáneas de mundo, actores y escena. Se retiró el puente que construía una escena sin parcelas para restaurar otra. |
| [Navigation](../../src/Emerald.World/Navigation) · 6 | Catálogo, tipos, coordenadas, destinos, Surf y tablas de encuentros. Se mantienen separadas las políticas de terreno y los datos de encuentros. |
| [Objects](../../src/Emerald.World/Objects) · 5 | Definiciones y visibilidad, registro y conexiones, estado individual y orientación ambiental. Se extrajeron registro e instancia de SourceObjectEvents. |
| [Movement](../../src/Emerald.World/Movement) · 7 | Reglas, programa temporal y cinco partes del scheduler. Se centralizaron solicitudes, cálculo de pasos y comprobación de propietario. |
| [Events](../../src/Emerald.World/Events) · 16 | Operaciones, contexto, ejecutor, servicios, condiciones, disparadores, selección y combates. Se retiró la segunda colección de activaciones consumidas. |
| [Campaign](../../src/Emerald.World/Campaign) · 9 | Catálogo de eventos, programa de intercambio, carga histórica, montaje y cinco partes del adaptador de Forge. Se conservan las sustituciones por identificador. |
| [Compilation](../../src/Emerald.World/Compilation) · 21 | Compiladores, restricciones de entrada, importación y traducción de instrucciones históricas. Se integraron verificaciones de macros y compilación de movimiento temporizado. |
| [Scenes](../../src/Emerald.World/Scenes) · 5 | Servicios de escena, reglas, fanfarrias, glifos y resolución de texto de fuente. El acceso a la cabecera de direcciones pasó al compilador. |
| [Data](../../src/Emerald.World/Data) · 1 | WorldData abre recursos embebidos. Cada catálogo valida su esquema y conserva su propia instancia. Visual Studio agrupa aquí los tres enlaces JSON. |

Las ocho clases repartidas son WorldState (7 partes), NativeNpcState (3), NativeObjectRegistry (3), NativeMovementScheduler (5), EventScriptExecutor (7), NativeWorldAdapter (5), NativeSourceControlFlowCompiler (3) y NativeSourceMovementCompiler (2). Los archivos de persistencia contienen las operaciones del propietario correspondiente.

## Propiedad y duración del estado

| Dato | Autoridad | Límite |
| --- | --- | --- |
| Mapa y casilla del jugador, orientación, elevación e identidad de campo | WorldState | WorldPersistentState guarda el estado lógico. TraversalSession conserva el paso en curso. El desplazamiento dibujado pertenece al host. |
| Variables, banderas, recibos de recompensa y de objetos, interacciones consumidas | WorldState | Las colecciones persistentes se capturan en orden estable. ClearTemporaryFieldEventData aplica la limpieza de una entrada real. La restauración de una entrada asentada conserva lo guardado. |
| Eventos de coordenadas | NativeSourceMapTriggerRouter consulta la casilla, la elevación y el valor entero de la variable | Resolver no consume. TryConsume registra la clave existente en WorldState. WorldEventSession controla la repetición por paso. Restaurar una partida cambia la colección que se consulta sin recrear el enrutador. |
| Objetos dinámicos, ocultación y retiradas de guion | WorldState | El registro de NPC mantiene instancias activas y cambios por identidad de mapa y actor. La visibilidad de una escena puede superponerse temporalmente. |
| Pose, ciclo, orientación, movimiento y posición permanente de NPC | NativeObjectRegistry y NativeNpcState | NativeObjectPersistentState guarda instancias estables, cambios de patrón, posiciones y retiradas. Las reservas, posiciones de escena y retenciones al cruzar pertenecen a la ejecución. |
| Metatiles | WorldState | Una sustitución local por nombre se guarda con el mundo. Los cambios de fuente por mapa e ID pertenecen a la escena. EffectiveCell calcula la celda que ven los consumidores. |
| Destino dinámico, reaparición, gráficos, música guardada, origen local de bayas e inicialización | WorldScenePersistentState | La escena valida colecciones, destino, símbolos y metatiles antes de modificar el mundo. |
| Parcelas y tiempo | WorldState posee 128 posiciones. Core valida su crecimiento. Application posee el reloj de campaña | El minuto local inicial admite ausencia. El último instante absoluto conocido se interpreta por separado. Se avanza el tiempo después de restablecer la entrada al mapa. |
| Cámara, diálogos, esperas, puertas, poses y control | Ejecutor y servicios de WorldEventSession | Los servicios reciben la identidad de ejecución. Ningún token ni imagen en curso se incorpora a la escena persistente. |

### Compatibilidad de partidas

[WorldScenePersistentState](../../src/Emerald.World/Persistence/WorldScenePersistentState.cs) conserva los campos y orden del contrato indexado, incluidos `BerryPlots` e `InitialBerryTimeOfDay`. CaptureSceneState toma copias. ValidateSceneState verifica también las parcelas sin nombre. RestoreSceneState valida antes de aplicar y toma su propia copia. El guardado canónico sigue siendo [GameSave V18](game-save.md).

Las campañas antiguas con árboles por nombre llegan como [OpeningScene](../../src/Emerald.Application/Persistence/GameSaveState.cs) junto al reloj local de OpeningCampaign. La conversión resuelve símbolos, rechaza parcelas desconocidas o duplicadas y deja vacías las demás posiciones iniciales. No deduce segundos transcurridos, una hora absoluta ni historial de adquisición. Medianoche y hora ausente se mantienen distintas. La proyección de apertura para comprobaciones rechaza árboles en crecimiento que el formato inicial no puede representar.

La [candidata](../../src/Emerald.Application/Persistence/TraversalSession.Persistence.cs) convierte una sola vez y aplica la misma escena antes y después de EnterMap. La primera aplicación establece los datos de campaña. La segunda restituye los datos que la entrada reinicia al reconstruir actores y mapa. Solo una línea temporal con reloj absoluto puede procesar el intervalo fuera del juego. La escritura, la integridad y la publicación siguen a cargo de Application.

## Navegación y propiedad del movimiento

1. MapPosition representa una casilla. MapFramePoint admite coordenadas con signo en el marco conectado. Una proyección cambia el marco y conserva la identidad del actor.
2. La colocación de escena puede admitir una casilla local bloqueada. La marcha ordinaria conserva las comprobaciones de destino, colisión, elevación, bordes y ocupación. El salto de saliente, Surf, las puertas y la salida dirigida de escena conservan sus reglas.
3. Los pasos de NPC comprueban el desplazamiento antes de convertirlo a coordenadas sin signo. Un desbordamiento devuelve destino ausente. El paso confirma ocupación y movimiento lógico juntos. Se mantienen las reservas ambientales y la preparación de salidas simultáneas de los grupos coordinados.
4. [NativeMovementScheduler](../../src/Emerald.World/Movement/NativeMovementScheduler.cs) registra marcha, espera y animación en sitio con límites propios. La identidad de ejecución se compara por igualdad. `scene` no puede cancelar ni recoger el resultado de `scene|child`. El token distingue solicitudes sucesivas del mismo actor.
5. El reloj de campo de Application avanza los programas temporizados. El intérprete espera el token correspondiente. Las poses interpoladas y los desplazamientos verticales son datos de presentación. Los bloqueos e invalidaciones se comunican al dueño antes de devolver el control.

## Eventos y contenido dirigido por datos

[EventOperation](../../src/Emerald.World/Events/EventOperation.cs) conserva los 91 valores de código. [EventContext](../../src/Emerald.World/Events/EventContext.cs) mantiene 20 fases, traza, resultados y esperas. [EventScriptExecutor](../../src/Emerald.World/Events/EventScriptExecutor.cs) comprueba la fase terminal, reanuda la presentación y despacha cada instrucción. Agrupa control de flujo, presentación, movimiento, actores, cambios del mundo y campaña. Sigue aplicando el presupuesto de 4.096 con predecremento y el límite de 32 llamadas.

Una espera de presentación puede haber avanzado el contador. Una solicitud a un servicio puede conservar la instrucción hasta recibir su resultado. Se mantienen las fases tipadas y los identificadores externos de diagnóstico. Cancelar termina la ejecución. Fallar conserva la instrucción para diagnóstico y libera los servicios una vez en lugar de encadenar dos limpiezas. Las pruebas cubren elecciones, llamadas, reanudación, límites y cancelación.

### Dos entradas al mismo ejecutor

- Forge valida el proyecto de Emerald.Content y publica el paquete. NativeCampaignWorld verifica adaptaciones, conexiones y colisiones de identificadores. NativeWorldAdapter genera operaciones y enlaces, preserva el ámbito del progreso y compone los catálogos. NativeConditionEvaluator consulta el mundo y el equipo al llegar a la rama.
- [HistoricalCampaign](../../src/Emerald.World/Campaign/HistoricalCampaign.cs) interpreta `campaign.json`, valida las huellas de recursos y resuelve definiciones. Si una historia nativa cubre `fallbackForStory`, omite la lectura del respaldo y elimina las entradas sustituidas del catálogo combinado y de los lotes que corresponda. Los paquetes anteriores conservan el respaldo.
- EventContentCatalog entrega el programa ejecutable. WorldEventSession proporciona servicios y recupera el control tras el resultado. Los programas de intercambio DataDrivenEventProgram conservan esquemas 1 a 4 según restricciones y dominios. Sus operandos escalares no representan por sí solos los menús, condiciones y planes completos de Forge. Se preserva la adaptación directa a EventOperation para esas estructuras.

### Frontera con las fuentes históricas

NativeSourceScriptCompiler elige el compilador lineal o el de flujo. Se comparten las traducciones de mensajes, inicialización de bayas y movimiento. Los adaptadores de regalos, objetos recogibles, cuestionario, servicios de campaña, repelente, Surf, televisión y parcelas conservan las comprobaciones específicas que justifican sus resultados. SourceEntryDomains y el análisis de escrituras implícitas limitan las ramas compilables. SourceNormalContext sigue verificando supuestos particulares de Hoenn.

[La comprobación de macros](../../src/Emerald.World/Compilation/NativeSourceControlFlowCompiler.Macros.cs) abre `asm/macros/event.inc` una vez por compilación que alcance switch, case o la entrada de entrenador sin introducción. Valida la expansión y, para el entrenador, sus condiciones de retorno en `src/battle_setup.c`. Se eliminaron SourceSwitch001 y SourceTrainerNoIntro131. La validación de la cabecera de direcciones se realiza al traducir instrucciones. [NativeSourceMovementCompiler](../../src/Emerald.World/Compilation/NativeSourceMovementCompiler.Timed.cs) verifica el final de la secuencia y registra su huella. TimedMovementProgramCodec lee y valida instrucciones compiladas sin abrir los scripts.

SourceDialogueImporter, SourceMapScriptImporter y SourceTextResolver conservan acceso explícito a fuentes para importación y resolución histórica. Los cargadores de mapas y programas también consumen archivos ya generados, cabeceras JSON, diálogos, lotes, ciclos de mapa, enlaces de centros y operaciones serializadas. Estos recursos son externos al ensamblado de World. El contenido nativo puede ejecutarse con el paquete y sus recursos montados. Una adaptación sobre un mapa histórico todavía necesita el mapa base integrado.

## Recursos y nombres

| Archivo en data/generated | Lector y uso | Procedencia y alcance |
| --- | --- | --- |
| movement-rules.json | SourceMovementRules, salto ordinario de 16 ticks | Dos huellas y SourcePlanSha256. Los arcos especiales se evalúan por separado. |
| scene-rules.json | SourceSceneRules, exclamación de 60 ticks, TV, direcciones y seis textos | Ocho huellas. Las constantes y textos corresponden al perfil integrado. |
| surf-rules.json | SourceSurfRules, permiso, movimiento 57 y elevación 3 | Listas diferenciadas para navegación, entrada y encuentros. No generaliza corrientes ni cascadas. |

Los tres ficheros mantienen los bytes de la revisión inicial. Un único EmbeddedResource por archivo usa `Link` bajo Data y `LogicalName` con prefijo `Emerald.World.Data.`. [WorldDataTests](../../tests/Emerald.Application.Tests/WorldDataTests.cs) inspecciona el manifiesto real y ejecuta los lectores. No se encontró un generador versionado que reproduzca estos tres archivos. Sus huellas acreditan entradas, sin garantizar una regeneración completa.

Se retiraron los números de incremento de los identificadores operativos de World y sus consumidores. Se mantienen nombres de rutas, claves de progreso, literales de operaciones especiales en programas publicados, versiones de intercambio, huellas y nombres históricos de pruebas. Las herramientas de verificación de una revisión histórica fija, como `verify_events.py` para el incremento 052, siguen describiendo su instantánea original.

## Verificación y límites

La solución completa compiló en Debug y Release con cero errores y advertencias. Cada configuración pasó 4.286 pruebas xUnit frente a las 4.271 iniciales, con cero fallos. Sigue omitida la comparación independiente de vectores de daño en C. Pasaron también los ejecutables de consola de Poc, MapImport, Traversal, Movement, Warps y Events con sus entradas locales.

- [Escena y activaciones](../../tests/Emerald.Application.Tests/WorldSceneTests.cs) cubre aislamiento de copias, rechazo antes de mutar, índice de parcelas y reversión de recibos. [SaveMigrationTests](../../tests/Emerald.Application.Tests/SaveMigrationTests.cs) conserva las 21 referencias históricas sin cambios. El juego cargó copias V18 anteriores al trabajo tanto después del inicial como después de conseguir la Pokédex.
- [Propiedad del movimiento](../../tests/Emerald.Application.Tests/MovementOwnershipTests.cs), [coordinación](../../tests/Emerald.Application.Tests/CoordinatedMovementTests.cs) y las suites de campo cubren bloqueos, cancelación, ocupación, elevación, colisiones, movimiento ambiental, bordes, puertas, teletransportes y recuperación del control.
- [Intérprete](../../tests/Emerald.Application.Tests/EventScriptExecutorTests.cs), [macros](../../tests/Emerald.Application.Tests/SourceMacroTests.cs) y [escenas de campaña](../../tests/Emerald.Application.Tests/CampaignSceneTests.cs) cubren reanudación, límites, cambio de una expansión de macro y exclusión de respaldos. En Oldale se comprueba que el lector ni siquiera pide el archivo sustituido. Las suites de campaña cubren además condiciones, cámara, expresiones, selección, regalos, mochila llena, recompensas, Surf, parcelas y reloj.

Las pruebas gráficas usaron escritorios Win32 privados, audio Dummy, entradas dirigidas dentro de Godot y carpetas temporales independientes. Se conservaron los resultados de cada etapa y se repitieron los recorridos afectados por la última consolidación.

| Entorno | Recorridos comprobados |
| --- | --- |
| Juego exportado para Windows | Rescate, selección, primer combate, regreso y recarga. Desde otra partida con inicial, entrenamiento ordinario, rival de Ruta 103, regreso al laboratorio, Pokédex y recarga. Servicios de Oldale y Rustboro con guardado y recarga. Developer Mode y restauración de escenario. |
| Paquetes en el juego exportado | Creekside, dos accesos a la prueba del guardabosques, combate de entrenador, cruce a Orchard, encuentro salvaje, victoria, movimiento posterior y recarga sin repetir el evento. |
| Host Godot .NET de Windows con Debug | Ruta 102, Centro y tienda de Petalburg, tutorial de Wally conectado con Ruta 102, Scott y recarga. Seguidor en ambos sentidos del borde, giros inversos, carga y STOP FOLLOW. Los controladores de estas pruebas están protegidos por DEBUG. |
| Studio y CLI instalados | Misma edición de activación del laboratorio en copias de NorthRoutes y manifiestos de paquete idénticos byte a byte. Se repitió la carga del laboratorio desde el juego instalado. |

La partida V17 de Petalburg ya tenía un seguidor elegido. El modo de preparación que exige una partida sin seguidor rechazó esa entrada. Se usaron los modos de lectura, inversión y cruce para esa partida. La selección y persistencia se verificaron también con el escenario de desarrollo. Los servicios de ciudad usan posicionamiento dirigido antes de recorrer las puertas. La cobertura de Surf, parcelas y todas las variantes de rechazo es automatizada, sin afirmar un recorrido visual exhaustivo.

## Continuidad

El bloqueo histórico de Ruta 101, los textos de región y rival y la regla de visibilidad decorativa del dormitorio siguen siendo decisiones concretas de Hoenn. Conviene migrarlas al contrato declarativo correspondiente cuando exista una segunda necesidad comprobable. Antes de modificar las reglas embebidas, recuperar sus generadores o documentar una reproducción independiente. Conservar las claves de progreso y comparar los respaldos durante cada sustitución de escena.
