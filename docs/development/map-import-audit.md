# Emerald.MapImport y sus herramientas de importación

La [base de comparación](https://github.com/znrxdev/pokeemerald-definitive/tree/dc835db021c9ba256ea1a090922a01dd4936c8e1/src/Emerald.MapImport) es la entrega de World. La auditoría abarca el importador, sus dos herramientas y la adaptación de hierba de Godot. Se conservaron los mapas de campaña, sus identificadores y la escritura de `GameSave V18`.

## Inventario

| Proyecto | C# iniciales | C# finales propios | Decisión |
| `---` | `---`: | `---`: | `---` |
| [Emerald.MapImport](../../src/Emerald.MapImport) | 6 | 14 | Cuatro partes de MapImporter y diez archivos de contratos, traducción y utilidades. Conserva referencias a Core y World. |
| [MapImport.Cli](../../tools/Emerald.MapImport.Cli) | 1 | 1 | Coordina selección de mapa o primer cuadro con las operaciones del importador. |
| [EventImport.Cli](../../tools/Emerald.EventImport.Cli) | 1 | 2 | Separa argumentos y coordinación. Referencia World y enlaza el archivo compartido ImportPaths.cs mediante Compile. |
| [MapImport.Tests](../../tests/Emerald.MapImport.Tests) | 1 | 5 | El arnés existente reúne las pruebas adicionales de fuentes, adaptación, PNG y animaciones. |

La base incluía MapImporter, MapModel, ImportedWorldAdapter, MapAnimationState, PngCodec y GrassFieldEffectAssets001. Se conserva la estructura plana del proyecto. Ninguno de los tres proyectos de producción declara JSON embebidos. Los documentos externos son entradas o resultados de importación y se mantienen fuera de una carpeta Data artificial.

## De las fuentes al motor

| Etapa | Responsable | Datos e invariantes |
| `---` | `---` | `---` |
| Lectura y procedencia | [SourceBundle](../../src/Emerald.MapImport/SourceBundle.cs) e [ImportPaths](../../src/Emerald.MapImport/ImportPaths.cs) | Raíz explícita, rutas relativas, longitud, SHA-256 y orden ordinal. Una segunda lectura que cambie los bytes del mismo nombre interrumpe la importación. |
| Orquestación | [MapImporter](../../src/Emerald.MapImport/MapImporter.cs) | Lee map.json, layouts.json y binarios de borde y celdas. Verifica versión del layout, dimensiones, constantes y máscaras frente a las cabeceras. Coordina la salida. |
| Tilesets | [MapImporter.Tilesets](../../src/Emerald.MapImport/MapImporter.Tilesets.cs) | Resuelve definiciones, gráficos, paletas y tablas primarias y secundarias. Comprueba ocho referencias por metatile y la correspondencia con atributos. |
| Atlas | [MapImporter.Atlas](../../src/Emerald.MapImport/MapImporter.Atlas.cs) | Conserva los tres fondos, rellenos, volteos, orden y pares de tile y paleta. Incluye los metatiles adicionales solicitados. En diagnóstico, deja transparentes los huecos identificados. |
| Extracción de animaciones | [MapImporter.Animations](../../src/Emerald.MapImport/MapImporter.Animations.cs) | Interpreta las declaraciones y transferencias admitidas, conserva secuencia y procedencia, y distingue cuadro estático, pistas seleccionadas y reproducción completa. |
| Colores y gráficos | [PngCodec](../../src/Emerald.MapImport/PngCodec.cs), [IndexedPalette](../../src/Emerald.MapImport/IndexedPalette.cs) y [AtlasPixels](../../src/Emerald.MapImport/AtlasPixels.cs) | El PNG conserva los índices. La paleta JASC se cuantiza a RGB555 y se expande con réplica de bits. El índice cero conserva sus canales RGB con alfa cero. Atlas inicial y actualizaciones usan la misma escritura de píxeles. |
| Adaptación | [ImportedWorldAdapter](../../src/Emerald.MapImport/ImportedWorldAdapter.cs) | Proyecta los datos ya importados en WorldMap. Conserva el JSON original y el orden de los eventos. La navegación, las reservas y las colisiones se resuelven en World. |

### Contratos y validación

[MapModel](../../src/Emerald.MapImport/MapModel.cs) mantiene ImportedMap con ContractVersion 1 y LayoutVersion emerald. MapCell conserva la palabra binaria y sus componentes. TileReference, Metatile, DrawCell, AtlasEntry, SourceGap y TilesetInfo describen recursos y composición. SourceHash acredita lecturas. ImportResult reúne el mapa y los píxeles. MapJson mantiene la serialización. MapImporter.Write genera map.json, atlas.png y manifest.json con las huellas de los bytes escritos.

El adaptador vuelve a decodificar cada palabra con DecodeCell y compara el resultado con los valores declarados. Metatile comparte la extracción de comportamiento y capa. Se comprueban dimensiones, casillas duplicadas o fuera de rango, referencias ausentes, identidades de actor, parcelas, direcciones de conexión y destinos dinámicos. Las ramas de eventos pueden compartir coordenadas. Se conserva el índice de cada portal y la elevación original que consulta WorldWarpResolver. El catálogo montado sigue siendo necesario para resolver destinos entre mapas.

Los contratos de Forge describen la autoría nativa. Las celdas ejecutables de World conservan los datos que usa la simulación. Ninguno necesita incorporar las tablas de píxeles o el formato de archivos de la fuente. Application continúa sin referencia a MapImport.

### Reproducción y presentación

[AnimationPrograms](../../src/Emerald.MapImport/AnimationPrograms.cs) valida cuadros, índices, destinos, ticks únicos por pista, hasta 20 transferencias por tick y las restricciones de edificios y Rustboro. [MapAnimationState](../../src/Emerald.MapImport/MapAnimationState.cs) prepara la cola por tick y un índice por tile. Al avanzar incrementa el contador antes de ejecutar las transferencias, preserva el orden entre pistas y actualiza todas las variantes de paleta afectadas. Reset restaura contador, tiempo y copia inicial del atlas.

La reproducción permanece junto al contrato compilado porque [Godot](../../src/Emerald.Godot/Presentation/World/AmbientMapAnimation.cs) y [Forge](../../src/Emerald.Forge.Core/LegacyPaletteAnimations.cs) usan las mismas muestras. No abre los scripts históricos. Godot aporta el reloj de campo y la subida de textura. Forge calcula cuadros para la autoría. World no necesita una dependencia gráfica. Un traslado adicional exigiría mover también el contrato compartido.

[GrassFieldEffectAssets](../../src/Emerald.MapImport/GrassFieldEffectAssets.cs) sustituye a GrassFieldEffectAssets001. [TraversalHost.GrassFieldEffects](../../src/Emerald.Godot/Traversal/TraversalHost.GrassFieldEffects.cs) conserva el UID del script anterior. El esquema 1, el discriminador `SOURCE_GRASS_FIELD_EFFECTS_001` y la ruta `res://GrassFieldEffects001/` mantienen la identidad del paquete instalado y las referencias de importación. Se conservaron las hojas originales de cinco y cuatro cuadros de 16 × 16, sin publicar nuevos gráficos ni manifiestos con rutas locales.

## Herramientas

**MapImport.Cli.** El [punto de entrada](../../tools/Emerald.MapImport.Cli/Program.cs) distingue la importación de mapas de `first-frame`. Valida operandos, opciones incompatibles, repeticiones y destinos. ImportFirstFrame reúne lectura indexada, paleta, extracción y codificación. Se mantienen `--allow-source-gaps`, `--extra-metatiles`, `--timed-source-animations` y `--timed-track`. El modo estricto sigue rechazando referencias ausentes. Los diagnósticos no inventan gráficos.

**EventImport.Cli.** [EventImportOptions](../../tools/Emerald.EventImport.Cli/EventImportOptions.cs) interpreta la selección de mapas, `--event`, `--dialogue`, `--entry-var`, `--entry-flag` y `--entry-domain`. Mantiene los tres mapas predeterminados cuando se omiten los argumentos opcionales. Una selección explícita de eventos evita cargar cabeceras que se descartarían. El [coordinador](../../tools/Emerald.EventImport.Cli/Program.cs) conserva `map-callbacks` y los indicadores `--timed-movement`, `--trainer-battles`, `--source-objects`, `--scene-services` y `--require-executable`.

SourceMapScriptImporter lee callbacks. NativeSourceScriptCompiler decide cómo compilar cada programa. SourceDialogueImporter recupera mensajes y textos de entrenador. La herramienta conserva el orden de descubrimiento, el esquema de SourceEventBundle, la huella de macros y los motivos de bloqueo. EventContentCatalog.GetExecutable comprueba capacidades en el contexto declarado. Ese contexto de muestra no demuestra que se pueda alcanzar el estado en campaña. Si se exige ejecución y hay un evento bloqueado, la herramienta termina sin escribir el lote.

Los argumentos inválidos generan diagnósticos en stderr y código de salida 1. Los destinos de lote deben ser nuevos y externos a la raíz de entrada. El comando `first-frame` recibe dos ficheros individuales y crea un fichero nuevo. [project_map_batch.py](../../tools/forge/project_map_batch.py) usa las dos herramientas, [materialize.ps1](../../content/authored/maps/Route104Campaign/materialize.ps1) consume la de mapas y [project.py](../../tools/project.py) ejecuta el arnés. World no depende de las herramientas.

Ejemplos desde la raíz, con destinos nuevos y el lote local preparado.

```powershell
dotnet run --project tools/Emerald.MapImport.Cli -- content/original Route101 .artifacts/route101-audit --timed-track=QueueAnimTiles_General_Flower
dotnet run --project tools/Emerald.EventImport.Cli -- map-callbacks content/original Route101 .artifacts/route101-callbacks.json
dotnet run --project tests/Emerald.MapImport.Tests -- content/original .artifacts/map-import-checks.json
```

## Verificación

- Se conservaron los binarios Release previos al cambio como referencia local. En el lote común, las 33 ejecuciones satisfactorias produjeron 89 archivos idénticos byte a byte. Incluyen documentos, atlas, manifiestos, programas temporizados, primer cuadro, eventos, callbacks y motivos de bloqueo. El gimnasio de Petalburg falló en ambas revisiones con el lote parcial por ausencia de `data/tilesets/secondary/petalburg_gym/tiles.png`. Sus tres resultados coincidieron al usar la copia histórica local.
- Se compararon también el lote predeterminado de eventos, texto explícito, evento ejecutable, condiciones de variable y bandera, dominios y rechazo obligatorio. Se usó una fuente sintética para aislar las restricciones de entrada. Se verificaron opciones inválidas, incompatibles, salidas internas y rechazos sin archivos residuales.
- Durante 512 ticks por caso se compararon las transferencias y los atlas completos, incluido el reinicio, de Rustboro, un edificio, una selección de flores y un programa general. Las huellas coincidieron. Las dos hojas de hierba regeneradas con la copia histórica coincidieron con los PNG instalados, y los resultados del generador coincidieron con la base.
- El adaptador leyó los 39 mapas integrados, con 194 actores, 122 portales, 62 eventos de coordenada y 15 conexiones. Eso prueba la adaptación del catálogo disponible. La regeneración individual se contrastó para los 26 nombres de `WorldMaps.json`, con la excepción de procedencia indicada para el gimnasio.
- Debug y Release compilaron sin advertencias ni errores. En cada configuración pasaron 4.286 pruebas xUnit, sin fallos y con la omisión previa del vector independiente de daño en C. Se incluyen las 21 muestras de guardado antiguas y el contrato V18. Pasaron los seis arneses de consola. Los 40 grupos de MapImport incluyen las pruebas nuevas de fuentes, adaptación, animación y PNG.
- Las pruebas gráficas se ejecutaron en escritorios Win32 privados, con audio Dummy, entradas internas y partidas temporales. En Petalburg las 257 lecturas del atlas de GPU coincidieron con la copia RGBA. El juego exportado recorrió exterior, Centro, tienda y recarga de Rustboro, el regreso al laboratorio, Creekside y Orchard con combate en hierba y retorno al campo. El host Debug comprobó el seguidor al invertir la dirección y cruzar el borde. Studio y la CLI instalados produjeron manifiestos idénticos para la misma edición de NorthRoutes. Se confirmó la recarga desde el ejecutable instalado.

## Límites de la comprobación

La raíz de fuentes es explícita. Se rechazan rutas absolutas en lecturas relativas y segmentos de retroceso. Se resuelven enlaces de los componentes y se exige el prefijo físico exacto de la raíz al leer. En Windows se comprobó el rechazo de una junction de lectura hacia fuera y de una salida redirigida hacia dentro. El sistema no concedió el privilegio para crear el enlace simbólico de la prueba, que se omitió con un diagnóstico. Quedan sin probar otros sistemas de archivos y cambios concurrentes de enlaces durante la operación. Los compiladores de World siguen enumerando sus propias fuentes y requieren un árbol de desarrollo de confianza.

El lote parcial tampoco contiene todas las entradas para la hierba. Se comprobaron las dos hojas y su transparencia, sin un recorrido visual independiente por hierba larga. La comparación de Rustboro cubrió el programa completo por CPU y recorridos visuales en la ciudad. La lectura exhaustiva de GPU se hizo en Petalburg. No se presupone que todas las extensiones sean regenerables con el lote parcial. Los recursos originales siguen sujetos a sus condiciones de uso.
