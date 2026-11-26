# Campaña 003 · Bide en Battle

**Código** 00b3a5d7932a09b691cab425a36eb138936343db · **Estado** RUNTIME_VERIFIED para individuales dirigidos y UNIT_TESTED para dobles.

**Alcance** · Mudkip obtiene Bide al nivel 15. El movimiento de tipo Normal tiene prioridad +1 y 10 PP. La edición usa la configuración efectiva del motor de Expansion y conserva el aprendizaje temprano de Mudkip.

| Contrato | Implementación | Prueba |
| --- | --- | --- |
| Inicio, espera y represalia | Battle cobra un PP al iniciar. Conserva dos turnos de carga en el participante activo. La elección queda comprometida y el controlador compartido continúa la acción. | Ejecución con cero PP restantes, rechazo de un movimiento alternativo, interrupción por retroceso y reinicio de la carga. |
| Daño devuelto | Se acumulan los PS efectivamente perdidos por ataques directos. Se devuelve el doble al último atacante, también si fue un aliado. Si ese puesto está vacío se elige un rival vivo. | Individuales y dobles, cambio de objetivo, veneno, un impacto de Falsotortazo con daño cero, inmunidad Fantasma, Protección y bloqueo de prioridad por Dazzling. |
| Manejo del encuentro | La represalia pasa por las fases existentes de contacto, objetos, PS, KO y progresión. Los estados de Bide pertenecen al combate. | Pruebas de PP y continuidad, retorno después de dos batallas ordinarias y recarga de la partida en los dos clientes. |
| Presentación | Application encola carga, mensaje intermedio, liberación y fallo. Godot usa el sprite del participante, un pulso de paleta y los efectos de impacto integrados. | Capturas de carga, mensaje de espera, impactos y elección del movimiento que se sustituye. El controlador Dummy registra los sonidos en el runtime. |

La carga usa el audio integrado de Harden como adaptación de presentación. Los tres acentos de impacto usan Comet Punch. La mezcla queda pendiente de escucha del propietario. La nomenclatura, el ritmo visual y los recursos reutilizados pertenecen al proyecto C#.

El recorrido gráfico parte de una copia sellada de la partida posterior a Scott. El arnés prepara a Mudkip al nivel 14 con un punto de experiencia por ganar. El primer combate entrega la EXP y activa el aprendizaje desde el menú común. En el segundo se ejecutan los tres turnos de Bide. El guardado V15 conserva nueve PP y el progreso. Una prueba separada carga el V16 de captura y evolución de R109 en los dos hosts. Los casos de dobles se verifican en el motor.

**Evidencia local** · evidence/C003-BATTLE-BIDE-1 en el workspace de desarrollo. Incluye el contrato estático con hashes, las pruebas xUnit, la ejecución gráfica, el resultado de recarga y las capturas. El alcance global de Battle sigue PARTIAL. La presentación se verificó en combates individuales y quedan composiciones avanzadas por revisar, como las habilidades de supresión y los movimientos copiados.

Pasaron 3.690 pruebas xUnit, incluidas diez de Bide. Se conserva la omisión histórica del oráculo C de daño. En ambos hosts Mudkip almacenó cuatro PS y devolvió ocho. Seedot pasó de 19 a 11 PS después de la animación. Las tres capturas centrales coinciden entre hosts. Los lectores V15 conservaron nueve PP y los lectores V16 conservaron equipo, identidad, posición, dinero y RNG. El sello de este incremento es verification.json.

**NEXT_EXACT_TASK** · Integrar Pursuit para Treecko al nivel 16 y verificar el efecto al interceptar un cambio voluntario, incluido el debilitamiento antes de que entre el reemplazo.
