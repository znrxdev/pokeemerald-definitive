# CODEX-HANDOFF — Battle Presentation Baseline 001

> Actualización vigente: [ORIGINAL-CARD-REFINEMENT.md](ORIGINAL-CARD-REFINEMENT.md). El propietario aprobó el encaje del sprite; la card ahora sigue la distribución original y usa tipografía compacta, HP y EXP reales. Resultado/commit actuales en C:\Users\PC\Documents\Codex\battle-presentation-001\reports\HUD-ORIGINAL-FINAL-RESULT.json. Los apartados siguientes conservan el informe de la primera baseline e542308 y sus resultados históricos.

TASK_ID: EMERALD-CANONICAL-BATTLE-PRESENTATION-BASELINE-001
STATUS: CANONICAL_IMPLEMENTED_RUNTIME_VERIFIED; OWNER_FINAL_VISUAL_REVIEW_PENDING.

La baseline visual está integrada en el csharp/game real desde GameSave V1 `8ddd0eb37672735b1064ea5639b5a040fb4b46a1`. El checkpoint de staging es `0359a6631c563a37ff469994169795db231ba3e2`; el commit canónico final se registra en el informe externo FINAL-RESULT.json y en Git HEAD después del cierre.

## Cambio aceptado durante la implementación

El propietario aclaró que el sprite trasero está diseñado para continuar detrás del panel. La primera composición de staging lo trataba como un cuerpo completo apoyado en el suelo y dejaba expuesto su borde inferior incompleto. Esa composición fue sustituida y sus evidencias permanecen conservadas.

El jugador usa ahora un anclaje compartido x=72, borde inferior de tinta y=120, con primer plano en y=118. Se ocultan intencionadamente dos filas inferiores, a tamaño nativo. El rival permanece completo sobre su plataforma. No hay offsets por Treecko ni modificación de PNGs. FullInk/Visible/HiddenBottomPixels documentan la distinción; no se denomina este comportamiento «cero clipping».

## Implementación

- BattleLayout001 centraliza áreas seguras, colocación, oclusión, anchura de texto y geometría de HP.
- BattleOverlay066 sigue siendo la vista existente; se presenta en un CanvasLayer del SubViewport original 240×160, con escala nearest 3×.
- Fondo, plataformas, marco HUD y marco inferior son cinco recursos independientes. Los marcos no contienen nombres, HP, PP ni Pokémon horneados.
- TrainerBattleMenu098 conserva íntegramente Handle y sus reglas. Su snapshot añade apodos/nombres, estados y tipos desde los datos existentes.
- SourceBitmapFont066 conserva el archivo fuente; elimina el fondo blanco de las celdas solo en una copia runtime. Glifos ausentes usan ?, sin alterar el apodo guardado.
- La prueba visual usa la misma vista de producción con siete fixtures explícitos. La prueba de Rick usa NPC, menú, turnos y resultados reales; no inyecta una victoria.

## Evidencia nueva en canónico

- Build de solución y exportación Windows x64: PASS.
- Core 31 PASS; Battle 1267 PASS + 1 SKIP heredado; Application 53 PASS (16 casos nuevos).
- MapImport 34, PoC 107, Events 37, Movement 47, Traversal 52 y Warps 60 PASS.
- Total: 1688 PASS, 0 FAIL, 1 SKIP heredado. No se presentan ejecuciones repetidas como casos nuevos.
- Godot y Windows a límites 30/60: siete casos visuales en cada ejecución, geometría válida, party/RNG/dinero sin cambios.
- Comparación independiente System.Drawing: 13.557 píxeles opacos visibles comparados por conjunto de siete capturas, con cero diferencias en cada una de las cuatro ejecuciones canónicas. Las posiciones esperadas son literales y las imágenes de referencia son los PNG originales.
- 28 PNG Pokémon originales: SHA-256 idénticos a la baseline.
- Victoria de Rick → recompensa 64 una sola vez → mundo → guardado → salida completa → segundo proceso → carga/F9: PASS en Godot y Windows. Identidad 100, HP 73, PP 28/30, EXP 21772, EV HP 2, flags/ledger y RNG permanecen según transcript independiente.
- Save de prueba V1: 4386 bytes, SHA-256 83DD08549F93FBD8F9FFE249680544EA0446A78F07E08A4E37D3D787A384849A; idéntico al de la entrega anterior.
- Derrota confirmada y error técnico: PASS en Godot; no se amplía la política de whiteout.

Las medias de 32 intervalos FramePostDraw después del calentamiento están próximas a 30/60 FPS. Engine.GetFramesPerSecond conserva en algunas ejecuciones de 60 una media de arranque de 26/29; se entregan ambos datos y los intervalos. No es una certificación de rendimiento sostenido.

## Incidencias conservadas

Una compilación inicial falló por dos imports de namespace ausentes; corregido. El primer driver cross-process falló antes de abrir Godot porque faltaba el directorio padre privado; creado y repetido correctamente, preservando el log. La primera agregación PowerShell de píxeles produjo total null, aunque los 14 registros individuales eran válidos; el agregador fue corregido y los recibos canónicos contienen 13557. Los finales de línea de los seis archivos existentes se conservan según baseline para evitar cambios masivos de formato. Estas incidencias no quedan ocultas ni se cuentan como PASS.

## Ubicaciones y recuperación

Workspace de entrega: C:\Users\PC\Documents\Codex\battle-presentation-001
Evidencias: evidence/; pruebas compiladas TRX y TEST-EVIDENCE.json en reports/; saves privados: private-saves/.
Windows canónico activo preparado: ROOT\csharp\releases\051\bp001-can\EmeraldDefinitive051.exe.
Windows GameSave anterior protegido: ROOT\csharp\releases\051\sv001-can\EmeraldDefinitive051.exe.
Manifiestos: EXACT-PROMOTION-MANIFEST-FINAL.json, ART-MANIFEST-FINAL.json, WINDOWS-PAYLOAD-MANIFEST.json y ORIGINAL-SPRITE-ALPHA-BOUNDS.json.

Recuperación: crear un checkout/workspace nuevo de 8ddd0eb..., conservar sus recursos y usar el export sv001-can anterior. No ejecutar reset/clean ni sobrescribir el checkout activo o las partidas para volver a esa baseline. El recibo anterior de build activa se conserva en evidence/ACTIVE-WINDOWS-PREVIOUS-RECEIPT.json.

## Límites y protección

Una baseline terrestre exterior y la presentación single existente; no todos los biomas, HUD doble, animaciones completas ni modernización global de especies. Battle global sigue PARTIAL y gameplay autónomo NOT_TESTED. El SKIP histórico de vectores C independientes se conserva; no se ejecutó C para eliminarlo. La derrota conserva la política canónica previa de whiteout parcial. Los glyphs fuera del alfabeto bitmap usan ?.

Todas las ventanas de validación se ejecutaron en escritorios privados inactivos, sin switch ni fallback. No se escribieron saves reales. No se modificaron fuentes/reglas Battle, World, Core, GameSave, Forge, 066/068, M136 histórico, checkout C, D: ni junctions. Del checkout C se leyó texto estático de posicionamiento; nunca se compiló ni ejecutó. La comprobación de protección es acotada al diff/manifiestos y al alcance efectivo de operaciones, no una nueva auditoría integral de todos los históricos.

## NEXT_EXACT_TASK

Revisar visualmente la composición corregida con el propietario. Conservar esta baseline recuperable. Cualquier siguiente trabajo de identidad nativa/OTID/CRC/RNG requiere su propio encargo; no se inició automáticamente. No continuar Battle histórico ni generar ZIP técnico de rutina.
