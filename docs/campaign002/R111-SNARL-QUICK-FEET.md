# R111 · Snarl, Quick Feet y continuidad V16

Reglas verificadas en el commit `ba57e825e8ef8373c4cf70caab71e8ff526b310d` de `feature/campaign002-route102-petalburg-scott`. R111 queda `PARTIAL` por los perfiles visuales y sonoros pendientes. Campaña 002 conserva la aceptación del recorrido hasta Scott y sigue `NOT_PROMOTED`.

| Contrato fuente | Implementación | Prueba y evidencia del staging | Estado |
| --- | --- | --- | --- |
| Poochyena evoluciona al nivel 18 y ofrece Snarl. Zigzagoon evoluciona al 20 y ofrece Slash. | El catálogo compartido de evolución genera las ofertas y conserva la ranura de habilidad o su máscara de posibilidades. | `PostBattleEvolutionIntegration105Tests` cubre las seis combinaciones de propuestas y dos victorias controladas que alcanzan el nivel requerido. `evidence/C002-R111-RULES-2/focused.log`. | `UNIT_TESTED` para contrato, aplazamiento y V16. Perfiles de escena pendientes. |
| Snarl es un movimiento especial de tipo Siniestro de 55 de potencia, 95 % de precisión y 15 PP. | Battle usa el catálogo común, el alcance a dos adversarios y la reducción de un nivel de Ataque Especial por objetivo elegible. | Tests de individuales, dobles, Soundproof y bloqueo del efecto secundario. `evidence/C002-R111-RULES-2/regression.log`. | `UNIT_TESTED` para reglas de combate. Efectos visuales y audio pendientes. |
| Quick Feet aumenta la Velocidad efectiva un 50 % con un estado principal. | Cálculo compartido entre individuales, dobles y movimientos dependientes de Velocidad. Omite la reducción de Velocidad por parálisis y conserva su comprobación de acción. | Cinco casos de estado con orden de turno controlado. `evidence/C002-R111-RULES-2/focused.log`. | `UNIT_TESTED`. |
| El jugador vuelve al mapa con su progreso aunque falte un perfil de escena. | Se usa el aplazamiento existente al finalizar el combate. Los dos casos mantienen nivel, experiencia, identidad, RNG y recodificación de V16. El reloj fijo del fixture aísla las comparaciones de bytes. | `MissingBattleProfileDefersFamilyEvolutionAndKeepsPostBattleV16Reloadable`. `evidence/C002-R111-RULES-2/regression.log`. | `UNIT_TESTED` para el componente. |
| Nueva Partida llega al final del diálogo de Scott. | Se ejercitaron la historia y Battle con entradas dirigidas y partidas privadas. | Godot con Brendan y Torchic. Windows con May y Mudkip. Blasco capturó a Ralts y el control volvió al jugador en Petalia en ambos. `evidence/C002-R111-SCOTT-1/result.json`. | `RUNTIME_VERIFIED` para estos dos recorridos. |
| El export se recupera desde Git. | Archivos del commit extraídos con `git archive`, compilados en .NET y exportados con Godot Mono 4.7.2. | Release PE x64 arrancó en modo headless. Export y directorios temporales retirados. `evidence/C002-R111-GIT-EXPORT-1/result.json`. | `RUNTIME_VERIFIED` para arranque Release. |

Pasaron 3.640 pruebas xUnit con una omisión histórica del oráculo C de daño, 245 escenarios de mundo e importación y 107 comprobaciones del PoC. Los recorridos gráficos usaron assemblies R111, el pack base R106 y recursos ya integrados en R110. La reconstrucción Release desde el commit se probó por separado.

El contrato de datos y los hashes de la fuente congelada están en [R111-SOURCE-CONTRACT.json](R111-SOURCE-CONTRACT.json). El sello local `evidence/C002-R111-VERIFICATION.json` tiene SHA-256 `bd6136f16647300113414d02de00e00e4e096cc1171c128846ca5c156a13e479`.

## Pendientes

El catálogo de Pokédex aporta los frontales normales y cries de Mightyena y Linoone. Para habilitar sus evoluciones faltan perfiles de envío y de escena, fotogramas de combate, variantes de paleta y audio de los consumidores correspondientes. También quedan la secuencia audiovisual de Snarl y Moxie al finalizar un movimiento que causa un KO. El siguiente combate con las dos formas evolucionadas y su recarga en ambos hosts siguen pendientes.

Las validaciones nuevas se hacen con compilaciones temporales dentro de la raíz de coordinación. Se conserva el recibo y se desactiva la compilación compartida de Roslyn en el entorno privado para que el servidor de compilación libere los archivos al acabar.
