# Contrato fuente de transiciones y entrada Battle003

Investigación estática del checkout congelado, sin ejecutar ni compilar C.
ROOT fuente:
`C:\Users\PC\Documents\Codex\2026-10-17\fase-experimental-integraci-n-de-pokeemerald\work\pokeemerald-expansion`.

## Selección acreditada

`src/battle_setup.c:106–119` define las siguientes columnas. La primera se
elige solamente si el nivel enemigo es **estrictamente inferior** al jugador;
la igualdad pertenece a la segunda. `GetWildBattleTransition:885–904` y
`GetTrainerBattleTransition:907–946` aplican esa condición.

| Entorno | Salvaje inferior / igual o superior | Entrenador inferior / igual o superior |
|---|---|---|
| Normal exterior | SLICE / WHITE_BARS_FADE | POKEBALLS_TRAIL / ANGLED_WIPES |
| Cueva | CLOCKWISE_WIPE / GRID_SQUARES | SHUFFLE / BIG_POKEBALL |
| Flash | BLUR / GRID_SQUARES | BLUR / GRID_SQUARES |
| Agua | WAVE / RIPPLE | SWIRL / RIPPLE |

La selección normal exterior es el alcance inmediato revisado para la API
`BattleTransitionRules003.Select`. Las otras filas no se acreditan implementadas
por tenerlas inventariadas aquí.

`GetBattleTransitionTypeByMap:822–844` prioriza Flash, luego tile surfable/agua,
luego tipo de mapa subterráneo/submarino, y por defecto exterior normal.
`GetSumOfPlayerPartyLevel:847–864` toma el primer miembro vivo/no-huevo para
singles; no necesariamente el slot0 ni una suma de todo el equipo.
`GetSumOfEnemyPartyLevel:866–883` toma el primer miembro rival para singles.
En dobles se suman dos por la selección de `minPartyCount`, no se reutiliza
sin más la comparación de un solo miembro.

Mugshots, clases Magma/Aqua y sus líderes/admins tienen ramas previas especiales
en `GetTrainerBattleTransition`; la comparación genérica no debe presentarse
como sustitución de esas ramas. No hay consumo RNG en esta selección normal.

## Primitivas de transición

Todas las transiciones fuente usan el mismo intro (`battle_transition.c:338–342`).
`Task_Intro:1105–1117` llama a `CreateIntroTask(0,0,3,2,2)`.
`TransitionIntro_FadeToGray/FadeFromGray:4042–4126` hace tres pulsos al gris
RGB5(11,11,11): blend0→16 y16→0 por pasos2, ocho ticks por mitad. Son48ticks
de mezcla, más las fronteras del scheduler fuente. Una adaptación Godot puede
mantener la coreografía de esos pulsos sin declarar equivalencia de scanlines,
paletas meteorológicas o timings completos del scheduler GBA.

### Slice

`battle_transition.c:2799–2874` conserva el mundo, desplaza filas alternas en
direcciones opuestas y reduce su ventana visible; acaba negro de forma intencional.
Estado fuente inicial: speed256 en8.8, accel1. Cada tick:

1. `effectX=min(240,effectX+(speed>>8))`.
2. Si speed<=4095, suma accel.
3. Si accel<128, duplica accel.

Una simulación aritmética independiente de estas constantes produce37ticks
de la fase principal. Vectores X: tick1=1,8=8,16=32,24=88,37=240.
No incluye los ticks de inicio/finalización ni los48ticks de pulsos previos.
Este barrido de filas puede reproducirse sobre una textura privada del mundo;
no exige emular registros HBlank/WIN0H.

### Poké Balls Trail

`battle_transition.c:497–499,1756–1855` usa cinco bolas32x32 con centros Y
16,48,80,112,144. Delays `[0,32,64,18,48]`; comienzan en X−16 o256 y se
mueven a8o−8píxeles/tick. Cada bola alterna el lado respecto a la anterior y
su paso cubre una banda32px con un trail de tiles oscuros. Se destruye al
salir de X[−15,255]. Desde los centros iniciales son34actualizaciones de
movimiento; la última fila inicia tras64ticks. La finalización total incluye
las fronteras de tasks, no se reduce a una cifra exacta aislada.

