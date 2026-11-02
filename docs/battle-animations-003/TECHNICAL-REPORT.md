# Battle003 — cierre técnico

Estado global PARTIAL. Código canónico 21d7634c52a096ab5cccf68555f3fc958b509def; baseline 5e576d4fe71a7aa6533621fe261b20466cfb0247. Windows activo C:\Users\PC\Documents\Codex\battle-animation-003\build\EmeraldDefinitive-Battle003.exe, fuente 98d69e8964d88a5d0468453086f5dbc2c821b757.

Antes: entrada instantánea y snapshots estáticos. Después: transición desde el mundo, retrato original del entrenador, lanzamiento/apertura de ball, aparición/retirada/reemplazo/KO, acciones por familia, impactos confirmados, barra de HP posterior al efecto y retorno a World. Battle conserva la autoridad; Application ordena la presentación; Godot dibuja sin poseer RNG ni party.

Quince movimientos de familia acreditados, no 384 animaciones originales. El resto del inventario es fallback condicional. Diecisiete movimientos primarios y un combate de Torchic auténtico se ejecutaron en la galería. No se produjo arte generado ni se rediseñaron Pokémon o protagonistas. La extracción y el oráculo independiente comprueban23 hojas y84.224 píxeles originales.

Nueva IA: contexto de ataque usa MAX, no93%; +6 por KO rápido y +4 por lento. El empate de velocidad del estimador es optimista conforme a fuente, sin consumir el empate del turno real. Source-known-state-v3 habilita únicamente el subconjunto probado flags3/11. El93% de defensa/cambio ocurre antes de STAB/tipos. Flag7, conocimiento oculto, prefijo RNG completo y reservas múltiples siguen pendientes.

Validación:1.642 C# PASS,0 FAIL,1 SKIP histórico;58 casos nuevos. Misma suite ejecutada en staging y canónico, sin sumar duplicados como cobertura adicional. Seis harnesses PASS. Tres entrenadores/6 miembros/12 turnos conservan estado, PP, EXP, objetos, recompensas, flags, RNG y SHA de save frente a Battle002, reproducción normal/acelerada y ambos hosts. Oráculo SFC independiente:92 draws comprobados y siguiente32=2613344771. Encuentro salvaje ordinario desde save legal previo: movimiento normal, victoria, huida, retorno y carga entre procesos. Derrota trainer dirigida en ambos hosts. Diez PNG del HUD byte-idénticos. Intro aceptada conservada:1.116.000 píxeles comparados,0 cambios en su unión final con título. Los límites30/60 son caps de render, no benchmarks sostenidos.

Se corrigieron hallazgos concretos: PS de reserva herida inventados como máximos; residuales que revelaban ambos bandos antes de su evento; efecto propio Focus Energy dirigido al rival; uso de un resultado histórico del rescate para animar turnos posteriores; HUD antes del envío; mensaje retrasado; y acumulación de recibos de diagnóstico en partidas normales. Este último fix solo admite recibos cuando hay evidence-dir. Recursos temporales se dibujan sin crear nodos de partículas; cada tick de galería exige cero hijos del overlay y el runtime final verifica cola vacía.

Incidencias de herramientas cerradas: primer commit sin identidad Git se resolvió mediante identidad por comando, sin configuración global. Un recibo llamado canonical-build003 apuntaba por defecto al staging y se conserva como tal; los gates válidos son canonical-owning-build003 y canonical-owning-tests003, con cwd canónico acreditado. git diff--check interpretó CRLF como whitespace por la política histórica-text; se verificó con cr-at-eol solo en la invocación, sin renormalizar fuentes ni cambiar configuración Git.

Solo se promovieron78 archivos de este incremento. BootHost y TraversalHost recibieron hooks selectivos; no se copió su frontend beta sobre el canónico. El export compuesto mantiene la beta aprobada y héroes originales. Se preservó el export Battle002. La salida build de este workspace es una única exportación activa: se regeneró tras el fix de diagnóstico; ambos manifiestos y commits de fuente se conservan, sin crear otra build histórica.

Protección:1.161 archivos canónicos ajenos al cambio,1.243 del anterior Battle002 y45 fuentes congeladas verificadas;11 estados ajenos de Visual Studio preservados. C congelado solo leído. Sin escritura a saves del dueño, D:, junctions, Forge, M136 o históricos.

Límites reales:
- Battle global PARTIAL y gameplay autónomo NOT_TESTED. Los controles dirigidos y fixtures se identifican como tales.
- 15 movimientos de familia verificados. 369 entradas conservadoras VISIBLE_FALLBACK condicionadas a aceptación de Battle; únicamente cuatro fallbacks ejercitados. Cero SOURCE_VISUAL_VERIFIED.
- Peck/Bite/MegaDrain/GigaDrain tienen mapping de familia sin certificación runtime individual y se cuentan conservadoramente dentro del fallback.
- No intérprete GBA, scanline/blend/paletas/timing exactos, animaciones originales completas ni MPlay. SoundCue expone NotAvailable.
- Transiciones exteriores singles: Slice y PokeballsTrail verificadas en encuentros; WhiteBars/AngledWipes tienen selección fuente unitaria y renderer, sin acreditación runtime contextual equivalente.
- Multigolpe muestra cada impacto confirmado y liquida HP agregado; no reproduce todavía todos los cambios visuales intermedios por impacto.
- Renderer de singles. Presentación general de dobles y coreografías específicas de campo no implementadas.
- IA known-state v3 limitada a flags3/11 y familia temprana, singles sin objetos, habilidades0/Overgrow/Blaze/Torrent; no conocimiento oculto, prefijo RNG nativo completo ni CHECK_VIABILITY general.
- Flags7 conserva su contrato previo. GetBestMonVanilla y selección general entre varias reservas no se ampliaron.
- Derrota trainer dirigida verificada; no certifica whiteout general. Captura, campaña completa Ruta103 y NuevaPartida integral no se reejecutaron: regresiones unitarias y pruebas históricas retenidas.
- La beta del frontend está preservada en staging y en el export compuesto; no fue promocionada al canónico. HUD y sprites existentes permanecen intactos.
- Se conserva un SKIP histórico: crítico×2 de un harness antiguo, reemplazado por contratos de configuración GEN9×1,5.

Siguiente tarea exacta: Implementar conocimiento de movimientos revelados y preview de CHECK_VIABILITY para flags7 de los rivales Ruta103, conservando v3 flags11 y el stream transaccional. Empezar por historial explícito y oráculos independientes de Growl/Leer + AI_CompareDamagingMoves; no desbloquear reservas múltiples ni atribuir conformidad RNG nativa hasta resolver el prefijo. No iniciado por Battle003.

Reproducción: desde C:\Users\PC\Documents\Codex\battle-animation-003, ejecutar tools/runtime_trainers.py con etiqueta nueva, --switches y --speed1/600; tools/runtime_visual003.py --mode gallery/wild/loss; tools/runtime_hud003.py. tools/run.py concentra entorno privado y herramientas; tools/isolated_desktop067.py exige escritorio inactivo sin fallback. No reutilizar etiquetas de evidencia existentes. FINAL-REPORT.json enumera los runs y manifiestos exactos.

Recuperación: checkpoints Git indicados y promotion/preimages conservan la preimagen de archivos existentes. Ante un rollback, preparar copia independiente del baseline o ejecutar el Windows002 conservado; no aplicar reset/clean ni restaurar archivos ajenos. Una retirada de archivos nuevos del canónico requiere una instrucción específica; no se ejecutó ninguna.
