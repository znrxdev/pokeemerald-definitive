# Campaña 003 · Metatiles compartidos y tienda de Férrica

**Código verificado** `84ba2e90d47c531dd42fb100fd13ae8200ae2d1b`. **Arte y transacciones** `RUNTIME_VERIFIED`. **Campaña completa** `PARTIAL`.

| Contrato | Implementación | Verificación |
| --- | --- | --- |
| Terreno integrado en el proyecto C# | El Estuario utiliza los metatiles, la paleta y las animaciones del atlas de Petalia. El paso entre las orillas se representa como un camino de tierra. La tienda toma sus recursos del atlas del Mart de Petalia y usa un interior propio de 15 × 10. | Las escenas de ambos mapas enlazan al atlas registrado. Forge produjo los mismos datos dos veces. Godot reconstruyó las tres capas de cada mapa con cero huecos de tiles. La captura gráfica se obtuvo jugando en Godot y en Windows x64. |
| Reutilización en Forge | La opción `reuse_atlas` acepta un proveedor ya registrado. Forge valida sus hashes, resuelve los metatiles con sus prioridades y giros, y conserva las referencias. | Dos proyecciones idénticas y nueve pruebas Python. Los atlas base coinciden con los del checkpoint anterior. Cada mapa nuevo registra su geometría y las referencias al proveedor. |
| Puerta y recorrido | El exterior de Férrica enlaza al comercio por su entrada existente, con umbral doble y vuelta a la calle. | Forge verificó los dos retornos. World verificó la llegada al interior y la salida. Dos recorridos gráficos cruzaron el Estuario, entraron y salieron por la puerta y guardaron en Férrica. |
| Compra, venta y guardado | El comerciante usa el mismo servicio, catálogo y menú de compra y venta del juego. El nuevo catálogo registra nueve productos y la ubicación de Férrica. | Compra de una Poción por 200 y venta por 50 en ambos hosts. La mochila recuperó la cantidad inicial. Las recargas cruzadas V15 conservan posición, inventario, dinero, RNG y progreso de Scott. |

La suite pasó 3.666 pruebas xUnit. Quedó una omisión histórica del vector C independiente. Los recorridos fueron dirigidos desde copias de dos partidas legales posteriores a Scott, Brendan con Mudkip y May con Torchic. La Release de Windows x64 se reconstruyó desde Git y pasó el arranque headless. Las pruebas gráficas registraron los eventos de audio con el controlador Dummy.

Forge inventarió 28 mapas. Férrica tiene tres puertas exteriores con retorno registrado, nueve con destino ausente y dos conexiones exteriores que aún carecen de mapa. El resto de la campaña y la aceptación humana del nuevo tramo quedan abiertos. Las evidencias se guardan en `evidence/C003-SHARED-SPRITES-1/atlas-verification.json`. El recibo de la Release está en `evidence/C003-SPRITES-GIT-EXPORT-1/result.json`.

## Uso en mapas siguientes

En el manifiesto del mapa, `reuse_atlas` selecciona un proveedor integrado. Cada entrada de `tiles` conserva un `source` con el identificador comprobado del metatile, más sus reglas locales de colisión y comportamiento. C# resuelve el recurso y sus programas de animación mediante `MapResourceBuilder`. La geometría sigue en World. La herramienta de inventario de Forge identifica qué cruces y retornos pierden un destino antes de construir el siguiente mapa.
