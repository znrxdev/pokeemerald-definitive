# Cierre002 — IA, cambios y conformidad de turnos

TASK_ID: EMERALD-CANONICAL-BATTLE-AI-SWITCHING-TURN-CONFORMANCE-002.
Estado global: PARTIAL. No se inicia una misión nueva fuera de este alcance.

Canónico inicial d2e9679a31dd582452f7b1cb7063db6e30714383. Código promovido
51cb3c8521d61aadb9be1a09ecd69f9ce4bb4550. Fuente de build Windows/staging
526eb44a839df4ff5bda20e66252949fe6d3fe21. Este handoff es posterior y documental.
El workspace y todos los receipts están en
`C:\Users\PC\Documents\Codex\battle-ai-switching-002`.

Se reutilizó el canónico con campaña Ruta103, GameSaveV1/V2 y el único motor
Battle. El staging usa además la beta aprobada6edac6e (intro y frontend003,
protagonistas originales). Esa presentación sigue sin promoverse al canónico:
la promoción002 solo contiene reglas, consumidores, tests, prueba diagnóstica
y documentación. No sustituir el frontend al retomar Battle.

## Antes → después

- FlagsCHECK_BAD_MOVE antes favorecían daño/accuracy/KO con un scorer de edición.
  Ahora seis perfiles fuente usan base100 y deducciones fuente revisadas,
  legalidad compartida, preview sin RNG y selección uniforme comprometida.
- Antes un preflight incompleto podía cambiar party antes de rechazar un
  drenaje contra el entrante. Ahora todos inspeccionan el contexto propuesto
  antes de comprometer identidad/PS/PP/slot/volátiles/RNG.
- Antes EXP/EV arrastraba participantes de un rival anterior. Ahora se inicia
  la máscara de participación de cada rival con el jugador activo.
- Antes Toxic arrastraba escalada al reentrar. Ahora conserva ToxicPoison
  y reinicia únicamente su contador de estancia en campo.
- Antes NaturalCure/Regenerator no resolvían la salida singles. Ahora curan
  el estado/PS del saliente y lo sincronizan una vez antes de cargar la reserva.
- Antes se aceptaban cambios bajo trapping por habilidades. Ahora se aplican
  ShadowTag/ArenaTrap/MagnetPull y sus excepciones modernas revisadas.
- Antes los residuales iban rival→jugador y podían producir un Draw falso.
  Ahora usan fases y velocidad, deteniéndose tras KO terminal del equipo.
- Antes la IA no podía optar por un cambio voluntario. Ahora existe la rama
  acotada ALL_MOVES_BAD con un único reserve efectivo, sin duplicar el motor.
- La UI ya no comunica éxito al rechazar un cambio ni divide por cero si
  no hay choices. Bind se rechaza explícitamente hasta implementar su familia.
- El recorrido real expuso Absorb contra Illuminate; se eliminó solo esa
  restricción artificial tras verificar que no altera el callback de drenaje.

## Evidencia nueva

- Canónico: build0errores/0advertencias;1584C#PASS,1SKIP histórico,0FAIL.
  Battle1413, Application140, Core31. El SKIP crítico×2 histórico permanece
  justificado frente a configuraciónGEN9×1,5; no se convirtió en PASS.
- Seis harnesses,339comprobaciones PASS,4workers: MapImport/Poc/Traversal/
  Events/Warps/Movement. No sumar ejecuciones repetidas como nueva cobertura.
- Godot30, Windows60 y Godot del canónico30: Rick→Allen→Tiana por NPCs y
  movimiento,6rivales,12turnos de movimientos, cambio obligado y voluntario
  por UI,3recompensas/176, retorno al mundo. Son diagnósticos dirigidos con
  party privada3miembros, no adquisición legal ni gameplay autónomo.
- Carga cruzada Godot↔Windows en procesos distintos: state/party/HP/PP/EXP,
  OTID del jugador, RNG/fingerprint/save idénticos; Tiana no vuelve a pagar.
  NextRandom32 independiente:2613344771; contador final117.
-12elecciones IA cotejadas mediante aritméticaSFC independiente, más vectores
  unitarios literales de scores/desempates/estado siguiente.
-10PNG de presentación Battle idénticos a opponent-center-windows60.
  Intro→PressStart:0de1.116.000píxeles distintos. Los límitesFPS no se
  presentan como benchmarks sostenidos.

Ver FINAL-REPORT.json, evidence/PROMOTION.json, canonical-tests002,
GODOT-INDEPENDENT-RUNTIME.json, WINDOWS-INDEPENDENT-RUNTIME.json,
VISUAL-REGRESSION.json y los manifiestos finales del workspace.

## Límites reales

La política nueva acredita scoringCHECK_BAD_MOVE sobre estado conocido:
NO reproduce preparación de conocimiento/predicción y sus consumos nativos.
RivalesRoute103 flags7/11 conservan edition-uniform-best-v1 y su heurística
anterior, no toda la IA nativa. Traineritems/switchAI general, selección
GetBestMonVanilla entre varias reservas, Smart/Ace/randomswitchin, cambios
forzados por movimientos, trapping volátil y callbacks de salida dobles siguen
parciales. Los reemplazos existentes toman primer elegible; esto es exacto
solo cuando queda una reserva o el contrato exige esa secuencia.
Gas/Shield/grounding no modelados y pares de cambio rival+ítem/doble cambio
del nuevo perfil se rechazan atómicamente. No se eliminó cobertura para simular
soporte. Bind ya no pasa como mero daño; su familia debe implementarse.

El OTID por miembro de la campaña legal se conserva por los tests existentes;
el diagnóstico gráfico usa el contratoV2 player-identity y no inventa ese
campo. Los gates de Save rechazaron una preparación incorrecta y un path de
slot absoluto durante el desarrollo; se corrigieron los runners, no Save.
Los intentos fallidos y el controlador que repetía POKéMON se conservan.

Battle global y conformidad IA global siguen PARTIAL.
AUTONOMOUS_GAMEPLAY_STATUS=NOT_TESTED.

## NEXT_EXACT_TASK

Ampliar el contrato de IA nativa por etapas: conocimiento/visibilidad y su
RNG, estimación fuente93%, TRY_TO_FAINT/CHECK_VIABILITY para los flags7/11
del rival; después GetBestMonVanilla y reservas múltiples. Reutilizar los
consumidores y los vectores actuales; no cambiar silenciosamente al scorer
antiguo ni certificar source parity por un replay. Bind/forzados y dobles
quedan detrás de esas fronteras. No iniciar ese nuevo hito automáticamente.
