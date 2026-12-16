# GameSave canónico

[GameSave](../../src/Emerald.Application/Persistence/GameSave.cs) identifica el esquema actual como **18** y la compatibilidad como `emerald-canonical-v18`. Todos los guardados nuevos usan estos valores, tanto en una partida sin campaña como en Hoenn, en escenarios de desarrollo y en paquetes de Forge. El archivo de la aventura sigue llamándose `gamesave-v1.json`. El nombre identifica la ranura y el encabezado identifica su contenido.

## Leer una partida anterior

En [1d18f83ce](https://github.com/znrxdev/pokeemerald-definitive/tree/1d18f83ce/src/Emerald.Application/Persistence), GameSaveIdentityCodec seleccionaba la versión según las funciones presentes. Desde V10, un documento podía incluir otro documento íntegro bajo `baseSave`. Cada capa calculaba su propia huella. Esa cadena se conserva únicamente como entrada histórica y en el proyecto de pruebas para fabricar variantes corruptas.

[GameSaveSerializer.Decode](../../src/Emerald.Application/Persistence/GameSaveSerializer.cs) comprueba el tamaño máximo de 2 MiB, la profundidad, los nombres duplicados y el encabezado. Para las versiones 1 a 17 delega en [GameSaveMigration](../../src/Emerald.Application/Persistence/GameSaveMigration.cs). El par formado por la versión y la compatibilidad identifica el contrato. Los números se conservan en el documento y en las reglas que lo interpretan. La [tabla histórica](application-audit.md#persistencia-y-compatibilidad) detalla el origen de cada dato.

Los 19 archivos que antes ocupaban Persistence/Legacy se sustituyeron por un lector parcial con cuatro archivos. Se retiraron los tipos de cabecera por versión, los códecs de cada incremento y el acumulador intermedio. Se analiza el documento una vez y se comprueba cada huella sobre los campos tipados en el orden original. La migración entrega directamente GameSaveState.

| Familia | Interpretación |
| --- | --- |
| Dominio e identidad | V1 conserva el dominio. La variante independiente de V2 añade identidad. Se distinguen por compatibilidad de la variante de campaña. |
| [Campaña y reloj](../../src/Emerald.Application/Persistence/GameSaveMigration.Campaign.cs) | V2 a V5 usan OpeningCampaign y LocalClockReading. Solo se conocía la hora local. La candidata aplica la conversión de la escena sin atribuir tiempo transcurrido desconocido. La variante de V3 con Walda exige el fondo. V6 a V9 comparten TimedCampaign con reloj absoluto y parcelas. |
| [Extensiones](../../src/Emerald.Application/Persistence/GameSaveMigration.Extensions.cs) | V10 a V17 se recorren en el mismo árbol JSON. Cada base debe ser anterior y cumplir el mínimo de su capa. La televisión exige una base diaria V13. La selección de seguidor exige una identidad presente en el equipo. |
| [Estructura](../../src/Emerald.Application/Persistence/GameSaveMigration.Shapes.cs) | Las comprobaciones compartidas exigen los campos publicados de dominio, actores, inventario, cajas, parcelas, correspondencia y televisión. Se distingue la ausencia de un campo de un valor nulo explícito. |

Opening es una proyección de lectura en memoria excluida de la escritura. Al guardar, la sesión captura la escena vigente y el reloj absoluto. Los nombres de propiedades publicados, entre ellos `abilitySlots105` y `abilityKnowledge107`, siguen siendo obligatorios al comprobar las huellas anteriores. El esquema actual y el nombre de la ranura permanecen intactos.

**Cargar no reescribe el archivo.** Solo un guardado posterior confirmado publica V18. El motor actual lee los formatos anteriores. Un ejecutable anterior puede rechazar V18. Para volver a una compilación antigua conserva el archivo previo al reemplazo.

## Composición y propietarios

[GameSaveState y sus componentes](../../src/Emerald.Application/Persistence/GameSaveState.cs) transportan instantáneas. La lógica de juego sigue en los propietarios de la sesión.

| Parte de state | Origen y significado |
| --- | --- |
| domain | Equipo por ranura, índice activo, inventario, dinero, flujo SFC32, mundo y actores. Incluye posición, banderas, variables, recibos y registros de recompensas. El Pokémon guarda personalidad, especie, nivel, EXP, naturaleza, IV, EV, habilidad, HP, movimientos, PP, estado, apodo, objeto y Pokérus. |
| playerIdentity | Identidad del entrenador cuando se conoce. El nombre y el protagonista pertenecen al estado del mundo. |
| bagStacks | Pilas físicas del checkpoint de Core. Un valor nulo conserva la ausencia de detalle físico y se distingue de una lista conocida vacía. Los perfiles 806, 808 y 809 se leen con las reglas de inventario vigentes. |
| campaign.timeline | Escena, conexiones dinámicas, punto de recuperación, parcelas, reloj absoluto, contrato RNG, objetos del PC y entrenador original por ranura. Una sesión independiente carece de campaña. |
| campaign.services | Procedencia del equipo, orden de mochila, caja actual, nombres, fondos, Walda y miembros almacenados con su posición y procedencia. |
| campaign.acquisition y pokedexPreferences | Descubrimientos, capturas, indicadores de enlace y preferencias. El historial desconocido no se rellena con un historial vacío. |
| campaign.easyChatProfile, writtenMail, questionnaire y registeredKeyItem | Perfil, cartas equipadas y buzón, respuesta y objeto clave. El valor nulo de registro indica dato desconocido. Cero significa explícitamente que no hay objeto registrado. |
| campaign.lastBerryUpdateSeconds, dailyState y television | Precisión conocida del cursor temporal, semilla, tendencias, ciclo de clima y programas. Se conservan los indicadores de procedencia y se comprueban sus requisitos. |
| abilitySlots y abilityKnowledge | Posiciones exactas y máscaras de posibilidades por personalidad. Se validan después de reconstruir equipo y PC, sin ampliar las posibilidades conocidas. |
| followerPersonality | Identidad de un miembro del equipo o ausencia de selección. |

[GameLaunchStorage](../../src/Emerald.Application/Persistence/GameLaunchStorage.cs) conserva los espacios de la campaña, escenarios y paquetes. Cada paquete de Forge mantiene su directorio por ID y su ranura `world.json`. Los ID y recibos de contenido se conservan en el mundo. Las preferencias del frontend y el permiso temporal de desarrollo siguen fuera de GameSave.

## Capturar y publicar

1. [TraversalSession.CaptureSaveState](../../src/Emerald.Application/Persistence/TraversalSession.Persistence.cs) exige una frontera estable. Una sola muestra del reloj sirve para procesar el crecimiento y capturar la escena. Después se toman el RNG y el inventario. CaptureGameSave sigue disponible para comparar la instantánea de dominio usada en diagnósticos.
2. GameSaveSerializer.Encode serializa el estado una vez. Calcula una huella SHA-256 hexadecimal en mayúsculas y escribe esos mismos bytes bajo `state` con un encabezado único. No selecciona una versión por funcionalidad.
3. [GameSaveStore](../../src/Emerald.Application/Persistence/GameSaveStore.cs) adquiere el bloqueo exclusivo y coteja la revisión aceptada por el usuario. Escribe un temporal en el mismo directorio, fuerza el vaciado y compara los bytes leídos. Valida la integridad, la forma completa y las reglas de restauración. La candidata de verificación no adelanta el reloj de bayas.
4. Antes de publicar se vuelve a cotejar la revisión si el llamador la proporcionó. Se conserva el reemplazo local NTFS con respaldo y la recuperación ante la desaparición del destino. Una ranura nueva se crea sin sobrescribir otra que haya aparecido durante la preparación.
5. Al cargar, CreateGameSaveCandidate recibe el estado compuesto y la opción de avance temporal. Reconstruye propietarios privados, repone el mapa estable y aplica habilidades y seguidor. Solo una candidata válida puede sustituir la sesión del host. La huella detecta corrupción accidental. No es una firma de autenticidad.

## Ejemplo de documento

El siguiente esquema JSON muestra la disposición de una sesión independiente. Los objetos vacíos y la huella abreviada representan datos omitidos. No es una partida cargable.

```json
{
  "format": "EmeraldDefinitive.GameSave",
  "schemaVersion": 18,
  "compatibility": "emerald-canonical-v18",
  "state": {
    "domain": {
      "party": [null, null, null, null, null, null],
      "activeSlot": -1,
      "inventory": { "distinctItemCapacity": 30, "sourcePocketProfile": null, "items": [] },
      "money": 0,
      "worldRandom": {},
      "world": {},
      "actors": {}
    },
    "playerIdentity": null,
    "bagStacks": null,
    "campaign": null,
    "abilitySlots": null,
    "abilityKnowledge": null,
    "followerPersonality": null
  },
  "integritySha256": "..."
}
```

## Incorporar otro dato

Identifica primero su propietario activo, la garantía que valida y qué significa su ausencia en partidas anteriores. Amplía el componente correspondiente, su captura y la construcción de la candidata. Si cambia la forma serializada o la representación de integridad, conserva una muestra previa, añade el lector y la conversión explícita y actualiza las constantes del único esquema vigente. No anides documentos anteriores. Comprueba carga sin modificación, rechazo de estados incoherentes, guardado, segunda carga y devolución del control desde la interfaz que usa el dato.

## Evidencia y alcance

**Compatibilidad automatizada.** [SaveMigrationTests](../../tests/Emerald.Application.Tests/SaveMigrationTests.cs) compara las huellas observables del lector publicado con la primera carga y la recarga tras guardar en V18. Las [21 muestras independientes](../../tests/Emerald.Application.Tests/Fixtures/GameSave/README.md) cubren V1 a V17, ambas variantes de V2 y V3 y los tres perfiles de mochila. Los dos perfiles anteriores se prepararon con el lector y el cálculo de integridad anteriores. V17 combina las capas de correo, registro, reloj, cuestionario, datos diarios, televisión, habilidades y seguidor. HistoricalSaveFixtures queda en el ensamblado de pruebas para las combinaciones históricas adicionales.

La comparación detectó que guardar siempre un array de pilas convertía el detalle desconocido de V2 a V4 en pilas explícitas. Se corrigió tomando SourceStacks008 del mismo InventoryCheckpoint que proporciona los totales. Las expectativas originales se conservaron. [CanonicalSaveTests](../../tests/Emerald.Application.Tests/CanonicalSaveTests.cs) verifica campos omitidos y duplicados, formato, compatibilidad, integridad, versiones desconocidas, referencias ausentes, cronología, actores y una modificación concurrente posterior a la confirmación. La suite de almacenamiento mantiene pruebas de fallos al preparar y reemplazar, incluidas las copias de recuperación.

**Solución.** Las compilaciones Debug y Release de PokemonEmeraldDefinitive.slnx finalizaron sin errores ni advertencias. En cada configuración se ejecutaron satisfactoriamente 197 pruebas de Core, 1.838 de Battle y 2.236 de Application. La única omisión previa es BattleDamageParityTests.MatchesIndependentCReferenceVectors. Estos recuentos corresponden a xUnit.

**Comprobaciones de la publicación inicial de V18**

**Compilación sin ventana.** La CLI publicada recompiló los paquetes de Hoenn y el proyecto de demostración de Forge. Godot .NET 4.7.2 exportó juego y Studio en modo headless.

**Pruebas gráficas en Windows.** Se usaron ejecutables exportados, escritorios privados inactivos, audio Dummy, entradas internas y copias de partidas de prueba. El rescate con apodo desde el camión V14 y la entrega de la Pokédex desde Ruta 103 V15 se probaron en recorridos separados con guardado y recarga en V18. La prueba de Developer Mode abrió la sesión, aparcó la campaña y volvió a ella sin cambiar el archivo V15. Un escenario independiente guardó la evolución, el movimiento aprendido, los miembros del PC y la selección de seguidor y volvió a cargarlos en otro proceso. Se verificó el paso de combate a evolución y el regreso al campo. Studio editó y reabrió la copia de NorthRoutes. El paquete de demostración compilado por CLI se recorrió y recargó con su propia ranura world.json V18.

En Oldale se comprobó la curación, la compra de dos pociones, la venta de una, la recarga con saldo de 2.650 y la salida de la tienda. Se recalculó la huella sobre los bytes de state de las ranuras de campaña, desarrollo y Forge. El juego instalado volvió a abrir la partida con la Pokédex y el escenario con seguidor. La prueba gráfica de almacenamiento verificó el contenido persistente de las cajas del escenario. Las permutaciones de equipo y PC y las combinaciones de formatos antiguos corresponden a la suite automatizada.

### Verificación tras consolidar los lectores

Se repitieron las suites completas en Debug y Release con los mismos resultados y sin modificar las 21 muestras históricas. Se inspeccionaron las DLL del juego, Studio y CLI para comprobar la presencia de GameSaveMigration y la retirada de los tipos versionados de partida. La [consolidación de World](world-audit.md) mantiene una única escena indexada. OpeningScene convierte los árboles por nombre al restaurar el estado de apertura sin cambiar los campos de V18.

Con la exportación de Windows se repitieron en escritorios privados el rescate desde V14, la entrega de la Pokédex desde V15 y la recarga de ambas ranuras en V18. Cada reemplazo dejó su respaldo en el formato de origen. El escenario de evolución volvió a abrirse con el movimiento aprendido y el seguidor seleccionado. Studio guardó y reabrió el evento del laboratorio y la CLI recompiló la campaña.
