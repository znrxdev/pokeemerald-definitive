# Emerald Visual Lab · Producción de recursos

## Referencias originales

Se empleó la herramienta integrada **ImageGen** con dos generaciones destinadas a convertirse en recursos del juego, conservando su imagen fuente y los PNG procesados.

| Referencia | Tamaño | SHA-256 |
| --- | --- | --- |
| [Entorno, edificios, vegetación y decoración](../../content/authored/maps/EmeraldVisualLab/references/environment-master.png) | 1247×1261 RGBA | `579411ADFDEAFB7CA60054C75D2ED470DCC3A3836919532939827DCB6C364746` |
| [Elenco y cuatro orientaciones](../../content/authored/maps/EmeraldVisualLab/references/characters-master.png) | 1060×1484 RGBA | `4B10B641E93D1573E6C829E8F62AA065BA3B74819AFB35363C34AFBEC3709C06` |

### Indicaciones de generación

**Entorno.** Hoja original de pixel art de un RPG rural de valle templado, cuadrícula de cuatro columnas por cuatro filas con una pieza aislada por casilla, fondo transparente, iluminación superior izquierda, escala coherente, verde salvia y bosque verde azulado, terracota, piedra caliza, pizarra y tierra ocre. Primera fila de muestras continuas de pradera, camino, suelo de bosque y agua. Segunda fila de arce, pino, arbusto y hierba alta. Tercera fila de casa de terracota, estación de investigación azul pizarra, casa de tejado salvia y grupo de rocas. Última fila de valla, cartel, flores y suministros. Siluetas claras, agrupaciones de píxeles definidos, sin etiquetas, logotipos ni marcas.

**Personajes.** Hoja transparente de siete filas por cuatro columnas con el mismo personaje en cada dirección (sur, norte, oeste, este). Protagonista masculino con cabello castaño rojizo, bufanda crema, chaqueta musgo, pantalón azul y mochila naranja. Protagonista femenina de pelo oscuro, diadema amarilla, blusa crema, chaleco verde azulado y mochila ciruela. Rival de pelo rubio ceniza y chaqueta vino. Investigador con canas, abrigo crema y gafas. Madre de vestido ocre y delantal crema. Madre del rival con vestido salvia y chal índigo. Habitante de pelo rizado, camisa verde azulada y peto marrón. Proporciones compactas de RPG portátil, vista elevada ortogonal, paleta coordinada con el entorno, postura de reposo, piernas visibles y separadas, sin referencias a personajes de otras franquicias.

Una ampliación posterior debe usar estas dos hojas como referencias visuales y conservar la silueta, altura, proporción, paleta y punto de contacto. Para nuevas animaciones de mayor amplitud se necesita una hoja de poses del mismo personaje, revisada antes de normalizar.

## Normalización y composición

La receta reproducible [visual_lab_author.py](../../tools/forge/visual_lab_author.py) utiliza Pillow (13.0.0 en esta entrega) para identificar los separadores transparentes, eliminar el alfa residual, reducir con muestreo por área, limitar los colores, alinear los pies y componer las hojas de marcha. Cada hoja final tiene tres columnas (reposo, paso A y paso B) y cuatro filas (sur, norte, oeste, este). Los pasos se derivan del mismo dibujo direccional mediante desplazamientos articulados de las piernas y una oscilación de un píxel. El reloj de campo despliega los cuatro momentos de marcha en 16 ticks ordinarios, incluidos los dos pasos de una animación de NPC. Los mapas reutilizan las mismas muestras para sus familias de 256 máscaras de transición, las sombras estáticas derivan de las siluetas originales y los edificios, árboles y adornos se dividen en prefabs de 16×16.

Las hojas maestras y los PNG normalizados se encuentran en el proyecto [EmeraldVisualLab](../../content/authored/maps/EmeraldVisualLab/project.json). La receta siguiente reconstruye la autoría inicial. Las modificaciones posteriores realizadas en Studio pertenecen al proyecto editable y deben conservarse antes de volver a ejecutar el generador.

```powershell
python -B tools/forge/visual_lab_author.py --project content/authored/maps/EmeraldVisualLab
dotnet run --project tools/Emerald.Forge.Cli/Emerald.Forge.Cli.csproj -c Release -- world validate --project content/authored/maps/EmeraldVisualLab/project.json --json
dotnet run --project tools/Emerald.Forge.Cli/Emerald.Forge.Cli.csproj -c Release -- content build --project content/authored/maps/EmeraldVisualLab/project.json --output build/visual-lab/rebuilt-package --json
```

