# Cierre de campaña: encuentros y Ruta 103

Estado global **PARTIAL**. Código canónico verificado: `03d968ab579c3d6c3162140ee83d6fee6fcff0f0`. Esta fase se cierra de forma recuperable y continúa el bloque frontend autorizado; no se declara terminado Battle ni la campaña de Hoenn.

La partida empieza en la UI normal, con party vacía y OTID creado una vez. Se recorren camión, madre, reloj/TV, rival y rescate; el inicial se obtiene por el evento original. Los encuentros proceden de pasos reales sobre terreno válido y usan el único RNG de Application. Battle conserva PS, PP, estados, EXP/EV y retorno al mundo. Se verificaron victoria y huida sin recompensas de entrenador en los salvajes.

Ruta103 se importó con MapImport vigente: 80×22, 1.760 celdas, 91 metatiles usados, 21.120 draw-cells, atlas164, 59 fuentes SHA-256 y cero recursos sin resolver. Un verificador Python independiente leyó map.bin, colisión/elevación, atributos, tiles, actores y conexiones originales. Se recorrió Oldale→Ruta103, se ejecutó el rival con scripts fuente, se confirmó la recompensa de300 y sus flags, y se guardó el estado estable. La pista General conserva metadata de cinco animaciones; el renderer actual usa frames estáticos.

## Evidencia de recorrido

| Host | Protagonista | Salvajes reales | Resultado rival | Dinero | Tiempo |
|---|---|---:|---|---:|---:|
| Godot | Brendan/Mudkip | 22 | May derrotada | 3300 | 265,24s |
| Windows | May/Mudkip | 21 | Brendan derrotado | 3300 | 273,26s |

Son recorridos dirigidos por controles normales, con entropía de Nueva Partida y entrenamiento real hasta nivel9. No se inyectaron party, posición, flags, seed ni victorias. AUTONOMOUS_GAMEPLAY=NOT_TESTED. Seis perfiles del rival tienen vectores independientes; solo estas dos combinaciones tienen el recorrido gráfico completo.

Al reabrir en procesos distintos, los bytes del save, identidad, RNG, party, flags y fingerprint coinciden. También pasan cargas Godot↔Windows y GameSaveV1 histórico. El nombre de archivo `gamesave-v1.json` se conserva por compatibilidad; el contenido de campaña declara su contratoV2. No se migraron saves del propietario.

## Cambios compartidos y defectos corregidos

- Arbitraje de un encuentro por paso después de eventos/warps; inmunidad temporal de cuatro pasos sin RNG y un draw fuente de objeto salvaje incluso cuando no lleva objeto.
- Corrección de BrightPowder: aplicar90% después del cálculo bruto de etapas, antes del clamp. Contextos Pecha/Klutz/Gas no modelados fallan atómicamente.
- `removeobject` ahora actualiza su hide flag, como la fuente. Esto impide que el Zigzagoon rescatado reaparezca y corrompa el estado de actores al volver.
- Reutilización selectiva del perfil nointroM131; lowering de switch/case y salto doble de32ticks; curación de madre con guardas explícitas schema3 de contenido. Los formatos de saveV1/V2 no cambian.
- Un primer lowering Compare conservó por error el target PLAYER en lugar del literal. El recorrido lo detectó; se corrigió y recompiló el bundle rival. No se rebajaron aserciones.
- Un primer probe gráfico perdió legalmente y llegó a casa; el controlador se estancó leyendo Lost histórico. Se detuvo solo su proceso, se preservaron logs y se corrigió el controlador para consultar el evento vivo. Ese intento no cuenta como PASS.
- Opciones de combate a la derecha en dos filas; mensaje dinámico izquierdo. Texto/cursor bajados4px. Rival centrado desde la plataforma(184,66), sustituyendo el anclaje fijo182. PNG originales, escala nativa, tarjetas, PS/EXP y protagonista se conservan. Cuatro galerías Godot/Windows30/60 y17.037 píxeles originales por galería verificados; diferencias limitadas al rival en el último ajuste.

