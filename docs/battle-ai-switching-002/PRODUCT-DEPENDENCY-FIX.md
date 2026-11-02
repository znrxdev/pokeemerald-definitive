# Dependencia descubierta por runtime

Con el scorer fuente ya no se favorece siempre Tackle por daño estimado.
El Shroomish auténtico de Tiana pudo elegir Absorb contra Volbeat/Illuminate.
La guardia histórica de drenaje excluía Illuminate como habilidad del objetivo
y abortó el evento antes de acreditar una victoria. El fallo se conserva en
`godot-switching30-r2`; no se reclasifica como PASS.

Illuminate solo afecta sus fases de precisión/evasión/pérdida de accuracy
en la configuraciónGEN9; no cambia el daño recibido ni el callback de drenaje.
Se amplía exclusivamente TargetSupported para esta habilidad, reutilizando
el cálculo actual de daño y curación. Fuente: battle_util.c10470–10474 y
la rama de curación por daño; la protección de stats ya reside en SourceStatRules.

Dos oráculos independientes nuevos fijan9PS reales perdidos y curación
floor(9*50/100)=4, aunque el daño calculado sea overkill. Absorb y MegaDrain
contra Illuminate pasan. No se suprimen guardas de Gas, objetos o contextos
no revisados. Suite completa actualizada1582PASS,1SKIP histórico,0FAIL.
Los nuevos recorridos deben confirmar el camino que antes estaba bloqueado.
