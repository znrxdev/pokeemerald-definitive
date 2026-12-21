# Emerald Visual Lab · evolución del renderizado

Esta hoja de ruta identifica oportunidades para incrementos posteriores al prototipo de dirección artística. El laboratorio evalúa primero el dibujo original, la composición, las siluetas y la legibilidad en movimiento con las capacidades actuales del motor. Las propuestas de esta hoja no forman parte de la implementación del prototipo ni implican su adopción en la campaña.

## Punto de partida

La cuadrícula lógica de Emerald Engine tiene celdas de 16 × 16 píxeles. La vista de exploración usa un `SubViewport` de 240 × 160, filtro nearest y coordenadas de presentación redondeadas a píxeles enteros. Godot usa el renderizador GL Compatibility. El tamaño de la ventana es independiente de esta resolución interna. Conservar la cuadrícula permite comparar una dirección artística nueva sin cambiar los desplazamientos, colisiones, conexiones ni eventos del mundo.

Forge define los atlas, los ID de tiles, la navegación, las elevaciones y las capas visuales por separado. Las capas nativas se materializan en `TileMapLayer`. Las capas de fondo se dibujan por debajo de los actores, que comparten una capa con ordenación por Y y anclaje en los pies. Las capas marcadas `foreground` se dibujan por encima de todos ellos. Esta regla permite colocar copas, dinteles y elementos elevados, siempre que el contenido divida adecuadamente sus piezas. La elevación lógica por sí sola no genera altura en pantalla, sombras ni una prioridad gráfica local automática.

| Capacidad | Límite comprobado en el código anterior al experimento |
| --- | --- |
| Atlas nativo | PNG relativo no entrelazado. Hasta 4096 píxeles por dimensión, 16 MiB por recurso y 4096 tiles definidos por tileset. Cada celda empieza en coordenadas múltiplos de 16. El alfa de un PNG RGBA permite componer piezas superpuestas. |
| Mapas | Entre 3 y 128 casillas por dimensión, hasta 64 mapas por proyecto y 12 capas por mapa. Terreno y elevación se validan independientemente de la imagen. |
| Animación de tiles | `NativeTileAnimation` admite entre 2 y 16 fotogramas en una fila del atlas, con cadencias entre 1 y 180 ticks por fotograma a 60 Hz. Los fotogramas no pueden ocupar celdas reservadas a otro tile o animación. Godot reproduce la secuencia con su atlas nativo. |
| Animación histórica | `AmbientMapAnimation` reproduce transferencias del atlas importado. Actualiza la textura sin reconstruir la geometría de las capas. El host integra sus ticks en el reloj de exploración. |
| Actores | En la base, `NativeActor.Tile` representa un tile estático de 16 × 16 y `CampaignGraphics` una referencia a una hoja histórica. El protagonista histórico usa fotogramas de 16 × 32, con el punto de contacto en el borde inferior de su celda y centrado horizontalmente. La mejora de hojas originales del laboratorio debe conservar el anclaje y la presentación independiente de la navegación. |
| Previsualización | El compositor de Forge mezcla la capa base, los actores y las capas de primer plano. Puede recortar, escalar y mostrar colisiones y elevaciones. La reproducción final de animaciones y el orden de actores en movimiento requieren comprobar el resultado en Godot. |
| Luz de campo | `NativeLighting` configura el radio de visión para escenarios oscuros. `TraversalHost.Lighting` dibuja una máscara radial por shader alrededor del protagonista, sobre el mundo y por debajo de la interfaz. La apertura del radio está vinculada a las condiciones de campo existentes. |
| Agua | Los tiles animados pueden representar el agua superficial. `TraversalHost.WaterRipple` captura planos del mundo para una transición de combate. Ese procedimiento tiene una finalidad distinta de un shader ambiental permanente. |
| Reloj de campaña | `WorldClock` conserva tiempo de campaña, fecha relativa y cursor de actualización de bayas, con origen UTC inyectable para pruebas. Expone `MinutesOfDay`, aunque actualmente no se usa como una iluminación general del mundo. |

Implementaciones de referencia en el repositorio

- [Contratos de contenido](../../src/Emerald.Content/NativeContent.cs), [validación](../../src/Emerald.Content/NativeContentValidation.cs) y [lector PNG](../../src/Emerald.Content/ForgePng.cs).
- [Compositor de Forge](../../src/Emerald.Forge.Core/ForgeRender.cs) y [montaje de capas en Godot](../../src/Emerald.Godot/Traversal/TraversalHost.Forge.cs).
- [Viewport y actores](../../src/Emerald.Godot/Traversal/TraversalHost.View.cs), [presentación del mundo](../../src/Emerald.Godot/Traversal/TraversalHost.WorldRendering.cs) y [animación ambiental de mapas importados](../../src/Emerald.Godot/Presentation/World/AmbientMapAnimation.cs).
- [Luz de campo](../../src/Emerald.Godot/Traversal/TraversalHost.Lighting.cs), [efecto de hierba pisada](../../src/Emerald.Godot/Traversal/TraversalHost.GrassFieldEffects.cs), [captura para la transición de agua](../../src/Emerald.Godot/Traversal/TraversalHost.WaterRipple.cs) y [reloj del mundo](../../src/Emerald.Application/Traversal/WorldClock.cs).

## Iluminación dinámica y sombras

