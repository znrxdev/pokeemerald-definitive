# Emerald Visual Lab · Dirección artística

## Identidad · valle templado

Un RPG de exploración en un valle húmedo de media montaña. La piedra caliza, la madera aceitada, los tejados de terracota, los helechos y los arroyos verdes definen un pequeño asentamiento de campo. La investigación se reconoce por su edificio de cubierta azul pizarra y ventanas altas. Los habitantes se distinguen por silueta, cabello, prendas y color de acento. El lenguaje de formas es curvo y orgánico en el paisaje, y geométrico y ensamblado en la arquitectura. Los dos mapas y los personajes son originales.

## Restricciones verificadas del pipeline

`NativeContentJson.CellSize` fija 16×16 píxeles por celda lógica. `NativeContentValidation` requiere coordenadas alineadas a esa cuadrícula, atlas PNG relativos, límite de 16 MiB por archivo y hasta 4096 entradas por tileset. El atlas admite secuencias horizontales de 2–16 fotogramas sin solapar otros tiles, a intervalos de 1–180 ticks. El terreno y los niveles de elevación (0–15) tienen datos propios, independientes de la apariencia. `NativeLayer.Foreground` define el dibujo delante de los actores. `TraversalHost.Forge` monta TileMapLayer con filtrado vecino más próximo. El contrato genérico incorporado al laboratorio utiliza hojas direccionales de 48×128 píxeles con doce fotogramas de 16×32.

## Especificación visual

| Elemento | Decisión |
|---|---|
| Celda y resolución | 16×16 nativos, sin alterar la resolución lógica. Escala entera y filtro nearest para evaluación. |
| Personajes | Huella de una casilla, caja de 16×32 con hasta 26 px de figura visible y pies alineados al centro inferior. Cabeza de 7–9 px, torso y piernas legibles, manos y rostro simplificados. |
| Perspectiva | Vista superior ortogonal oblicua de RPG, fachadas frontales visibles y sin puntos de fuga. Norte arriba. |
| Paleta base | Verde salvia `#829b58`, pradera `#a0b96d`, bosque `#315b45`, sombra `#4b6448`, tierra `#c6a97a`, borde `#927b52`, piedra `#8b9690`, agua `#559f9f`, crema `#e9d4a6`, terracota `#b86d51`, pizarra `#496c77`. |
| Saturación y contraste | Verdes moderados, sombras frías, luces cálidas. Los personajes y señales reservan acentos más saturados. Los caminos deben leerse sin contornos oscuros. |
| Iluminación | Superior izquierda, una dirección común. Sombras cortas al sudeste, proyectadas en tiles de suelo o incluidas en la pieza. |
| Contornos | De un píxel en siluetas y elementos interactivos, tintados por material. Sin contorno negro uniforme. |
| Densidad | Terreno base tranquilo, agrupaciones naturales de 2–5 motivos y descansos visuales alrededor de cruces, puertas y señales. |
| Escala | Árbol 2–3 celdas de ancho y 3–4 de alto. Vivienda 5–6×4–5, laboratorio 7×5. Rocas pequeñas 1–2 celdas. Vallas y carteles de altura de cintura o pecho. |
| Composición | Caminos de dos o tres celdas con esquinas redondeadas y bordes irregulares coherentes. Vegetación agrupada, claros y límites naturales. Los troncos bloquean el movimiento, las copas pueden superponerse. Desniveles emplean caras frontales y pasos legibles. |
| Animación | Cuatro direcciones. Tres poses por dirección: reposo, paso izquierdo y paso derecho. Ciclo reposo/paso 1/reposo/paso 2, ritmo de marcha estable. El reposo no oscila. |
| Transparencias | PNG RGBA, alfa binario para el pixel art opaco, fondo transparente en decoraciones y personajes. Sombras de contacto pueden usar alfa discreto. |
| Atlas | Celdas 16×16 sin márgenes internos, nombres semánticos, fuentes maestras separadas del atlas final. Los elementos grandes se recortan como prefabs/capas coherentes. |
| Legibilidad | Ruta visible a escala 1× y 3×, pies reconocibles frente a suelo y hierba, contraste entre decoración y obstáculos, puertas y señales con acceso libre. |

## Referencias y producción

Las dos referencias maestras cubren entorno natural, arquitectura, vegetación, objetos y elenco. Se utilizó ImageGen para crear hojas originales coordinadas. Las hojas se inspeccionan y se adaptan al grid mediante recorte, normalización de escala, alfa y ensamblaje determinista. Las transiciones entre suelo y caminos se derivan de una misma familia de muestras, evitando discontinuidades entre tiles. Los mapas y personajes experimentales emplean esas fuentes originales. El host conserva su interfaz y servicios de presentación existentes.

Los PNG fuente y finales se organizan bajo `content/authored/maps/EmeraldVisualLab/`. Los nombres utilizan minúsculas, guiones y función semántica, con IDs de mapa `MAP_VISUAL_LAB_VILLAGE` y `MAP_VISUAL_LAB_TRAIL`. Los IDs de actores, eventos y prefabs se mantienen estables. El proyecto Forge contiene mapas, capas, navegación, conexiones y eventos declarativos. La [receta de producción](asset-production.md) permite reconstruir las fuentes editables y el paquete. Las capturas de ejecución validan las decisiones a escala real.
