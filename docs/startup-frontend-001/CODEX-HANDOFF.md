# Campaña + frontend001: cierre por fases

**Estado global PARTIAL. Ambas fases se cierran con alcance verificado y límites explícitos.** Frontend promovido selectivamente al canónico: `597b2d7d994cc2d90f29b8969e8bca00bdaca531`; build source `288ba570bbac6c0253692b2df065921fba5526cd`. La promoción no declara terminado el juego ni paridad completa C.

## Fase1: continuidad de campaña

Checkpoint `d32d63837b939e75553d743f3dbf1906a071cf11`; informe y evidencia en `C:\Users\PC\Documents\Codex\wild-encounters-route103-001`. Nueva Partida legal→inicial→salvajes al caminar→curación madre→Oldale→Ruta103→rival→guardado/carga. Godot/Windows dirigidos:22/21salvajes, rival real derrotado, dinero3300, misma identidad/party/RNG. Seis perfiles fuente del rival,96prefijos independientes, importador vigente;59fuentes SHA y1760celdas/91metatiles contrastados independientemente. Captura/Pokédex/PC, enfermera, Ruta110 y animaciones General no se acreditan completos. Battle, IA y gameplay autónomo conservan sus estados parciales.

## Fase2: producto integrado

Se conserva un FrontendSession, su SourceTextPlayback, el owner Application y el mismo handoff al camión. UI lógica240×160 con pixel nearest, fuente bitmap,20marcos nativos repetidos en tiles8px y teclado de nombre. Se eliminaron LineEdit/Panel genéricos para el nombre del jugador y el cuadro de texto del flujo normal. El cuadro de campaña utiliza el mismo lenguaje visual; no se cambió el HUD de combate.

La secuencia de edición incluye copyright, cielo, ciclistas con frames nativos, legendarios, Rayquaza, título dinámico y PressStart. Logo centrado por alpha visible, scroll y blink independientes del RNG. No es emulación de la intro C ni certificación de sus timings/audio. MainMenu ofrece NewGame, Continue cuando hay slot y Options. Options muestra los seis valores originales y KeyMapping. La configuración vive en `frontend-v1.json` schema1, separada de GameSave; se valida antes de escribir un temporal+flush+File.Replace. Un config corrupto/incompatible se conserva y rechaza; no se migra en silencio.

Bindings físicos de10acciones: Up/Down/Left/Right,A,B,Start,Select,L,R. Se rechazan duplicados/teclas reservadas y la edición es inmutable. Escape sigue como cancelación de emergencia; F5/F9 permanecen dedicados. Defaults: flechas/WASD, Z/Enter/Space aceptar, X/Escape cancelar, **M menú/Start**, Shift Select y Q/E L/R. M evita quitar Enter de su interacción previa. Un binding explícito sustituye sus aliases anteriores. La prueba cambió A→K, Start→P y Up→I mediante la propia interfaz.

El Start remapeado abre un menú de pausa estable con Continue/Save/Controls. No entra en eventos/batallas/warps inestables. La pausa congela los ticks del dominio y el RNG; al cerrar se limpian held keys. Save reutiliza GameSave existente. Se verificó un paso real con I y posterior carga en otro proceso, sin corrupción de flags/party/OTID/RNG.

## Arte y procedencia

37recursos activos nuevos; ninguna imagen AI. El material nativo indexado/paletas era editable y permitía un retoque más acotado que regenerar anatomía. Los PNG originales siguen intactos. Brendan/May conservan9frames16×32 y el espejo derecho del catálogo fuente. Se refinó únicamente paleta de ropa; las primeras22filas/frame de overworld y35filas/frame de los frentes/backs conservan los píxeles opacos originales. Todas las dimensiones y máscaras alpha se verificaron con System.Drawing y PLTE/JASC externos, sin usar el importador candidato como oráculo.

| Recurso | Brendan ropa modificada | May ropa modificada | Cabeza/alpha |
|---|---:|---:|---|
| Overworld9frames |368|200|exactas|
| Frente64×64 |267|83|exactas|
| Back64×256,4frames |2043|806|exactas|

Overworld y selección usan las variantes en producto. Frentes y cuatro backs se inspeccionaron en galería Godot/Windows; todavía no hay secuencia de entrenador enviando Pokémon. Es una preparación de recursos real, no prueba de esa presentación en combate. `Startup001/manifest-final.json` conserva37outputs y hashes de fuentes; los intentos no seleccionados quedan físicamente en staging e ignorados/excluidos del export, sin borrar ni mover originales.

## Evidencia y regresiones

1478C#PASS,1SKIP heredado,0FAIL;339harnessPASS/4workers. No se suman ejecuciones repetidas. Godot y Windows ejecutaron frontend completo en procesos privados; opciones y bindings restaurados en otro proceso y con SHA idéntico entre hosts. Nueva Partida inicial mantuvo party vacía y3000dinero. Continuación hasta inicial/laboratorio con nuevo textbox/remapeo:69,47s Godot30. Oráculo independiente verificó reset fuente, OTID, PID/IV/inicial, RNG y tres procesos.