El documento contiene dos mapas conectados, un atlas, siete hojas de personaje, prefabs, pinceles de terreno, capas, alturas, colisiones y eventos. Studio puede abrir y editar el documento de autoría, incluidos el sprite de proyecto seleccionado por NPC, su orientación, movimiento y evento. Los PNG y las entradas `characterSprites` y `playerSprites` se preparan con la receta compartida. Para probar un paquete autónomo se utiliza el mismo host de exploración y el preset `Standalone Forge Windows x64`. El script [Build-NativePackage.ps1](../../tools/windows/Build-NativePackage.ps1) acepta la ruta del proyecto, la del ejecutable de Godot .NET y una carpeta de salida independiente.

## Uso del prototipo

Desde la raíz de este worktree, `build/visual-lab/windows-x64/EmeraldVisualLab.exe` inicia Alderbank Village directamente. `Play-male.cmd` y `Play-female.cmd` seleccionan la apariencia del protagonista y cada perfil dispone de guardado y preferencias propios. Las flechas desplazan al personaje y Z confirma la interacción. F5 y F9 guardan y recuperan el estado estable de campo. El camino norte conecta con Alderbank Trail y permite volver al pueblo. Studio y CLI de esta rama se distribuyen en `build/visual-lab/studio` y abren el mismo proyecto editable, con el contrato de personaje original.

## Limitaciones iniciales

La animación de cuatro direcciones utiliza tres poses por dirección y una oscilación limitada. Las capacidades gráficas especiales de carrera, salto y natación requieren más hojas originales. La hierba del laboratorio se dibuja debajo del personaje. Una franja de hierba en una capa elevada global podía ocultar la cabeza desde una casilla vecina, por lo que se reservó la capa elevada para copas de árboles y elementos de ese tipo. Una oclusión localizada de pies requiere un modo de profundidad por celda. Las sombras son estáticas. El salto direccional de la cornisa utiliza niveles compatibles con el motor actual y la franja elevada de bosque es inaccesible, porque pasar de elevación 3 a 4 a través de una casilla de altura 0 mantiene la altura de entrada. Una rampa transitable necesita un contrato de navegación específico. Las viviendas y el laboratorio se evalúan desde el exterior, con NPC y carteles, dentro de la prueba de dos mapas. El prototipo conserva los servicios de interfaz del host, aunque el paquete de mapas, personajes y eventos funciona sin catálogo histórico de campaña.

## Verificación de la entrega

Las pruebas gráficas de las exportaciones de Windows se ejecutaron en escritorios Win32 privados, con audio Dummy, partidas y preferencias temporales. Se comprobó el inicio de ambos protagonistas, colisión con actores y terreno, diálogo, devolución del control, los dos fotogramas de marcha del jugador y de un NPC con patrulla, primer plano de árboles, hierba, salto de cornisa, conexión de ida y vuelta y guardado y recarga. Los cinco recorridos incluyeron posiciones iniciales de prueba para visitar la estación de investigación, la cornisa y la patrulla. Studio abrió una copia del proyecto, previsualizó y cambió un sprite de NPC, deshizo la edición, editó terreno, deshizo y rehízo, guardó, reabrió y creó un paquete con el cambio. La CLI de la distribución experimental reconstruyó un manifiesto idéntico al instalado. Las 60 pruebas de regresión enfocadas en personajes, entrenadores nativos, campaña nativa y control del mundo pasaron.

El [mosaico de capturas reales en Godot](evidence/gameplay-gallery.png) reúne seis vistas ampliadas mediante vecino más próximo. Los PNG individuales conservan el viewport original de 240×160. También se guardaron la [autoría de mapas](evidence/studio-map.png), la [edición de personajes](evidence/studio-character.png) y las parejas de fotogramas de marcha del [jugador A](evidence/player-walk-a.png), [jugador B](evidence/player-walk-b.png), [NPC A](evidence/npc-walk-a.png) y [NPC B](evidence/npc-walk-b.png).

El experimento se mantiene en `experiment/visual-lab` a partir de `07b293c7b`. El árbol de Emerald.Battle conserva su identidad Git y las tres distribuciones experimentales utilizan las mismas huellas de Emerald.Battle que los productos habituales. Las distribuciones de campaña y Studio habitual no se actualizaron. La evaluación de estilo y cualquier adopción posterior pertenecen al propietario.
