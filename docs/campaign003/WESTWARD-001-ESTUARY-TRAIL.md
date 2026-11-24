# Campaña 003 · Salida oeste de Petalia

**Código verificado** `8df2506a07c022955c2417d2d9fce160b855a4d2`. **Cruces y guardado** `RUNTIME_VERIFIED`. **Juego completo** `PARTIAL`. La aprobación anterior del propietario llega hasta Scott.

| Requisito | Implementación | Prueba y resultado |
| --- | --- | --- |
| Cruzar al oeste de Petalia | Sendero del Estuario, mapa propio de 32 × 28 con puente, pasarela, señalización y conexión con la entrada sur de Férrica. | Ambos protagonistas recorrieron los dos cruces y volvieron a Petalia antes de guardar en el sendero. Godot y Windows, dirigidos desde partidas legales posteriores a Scott. |
| Conservar el estado | Los cruces pasan por el catálogo y la sesión normales de World. El nombre del lugar se lee de los datos del mapa. | Cuatro procesos, con escritura y lectura cruzadas. Coincidieron posición, identidad, progreso de Scott, flags, RNG, dinero, mochila y SHA-256 del archivo leído. Ambos guardados conservaron su esquema V15. |
| Reutilizar presentación y eventos | TileMap de tres capas, título de mapa y dos carteles con el ejecutor de diálogo compartido. Se reutilizó la pista ambiental ya disponible. | Construcción sin huecos. Captura gráfica en ambos hosts y lectura del cartel norte durante el recorrido. El audio de las pruebas gráficas usó el controlador Dummy. |
| Extender Forge | Compilador de mapas de autoría propia con manifiestos, verificación de entradas, cruces reversibles y camino entre accesos. Publicación en un destino nuevo. | Dos producciones con los mismos hashes. Cinco pruebas Python y cuatro pruebas C# para catálogo, navegación ordinaria, carteles y error por mapa ausente. |
| Regresión y exportación | El encabezado del mapa base se conserva. La extensión se aplica al catálogo jugable después de importarlo. | 3.663 pruebas xUnit superadas y una omisión histórica del vector C independiente. Export Release Windows x64 con reconstrucción desde Git y inicio headless verificado. |

## Reproducción

El código del compilador está en `tools/forge/project_maps.py` y la entrada en `content/authored/maps/EstuaryTrail/`. Usa la instalación verificada de Emerald Forge con `Pillow`. Añade el directorio `src` de esa instalación a `PYTHONPATH` y pasa el checkout del juego y un destino nuevo al compilador. Los artefactos neutros se consumen con el constructor de mapas de Godot que ya usa el proyecto. `WorldExtensions.json` declara las dos conexiones y sus contrapartes.

Los recibos de validación se guardan dentro del workspace activo, bajo `evidence/C003-ESTUARY-WEST-1/west-verification.json`. El export exacto está registrado en `evidence/C003-ESTUARY-WEST-GIT-EXPORT-1/result.json`. El driver gráfico fue privado. El producto publicado conserva el mismo código, datos y recursos del recorrido, con el driver fuera de Git. Las partidas de origen se leyeron y copiaron con SHA-256 y se mantuvieron intactas.

## Frontera

La cobertura nueva llega a la entrada sur de Férrica. El sendero tiene tránsito, colisiones y carteles, con el agua y la arboleda como terreno de borde. Queda abierto el desarrollo de contenido posterior a la llegada, incluidos los interiores y destinos que carecen de integración. La regresión gráfica completa desde Nueva Partida hasta Scott sigue registrada en R111. La validación del sendero se ejecutó desde Continuar. Aceptación humana de este incremento `OWNER_PLAYTEST_PENDING`.
