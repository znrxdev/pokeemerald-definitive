# IA003 — contrato fuente investigado e incremento acotado

Se reutiliza SourceBackedTrainerActionPolicy. Este agente escribió únicamente
TrainerAiPolicy.Advanced003.cs y TrainerAiAdvanced003Tests.cs más este informe.
El integrador añade constructor/dispatch/commit en archivos compartidos.
No se compiló ni ejecutó C; no se modificó canónico, históricos o fixtures.

## Configuración efectiva: no aplicar93% indiscriminadamente

`include/config/ai.h:100` declara `AI_ROLL_ATTACKING=AI_ROLL_MAX`.
Líneas101–103 declaran mediana para DEFENDING y SWITCHIN_ATTACKING/DEFENDING.
`battle_ai_util.c:111–145` elige esos contextos. Por ello TRY_TO_FAINT en
este perfil usa el daño máximo100%, no93%. Risky/Conservative tienen otras
ramas y no están habilitados aquí.

El93% se define en `include/battle_ai_util.h:8–10`; DmgRoll en
`battle_ai_util.c:569–573` multiplica y divide por100 ANTES de
`AI_ApplyModifiersAfterDmgRoll`, líneas861–865 y978–987. No equivale a
multiplicar el daño final por93%. Ejemplo literal: Treecko5/Atk9 Leafage40
contra Mudkip5/Def10 genera daño base4. Máximo:STAB6×2=12.
Mediana:floor(4×93/100)=3,STAB4×2=8. floor(12×93/100)=11 sería incorrecto.

## TRY_TO_FAINT

`battle_ai_main.c:3075–3107`: si el movimiento dañino puedeKO, sumaFAST_KILL6
oSLOW_KILL4 (`include/battle_ai_main.h:39–40`). Status no cambia.
El camino last-chance de prioridad necesita predicción/RNG y queda excluido
por el perfil de movimientos prioridad0.
`battle_ai_util.c:1387–1443`: AI_WhoStrikesFirst considera al AI más rápido
cuando hay empate de velocidad; no muestrea el empate real del turno.
El ejecutor Battle conserva su propio RNG y orden de acciones.

Flags aceptados3 y11;11solo Scratch/Growl/Ember, donde
FORCE_SETUP_FIRST_TURN resulta inerte conforme al switch de
`battle_ai_main.c:6029–6097`. CHECK_VIABILITY no se acepta todavía en este modo.
La familia bandera3 acota Pound/Scratch/Tackle/Leafage/Ember/WaterGun/Growl/Leer.
Solo singles sin objetos y habilidades0/Overgrow65/Blaze66/Torrent67, sin
Endure. El preview reutiliza las fases autoritativas de DamageCalculator,
incluidos stats, etapas, burn y habilidad de inicial; nunca el stream propio.

Vectores independientes HardyIV0EV0 nivel5:

| Especie | HP/Atk/Def/SpA/SpD/Spe |
|---|---|
| Treecko |19/9/8/11/10/12|
| Torchic |19/11/9/12/10/9|
| Mudkip |20/12/10/10/10/9|

TorchicEmber→Treecko:base5→STAB7→efectivo14. Mediana12.
Con objetivo13PS, configMAX acreditaKO y score104 porque Torchic es lento;
Scratch6/Growl no reciben bonus. Con15PS, Ember vuelve100.
TreeckoLeafage→Mudkip12PS da score106; Pound4 y Leer quedan100 en flags3.
TorchicScratch→Mudkip5PS empataSpeed9 y obtiene106 por optimismo fuente.
BlazeTorchic6/19PS aumentaSpA12→18:base7→STAB10×2=20, KO19PS con score104.

Los tests fijan estos enteros, fronteras de elección de3slots y estado SFC
resultante. Las expectativas no consultan el scorer ni el daño bajo prueba.

## Conocimiento y RNG nativo: sigue parcial

`battle_ai_util.c:1761–1804` AI_DecideKnownAbilityForTurn:
habilidad propia/omnisciente/revelada/trapping conocida retorna sin draw.
Desconocida enumera slots de especie y RandomUniform, incluso un único slot.
`1807–1837` decide conocimiento de objeto y negación porKlutz/Embargo/MagicRoom.
`GetMovesArray`,2560–2566, devuelve movimientos privados del jugador solo
con omnisciencia; si no, usa historial de movimientos revelados.
La simulación AI_CalcDamage prepara también una variante de daño aleatorio
aunque el contexto consumidor elijaMAX. Ese prefijo tampoco está emulado.

Por tanto el nombre honesto del modo es `source-try-to-faint-known-state-v3`.
No certifica IA nativa completa, conocimiento oculto o su prefijo RNG.

## CHECK_VIABILITY: dependencias precisas para el siguiente incremento

`battle_ai_main.c:5996–6024` suma efecto primario, adicional y objeto;
`971` invoca después AI_CompareDamagingMoves,4093–4264, que suma+1a los mejores
por hits-to-KO, resistencia de berry, prioridad, charge, sacrificio,
KOgarantizado, accuracy y efecto. No equivale a ordenar siempre por daño.

Growl/Leer son EFFECT_STAT_CHANGE y additionalEffect guaranteed conchance0
(`moves_info.h:1147–1171,1202–1228`); pueden sumar dos veces su evaluación
de reducción: GetStatChangeScore y AdditionalEffectScore. En contexto útil
sinKO disponible son+4en total, no+2. IncreaseStatDownScore
(`battle_ai_util.c:2417–2496`) exige no estar ya≤stage3, no residualletal,
no habilidad que suba stats al perderlos y no KO disponible delAI.
Growl necesita movimiento físico CONOCIDO del jugador; Leer necesita
movimiento físico delAI. Ember10% no es guaranteed, por lo que esa parte
de AdditionalEffectScore no bonifica burn. Estos límites impiden activar
flags7honestamente sin más historial/fases.

## Reservas múltiples: contrato para trabajo posterior

`battle_ai_switch.c:2482–2580` GetBestMonVanilla:
BatonPass→mejor resistencia con ataque supereficaz→mayor daño→fallback.
Mayor daño usa `>` y conserva primero en empate. El tipo defensivo suma
efectividad frente a cada tipo del oponente (monotipo se duplica;
inmunidad se convierte0,1), no una simple multiplicación global.
La máscara typeMatchupIds se acumula al mejorar bestResist, no se vacía.
`2025–2047` GetSwitchinCandidate elige el último bit si no hayrandomflag.
`2050–2072` fallback recorre del final mientrasindex>0, no≥0.
`2607–2643` SEQUENCE_SWITCHING eligeprimerlegal; SMART_MON usaotroalgoritmo.
No sustituir por heurística de mayor nivel/tipo y llamarla source-conformant.
