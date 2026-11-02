# IA y cambios002 — contrato acotado

Base canónica d2e9679; presentación aceptada en prototipo6edac6e. Los dominios
Battle/Application/World/Save eran byte-idénticos entre ambas bases. No se
promociona automáticamente la presentación del prototipo.

## IA

`source-bad-move-known-state-v2` reutiliza SourceBackedTrainerActionPolicy y
el único BattleState. Tiene base100, flags exactamente CHECK_BAD_MOVE,
deducciones20para inmunidad/bloqueo ordinarios y Contrary objetivo,
10para cambios de stats imposibles. No agrega daño, accuracy, supereficacia
o KO al score de ese flag. CanSelectMove/PP siguen siendo la legalidad.
Decide no muta ni consume RNG; selección comprometida usa high-half de
Random16 y un draw incluso con un candidato. Struggle conserva su contrato.

Está habilitado por Application para los seis perfiles fuente flag1:
Rick, Allen, Tiana, Calvin1, GruntPetalburgWoods y GruntRusturfTunnel.
Sus familias tempranas están verificadas; otras familias/flags se rechazan
si se solicitan a este modo. Rivales7/11 conservan el contrato anterior
edition-uniform-best-v1; su heurística no se presenta como IA nativa.

El nuevo modo usa estado conocido: no emula conocimiento/predicción nativos
ni los draws de preparación de habilidad/objeto. No acredita la secuencia
completa de la IA C. Soundproof/supresión/bypass no revisados se rechazan.

La rama ALL_MOVES_BAD de cambio rival se limita a un reserve saludable
con ataque efectivo, sin objetos/campo/hazards y habilidades ordinarias
expresamente revisadas.100% no consume RNG. Un ataque actual efectivo o
status evita esa rama. Multi-reserve/GetBestMonVanilla, Smart/Ace, ramas
de switching adicionales, trainer items y doble cambio siguen parciales.
Los pares no revisados de cambio rival con ítem/doble cambio se rechazan
antes de comprometer recursos.

## Cambios y turnos

- Todos los preflights de respuesta inspeccionan el entrante provisional,
  restaurando las referencias originales en finally; sin compromiso RNG.
- NaturalCure30 limpia al saliente; Regenerator144 cura floor(maxHP/3)
  con clamp antes de sincronizar la party. El KO no ejecuta estos callbacks.
- ShadowTag23/ArenaTrap71/MagnetPull42 impiden cambios ordinarios; Ghost,
  ShadowTag propio, Flying/Levitate y ShedShell usan las excepciones fuente.
  El selector fuente usa ShedShell bruto para esta comprobación incluso
  con Klutz. Gas/Shield y grounding especial no representados se rechazan.
- Stats/volátiles se limpian con el mecanismo existente; estado persistente
  se conserva excepto NaturalCure y contadorToxic al reentrar. Save no cambia.
- Participación EXP/EV se reinicia para cada nuevo rival, incluso reemplazo
  simultáneo; no cobran de rivales futuros los miembros que no participaron.
- Residuales singles: fases Poison/Toxic antesBurn, velocidad efectiva dentro
  de fase y empate de fin de turno existente. Se detienen tras KO terminal
  del equipo; con reservas continúan hasta la frontera de reemplazo existente.
- Bind deja de aceptarse como mero daño: no representa aún trapping/residual.
  Se mantiene una restricción explícita, no una resolución silenciosa errónea.

## Fuente estática efectiva

- src/battle_ai_main.c171–199,1381,1409,1469–1471,1738–1753,974–1017:
  base, deducciones y empate. src/random.c185–188: RandomUniform.
- include/config/ai.h11,58; src/battle_ai_switch.c482–550 y1414–1476:
  ALL_MOVES_BAD100%, contexto y orden. GetBestMonVanilla2482–2580 pendiente.
- src/battle_script_commands.c7488–7548 y data/battle_scripts_1.s3058–3085:
  salida. src/battle_util.c4991–5040: trapping; battle_main.c3967–3978:
  ShedShell bruto frente a habilidades. include/config/battle.h45,195: GEN_LATEST.
- battle_util.c1288–1320: participantes por rival. battle_end_turn.c560–563,
  battle_controllers.c1500: contadorToxic de campo no se recarga desde party.
- battle_end_turn.c30–41,1572–1573,1637,1673 y battle_scripts_1.s4131–4141:
  orden residual y checkteamslost inmediato.

No se ejecuta ni compila C. Los tests usan expectativas literales/cálculos
independientes; los recorridos gráficos son dirigidos, no gameplay autónomo.
SaveV1/V2, OTID, dueños de party/RNG, HUD y arte aceptado se preservan.
