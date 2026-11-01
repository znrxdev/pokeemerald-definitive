# Card original — refinamiento y tipografía compacta

Continuación del mismo encargo EMERALD-CANONICAL-BATTLE-PRESENTATION-BASELINE-001. Baseline recuperable anterior: e542308db8965cd47093c5cd26d7746372ea6c70. El propietario aprobó el encaje del sprite trasero y solicitó la distribución del HUD original; después pidió reducir la proporción del texto.

## Presentación

Card jugador: (122,76,112,40). Card rival: (6,6,112,30). Nombre/apodo en mayúsculas a la izquierda; símbolo de sexo derivado de la identidad existente; nivel alineado a la derecha. HP en rail central, números de HP debajo en la card del jugador, y EXP en la base. El rival conserva su barra de HP y no muestra EXP ni HP numérico, siguiendo la jerarquía original.

El marco, las etiquetas HP/EXP y los rails vacíos son recursos separados. No hay nombres, niveles, cifras de HP ni rellenos de HP/EXP horneados. Los dos PNG nuevos se encuentran en src/Emerald.Godot/BattlePresentation001/OriginalCards/. Procedencia y referencia del propietario en artwork/battle-presentation-001/ORIGINAL-CARD-PROVENANCE.json.

BattleCardFont001 es una fuente de píxel entero exclusiva de estas cards: glifos variables 4×7, M/W 5×7, con sombra de un píxel. Reduce el texto de TREECKO de aproximadamente 42 a 35 píxeles de avance y de 10 a 8 píxeles de altura visible. No usa escalado fraccionario, interpolación ni blur. El resto del menú conserva su fuente original. Los PNG de fuente y Pokémon permanecen intactos.

La card muestra el mismo dato completo en el snapshot; los nombres que no caben se abrevian visualmente con puntos. Los caracteres fuera del alfabeto de la fuente se muestran como ?, sin cambiar el apodo guardado.

## Datos dinámicos

BattleExperienceView001.From usa SpeciesCatalog y ExperienceTables existentes. EXP se representa respecto del inicio del nivel y del inicio del siguiente, sin crear otra fórmula de progresión. Nivel 100 deja la barra vacía, comprobado textualmente en battle_interface.c. La proyección no escribe sobre party, nivel, experiencia, dinero, PP, objetos ni RNG.

El relleno HP mantiene al menos un píxel cuando HP>0. EXP no nula dentro del nivel también conserva ese mínimo visual, según CalcBarFilledPixels de la fuente. HP=0 y progreso EXP=0 quedan vacíos. Los rails interiores son HP 58×4 y EXP 78×3; son tamaños de esta presentación, no una declaración de dimensiones nativas exactas.

Para Treecko MediumSlow nivel 30, el rango real es **21760 → 24294**. La prueba real de Rick registra **21760 → 21766** después del primer Wurmple y **21772** al final; no se inventa una ganancia de EXP para el arte. El progreso inicial dibuja cero píxeles y tras el KO un píxel azul, de acuerdo con el mínimo y la cuantización. La prueba visual 12/36, Lv13 y EXP 1524 dentro de 1261→1612 es un fixture de composición claramente rotulado, no la partida del propietario.

Dos aserciones iniciales fallaron porque sus fixtures calculaban erróneamente el piso de nivel 30 como 21600. Se conservaron los fallos; se contrastó independientemente la fórmula fuente MediumSlow (6n³/5−15n²+100n−140), que da 21760, y se corrigieron los fixtures. No se cambió el motor para hacerlos pasar.

El símbolo de sexo solo lee personality y GenderRatio ya importados. Usa los casos fijos 0/254/255 y el umbral del byte inferior verificados en pokemon.c. No genera identidad, OTID, CRC ni consume RNG; no inicia el trabajo futuro de identidad nativa.

## Verificación

Se añaden 18 casos Application: umbral de sexo, EXP inicial/intermedia/casi completa, reinicio de nivel, nivel máximo, rango real de crecimiento y actualización del menú después de un KO real. Se conservan los 16 casos de composición, la oclusión de dos filas del sprite trasero y todos los tests previos de Battle/GameSave.

Las pruebas gráficas usan ocho fixtures con la vista de producción en escritorios privados a 30/60 FPS. El driver de NPC utiliza menú/turnos reales y captura trainer-exp-progress después del primer KO. La prueba de guardado ejecuta write y read en procesos separados, con el mismo archivo V1 y el mismo RNG del transcript previo. La comparación independiente de píxeles Pokémon usa las mismas posiciones literales, demostrando que el encaje aprobado no cambió.

Los resultados finales, commits, hashes, FPS de muestra, manifiestos y build activa se registran en C:\Users\PC\Documents\Codex\battle-presentation-001\reports\HUD-ORIGINAL-FINAL-RESULT.json. Las evidencias anteriores no se eliminan ni se presentan como pruebas nuevas de este refinamiento.

## Recuperación y siguiente paso

Conservar e542308 y la build bp001-can anteriores, además de 8ddd0eb y sv001-can. Para recuperar, usar un workspace nuevo del commit elegido y su build, sin reset/clean del activo y sin escribir sobre partidas reales.

Revisión visual final del propietario sobre la card compacta. No iniciar otra familia Battle, identidad nativa/OTID/CRC/RNG, nuevos biomas ni GameSave V2 automáticamente. Battle global PARTIAL; gameplay autónomo NOT_TESTED.
