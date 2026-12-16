# GameSave canónico

[GameSave](../../src/Emerald.Application/Persistence/GameSave.cs) identifica el esquema actual como **18** y la compatibilidad como `emerald-canonical-v18`. Todos los guardados nuevos usan estos valores, tanto en una partida sin campaña como en Hoenn, en escenarios de desarrollo y en paquetes de Forge. El archivo de la aventura sigue llamándose `gamesave-v1.json`. El nombre identifica la ranura y el encabezado identifica su contenido.

## Leer una partida anterior

En [1d18f83ce](https://github.com/znrxdev/pokeemerald-definitive/tree/1d18f83ce/src/Emerald.Application/Persistence), GameSaveIdentityCodec seleccionaba la versión según las funciones presentes. Desde V10, un documento podía incluir otro documento íntegro bajo `baseSave`. Cada capa calculaba su propia huella. Esa cadena se conserva únicamente como entrada histórica y en el proyecto de pruebas para fabricar variantes corruptas.

[GameSaveSerializer.Decode](../../src/Emerald.Application/Persistence/GameSaveSerializer.cs) comprueba el tamaño máximo de 2 MiB, la profundidad, los nombres duplicados y el encabezado. Para las versiones 1 a 17 delega en [LegacySaveReader](../../src/Emerald.Application/Persistence/Legacy/LegacySaveReader.cs). Los lectores verifican cada combinación permitida de versión, compatibilidad, campos y huella SHA-256 sobre el DTO original, con su orden de serialización. Una capa histórica solo puede contener las bases que reconocía su contrato. La [tabla de versiones](application-audit.md#persistencia-y-compatibilidad) describe el origen de cada dato.

El acumulador interno LegacySaveParts sustituye a DecodedGameSave en los lectores recursivos. Conserva la versión de origen durante la lectura y entrega un único GameSaveState mediante ToState. Los documentos de campaña anteriores a V6 solo conocen una hora local y la representación anterior de las parcelas. El campo interno Opening permite aplicar esa información en la candidata con su reloj, sin atribuirle tiempo transcurrido desconocido. Se excluye del JSON. La siguiente captura toma la escena vigente y el reloj absoluto.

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

**Compatibilidad automatizada.** [LegacyMigrationTests](../../tests/Emerald.Application.Tests/LegacyMigrationTests.cs) compara las huellas observables del lector publicado con la primera carga y la recarga tras guardar en V18. Las [21 muestras independientes](../../tests/Emerald.Application.Tests/Fixtures/GameSave/README.md) cubren V1 a V17, ambas variantes de V2 y V3 y los tres perfiles de mochila. Los dos perfiles anteriores se prepararon con el lector y el cálculo de integridad anteriores. V17 combina las capas de correo, registro, reloj, cuestionario, datos diarios, televisión, habilidades y seguidor. LegacyFixtureWriter queda en el ensamblado de pruebas para las combinaciones históricas adicionales.

La comparación detectó que guardar siempre un array de pilas convertía el detalle desconocido de V2 a V4 en pilas explícitas. Se corrigió tomando SourceStacks008 del mismo InventoryCheckpoint que proporciona los totales. Las expectativas originales se conservaron. [CanonicalSaveTests](../../tests/Emerald.Application.Tests/CanonicalSaveTests.cs) verifica campos omitidos y duplicados, formato, compatibilidad, integridad, versiones desconocidas, referencias ausentes, cronología, actores y una modificación concurrente posterior a la confirmación. La suite de almacenamiento mantiene pruebas de fallos al preparar y reemplazar, incluidas las copias de recuperación.

**Solución.** Las compilaciones Debug y Release de PokemonEmeraldDefinitive.slnx finalizaron sin errores ni advertencias. En cada configuración se ejecutaron satisfactoriamente 197 pruebas de Core, 1.838 de Battle y 2.236 de Application. La única omisión previa es BattleDamageParityTests.MatchesIndependentCReferenceVectors. Estos recuentos corresponden a xUnit.

**Compilación sin ventana.** La CLI publicada recompiló los paquetes de Hoenn y el proyecto de demostración de Forge. Godot .NET 4.7.2 exportó juego y Studio en modo headless.

**Pruebas gráficas en Windows.** Se usaron ejecutables exportados, escritorios privados inactivos, audio Dummy, entradas internas y copias de partidas de prueba. El rescate con apodo desde el camión V14 y la entrega de la Pokédex desde Ruta 103 V15 se probaron en recorridos separados con guardado y recarga en V18. La prueba de Developer Mode abrió la sesión, aparcó la campaña y volvió a ella sin cambiar el archivo V15. Un escenario independiente guardó la evolución, el movimiento aprendido, los miembros del PC y la selección de seguidor y volvió a cargarlos en otro proceso. Se verificó el paso de combate a evolución y el regreso al campo. Studio editó y reabrió la copia de NorthRoutes. El paquete de demostración compilado por CLI se recorrió y recargó con su propia ranura world.json V18.

En Oldale se comprobó la curación, la compra de dos pociones, la venta de una, la recarga con saldo de 2.650 y la salida de la tienda. Se recalculó la huella sobre los bytes de state de las ranuras de campaña, desarrollo y Forge. El juego instalado volvió a abrir la partida con la Pokédex y el escenario con seguidor. La prueba gráfica de almacenamiento verificó el contenido persistente de las cajas del escenario. Las permutaciones de equipo y PC y las combinaciones de formatos antiguos corresponden a la suite automatizada.
