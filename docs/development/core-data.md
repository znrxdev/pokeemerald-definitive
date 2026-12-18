# Recursos de Emerald.Core

Complemento de la [auditoría de código](core-audit.md). Base de comparación [fd6ae873b](https://github.com/znrxdev/pokeemerald-definitive/commit/fd6ae873b). El inventario se obtiene de los elementos `EmbeddedResource` evaluados por MSBuild y del manifiesto real del ensamblado Release.

| Medida | Base | Consolidación |
| --- | ---: | ---: |
| JSON operativos y nombres lógicos únicos | 23 | 18 |
| JSON con sufijo de incremento | 21 | 0 |
| JSON enlazados bajo Data en Visual Studio | 0 | 18 |
| Bytes físicos de los JSON | 4.076.772 | 3.241.073 |
| Perfiles físicos de bolsillo | 3 | 1 |
| Perfiles físicos de Pokérus | 2 | 1 |
| Recursos de especies y evolución | 7 | 5 |
| Filas de especie de los dos catálogos de metadatos generales | 236 | 218 |
| Perfiles de guardado de mochila aceptados | 3 | 3 |

La diferencia de bytes incluye cambios de formato JSON. No mide el consumo de memoria ni el tiempo de inicio. No se amplió la cobertura jugable.

## Organización del proyecto

[Emerald.Core.csproj](../../src/Emerald.Core/Emerald.Core.csproj) enlaza cada archivo externo una vez con `Link="Data\nombre.json"`. El archivo físico continúa en [data/generated](../../data/generated), sin copia local ni subcarpetas adicionales. El recurso se lee por `Emerald.Core.Data.nombre.json`. El nombre lógico es explícito para que el explorador y el sistema operativo no determinen su identidad.

```powershell
dotnet msbuild src/Emerald.Core/Emerald.Core.csproj -getItem:EmbeddedResource -property:Configuration=Release
dotnet test tests/Emerald.Core.Tests -c Release --filter "FullyQualifiedName~CoreDataTests|FullyQualifiedName~BagProfileTests|FullyQualifiedName~PokerusRulesTests"
```

## Inventario y decisiones

Los nombres de ambas columnas omiten la extensión `.json`. Cada fila corresponde a un recurso final. Los números de esquema pertenecen a los datos. La procedencia indicada es la de los artefactos inspeccionados. Los extractores originales no están versionados en este checkout.

| Entradas en la base | Resultado | Esquema, procedencia y cobertura | Lectura directa, consumidores y decisión |
| --- | --- | --- | --- |
| bag-pockets-133, bag-pockets-campaign-002, bag-berry-alias-002 | bag-pockets | 1 + 1 + 1 → 2. Constantes, configuración y tablas de objetos. 810 filas, cinco capacidades, ocho fuentes | BagPocketRules → InventoryState, PcItemStorage y validación de guardado. Absorbe las tres adiciones en orden. |
| berry-rules-002 | berry-rules | 1. Reglas agrícolas de tercera generación, 67 bayas, 89 parcelas identificadas de 128 posiciones | BerryCatalog → crecimiento y mundo. La referencia al perfil original documenta la extracción. La fila 514 ya pertenece al catálogo vigente. |
| berry-items-002 | berry-items | 1. Tabla de objetos y gráficos. 68 filas con regadera, atlas de ocho columnas | BerryItemCatalog → mochila, regalos, contenido e interfaz. Nombres, plurales y precios complementan las reglas agrícolas. Conserva la huella del catálogo de bayas. |
| campaign-shop-catalog | campaign-shop-catalog | 1. Inventarios por etiqueta, sección y condiciones de tres tiendas de Hoenn | SourceShopCatalog → tiendas, televisión y contenido. `tools/forge/project_maps.py` lo lee al proyectar mapas. Se mantiene la ruta contractual. |
| daily-calendar-rules-002 | daily-calendar-rules | 1. Configuración de mundo, 64 banderas y siete umbrales | DailyCalendarRules → reloj de campaña y televisión. La semilla diaria y los reinicios tienen una cadencia distinta a las tendencias. |
| daily-trends-rules-002 | daily-trends-rules | 1. Datos de Dewford, cinco tendencias y tres grupos | DewfordTrendRules → CampaignDailyState. Mantiene el orden de palabras y el consumo del RNG. Se actualiza la huella del vocabulario. |
| easy-chat-catalog-002 | easy-chat-catalog | 1. Tablas y scripts de vocabulario. 1.815 palabras, 22 grupos, 27 entradas alfabéticas | EasyChatCatalog → correo, tendencias, cuestionario y menús. Se mantiene la codificación de nueve bits y se actualiza la ruta de la Pokédex. |
| early-evolution-105 | evolution-rules | 1. Generación 9, 27 especies, diez IDs de adquisición directa. Datos de familias, movimientos y condiciones | EvolutionRules → Battle, equipo y evolución. Conserva aristas, límites, orden y huellas de procedencia. |
| hoenn-route104-species | hoenn-route104-species | 1. Siete especies de campaña, tres fuentes y revisión independiente | EvolutionRules valida el suplemento de forma separada. Sus IDs son disjuntos de los 27 anteriores. 104 designa una ruta. |
| items-metadata-002a | items-metadata | 1. Extracción de src/data/items.h. 532 filas y 340 rechazos documentados | ItemCatalog → Battle, tiendas, equipo, Forge y presentación. Tener un bolsillo conocido no certifica un efecto de objeto. |
| pokedex-catalog-002 | pokedex-catalog | 1. Configuración regional y general, 1.571 fichas y tres órdenes | PokedexCatalog → sesión de Pokédex y vocabulario. Las fichas son independientes de la pertenencia a vistos o capturados. |
| pokerus-121, pokerus-exit-122 | pokerus-rules | 1. Se unen campos compatibles de dos documentos de esquema 1, once fuentes y dieciséis pesos | PokerusRules lee y valida una vez. PostBattlePokerus consume las probabilidades y el orden de tiradas. El equipo mantiene el byte opcional. |
| questionnaire-rules-002 | questionnaire-rules | 1. Scripts y símbolos de mapas. 12 dependientes, cuatro palabras y seis textos | QuestionnaireRules → interacción e interfaz. Mantiene la frase y los IDs, con la nueva huella del vocabulario. |
| species-facts-065 | species-facts | 1. 29 fichas verificadas contra 23 fuentes y el plan de extracción | SourceSpeciesFacts → SpeciesCatalog.Get. Suplemento ejecutable sin listas de aprendizaje. Conserva la inicialización explícita y la procedencia de cada fila. |
| species-metadata-013b, species-metadata-002a | species-metadata | 2 + 2 → 3. Sondas GCC con sus configuraciones y registros. 218 fichas, 2.598 movimientos, selección de 18 IDs con 164 movimientos | SpeciesMetadataTable → CompleteSpeciesCatalog y SpeciesCatalog. La selección preserva su propio orden y la evidencia de la sonda original. |
| storage-rules-067 | storage-rules | 1. Configuración de PC, 14 cajas de 5 × 6 y ocho movimientos de campo | PokemonStorageRules → cajas, movimientos y guardado de Pokémon. El depósito de objetos tiene un contrato diferente. |
| television-rules-002 | television-rules | 1. Scripts, mapas de tiendas y configuración. 25 posiciones y siete constantes | TelevisionRules → noticias diarias, compras y resultados de campaña. La posición temporal y las reglas de emisión son propias. |
| wild-species-020b, water-species-002 | wild-species | 1 + 1 → 2. Ocho especies terrestres y cuatro acuáticas. Se conservan la huella de la base acuática y veinte fuentes del suplemento | SpeciesMetadataTable → inicialización de encuentros. Seis referencias al catálogo y seis fichas locales. Los pesos de encuentro siguen perteneciendo a las tablas de mapas. |

## Partidas y compatibilidad

Los tres primeros identificadores se calcularon con los bytes originales de Git. Son identificadores del formato de guardado. La reserialización del recurso consolidado no los redefine.

| SHA-256 guardado | Filas admisibles de la lista ordenada | Contrato original |
| --- | ---: | --- |
| `54079739468A444165C0C949067B0680740845415B7CABAE98D609AAB404AB80` | 806 | Perfil base |
| `33CF600538A9D865733998345C912BDE9CCB30E8A06C9CCA814C95E4A5CCA030` | 808 | Bytes de la base seguidos por la extensión de campaña con 120 y 199 |
| `CB73C9E35D6C77F34502BEF306622C78479AE7317FB38855007517A50130C58E` | 809 | Concatenación anterior seguida de la incorporación de 514 |
| `7277FBFB60877E01DB97C954D8147278053C380CFBE216CD6BCAF16BAE94A688` | 810 | SHA-256 de los pares ID:bolsillo con LF, incluida la MT39 (620) |

`BagPocketRules.Accepts` busca la posición del ID de cada total y cada pila física. Las posiciones son índices de catálogo, no intervalos de valores numéricos. Un perfil desconocido o un objeto de un perfil posterior falla antes de publicar la mochila. Las mochilas antiguas sin perfil conservan su ruta anterior. Al capturar de nuevo una mochila con bolsillos se conserva la tercera huella salvo que un objeto requiera la cuarta. La firma de pares ID/bolsillo y las pruebas independientes de los cuatro prefijos protegen el orden frente a cambios accidentales.

Forge ya ofrece `giveItem` e `ifFull`, pero el perfil anterior rechazaba el ID 620 y la extracción de metadatos lo omitía. La nueva fila permite guardar y restaurar la pila en cualquier entrega de campaña. `CampaignItemServices.Describe` aporta la ficha para el menú sin habilitar venta, transferencia ni aprendizaje. `BagProfileTests` comprueba los límites de cada perfil y `CampaignBagStacks008Tests` cubre el rechazo por pila llena, el reintento y la lectura desde el menú al recargar.

Los límites son 30 plazas de objetos, 30 de claves, 16 de bolas, 64 de máquinas y 46 de bayas, con cantidades de hasta 999. Máquinas y bayas admiten una sola pila por objeto. La cuerda de huida se retira de la lista de entradas bloqueadas al quedar clasificada por la extensión. El reparto entre pilas y la restauración siguen a cargo de InventoryState.

## Especies, disponibilidad y precedencia

- Las 18 fichas y listas de aprendizaje de la selección coincidían campo por campo con el catálogo de 218. Se preservan sus IDs en orden, los recuentos y los dos registros de extracción. La selección no se calcula por pertenencia a la Pokédex.
- Los IDs 100, 261, 263, 265, 270 y 278 comparten estadísticas, habilidades, tipos y movimientos con el catálogo general. El perfil salvaje mantiene origen y parámetros de captura propios, incluida la ruta de fuente distinta del ID 100. Las cuatro especies acuáticas son 72, 118, 183 y 279. La validación del suplemento conserva el conjunto de movimientos, las fuentes y las restricciones de sus filas.
- En los 14 IDs compartidos por fichas verificadas y evolución, los campos comunes de juego coinciden. Cada documento conserva pruebas de extracción, cobertura y validaciones propias. No se infieren evoluciones a partir de fichas generales. El suplemento de Ruta 104 se valida sin crear aristas entre perfiles.
- Para 280, la proyección salvaje contiene `RALTS_FAMILY_TYPE2` y un ID negativo que se descarta en la proyección numérica. La ficha ejecutable y la evolución resuelven Psíquico y Hada. Se conserva esta diferencia. `TryGetMetadata` consulta encuentros, selección y evolución. `Get` consulta fichas verificadas, evolución y después metadatos. Las dos consultas responden a contratos distintos.

## Procedencia y reproducción

El repositorio conserva las proyecciones revisadas en Git. No se localizaron los extractores originales de estos 23 archivos en el árbol versionado. No se certifica una extracción completa desde las fuentes C ni se exige un checkout histórico para ejecutar el motor. El proyector de mapas de Forge utiliza el catálogo de tiendas con la misma ruta y la CLI recompila los paquetes de campaña. Los lectores de macros de importación no escriben estos catálogos.

Se conservaron las rutas de procedencia, líneas, revisiones, hashes y datos de las sondas. Al cambiar el nombre de la Pokédex en `ReusedInputs` se actualizaron las dos huellas dependientes de Easy Chat y el manifiesto de Godot con la nueva longitud. Las dos entradas reutilizadas apuntan a archivos presentes y comprobados. `move-metadata-012d.json` pertenece a otro contrato. El suplemento histórico `battle-water-species-002.json` está integrado en `battle-species.json` de Application. La referencia a la evolución anterior en `docs/campaign002/R111-SOURCE-CONTRACT.json` es evidencia histórica.

La comparación contra la base cubrió los 23 documentos. Once recursos conservaron sus bytes. Otros tres cambiaron solo la referencia de Pokédex o las huellas de vocabulario. Se cotejaron los campos y fuentes de los dos perfiles de Pokérus, las filas y límites de los tres perfiles de mochila y las fichas y movimientos de las cuatro proyecciones de especies. Las pruebas de Core comparan las proyecciones públicas con las huellas obtenidas de la DLL anterior para todas las fichas, la selección, los 45 resultados de metadatos efectivos y los valores declarados de SpeciesId.

## Alcance futuro

Los límites de almacenamiento, la codificación y los sorteos son reglas de dominio parametrizadas. Las tiendas, dependientes, parcelas, tendencias de Dewford, umbrales diarios, noticias, numeración regional y selección de especies dependen de Hoenn. Cuando exista un propietario de perfiles por campaña conviene separar primero esas asignaciones del motor, conservando los IDs de guardado. Este cambio mantiene la dirección de dependencias de Core y no incorpora otro cargador de paquetes.

## Verificación de esta entrega

La solución Release compiló sin advertencias ni errores. Pasaron 197 pruebas de Core, 1.838 de Battle y 2.193 de Application. La prueba de críticos con multiplicador doble ya figuraba omitida en la revisión base. La comprobación de MSBuild confirmó los 18 enlaces y sus rutas. El ensamblado permitió abrir los 18 documentos.

En Windows se comprobaron el rescate con apodo y la entrega de la Pokédex desde una partida anterior al cambio. Se usaron copias temporales, audio Dummy y escritorio privado. Studio y CLI produjeron el mismo manifiesto después de editar en copias independientes el disparador del laboratorio. La compilación de la campaña integrada también pasó.
