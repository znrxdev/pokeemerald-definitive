# Emerald.Godot · auditoría de la presentación y el host

Base de comparación [d502d72c1](https://github.com/znrxdev/pokeemerald-definitive/commit/d502d72c1c8d12b1d81e3779e2a093c3bc13d238). La entrada normal sigue siendo [BootHost.tscn](../../src/Emerald.Godot/BootHost.tscn). El host usa Godot.NET.Sdk 4.7.2 y net8.0. Las referencias directas son Application y MapImport. Se conservan la dirección de dependencias, las reglas de Battle y las conexiones aceptadas de la campaña.

## Inventario y navegación

El recuento considera archivos versionados, excluye la caché de importación y el despliegue local regenerable de la campaña.

| Tipo | Inicial | Final | Función |
| --- | ---: | ---: | --- |
| C# | 224 | 227 | Operación, adaptación, diagnóstico y pruebas |
| C# en la raíz | 174 | 0 | El código se agrupa por responsabilidad |
| Escenas / tilesets | 43 / 39 | 43 / 39 | Cuatro escenas de host y 39 mapas |
| PNG / WAV | 3.003 / 1.254 | 3.003 / 1.254 | Texturas, atlas, muestras y material de procedencia |
| JSON | 241 | 241 | Registros, mapas, campaña, manifiestos y entradas de prueba |
| UID / configuraciones de importación | 152 / 4.248 | 152 / 4.248 | Identidad y propiedades de recursos |
| Shaders | 1 | 1 | Paleta de presentación |
| Proyecto / solución local / copia antigua | 1 / 1 / 1 | 1 / 1 / 0 | Se retiró la copia sin consumidores |
| Configuración del juego / exportación | 1 / 1 | 1 / 1 | Autoload y exportación local |

| Directorio de [Emerald.Godot](../../src/Emerald.Godot) | C# | Responsabilidad |
| --- | ---: | --- |
| Frontend, incluida Opening | 16 | Arranque, película, menú inicial, controles y opciones |
| Hosting | 2 | Vida de la sesión y resolución de paquetes Forge |
| Traversal | 31 | Coordinación de campo, presentación del mundo, combate y menús |
| Presentation/Battle | 31 | Sprites, HUD, animación, reproducción de resultados y evolución |
| Presentation/World | 7 | Actores, seguidores, puertas, atlas y animación ambiental |
| Presentation/Menus | 28 | Menús de campaña, fuentes, ventanas, paletas, PC y Pokédex |
| Presentation/Audio | 7 | Música, sonidos, fanfarrias y cries |
| Development | 8 | Código de acceso, menú y adaptadores de herramientas |
| Diagnostics | 4 | Rendimiento y visores de mapas |
| Playtests, incluidas Galleries | 93 | 80 controladores y auxiliares, 13 galerías |

## Sesión y propiedad de entrada

1. [BootHost](../../src/Emerald.Godot/Frontend/BootHost.cs) recoge las opciones de inicio, resuelve preferencias y campaña y dirige el frontend. `FrontendSession` decide la navegación. `FrontendCanvas` dibuja. New Game y Continue entregan una petición de entrada al campo y comparten la transición de escena.
2. [OverworldSessionOwner](../../src/Emerald.Godot/Hosting/OverworldSessionOwner.cs) vive en la raíz del árbol, conserva la campaña instalada y controla las asignaciones de `Session` y `DeveloperScenario`. `BindSession` enlaza la consulta de acceso al publicar el candidato. Al depurar una recarga, compare el candidato de `Load` con la referencia que publica `BindActiveSession`. Los nodos usan esa misma sesión.
3. [SessionStart](../../src/Emerald.Godot/Traversal/TraversalHost.SessionStart.cs) distingue creación, restauración, retorno, Forge y pruebas independientes. Application valida y reconstruye la partida. Se conservan la identidad y el estado no guardado de la campaña estacionada al entrar voluntariamente en escenarios. El propietario centraliza inicio y reinicio. Volver desde el selector o desde el escenario recupera también las opciones y controles personales.
4. `DEVMODE` y F10 siguen el acceso del proceso. Las preferencias conservan opciones y asignaciones. El valor antiguo `DeveloperModeUnlocked` se ignora. La desactivación revoca el acceso. Los escenarios usan su propio almacenamiento y las automatizaciones usan directorios temporales.

### Del tick a la pantalla

El archivo principal de [TraversalHost](../../src/Emerald.Godot/Traversal/TraversalHost.cs) pasó de 655 a 208 líneas. Conserva preparación, reloj físico, actualización gráfica y tratamiento de fallos. Los parciales comparten el mismo estado. Para aislar un fallo se puede seguir este recorrido.

- [View](../../src/Emerald.Godot/Traversal/TraversalHost.View.cs) monta el viewport, las capas y los nodos del mundo. [Input](../../src/Emerald.Godot/Traversal/TraversalHost.Input.cs) canaliza las entradas, la dirección mantenida y la inspección. Los diálogos, menús y transiciones mantienen sus prioridades.
- `_PhysicsProcess` comprueba los bloqueos y atiende la presentación de combate antes de `TraversalSession.Tick`. `_Process` consume la fracción visual. [WorldRendering](../../src/Emerald.Godot/Traversal/TraversalHost.WorldRendering.cs) proyecta posiciones, poses, cámara, profundidad y visibilidad. World decide pasos y ocupación. Las conexiones, elevaciones, puertas, hierba, agua y seguidores siguen consumiendo el estado del campo.
- `AdvanceBattlePresentation` interpreta la cola de Application. Para una confirmación pendiente, inspeccione `_battleVisual.WaitingForConfirmation`, la muestra actual y la transición a evolución. El host mantiene la capa de resultado hasta completar la entrega. Battle conserva resolución, orden, daño y RNG.
- El constructor de recursos sigue siendo una herramienta de autoría. `MapAnimationState` se mantiene en MapImport porque Forge y Godot consumen el mismo estado de animación.

## Consolidaciones y límites

**Combate.** El overlay mantiene una caché de texturas por directorio y nombre para cinco familias que repetían la carga de PNG. La clave distingue recursos homónimos. Permanecen separados los fotogramas transformados, las variantes de paleta, las formas, los frentes y las vistas traseras. Se mantienen coordenadas, anclajes, duraciones y orden de dibujo. Los retratos siguen teniendo un uso diferente del catálogo de espaldas.

**Interfaz.** `SourceBitmapFont.Wrap` comparte el ajuste de líneas de frontend, campaña y Forge. Se eliminaron repeticiones al clasificar las páginas de la mochila, elegir la paleta y dibujar el selector. La ventana resuelve la textura una vez por dibujo. `NativeWindow` recorta mosaicos parciales y resuelve la transparencia por índice. `SourceMenuArt` conserva el marco interior y los mosaicos completos. El PC, el correo, la Pokédex, Easy Chat, inventario, equipo y comercio conservan sus propias transiciones. Los menús presentan las decisiones de Application y Core.

**Audio.** `OriginalCampaignSound` comparte la comprobación de longitud PCM estéreo de 16 bits. Se mantienen las diferencias de formato de las voces, los reproductores y la gestión de música, pausa, volumen, restauración y cancelación. El control temporal sigue ligado a la presentación correspondiente. Las pruebas con Dummy verifican la reproducción registrada, sin evaluar la mezcla audible.

## Contratos, rutas y recursos

La normalización se hizo sobre identificadores de C# en ambas configuraciones. Por ejemplo, `BattleOverlay`, `CampaignServicesOverlay`, `DoorPresenter`, `ProductControls`, `PerformanceOverlay` y `AmbientMapAnimation` ya se encuentran por su responsabilidad. Se mantuvieron claves inferidas de informes JSON mediante asignaciones explícitas, entradas de línea de comandos y nombres de evidencias consumidos por herramientas. Los nombres procedentes de contratos externos conservan su identidad.

- Se actualizaron los scripts de 27 escenas, el autoload y el constructor aislado de [lotes de mapas](../../tools/forge/project_map_batch.py). Se compararon las 152 identidades registradas con el árbol inicial. Las referencias de escena son por ruta. Los 151 UID de C# y el del shader se conservaron. El nombre de nodo `AmbientAnimation136` sigue compartido por escenas y consumidores de la animación.
- Los tres registros `WorldMaps.json`, `WorldExtensions.json` e `InteriorVisibility.json` aparecen en Data mediante `None` y `Link`. Sus rutas físicas sirven a los importadores, Forge, los arneses y `res://`. La exportación sigue en manos de Godot. Los 78 documentos de Imported y los manifiestos de gráficos y sonido permanecen junto a sus recursos.
- [Events/campaign.json](../../src/Emerald.Godot/Events/campaign.json) conserva el orden de 48 bundles, ocho documentos de scripts y el enlace de centros. Se comprobaron las 57 huellas con normalización CRLF a LF como en World. Se mantienen `fallbackForStory`, los reemplazos nativos y la distinción entre fuente histórica y paquete instalado. La campaña integrada tiene prioridad sobre la ruta local de compatibilidad.
- Los directorios como `Startup001`, `Actors066` y `BattleAnimations003`, el shader `SourcePaletteBlack002`, los nombres del preset y la identidad de aplicación conservan consumidores y referencias de procedencia. Cambiar el nombre del proyecto alteraría la ubicación de `user://`. No se movieron recursos binarios. La importación local produjo metadatos regenerables que quedan fuera del cambio publicado.
- La solución local `Emerald.Godot.sln` sigue en uso en [tools/project.py](../../tools/project.py). La copia `.csproj.old` carecía de referencias y omitía dependencias vigentes. El preset recibe la ruta de salida explícita del proceso de distribución. Se mantienen la solución principal y los lanzadores habituales.

## Diagnósticos y regresiones

Se separaron las galerías y los recorridos de prueba de las vistas de producto. Los parciales conservan acceso al estado que observan. 41 archivos de Playtests están protegidos íntegramente por `#if DEBUG`. Hay además bloques condicionales en el host. Se mantienen en Release las pruebas dirigidas que permiten validar el ejecutable distribuido, incluidos inicio, campaña, Developer Mode y paquetes. Requieren argumentos explícitos. El acceso de producto a herramientas sigue disponible sin activar un controlador de prueba.

Dos recorridos de Debug revelaron defectos de verificación reproducibles.

- Al cerrar la Pokédex, un diagnóstico comparaba los minutos locales de dos instantes distintos. El dominio y el archivo seguían intactos, la entrada estaba libre y el único cambio observado fue de 496 a 497 minutos. Se comparte la comprobación del reloj absoluto con la prueba de campo. Se conserva el desfase respecto a UTC, se contrasta el tiempo transcurrido y se comprueban el cursor de bayas, el resto de la campaña, RNG y archivo. Se retiró la instrumentación temporal.
- Al recargar el PC compartido en un proceso independiente, el informe se escribía antes de la primera captura. La familia de pruebas de Ruta 102 prepara el directorio de evidencias en el primer cuadro tras verificar el modo y la ruta. La recarga ya funciona en un directorio nuevo.

Ejecute `python -B tools/test_godot_resources.py` para verificar la escena de entrada, las rutas de recursos de escenas y tilesets (incluida la capitalización), los UID de scripts adjuntos y el autoload. Esta comprobación complementa la importación con el editor y la exportación descritas en [compilación](../../BUILD-AND-RUN.md). El primer escaneo de la caché anterior intentó resolver la ruta vieja del autoload. La segunda importación y la exportación de comprobación terminaron sin ese error. El constructor aislado regeneró la escena y el tileset de LittlerootTown con el mismo texto. También pasaron las 15 pruebas de mapas de proyecto.

## Verificación de la entrega

**Solución y arneses.** Debug y Release compilaron sin errores ni advertencias. Por configuración pasaron 197 pruebas de Core, 1.851 de Battle y 2.251 de Application (4.299 en total). Se mantiene la omisión de vectores C de daño. La compatibilidad incluye GameSave V1–V18 y 21 partidas históricas de referencia. Pasaron Poc, MapImport, Events, Movement, Traversal y Warps. La comprobación opcional de enlaces simbólicos de MapImport continúa limitada por el privilegio de Windows. Las preferencias y partidas de las pruebas gráficas se aislaron en perfiles temporales, incluidos guardados V18 anteriores a la auditoría. Se usaron escritorios Win32 privados, entradas internas y audio Dummy.

| Entorno | Recorridos verificados |
| --- | --- |
| Juego exportado Windows | Apertura y regreso al menú, New Game, camión, Continue, rescate, selección y apodo, primer combate, entrenamiento, rival de Ruta 103, regreso al laboratorio, entrega de Pokédex y Poké Balls y recarga. |
| Juego exportado Windows | Preferencia antigua, código incorrecto, desbloqueo, F10, desactivación, sesión estacionada y recuperada, acceso del lanzador, escenario independiente, reinicio y recuperación si el archivo del escenario no se puede abrir. |
| Juego exportado Windows | Victoria, EXP, subida de nivel, aprendizaje, evolución, captura desde la mochila, cambio forzoso, derrota, huida, control de campo y nuevo combate. Servicios de Rustboro con puertas, centro y tienda desde una posición preparada y recarga. |
| Host Debug | Ruta 102 a Petalburg, centro, tienda, mochila, tutorial de Wally, Scott y recarga. Menús de equipo y PC compartido entre Oldale y Petalburg con depósito, retirada y recarga. |
| Host Debug | Selección y retirada del acompañante, recarga, giros, inversión de dirección, cruce de mapas e interacción de campo. Pokédex de campo y recorrido completo sobre una muestra privada con seis vistos y dos capturados. |
| Studio, CLI y juego exportado | Edición del proyecto de condiciones de Creekside, paquetes idénticos, ejecución de cada paquete y recarga con el mismo binario. Ranger Trial, entrenador, cruce a Orchard y encuentro salvaje. |
| Instalación final | Continue posterior al laboratorio. Edición del disparador del laboratorio en Studio y generación con la CLI sobre la edición equivalente. Los manifiestos coincidieron. |

**Reproducción de autoría.** Se siguió [el ejercicio de condiciones](cli-conditions.md) con la versión inicial de dos requisitos en Studio y el resultado equivalente mediante la CLI. Para reproducir también la edición de la opción negativa de Studio se debe aplicar `map set-dialogue MAP_FORGE_CREEK guide '0/otherwise/0/then/0/option:no/0' 'Perhaps another time.'` al proyecto final antes de compilar. Se probó cada manifiesto con `--forge-proof=requirements` y `--forge-proof=requirements-reload`. Los siete ensamblados Emerald del juego conservaron sus huellas antes y después de la autoría y al instalarse.

**Alcance visual.** Se cotejaron capturas comunes de la base y la entrega. Coincidieron exactamente 33 de 39 muestras de Ranger Trial y 41 de 48 muestras de los recorridos de combate agrupados. En el inicio desde partidas de distinta procedencia coincidieron 5 de 17. Al repetir el rescate y primer combate desde la misma partida V14 en el ejecutable instalado, las 27 capturas de ese recorrido coincidieron píxel por píxel en RGB. Las capturas de campo e instantes de animación no constituyen una comparación sincronizada cuadro a cuadro. No se acredita identidad de todos los píxeles, dispositivos de sonido reales, galerías ni combinaciones de recursos. El ejercicio de Creekside se hizo como paquete independiente. La campaña instalada no declara la antigua demostración `forge-creekside-composition` requerida por el diagnóstico nativo de esa variante.

## Cierre del programa

Con esta entrega se cierran las auditorías independientes de [Core](core-audit.md), [Application](application-audit.md), [World](world-audit.md), [MapImport](map-import-audit.md), [Battle](battle-audit.md) y Godot. Content y Forge quedan fuera de este programa. El siguiente hito es producir la campaña completa hasta la primera medalla mediante Emerald Forge. Las mejoras arquitectónicas futuras se aplicarán durante el trabajo ordinario mediante Boy Scout Rule, salvo problemas concretos que justifiquen una intervención independiente.
