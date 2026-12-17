# Introducción y título

Inicia el juego normalmente. En Windows, **Intro** o **Z** saltan la película y dejan visible **PRESS START**. Vuelve a pulsar para entrar al menú. En el título listo, **X** repite la película completa. Si reasignaste controles se usan las acciones **START**, **A** y **B**. Durante la aparición del logotipo, la primera pulsación completa el dibujo. El menú requiere otra pulsación.

Para comparar el montaje clásico, abre PowerShell desde la carpeta del ejecutable.

```powershell
.\PokemonEmeraldDefinitive.exe -- --opening=classic
```

En el perfil **Godot aislado** de Visual Studio, añade temporalmente `--opening=classic` después de `--` en los argumentos. Conserva los directorios privados del perfil. Omite el argumento para volver a la edición normal. El selector solo afecta a ese proceso. [Preparar el perfil](README.md)

## Leer el recorrido en el depurador

1. [BootHost.cs](../../src/Emerald.Godot/Frontend/BootHost.cs) carga la configuración y crea el frontend desde `BootHost.tscn`. Pon el primer punto de interrupción en [InitializeOpening](../../src/Emerald.Godot/Frontend/BootHost.Opening.cs). Ambos montajes comparten el mismo control, los botones, la sesión y los canales de audio.
2. En [OpeningSequence.cs](../../src/Emerald.Godot/Frontend/Opening/OpeningSequence.cs) sigue `Step` y `Publish`. `_clock` avanza una vez por tick físico a 60 Hz. `Scene` identifica el plano y `SceneTick` mide su edad. `_Draw` puede ejecutarse varias veces sin repetir un sonido. Durante estos planos `ProcessOpening` impide que avance también el reloj de `FrontendSession`.
3. Para ver el corte al estanque pon una condición en `Publish`, `scene == OpeningScene.Undertow && tick == 0`. Antes de cambiar de plano se libera la vista de Petalburg. Al llegar al título, `EnterTitle` reinicia el reloj y detiene el efecto anterior.
4. Para seguir una tecla desde el teclado hasta el menú, observa `HandleOpeningInput`, `LeaveTitle` y `ProcessOpening`. Una salida dura 16 ticks. Si `TitleRepeating` está activo, `ReplayOpeningFromTitle` y `Restart` devuelven ambos relojes al inicio. En la otra salida `RenderOpening` detiene la música y entrega el control al menú. [Continuar o empezar la partida](arranque.md)

## Cambiar el montaje

En [OpeningSequence.Definitive.cs](../../src/Emerald.Godot/Frontend/Opening/OpeningSequence.Definitive.cs), `StepDefinitive` y `StepConflict` usan tiempos absolutos dentro de cada pieza. La duración de un plano es la diferencia entre dos entradas consecutivas. Mover `JourneyCue` 30 ticks hacia delante añade medio segundo a la bici y lo resta al paseo. Comprueba la llegada a la orilla antes de mover ese corte.

| Música | Ticks desde la primera nota | Imagen |
| --- | --- | --- |
| `mus_intro` | 0, 280, 853 | Amanecer, primera onda, vuelo bajo |
| `mus_intro` | 1033, 1409, 1878 | Bicicleta, paseo por Petalburg, reflejo |
| `mus_intro` | 2096 | Entrada de la segunda pieza |
| `mus_intro_battle` | 0, 182, 319, 476 | Tierra, mar, encuentro y tormenta |
| `mus_intro_battle` | 594, 732, 884, 904 | Rayquaza, carga, último golpe y paso al título |
| `mus_title` | 30, 130, 231, 434 | Logotipo, Emerald, subtítulo y botón |

- **Bosque y bicicleta.** En `DrawDawn` las hojas cercanas recorren el doble que los setos. En `DrawChase` las montañas se mueven un píxel cada 18 ticks y la hierba cercana siete píxeles por tick. `Pan` suaviza ambos extremos y redondea la posición final. Los centros de los sprites y los recortes usan una pantalla de 240 × 160. `FitWindow` compensa la escala de Godot para mantener los píxeles cuadrados y el encuadre centrado.
- **Paseo.** [Journey](../../src/Emerald.Godot/Frontend/Opening/OpeningSequence.Journey.cs) prepara las capas de la ciudad durante el negro entre créditos. `StartJourney` activa el agua y el dibujo del mapa solo al entrar en el plano. `JourneyCamera` mueve el recorte. `DrawTraveler` coloca los pies en píxeles del mapa, usa los cuadros reales de marcha y retrasa a Zigzagoon 22 ticks. No se crea una partida ni se ejecutan eventos.
- **Legendarios.** [Legends](../../src/Emerald.Godot/Frontend/Opening/OpeningSequence.Legends.cs) separa las figuras de sus fondos en memoria, anima las marcas y reparte las nubes por profundidad. [Title](../../src/Emerald.Godot/Frontend/Opening/OpeningSequence.Title.cs) conserva el arco de EMERALD, dibuja el subtítulo con la fuente del juego y desplaza las nubes laterales sobre la silueta.
- **Sonido.** [Audio](../../src/Emerald.Godot/Frontend/Opening/OpeningSequence.Audio.cs) valida los WAV originales y respeta los límites de su manifiesto. Cada tick equivale a 735 muestras por canal a 44,1 kHz. `StepConflict` adelanta los efectos que tienen ataque lento y baja la ganancia del grito 384. El título dura unos 100,55 segundos. La música tiene un final compuesto, así que al terminar vuelve la película entera.
- **Referencia.** [Classic](../../src/Emerald.Godot/Frontend/Opening/OpeningSequence.Classic.cs) y [Ride](../../src/Emerald.Godot/Frontend/Opening/OpeningSequence.Ride.cs) conservan la coreografía anterior. Los directorios `OpeningOriginal012` y `OpeningAudio012` son rutas históricas compartidas con la introducción de Birch. Mantén sus nombres, manifiestos, UID y atribuciones. [Procedencia](../licenses/ASSET-PROVENANCE.md)

## Comprobar el resultado

Desde la raíz del checkout con la distribución instalada, prueba la repetición en un escritorio privado.

```powershell
python -B tools/run_private_godot.py --executable build/windows-x64/PokemonEmeraldDefinitive.exe --timeout 220 -- --startup-validation=opening-repeat
```

En [las pruebas de apertura](../../src/Emerald.Godot/Playtests/BootHost.OpeningChecks.cs), cambia el valor por `opening-auto` para esperar el final natural, `opening-layout` para redimensionar o `opening-journey`, `opening-cry` y `opening-reveal` para saltar en tres momentos distintos. Comprueba el regreso desde el menú al título y la segunda entrada al menú.

La captura opcional `opening-film` guarda PNG a 30 imágenes por segundo y la mezcla interna de Godot con audio Dummy en el directorio temporal. La película del juego se dibuja en directo. Escucha el resultado final desde el ejecutable normal para valorar los niveles en tu equipo.
