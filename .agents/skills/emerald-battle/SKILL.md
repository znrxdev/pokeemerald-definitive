---
name: emerald-battle
description: Implementa y verifica reglas de combate del motor en C#. Úsala para orden de acciones, daño, efectos, IA, estado temporal y cambios en el consumo de RNG.
---

# Combate

Mientras Battle esté congelado, usa esta skill para diagnóstico y verificación. Los cambios de reglas requieren que el propietario autorice retomar Battle, aunque el cambio se plantee en datos o en otro ensamblado. Registra los bloqueos de campaña en el [backlog de dependencias](../../../docs/development/campaign-battle-backlog.md).

- Sigue la entrada de turno y las transiciones de `BattleState` en [Emerald.Battle](../../../src/Emerald.Battle). Localiza cuándo se resuelve el efecto y comprueba su interacción con precisión, daño, reacciones, cambios de combatiente y final de turno. Identifica el comportamiento de la versión existente y la configuración registrada de `pokeemerald-expansion` al evaluar diferencias.
- Reutiliza los resolutores del motor para efectos de la misma familia. Añade datos declarativos cuando describan variaciones de una regla común. Separa el estado temporal de batalla del estado persistente del equipo. Devuelve resultados para que Application y Godot los presenten.
- Usa el flujo de `Sfc32Random` de la sesión y termina el turno con un estado reproducible. Mantén la aleatoriedad visual separada. Si el orden de resolución modifica el consumo, verifica el resultado y la posición del flujo antes de cerrar el cambio.
- En [Battle.Tests](../../../tests/Emerald.Battle.Tests), ejecuta un turno con datos sintéticos, una semilla conocida y expectativas independientes. Comprueba individuales, dobles o IA cuando compartan la ruta afectada. Para efectos persistentes, verifica el traspaso a través de Application.
- Valida también los resultados. Preserva EXP, EV y aprendizaje disponible cuando un movimiento del catálogo aún carece de implementación. Presenta el aviso correspondiente y permite confirmar el resultado antes de devolver el control.
- Nombra los efectos por lo que hacen y conserva las versiones de corpus y los IDs de recursos. Sigue el [recorrido de combate](../../../docs/development/combate.md) para documentar cambios al flujo de turnos o resultados.
- En refactorizaciones, conserva una referencia ejecutable anterior y compara las trazas y los estados del RNG con las mismas decisiones, incluidos rechazos y cancelaciones. Consulta la [auditoría de Battle](../../../docs/development/battle-audit.md) antes de reagrupar datos con huellas o cambiar las fases de sincronización del equipo.