## Validación y límites

1471 C# PASS,1 SKIP heredado,0 FAIL. Harnesses:339 PASS con4workers. El SKIP conserva la discrepancia conocida del oráculo antiguo crítico×2 frente a GEN9×1,5. No se suma el total de ejecuciones repetidas. Las galerías muestrean32intervalos; no se certifica FPS sostenido por un límite de render.

- Captura ordinaria deshabilitada atómicamente: todavía no se ejecutó el regreso posrival al laboratorio que entrega Pokédex y cinco Poké Balls; faltan los owners persistentes de Pokédex/PC para ese flujo.
- Whiteout verificado por tests integrados de recuperación en casa. Un primer probe gráfico observó pérdida y vuelta a casa, pero terminó detenido por fallo del controlador de pruebas. No se acredita un ciclo gráfico completo de whiteout ni los destinos enfermera.
- Ruta103 conserva cinco pistas General, pero el render canónico sigue estático. M136 tiene MapAnimationState reutilizable; no se promovió su pipeline ni se duplicó el importador.
- Ruta102 tiene mapa pero su tabla de encuentros queda explícitamente fuera del perfil revisado. La conexión fuente Ruta103→Ruta110 se conserva y rechaza el destino no integrado.
- Encuentros limitados al perfil terrestre temprano revisado, sin modificadores complejos, surf, pesca o roaming. Klutz+Gas y reacciones Pecha no modeladas rechazan antes de mutar.
- Identidad/RNG del rival usa eed-trainer-semantic-v1; no certifica CRC de estructuras C con padding/punteros ni secuencia completa de IA nativa. IA global y Battle siguen PARTIAL.
- Una prueba histórica SKIP conserva el oráculo crítico antiguo ×2 frente a configuración efectiva GEN9 ×1,5. No se convirtió en PASS.
- Recorridos gráficos con controlador de inputs normales: RUNTIME_VERIFIED dirigido. AUTONOMOUS_GAMEPLAY sigue NOT_TESTED.

## Herramientas, protección y recuperación

No se promovió Forge PR003: solo una copia aislada extendió la selección de perfiles AI para proyectar seis equipos auténticos, preservando sus flags y los seis perfiles previos. El diff de tooling queda adjunto para revisión. El canónico sigue usando MapImport existente.

Manifiestos protegidos coincidentes: M1361939fuentes/119.201.579bytes, ForgePR003130archivos; HEAD y ejecutable del checkout C congelado idénticos. C no fue ejecutado, compilado ni modificado. No hubo operaciones en D:, junctions, saves reales,066/068 ni Git destructivo. Las once entradas ajenas de VisualStudio conservan su estado. Comprobaciones limitadas a los manifiestos nombrados; no se afirma una auditoría completa de discos.

Ejecutable activo: `C:\Users\PC\Documents\Codex\2026-10-17\fase-experimental-integraci-n-de-pokeemerald\csharp\releases\051\wr002-active\EmeraldDefinitive051.exe`. El export anterior permanece como rollback. wr002 solo añade el centrado visual al código del recorrido integral wr001; no se repitió todo el recorrido por un cambio de geometría. wr002 tiene galerías30/60 y carga del save final verificada.199archivos,211.937.933bytes. Las evidencias están en `C:\Users\PC\Documents\Codex\wild-encounters-route103-001\evidence` y se referencian por hash; no se copiaron replays/builds a Git ni se generó ZIP.

## Continuación exacta

Continuar inmediatamente FASE2 EMERALD-CANONICAL-STARTUP-FRONTEND-AND-PRESENTATION-001 desde copia independiente del canónico actualizado; conservar este cierre y backlog de captura/animaciones.

Backlog de campaña: regreso original Oldale/Lab y entrega Pokédex/PokéBalls con contratos persistentes explícitos antes de captura; integración selectiva de MapAnimationStateM136 para General; Route102/hazards/modificadores y whiteout enfermera según capacidades fuente. Este backlog no desplaza el frontend solicitado ahora.
