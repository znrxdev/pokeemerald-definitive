# NEXT_EXACT_TASK

Las cinco oleadas tienen cierres recuperables dentro del alcance implementado. Battle global PARTIAL; gameplay autónomo NOT_TESTED. No confundir el recorrido dirigido con una partida legal de campaña.

Siguiente trabajo recomendado: **frontera de Nueva Partida legal y persistente**, reutilizando Application/OTID/V2, estado de historia/party/inventario y compilador de eventos. El mayor límite de producto observado es que la party y la posición inicial todavía se preparan mediante una entrada privada explícita. No hace falta esperar a un ABI C no atestado: semantic-v1 es la decisión explícita autorizada de esta edición.

Antes de implementarlo: leer handoff y manifiestos; determinar la mínima frontera ya disponible en canónico y las investigaciones M135/M136. No iniciar otra auditoría de todo Battle ni copiar otro motor. Mantener la política RNG de las partidas anteriores y ausencia de identidad V1 sin migración implícita. La configuración semantic-v1 es explícita del host, no un nuevo campo arbitrario de guardado.

Prioridades de Battle posteriores: completar prefijo/flags de IA y decisiones de cambio con fuentes; ampliar familias volátiles y campo según el entrenador que desbloqueen; integrar cambios/dobles en World solo donde la infraestructura actual permita gates reales. Calvin permanece bloqueado por rematches/MatchCall/flujo narrativo; los otros tres NPC son reales y ejecutables.

Canónico: `C:\Users\PC\Documents\Codex\2026-10-17\fase-experimental-integraci-n-de-pokeemerald\csharp\game`. Código verificado/exportado: `b42f3bc1d57d67b09fbc4da6a9862b1d66e6dbae`. El commit documental final se registra en FINAL-STATUS.json. Staging: `C:\Users\PC\Documents\Codex\battle-breakthrough-001\game`. Activo Windows: `C:\Users\PC\Documents\Codex\2026-10-17\fase-experimental-integraci-n-de-pokeemerald\csharp\releases\051\bt001-active\EmeraldDefinitive051.exe`.

Reproducción: tools de WORKSPACE y evidencia con salidas nuevas; no repetir lo ya aceptado sin cambios. Mantener ventanas de prueba en escritorio privado inactivo y usar saves privados. No tocar checkout C congelado, M136,066/068,Forge,archivados o junctions.
