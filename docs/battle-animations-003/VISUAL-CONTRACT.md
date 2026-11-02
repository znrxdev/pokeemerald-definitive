# Battle003: contrato visual

Battle resuelve una acción una sola vez. Application conserva una secuencia efímera con IDs monotónicos y snapshots anteriores/posteriores confirmados. Godot dibuja esa secuencia a ticks físicos de 60 Hz; el límite de render 30/60 no gobierna reglas, PP ni RNG. La aceleración es una herramienta privada, condicionada a evidence-dir y save-dir.

Los resultados incluyen el orden real de acciones y los snapshots incluyen identidad para distinguir cambios entre especies iguales. Son metadatos transitorios: GameSave V1/V2 no incorpora campos ni cambia esquema. Los controles y guardado por UI se bloquean mientras hay presentación pendiente. Rechazos sin resultado aceptado no generan retirada ni movimiento.

Transición → entrenador cuando corresponde → envío rival → envío jugador. Cada acción confirmada produce movimiento, impactos, actualización gradual de HP y efectos confirmados; la recuperación usa las cantidades ya resueltas. El multigolpe representa los impactos confirmados y aplica su delta total en la barra, no una reproducción fuente exacta por impacto. Residuos/recoil se liquidan desde el resultado autoritativo. KO precede al envío de la reserva. Fin → retorno → liberación de la captura de World. No hay nodos de partículas transitorios: se dibujan recursos cacheados y geometría.

Las adaptaciones se distinguen por familias; no se traduce el intérprete GBA. Recursos: PNG/paletas originales, nearest, índice cero transparente, 23 hojas y 84.224 píxeles contrastados por oráculo independiente. Slice/trail/white-bars/angled son adaptaciones de selección fuente para singles exteriores, no todos los contextos de Emerald. Los trails usan direcciones visuales deterministas en lugar de Random2 nativo. Blanco, mezclas, scanlines y timing de callbacks no tienen certificación GBA exacta.

Cada evento expone Sound(Cue, Availability=NotAvailable) en su mismo límite temporal. No hay efectos de audio nativos nuevos ni equivalencia audiovisual completa.

Cobertura: MOVE-COVERAGE.json cruza 384 identificadores reconocidos con sus scripts. Quince movimientos tienen una adaptación de familia ejecutada; los otros 369 se clasifican conservadoramente como VISIBLE_FALLBACK, condicionado a legalidad de Battle. Cuatro fallbacks se ejercitan, no 369. Cero movimientos se certifican SOURCE_VISUAL_VERIFIED. La existencia de un script, un asset o un handler no acredita su coreografía.

La IA sigue separada. El modo flags3/11 source-try-to-faint-known-state-v3 conserva el stream de Application y selección transaccional existente. Flags7 retiene el camino previo. Conocimiento oculto, prefijo RNG nativo, CHECK_VIABILITY general y GetBestMonVanilla entre varias reservas continúan PARTIAL/NOT_IMPLEMENTED.
