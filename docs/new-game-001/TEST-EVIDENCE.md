# Evidencia y regresiones

## Métricas

|Suite|Baseline retenida809707|Nueva ejecución canónica|
|---|---:|---:|
|Core|31PASS|31PASS|
|Battle|1304PASS/1SKIP|1304PASS/1SKIP|
|Application|97PASS|116PASS|
|Total C#|1432PASS|1451PASS/0FAIL/1SKIP|
|Harness|337PASS|338PASS|

La baseline procede de la entrega anterior verificada; no se representa como una nueva ejecución en esta tarea. Cifras nuevas: canonical-new-game-csharp-tests/*.trx; prepromotion-harness-events(37),mapimport(34),movement(47),poc(107),traversal(52),warps-r2(61). No se suman repeticiones como más cobertura. El SKIP es MatchesIndependentCReferenceVectors,documentado previamente por el antiguo vector crítico×2 frente a GEN9×1.5; no se ha ocultado como PASS.

## Contratos nuevos

Aplicación: dos avatares×3iniciales,save intermedio y continuación; nombre inválido,party vacía y Battle rechazado sin RNG;factory owners;OTID/PID/IV/naturaleza/habilidad/estadísticas y consumo;compatibilidad V1/identidad V2/campaña;datos malformados con hash recalculado se rechazan de manera atómica;guardas de compilación(variables escritas,efectos implícitos,schema incompatible) y runtime antes de flags/RNG. Tests de save usan directorios privados. Vector literal seed1:OTID3863703230,starterPID4155912429,IV(16,27,17,31,13,16),naturaleza4;expectativas independientes, no obtenidas preguntando al motor validado.

verify_new_game.py usa SFC aritmético Python independiente y lee el script original congelado estáticamente:159flags y80 árboles. Verifica las dos extracciones de identidad,PID+IV de inicial y rival,contador/estado/nextdraw por turno. Esto acredita continuidad y consumo en esos puntos; no prueba toda la secuencia nativa de IA/RNG ni la inicialización auxiliar omitida.

## Runtime dirigido nuevo

- ng-godot-complete-{opening,story,loaded-starter}:3 procesos,60/30/60FPS,Brendan/Mudkip,2turnos/victoria. Corresponde al staging de esta tarea, antes de la última restricción estática del compilador y del ajuste de compatibilidad de templates legacy. Esos cambios se verificaron después en C#; la carga canónica final de May y las galerías Godot también pasaron.
- ng-windows-may-{opening,story,loaded-starter}:3 procesos de la export final,60/30/60,May/Treecko/HOJA,3turnos/victoria. Carga final mismoarchivo/huella/OTID/RNG;no duplicación.
- NEW-GAME-CROSS-HOST.json: Windows carga copia privada de Godot;Godot canónico carga copia privada de Windows. Dominio,campaña,identity,rng,partyOwners,huella y SHA coinciden. F9 vuelve a cargar por el mismo Store.
- new-game-regression-v1-{godot,windows}-cross-process.json:4 procesos,V1 conserva SHA83DD08549F93FBD8F9FFE249680544EA0446A78F07E08A4E37D3D787A384849A,party/PP/EV/moneda/ledger/flag/nextRNG literales. El proceso de lectura no repite batalla.
- PRESENTATION-REGRESSION-SUMMARY.json:9 vistas+1 ventana por host/FPS,40PNG exactos;36 son240×160 lógicos y4ventanas. Galería de fixtures explícita, no prueba de campaña. Los cuatro verificadores de píxeles fuente pasan.

La secuencia de historia propone inputs por estado a través del pipeline normal de Godot; no escribe el dominio. Sí es un recorrido preprogramado y por ello no acredita gameplay autónomo ni una prueba manual humana. FPS son límites configurados; no se presenta benchmark de frametime.

## Incidencias conservadas

El primer harness warps detectó13 archivos fuente del camión ausentes del corpus portable; se copiaron con hashes/procedencia y la repetición pasó61. Primer probe de carga lab esperaba ausencia de callback antes del primer tick: se corrigió el verificador para permitir ejecutar el callback real pendiente,sin adelantar variables. El primer launcher privado no resolvió `python` sin ruta; se usó el intérprete absoluto existente. El primer contador de galería esperaba9PNG totales: la baseline también contiene9vistas+1ventana; conjuntos y bytes completos coinciden. La búsqueda limitada del EXE congelado en build no encontró el baseline; el EXE real está en la raíz,se verificó su SHA. No se atribuyen estos fallos de verificador/localización a errores de gameplay ni se suprimen sus registros.

Consultar receipts/logs conservados externos,manifiestos y fuente Git. No nuevas pruebas de Forge: no se cambió Forge ni se necesita una nueva importación masiva.
