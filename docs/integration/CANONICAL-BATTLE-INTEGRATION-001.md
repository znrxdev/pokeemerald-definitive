# Integración canónica de Battle 067 después de M136

TASK_ID: EMERALD-POST-M136-CANONICAL-BATTLE-APPLICATION-WORLD-INTEGRATION-001

El módulo Emerald.Battle y sus recursos se promueven desde M136 (1e0aad392e242f849409195dc09504ab78d0f776), sin modificar el laboratorio ni copiar 067/g. Core comparte un único modelo persistente y la API Sfc32State/Capture añadida de forma compatible. Application referencia Battle; World no depende de Battle y continúa usando su ejecutor original. Godot presenta snapshots y entrega comandos a Application.

## Ownership y lifecycle

ApplicationGameState es el owner de PartyState, InventoryState, WalletState y Sfc32Random. TrainerBattleSession utiliza la misma PartyState y recibe ref al RNG de Application para entradas, turnos, objetos, cambios y aprendizaje. La generación local del equipo rival usa entradas explícitas distintas; no consume ni reemplaza el RNG del mundo.

WorldEventSession integra INativeTrainerBattleService098 en el EventScriptExecutor existente. StartTrainerBattle suspende el mismo executionId. El menú M98 y la presentación M66 se reutilizan sin CampaignBattleSession066. OverworldSessionOwner retiene TraversalSession al reemplazar el nodo de presentación, incluso cuando el evento ya acabó.

La victoria real de Battle muestra el texto de derrota; su confirmación aplica el payout fuente saturado y el flag nativo, marcando el ledger World al final. No hay mutación fallible de inventario después de adquirir el reward key. La siguiente interacción con el entrenador vencido ejecuta su diálogo posterior sin nuevo pago, EXP ni RNG. El error técnico/cancelación recupera in situ la party/bag/RNG acotados y libera la continuación. La derrota confirmada conserva sus efectos y NO ejecuta las operaciones posteriores de victoria.

## Alcance comprobable

Ruta102 y Rick son originales: dos Wurmple nivel4, recompensa64, flag nativo1895. Se reutilizan mapas/eventos/assets ya importados y se conserva un corpus crudo mínimo de tres archivos/6570bytes para los oráculos. No se genera un entrenador artificial.

Los perfiles Fixtures/canonical-trainer-{win,loss,error}.json son entradas dirigidas explícitas al mismo TraversalHost; no son GameSave, nueva partida nativa, identidad CRC/OTID ni gameplay autónomo. El perfil de victoria usa el vector Treecko30/QuickAttack ya retenido en M135. La política IA es CheckBadMove parcial.

La apertura normal sin perfil no inventa party ni semillas de entrenador. La futura campaña debe aportar sus owners e inputs reales. Un resultado Lost deja la party debilitada y libera el control, marcando necesidad de recuperación; el whiteout general del canónico NO se implementa aquí. El whiteout y las demás funcionalidades M136 no promovidas permanecen intactas en el laboratorio.

## Construcción y pruebas

.NET8/x64, SDK y Godot Mono registrados en config/toolchain.local.json, sin DLL o proyectos apuntando a067. NuGet usa el feed registrado de csharp/toolchains y los mismos paquetes de tests ya existentes. Solución PokemonEmeraldDefinitive.slnx. Tests: Emerald.Battle.Tests, Emerald.Application.Tests, Core y harness existentes. La exportación existente admite --no-portable-copy para evitar duplicar el payload; respeta las cachés explícitas del caller. Sus presets temporales se restauran byte a byte.

Las pruebas gráficas automatizadas deben ejecutarse en un escritorio Win32 privado INACTIVO. No usar lanzadores históricos que abran en el escritorio del propietario para pruebas. El runtime dirigido usa --trainer-integration-proof=win|loss|error y --evidence-dir=<directorio nuevo>, o --trainer-start=res://Fixtures/canonical-trainer-win.json para prueba manual interactiva. No se inyectan victorias. El nombre legado EmeraldDefinitive051.exe procede del exportador existente; no identifica la revisión del código.

## Límites y siguiente trabajo

Battle global PARTIAL. Native AI/CRC/OTID, GameSaveV1, campaña completa y AUTONOMOUS_GAMEPLAY siguen sin acreditación. No se promueven el reloj, boot, capturas/PC, whiteout completo ni Woods/Rustboro M136 por copiar el laboratorio entero. No se modifica Forge,068,066,checkout C, saves o archivos D:.

Siguiente candidato: primer incremento de GameSaveV1 sobre estos owners canónicos, incluyendo RNG, party, inventario/wallet, posición/flags/vars y ledger de recompensas. Requiere nueva instrucción; no se inicia automáticamente.