La fuente usa `Random() & 1` para escoger el primer lado (`1774–1796`). Este
es un detalle visual que **no debe consumir el RNG de Battle en Godot**.
Un lado fijo o derivado de identidad visual sin RNG es una adaptación explícita:
la coreografía puede ser source-like, pero no se certifica la secuencia C exacta.

### White Bars Fade

`battle_transition.c:710–720,3640–3809`: ocho bandas de20px, delays
`[0,20,15,40,10,25,35,5]`. Su borde avanza desde X240a0 por16px/tick y la
mezcla blanco0→16 se completa en32ticks por banda. Después llega la mezcla
negra con incremento1hasta superar16 (`3720–3727`). Las ocho bandas deben
terminar antes de cambiar de fase. Es un efecto blanco intencional, no un
frame blanco/negro accidental entre la captura de mundo y la escena Battle.

### Angled Wipes

`battle_transition.c:740–752,3883–4008`: siete barridos negros con vectores
`(startX,startY,endX,endY,yDirection)`:

```text
(56,0,0,160,0)
(104,160,240,88,1)
(240,72,56,0,1)
(0,32,144,160,0)
(144,160,184,0,1)
(56,0,168,160,0)
(168,160,48,0,1)
```

Delays entre barridos `[8,4,2,1,1,1,0]`; la función procesa hasta16avances
de su línea por tick. Una máscara Godot de polígonos puede adaptar esa
coreografía; sin `InitBlackWipe/UpdateBlackWipe` y comparación de imágenes no
debe declararse equivalencia exacta de cada píxel/scanline.

## Envío, retirada y KO

La configuración efectiva no es estrictamente la estética/timing de Emerald
GEN3: `include/config/battle.h:425–427` fija `B_ENEMY_THROW_BALLS=GEN_LATEST`
y los sonidos de lanzamiento modernos. Ambos lados pueden lanzar la bola.

`src/pokeball.c:401–445`:

- Jugador: origen de bola(24,68).
- Rival moderno: coordenada del battler+(24,−16).
- `SpriteCB_MonSendOut_1:1000–1013`: arco inicial25ticks, destino coordinado
  con el battler y Y+24, amplitud−30.
- La fase2 incluye ralentización/rotación condicional de la bola; un arco
  parabólico25ticks constituye adaptación de familia, no reproducción íntegra.
- `SpriteCB_ReleaseMonFromBall:821–901`: abre la bola, emite partículas,
  aplica fade de color/flash y dispara `BATTLER_AFFINE_EMERGE`; la criatura no
  debe estar visible antes de esa frontera.

Frames nativos de bola (`pokeball.c:122–140`): cerrado tile0; abrir tile4por
5ticks y tile8por5ticks; cerrar tile4por5y tile0por5.
`src/data.c:83–95` define Emerge inicial0x28y+0x12durante12ticks, terminando
en0x100; Return tiene−2durante18y−16durante15. Son parámetros affine GBA;
no se copian sus signos a escala Godot sin tratar la transformación inversa.

Retirada real: `data/battle_anim_scripts.s:29425–29435` comienza
`AnimTask_SwitchOutBallEffect`, espera10ticks y añade
`AnimTask_SwitchOutShrinkMon`. `battle_anim_throw.c:591–614` aumenta el
parámetro affine0x100por0x30hasta0x2D0, preserva el apoyo inferior y oculta al
terminar. La tarea de partículas/fade se solapa; no destruir el sprite antes
de esa secuencia ni reproducirla si el cambio fue rechazado.

