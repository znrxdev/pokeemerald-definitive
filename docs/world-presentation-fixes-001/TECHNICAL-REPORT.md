# Correcciones de presentación y continuidad001

Estado: COMPLETED_VERIFIED_SCOPE. Los ocho puntos de la solicitud se implementaron y verificaron. Juego global PARTIAL; autonomía NOT_TESTED.

Canónico inicial: 0c0538d986baf104ed571b1ca9942720d887e30e. Código promovido: ebd456abe70cecc102183df6b2ecdeff9307ca96. Build Windows fuente: f3951dc8612fdef09f0c69c977b49be51decdf35.

## Escala de ventana

Máximo ajuste proporcional con nearest; startup y World/battle, ventana redimensionable. Evidencia: evidence/windows-fixes-opening60/frontend-resize.json

## Protagonista superpuesto a la madre

Padre YSort compartido, origen en los pies y misma prioridad; verificación de píxeles en ambos órdenes. Evidencia: evidence/windows-fixes-depth60/PIXEL-DEPTH-ORACLE.json

## Reloj negro

Fade en viewport por debajo del reloj;12recursos originales,360pivotes, ajustes y confirmación existentes. Evidencia: evidence/windows-fixes-story60/world-fix-clock-editing-window.png

## Mancha morada del laboratorio

Diagnóstico desactivado en campaña; sus8fondos están cubiertos por512píxeles BG1. Se preserva el diagnóstico y los datos originales.. Evidencia: evidence/CLOCK-AND-LAB-PIXEL-ORACLE.json

## Negro y árboles ausentes junto al laboratorio

Borde externo original2x2 repetido; se excluyen las celdas reales de mapas vecinos y se preserva colisión. Evidencia: evidence/windows-fixes-walk60/world-fix-lab-and-original-border-window.png

## Puertas estáticas

Warps ordinarios usan apertura/cierre SourceDoorService existente; fases20ticks y liberación de poses. Evidencia: evidence/windows-fixes-story60/world-fix-door-open-256-window.png

## Caminata incompleta

Reloj visual conserva ciclo de32ticks entre casillas; nueve frames originales observados; cuatro direcciones unitarias. Evidencia: evidence/HOST-AND-WALK-COMPARISON.json

## W se pierde al cambiar de mapa

Callbacks síncronos sin lock preservan el gate previo; una única pulsación W cruzó a Ruta101 y continuó. Escenas y warps conservan gates.. Evidencia: evidence/windows-fixes-walk60/world-fixes-result.json


## Validación

1.652C#PASS,0FAIL,1SKIP histórico en staging y canónico; diez casos nuevos independientes. Seis harnesses PASS con cuatro workers: mapas, POC, traversal, eventos, warps y movimiento. Doce recursos de reloj/171.008píxeles verificados con GDI y aritmética BGR555/OAM1D independientes del importador. Profundidad de madre/protagonista contrastada píxel a píxel en ambas direcciones en Godot, Windows y canónico. Las diez capturas estáticas del HUD siguen byte-idénticas.

Apertura normal, partida legal y adquisición de inicial, batalla, vuelta al laboratorio, salida y conexiones, save/load entre procesos. Brendan probado en Godot y May en Windows. Del mismo save legal de laboratorio se ejecutó la caminata en ambos hosts: state, identidad, RNG y SHA de save coinciden. Se observaron los nueve frames0..8 y W se retuvo sin liberación al cruzar. Resize980x820/1600x900 conserva el máximo ajuste proporcional. Son recorridos dirigidos, no gameplay autónomo.

## Incidencias y decisiones

El reloj anterior estaba bajo una capa negra externa al viewport. Ahora la capa90 permanece por debajo de clock101. La aguja fuente es PNG gris4bpp: el lector previo la rechazaba. Se amplió el decoder existente mediante un opt-in estricto e inversión15-nivel conforme a gbagfx; se comprobó un vector independiente y CRC corrupto. No se creó otro parser ni se instalaron paquetes.

La supuesta falta de gráficos del laboratorio era el marcador Z100 por encima de BG1 opaco. GDI comprobó cobertura64/64 de cada uno de ocho tiles. No se editó el mapa, atlas, paletas, colisión ni elevación; el visor conserva la información no resuelta.

El primer test de conexión activó correctamente el rescate real de Abedul: el fixture pre-starter no era un caso libre de historia. Se delimitó la continuidad post-rescate y se añadió un test adversarial que exige conservar la suspensión original antes del inicial. No se alteraron expectativas para ocultar un fallo de continuidad.

La primera captura auxiliar de profundidad falló por no crear la carpeta privada; corregido. La exportación encontró ausente la configuración local no versionada; se reutilizaron los templates verificados por referencia de solo lectura al workspace previo. No se sobrescribió el export anterior.

La promoción detectó diferencias reales respecto a la beta. Se adaptaron hooks de BootHost, TraversalHost y aspect sin copiar la UI beta al canónico. El canónico retenía un override antiguo de caminata Startup001: se restauró el binding al atlas original ya aprobado, coherente con la petición previa de rollback y esta corrección de frames. No se rediseñaron PNG.

## Protección y recuperación

1235archivos canónicos ajenos, 1313archivos del staging anterior, once estados VS y todos los archivos del export Battle003 verificados. Fuentes del reloj estáticas preservadas; no ejecución/build C, D:, junctions, saves del dueño, borrados, reset/clean ni publicaciones. Preimágenes selectivas en promotion/preimages y baseline Git conservado. Para un rollback preparar otra copia desde el checkpoint, sin restaurar archivos VS ajenos ni borrar archivos nuevos sin instrucción.

Build: C:\Users\PC\Documents\Codex\world-presentation-fixes-001\build\EmeraldDefinitive-WorldFixes001.exe. Utilizar PROBAR-CORRECCIONES.cmd para un arranque normal con saves privados. No incorpora comandos de entrenador, party, posición, flags o RNG.

NEXT_EXACT_TASK: Retomar la prioridad que indique el propietario. El siguiente frente técnico de Battle continúa siendo conocimiento explícito y CHECK_VIABILITY de flags7, según el handoff Battle003; no se inició dentro de esta corrección.