El siguiente paso potencial consiste en introducir parámetros visuales nativos para fuentes locales de luz, color ambiental y sombras de contacto. Se separarían de la oscuridad de campo que controla la progresión y de cualquier operación de navegación. El laboratorio inicial puede evaluar las sombras dibujadas en los atlas y las distintas zonas iluminadas de cada construcción mediante composición estática.

Las luces ambientales futuras podrían probarse con `PointLight2D` o una composición de máscaras pixeladas en el viewport de campo, a partir de una lista declarativa de emisores y posiciones editables en Forge. Para sombras se comenzaría con máscaras de contacto ancladas a los pies y proyecciones estáticas orientadas en la dirección de iluminación documentada. Después se evaluaría si la oclusión dinámica proporciona una mejora apreciable en la resolución interna. En cada caso se comprobarían personajes bajo los árboles, cruces de mapa, elementos sobre el suelo, solapamiento entre emisores y conservación del cuadro de diálogo.

## Agua y materiales de entorno

Un shader de agua podría aportar pequeños desplazamientos de textura, reflejos simplificados y ondas periódicas. Conviene identificar las superficies por arte o un material declarativo del tile. El comportamiento físico de cada terreno seguiría perteneciendo a la navegación. Un primer ensayo usaría un único tile/material repetible y compararía el resultado con una animación del atlas existente.

Los bordes de agua deberían conservar su transparencia, las coordenadas del material deben permanecer ancladas al mundo durante el desplazamiento de cámara y la superficie no debe ocultar personajes situados en una pasarela. La captura multiviewport utilizada en la transición de combate ilustra una composición de planos especializada. Para una superficie persistente conviene evitar capturar todos esos planos cada fotograma y medir el coste antes de decidir el diseño.

## Vegetación, viento y partículas

Las hojas, flores y hierbas pueden incorporar ciclos suaves mediante la animación horizontal del atlas, manteniendo la silueta y el anclaje de cada pieza. Si el ciclo necesita variar con la posición o una ráfaga compartida, un reloj visual de viento y pequeñas variaciones de fase reutilizables podrían coordinar varias piezas del entorno. Estos parámetros deberían configurarse por material o zona, con una amplitud acotada en píxeles internos. Los componentes de un mismo árbol necesitan continuidad entre tiles, especialmente donde se dividen por prioridad gráfica.

El efecto actual de hierba pisada observa pasos del mundo y presenta debajo de los actores una secuencia de recurso fijo. Es una referencia para separar emisiones de presentación y estado de juego. Una ampliación futura podría vincular el efecto a un recurso original configurable por terreno, reutilizando los eventos de movimiento y la cadencia del motor. Partículas de polvo, polen u hojas se estudiarían después como emisores con límites de cantidad, duración y región. Su presencia sería visual y no modificaría las colisiones ni el consumo de números aleatorios de campaña.

## Atmósfera y ciclo día/noche

Los cambios de ambiente pueden expresarse como perfiles de color y luminancia aplicados al campo, con la interfaz y los cuadros de diálogo fuera de la composición. Esto permitiría ensayar niebla, lluvia decorativa e iluminación de amanecer o atardecer sin duplicar los atlas. Antes de introducir meteorología jugable habría que distinguir los nuevos efectos visuales de las condiciones y variables de campaña que tienen consecuencias físicas.

Para una transición de día y noche, `WorldClock.MinutesOfDay` proporciona un valor de referencia en sesiones que utilicen el reloj configurado de campaña. El renderizador consumiría una hora de visualización explícita e inyectable, a partir de perfiles de color aprobados por dirección artística. Las pruebas podrían fijar la misma escena a diferentes horas para comparar legibilidad, saturación, sombras y continuidad sin afectar las reglas del reloj ni la persistencia de bayas. El editor debería ofrecer una previsualización temporal del mismo perfil visual.

## Posprocesamiento

Una vez validado el arte base, se pueden comparar tratamientos de contraste, paleta o separación de planos con posprocesamiento limitado al viewport de campo. Se evaluará cada efecto individualmente a resolución nativa y a la ampliación habitual de ventana. Deben conservarse los píxeles nítidos, las diferencias entre terreno transitable y obstáculos, y los colores de señales importantes. Cualquier composición posterior al mundo debe respetar máscaras de transición, orden de la interfaz y renderizado del diálogo.

## Orden propuesto de evaluación

1. Comprobar las piezas originales, el movimiento de personajes, terreno y prioridades en los dos mapas del laboratorio.
2. Cuando la dirección artística esté aprobada, ensayar por separado animación ambiental y agua, con recursos propios y entradas editables en Forge.
3. Estudiar luces dinámicas y sombras de contacto bajo la misma composición artística. Verificar fidelidad en Godot con posiciones fijas y durante el movimiento.
4. Experimentar con viento, partículas y perfiles atmosféricos, y después con el ciclo día/noche y las opciones de posprocesamiento.

Cada ensayo posterior debería mantener una captura de referencia sin el efecto y una captura de comparación en la misma posición y hora, con el mismo paquete Forge y la misma resolución. Para los efectos dinámicos se usarán capturas en varios fotogramas, pruebas de retorno al campo, conexiones en ambos sentidos y mediciones del coste de renderizado. La elección de incorporarlos a la campaña será posterior a la valoración del propietario. El prototipo inicial no implementa estas ampliaciones.
