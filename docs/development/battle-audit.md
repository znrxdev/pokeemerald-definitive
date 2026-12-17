# Emerald.Battle · auditoría de mantenimiento

Base de comparación [7cbfcfe85](https://github.com/znrxdev/pokeemerald-definitive/commit/7cbfcfe859f04d161d40d894c6a22bf0677896a1). Se conserva un motor de resolución. La campaña puede seguir usando sus capacidades actuales. El desarrollo de reglas nuevas y el rediseño de la comunicación con la campaña quedan para después de completarla.

## Inventario y navegación

Recuento sintáctico con Roslyn sobre los fuentes del proyecto, excluidos los productos de compilación. Los métodos y propiedades cuentan declaraciones explícitas, sin miembros sintetizados. Los tipos parciales cuentan una vez.

| Medida | Base | Actual |
| --- | ---: | ---: |
| Archivos C# (en la raíz) | 110 (110) | 119 (0) |
| Líneas C# | 8.839 | 9.324 |
| Tipos superiores públicos / internos | 188 / 7 | 188 / 8 |
| Métodos con modificador público / resto | 303 / 306 | 303 / 310 |
| Propiedades con modificador público / resto | 196 / 42 | 196 / 43 |
| Tipos parciales | 4 | 4 |
| JSON embebidos | 51 | 45 |

[Proyecto e inventario de recursos](../../src/Emerald.Battle/Emerald.Battle.csproj) · [Guía de combate](combate.md) · [Pruebas](../../tests/Emerald.Battle.Tests)

| Directorio en [Battle](../../src/Emerald.Battle) | Archivos | Responsabilidad |
| --- | ---: | --- |
| State | 12 | Combatientes, configuración, fases, relevos, formas y resultados |
| Resolution | 16 | Acciones, respuestas, orden, precisión, crítico, potencia, daño y cierre |
| Effects | 32 | Efectos de movimientos, reacciones y condiciones de campo |
| Abilities / Items | 8 / 4 | Habilidades, objetos equipados y uso en turno |
| Moves / Data | 6 / 3 | Selección de perfiles, catálogos y apertura de recursos |
| Sessions / Trainers | 3 / 13 | Equipo, fases, decisiones, generación y recompensa |
| Capture / Progression | 4 / 7 | Captura, huida, experiencia, PP y aprendizaje |
| Doubles / Diagnostics | 5 / 6 | Rutas parciales de dobles y trazas reproducibles |

**Traslado y extracción.** El núcleo de `BattleState` pasa de 1.137 a 327 líneas. Sus 48 parciales pasan a 55. `BattleResults.cs` reúne `ActionResult`, `TurnResult` y `BattleStatus`. Los comandos terminales, relevos, acciones, respuestas, cierre, efectos secundarios y progreso se leen junto a sus reglas. Se conservan los parciales de `CaptureMechanics` (2), `SourceBackedTrainerActionPolicy` (5) y `TrainerBattleSession` (2).

**Renombrado.** Se revisaron 264 nombres históricos de símbolos y sus consumidores, incluidos los exclusivos de Debug. `BattleParticipant`, `BattleConfiguration`, `CaptureContext`, los lectores `Source*` y los parciales toman nombres funcionales. Hay que recompilar los consumidores C# que usaban nombres antiguos. Se conservan por contrato JSON `TwoTurn002`, `AvoidedAirborne002`, `DefenderAirborne107`, `PlayerItem002`, `EndTurnAbilities106` y `PlayerActionOrder003` mediante `JsonPropertyName`. Los identificadores de dominio, SHA y versiones de algoritmos conservan su significado.

## Estado y secuencia

- **Core** mantiene los datos de cada Pokémon y el equipo. `BattleParticipant` conserva el vínculo con el miembro original. El activo de combate proyecta la forma y habilidad temporales. Los cambios de HP, PP, movimientos, objeto y estado principal se sincronizan con el miembro correspondiente. Las etapas, precisión, protección, ataduras y demás efectos volátiles pertenecen al combate.
- **BattleState** mantiene el turno, campo, clima, trampas, acciones pendientes y resultado. `LoadReplacement` comparte la carga de ambos bandos. Tras validar el cambio se resuelve la atadura y se vincula el participante al miembro entrante antes de restaurar sus datos. Se conservan la entrada pendiente, la generación del activo, la restauración de datos del miembro y el reinicio de etapas y volátiles. Solo la sustitución rival reinicia sus indicadores de recompensa. Se eliminaron `NewStages`, `NewAccuracyStages` sin uso y la constante duplicada de Hydration (93).
- **PartyBattleSession** sincroniza el equipo antes de decidir la fase en `ReconcileBattle`. Incluye turnos, cambios, captura, interrupción y huida. **TrainerBattleSession** delimita participantes de cada enfrentamiento con `BeginTrainerMatchup` y termina las decisiones de aprendizaje de miembros inactivos con `FinishInactiveDecision`, incluida la cancelación. La progresión aplica la experiencia y deja las elecciones pendientes al propietario de la sesión.
- **Resolución** recibe el RNG del llamador. `SelectForTurn` conserva el camino de las políticas con RNG y la decisión determinista de las demás. El rechazo previo mantiene la selección disponible. Las trazas de combate, entrenador, cambios, experiencia y efectos observan estas rutas.
- **Application** prepara los encuentros, coordina recompensas, decisiones, evolución y continuación de la campaña con World. Interpreta victoria, derrota, huida, captura, interrupción y demás resultados. Godot presenta mensajes y devuelve el control. Battle solo referencia Core. Forge suministra datos al recorrido nativo mediante los contratos existentes.

### Familias conservadas

Se mantienen separados los modificadores del atacante y las defensas del objetivo, la precisión y el crítico, la potencia condicional y por peso, el daño fijo y las fases de daño. Los golpes fijos y variables tienen condiciones de repetición distintas. Un efecto por impacto, una reacción por contacto y una modificación al finalizar el movimiento pueden ocurrir en momentos diferentes. La protección, los cambios de etapa, los estados principales, el deshielo y las reacciones conservan sus guardas.

Recuperación, absorción, retroceso y daño al fallar usan bases y destinatarios diferentes. Las habilidades y objetos de entrada, salida y caída, las trampas, las formas y las continuaciones de varios turnos mantienen sus puntos de aplicación. Dobles conserva la selección, el daño repartido y los relevos disponibles. En el cierre se conserva la secuencia de clima, habilidades, Aqua Ring, veneno y quemadura con orden de velocidad, atadura, Yawn y limpieza. Reordenar estas fases puede consumir otras extracciones aun con los mismos HP finales.

## Perfiles de campaña y generación

`CampaignBattleRules` contiene decisiones de Hoenn sobre niveles iniciales, movimientos, umbral de huida y recompensa del primer encuentro. `ProjectTrainerCatalog` aporta los perfiles propios. `TrainerMetadata` distingue el subconjunto de campaña del catálogo completo. `TrainerPartyFactory` mantiene la preparación acotada y la explícita. `SourceTrainerParties` cubre 12 equipos históricos. `SourceTrainerRick` delega en `TRAINER_RICK`. `SourceTrainerRewards` contiene 28 registros y `TrainerRewardCalculator` aplica las condiciones de recompensa. La extracción futura de estos perfiles deberá mantener las decisiones narrativas en Application y World.

Se conservan `TrainerSeedContractV1` y `SemanticTrainerTraceV1`. `eed-trainer-semantic-v1` define la codificación semántica con enteros little-endian, texto UTF-8 y CRC32B combinado con OTID por XOR. El flujo WORLD 1 aporta un OTID por miembro y la generación usa su flujo local. La codificación es independiente del ABI de C. `EditionUniformBestV1`, `SourceCheckBadMoveV2` y `SourceTryToFaintV3` identifican políticas distintas. Sustituir estos nombres por el de la política más reciente perdería información sobre decisiones y empates.

## Datos y procedencia

El proyecto enumera los 45 nombres físicos, los enlaces `Data/*.json` de Visual Studio y los identificadores `Emerald.Battle.Data.*`. Cada recurso tiene una única copia en `data/generated`. `BattleResources.Open` centraliza la apertura. Se comprobaron los nombres del manifiesto y la lectura de los recursos en el ensamblado. De los 45 archivos, 42 conservan los bytes de su entrada anterior.

| Familia | Intervención y condición de equivalencia |
| --- | --- |
| `direct-moves` | 365 filas base y tres suplementos de una fila (Gust, Snarl y Pursuit) en un documento. Se conservan los perfiles y su precedencia para PP, potencia, crítico y contacto. |
| `progression` | 29 entradas base y cuatro del suplemento de agua. `hoenn-starter-learnsets` mantiene su alcance propio. |
| `turn-order` | 52 objetos base y 68 del suplemento de bayas. Las tres coincidencias requieren concordancia de símbolo y parámetro. |
| `hp-items` | Se conserva el esquema 2 de 108, con dos objetos y doce huellas. Incluye las siete de 097, esquema 1 sin lectores que se retiró. |
| `trainer-metadata-campaign` y `trainer-metadata-complete` | 28 y 854 entradas. Difieren en la tercera especie de Wattson1 (Magnemite / Magneton) y en la grafía de Sand-Attack de Ben. Se mantienen ambos. `trainer-rick` se conserva por procedencia, sin lector operativo directo. |
| `contact-rules`, `contact-boundary` y `contact-spore` | Las 396 entradas de contacto, los requisitos previos a la extracción y la reacción condicional tienen responsabilidades distintas. |
| `move-metadata` | El archivo físico `move-metadata-012d.json` figura con ruta y huella en `ReusedInputs` de Easy Chat. Renombrarlo invalidaría la cadena de procedencia de tendencias, cuestionario y Godot. El nombre lógico ya es funcional. |

En progresión y orden de turno, `BattleResources.ReadPair` verifica la base mediante su digest original y el contrato del lector. Al regenerar hay que escribir `Base` antes de `Supplement` y preservar los bytes UTF-8 originales de la base, incluido el salto final cuando exista. Reformatear el documento puede invalidar la huella. Los demás perfiles de resolución, habilidades, objetos, aprendizaje y entrenadores conservan sus ámbitos y valores.

### Herramientas

[Emerald.BattleImport](../../tools/Emerald.BattleImport) sustituye el nombre de carpeta `Emerald.BattleImport.Cli`. La base carecía de proyecto ejecutable y de `Program.cs`. `ExpansionMacroResolver` resuelve macros para las pruebas de Core y Battle. `SourceInitializerFields` lee campos de inicializadores y `DirectMoveImporter` interpreta las definiciones revisadas, banderas y exclusiones de movimientos. Las pruebas de Battle los compilan por enlace y contrastan los perfiles con texto de fuente independiente. El juego no carga las fuentes históricas ni depende de esas herramientas.

No se localizó una cadena completa de extractores para reproducir los 45 documentos. Se preservaron los datos revisados y sus huellas. Los lectores auxiliares permiten verificar subconjuntos con las fuentes locales disponibles. Para ampliar la cobertura habrá que recuperar primero las entradas y los extractores correspondientes.

## Verificación de comportamiento

Se conservó el binario Release de la base antes de la intervención. La suite inicial de Battle pasó 1.838 pruebas con una omisión. Para repetir la comparación acotada con el corpus indicado en [compilación](../../BUILD-AND-RUN.md) se puede ejecutar

```powershell
dotnet test tests/Emerald.Battle.Tests/Emerald.Battle.Tests.csproj -c Release --filter FullyQualifiedName~BattleDeterminismTests
```

- `BattleDeterminismTests` fija seis huellas del binario original. Son 396 turnos a igual velocidad con Tackle, Mud-Slap, Waterfall, Ember, Quick Attack y Growl contra Tackle. Se usan semillas 0 a 63, 0xCAFEBABE y uint.MaxValue. Se incluyen los campos de las tuplas, los estados inicial y final del generador, resultados, efectos y PP.
- Un consumidor temporal común de los dos ensamblados comparó 1.395 líneas JSON byte por byte. Incluyó trazas de equipo, experiencia, entrenador, combate y cobertura, el conjunto anterior, huida permitida y prohibida, Poké Ball y Master Ball con flujo 7, rechazos, cambio válido, interrupción, Rick y cuatro perfiles propios. El SHA-256 común fue `A2422C1D5DB41FF6A6A1B439D016C5D8FF53D7C2E24E4F86285236A3D261422B`. Incluye el fallo histórico descrito abajo.
- Una segunda comparación con semillas 0 a 127 produjo salidas idénticas para 768 turnos de contacto (habilidades 9, 38 y 49 con HP completo o 1 HP) y 256 turnos de dobles (dos turnos consecutivos de Work Up por semilla). Se contrastaron las reacciones, resultados y estados del RNG.
- Con una copia instrumental temporal de Core se registraron flujo, contador y palabras a, b, c antes de cada `Next32`, incluida la inicialización. Las 31.858 entradas coincidieron en orden y contenido (SHA-256 `1F27367D2917A1086C765A58E25C5B376A53AA5932F2DFA2E2077A57E9990B46`). La salida coincidió con la obtenida sin instrumentación. Esta comparación cubre las rutas muestreadas. Los productos publicados usan Core ordinario.

La solución completa compiló en Debug y Release sin errores ni advertencias. En cada configuración pasaron 197 pruebas de Core, 1.851 de Battle y 2.251 de Application, 4.299 en total y cero fallos. Se incorporaron 13 comprobaciones de equipo, datos y determinismo. Se conserva la omisión histórica `BattleDamageParityTests.MatchesIndependentCReferenceVectors`. Se cubrieron GameSave V1–V18 y las 21 partidas de referencia. Pasaron los arneses de consola de MapImport, Events, Movement, Traversal, Warps y Poc. La subcomprobación de enlaces simbólicos en MapImport sigue limitada por los permisos de Windows.

### Recorridos en Windows

Escritorios Win32 privados, audio Dummy, entradas internas y perfiles de prueba independientes. Se usó el juego exportado Release salvo donde se indica.

- Rescate desde el camión, selección y nombre del inicial, victoria, laboratorio y recarga. Encuentros ordinarios con victoria y huida. Entrenamiento hasta nivel 9, victoria ante el rival en Ruta 103, regreso al laboratorio y recarga en procesos independientes. Se repitieron la recarga y la comparación de las 1.395 líneas con la distribución instalada.
- Developer Mode con victoria, mensajes, experiencia, evolución, cruce de Ruta 102 a Petalburg, interacción con un cartel, reapertura del menú y otro combate. Captura desde la mochila, cambio forzoso, derrota y recuperación en el centro. Aprendizaje y sustitución de movimiento, guardado y recarga. Revancha y evolución tras combate salvaje y de entrenador.
- Forge con el paquete regenerado de Ranger Trial, entrenador nativo, recorrido Creekside–Orchard, victoria salvaje y recarga. Studio y CLI produjeron el mismo manifiesto tras la misma edición de laboratorio.
- La comprobación de megaevolución requiere el controlador de Debug. Se verificó en Godot .NET con recursos locales temporales de la forma 935 y se comprobó la restitución de forma, habilidad y objeto. Esos recursos de prueba quedan fuera de la distribución.

## Hallazgos para después de la campaña

1. `BattleEffectParityScenario.Run` lanza `InvalidOperationException` en las cinco semillas declaradas en ambos binarios. `SingleEffect` busca `AccuracyStage` para Mud-Slap y recibe `StatGroup`. Una ejecución independiente confirmó `Flinch` para Waterfall. Revisar la traza y su referencia C antes de usarla como prueba de paridad.
2. `LastTrainerSwitch` se limpia en `ResolveTurn`. Al usar objetos o cambiar mediante `UsePlayerItem` o `SwitchPlayer` puede seguir describiendo el turno previo. Revisar la vigencia del diagnóstico al definir el próximo contrato de resultados.
3. La clasificación de 839 movimientos se mantuvo en uno con paridad probada, nueve ejecutables de fuente, 471 manuales sin paridad verificada y 358 solo con datos validados. La estabilidad frente a la base no acredita fidelidad completa a la fuente. Quedan los pivotes, interacciones de habilidades, presentación de dobles y demás carencias de la [hoja de ruta](../../ROADMAP.md). Retomar estas familias tras la campaña con pruebas de comportamiento y consumo de RNG independientes.