World remapeado: menú/pausa, un paso ordinario y save/read entre procesos en ambos hosts. La prueba parte de una copia privada de la campaña legal de fase1; no inyecta party/posición/flags. V1 literal y V2 conservan continuidad. Galería Battle:11PNG byte-idénticos al cierre de fase1 y17037píxeles Pokémon originales contrastados. Las comprobaciones30/60 son caps/escenarios ejecutados; no se infiere FPS sostenido ni autonomía.

## Complicaciones corregidas

- El primer import de scene3 encontró PNG grayscale; el experimento de paleta no quedó acreditado visualmente y se excluyó. El parser solo amplía opt-in de índices8bpp para el logo, manteniendo4bpp estricto por defecto; grayscale sigue rechazado. No se creó otro parser.
- Usar la paleta del texto para marcos producía colores equivocados; ahora cada marco toma su PLTE nativa y sus tiles se repiten sin estirar detalles.
- El primer logo tratado como tilemap quedó vacío; se usó su PNG indexado nativo y se centró por alpha. Los artefactos anteriores se preservan fuera del conjunto promovido.
- Las primeras capturas de UI podían tomarse tras el siguiente input y faltaba el receipt ReadyForTruck. Se añadieron gates de frame y un cierre explícito; el recorrido posterior PASS conserva receipts separados.
- Normalizar Escape a B expuso un handler de apodo que solo aceptaba Escape; ahora acepta también el B lógico sin alterar el contrato del evento. La historia dirigida volvió a PASS.
- Continue cargaba el template sin las opciones actuales; ahora recibe Options sin introducir campos nuevos en GameSave.

## Límites que siguen vigentes

- Intro animada de edición con recursos originales y reloj60Hz. No se certifican temporizadores, OAM, scanlines, transiciones ni audio de la intro C exactos.
- Text speed,20marcos, L=A, navegación LR del frontend y key remapping tienen consumidores efectivos. BattleScene/BattleStyle y Mono/Stereo se guardan correctamente, pero faltan consumidores de animación/regla/audio. No se presentan como equivalencia funcional completa de Options.
- Brendan/May: overworld vivo y frentes de selección usan el refinamiento. Los cuatro back frames por personaje están preparados y revisados en galería; no se implementó el entrenador entrando/enviando Pokémon durante combate. No confundir ASSET_GALLERY con ese runtime.
- Mapeo de teclado físico:10acciones. No se añadió soporte de dispositivos joypad. Select/L/R solo actúan donde existe consumidor; no se inventó un objeto registrado.
- Nombre: teclado de dos páginas1..7letras/dígitos, compatible con contrato vigente. No se amplió silenciosamente a todos los signos del naming nativo.
- Campaña: captura legal pendiente del regreso posrival al laboratorio/Pokédex/Balls y owners persistentes de captura/PC. Whiteout solo perfil casa; animaciones General de Ruta103 siguen estáticas. IA/Battle global PARTIAL.
- Prueba histórica de crítico×2 sigue SKIP frente a GEN9×1,5. No se modificó ni contó como PASS. Gameplay autónomo NOT_TESTED; recorridos y galerías son dirigidos.

## Protección, build y continuación

M136:1939fuentes/119201579bytes y HEAD idénticos; ForgePR003:130archivos de manifiesto idénticos; frozenC HEAD/ejecutable idénticos, nunca ejecutado/compilado/modificado. No se tocó D:, junctions,066/068,saves reales,Git protegido ni licencias. Las once entradas ajenas VisualStudio conservan su estado. Verificación por ámbitos/manifiestos nombrados, no auditoría de todo el disco. Espacio libre al cierre~39.69GiB.

Build activa `C:\Users\PC\Documents\Codex\2026-10-17\fase-experimental-integraci-n-de-pokeemerald\csharp\releases\051\sf001-active\EmeraldDefinitive051.exe`; rollback `C:\Users\PC\Documents\Codex\2026-10-17\fase-experimental-integraci-n-de-pokeemerald\csharp\releases\051\wr002-active\EmeraldDefinitive051.exe`. Un export nuevo de frontend,199archivos/212081709bytes; no copias portables duplicadas ni ZIP. La build proviene del staging verificado y coincide con los105paths promovidos. Comandos exactos/receipts en `C:\Users\PC\Documents\Codex\startup-frontend-presentation-001\evidence`; el índice adjunto los referencia por SHA256.

**NEXT_EXACT_TASK:** Cerrar consumidores pendientes de Options (audio y BattleScene/BattleStyle) y presentación de entrenador usando los contratos existentes, sin otro motor; después retomar el regreso fuente Oldale/Lab, Pokédex y PokéBalls con persistencia explícita antes de captura. No repetir fase1, importaciones ni la Nueva Partida legal.

El encargo se detiene después de esta entrega; no se inicia automáticamente ese siguiente trabajo.