KO rival: `battle_main.c:2450–2497` usa `8-frontPicYOffset/8`bandas, desplaza
8px hacia abajo cada2ticks y borra los bloques inferiores del sprite. Puede
adaptarse con clipping de la textura intacta, sin editar el PNG original.
KO jugador: `battle_controllers.c:2595–2627` oculta el healthbox, asigna
velocidad(0,5) y `SpriteCB_FaintSlideAnim`; `battle_main.c:2575–2582` desliza
hacia abajo. La oclusión inferior por la interfaz aprobada sigue siendo válida.

## Recursos originales y sus paletas

Dimensiones leídas directamente de IHDR; no se modificaron los PNG.

| Recurso | Dimensiones | Paleta y uso |
|---|---:|---|
| `graphics/balls/poke.png` |16x48|Indexado4bpp, PLTE propia;3frames16x16; pokeballs.h4–5|
| `graphics/balls/open.png` |16x16|Indexado4bpp; overlay de apertura, pokeballs.h85|
| `graphics/battle_transitions/pokeball.png` |32x32|4bpp; `graphics/field_effects/palettes/pokeball.pal`|
| `graphics/battle_transitions/pokeball_trail.png` |8x16|Grayscale4bpp, requiere decoder compatible+paleta externa|
| `graphics/battle_anims/sprites/particles.png` |8x64|Indexado4bpp,8tiles8x8|
| `graphics/battle_anims/sprites/circle_impact.png` |8x8|PLTE de partículas `gBattleAnimSpritePal_CircleImpact`|
| `graphics/trainers/front_pics/youngster.png` |64x64|PLTE propia según graphics/trainers.h170–171|
| `graphics/trainers/front_pics/bug_catcher.png` |64x64|PLTE propia, rama original graphics/trainers.h234–239|
| `graphics/trainers/front_pics/lass.png` |64x64|PLTE propia, graphics/trainers.h106–107|
| `graphics/trainers/front_pics/{brendan,may}.png` |64x64|JASC `graphics/trainers/palettes/{hero}.pal`|
| `graphics/trainers/back_pics/{brendan,may}.png` |64x256|Misma JASC;4frames64x64|

Rick es BugCatcher; Allen Youngster; Tiana Lass (`src/data/trainers.h:30799+,
16781+,30223+`). No utilizar un único retrato de entrenador para los tres.
La fuente de BugCatcher tiene una rama BETA01_DEMO&&!NATIVE_ORIGINAL_ART que
usa arte custom: el proyecto solicita conservar el diseño original aceptado,
por lo que debe declararse el uso de la rama original `bug_catcher.png`.

`sBallParticles[BALL_POKE]`, `battle_anim_throw.c:245–251`, usa particles,
paleta CircleImpact, fadeRGB5(31,22,30) y PokeBallOpenParticleAnimation.
La tarea (`1528–1580`) crea16partículas, una por tick, ángulos0,32,...,224
repetidos dos veces. Esto permite una primitiva reutilizable de apertura
sin inventar un efecto de movimiento ni un sistema de reglas paralelo.

El importador indexado existente puede decodificar PNG/paleta y aplicar
BGR555→RGB5replicado, índice0transparente. No obtener paleta de un PNG
ya retocado cuando existe la paleta original. Conservar hashes de fuente,
manifest de salida y normalización técnica, y usar nearest en Godot.

## Clasificación y límites

La tabla de selección y las constantes registradas son SOURCE_VERIFIED por
lectura estática. Los movimientos, sendout, retirada, clipping y máscaras
adaptados a Godot son FAMILY_VISUAL hasta contrastar sus coreografías y
recursos mediante pruebas visuales. Ni estas notas ni la importación de
PNG acreditan SOURCE_VISUAL_VERIFIED por sí solas.

El renderer debe consumir eventos ya confirmados con identidad+orden,
bloquear inputs durante la cola visual y mantener separadas las huellas
lógicas y el tiempo mostrado. Una secuencia repetida/skip/acelerada no debe
volver a ejecutar Battle, consumir RNG, deducir PP o confirmar recompensas.
Los tiempos pueden reproducirse en un reloj visual60Hz independiente del
render30/60FPS. Los gaps de audio se registran como eventos pendientes, no
como equivalencia audiovisual completa de MPlay.
