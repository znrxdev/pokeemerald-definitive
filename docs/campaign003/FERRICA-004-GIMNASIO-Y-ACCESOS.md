# Campaña 003 · Gimnasio y accesos de Férrica

**Código** 351709ce66fafa7e008018711d2cbb833a780bec · **Estado** RUNTIME_VERIFIED en recorridos dirigidos · **Aceptación** OWNER_PLAYTEST_PENDING.

| Alcance | Implementación | Evidencia |
| --- | --- | --- |
| Gimnasio | El circuito de la cantera usa un interior propio y los atlas y sprites integrados en C#. Timo abre el desafío de Iria. Las dos victorias pasan por el motor de Battle, con EXP, pago y medalla. | Dos partidas posteriores a Scott. Se verificó el requisito de Timo, la victoria sobre Poochyena, Seedot y Nosepass, el premio total de 816 y la recarga sin combate ni premio repetido. |
| Puertas y conexiones | Nueve entradas exteriores enlazan ocho interiores, incluido el gimnasio. El salón tiene dos retornos con coordenadas distintas. El norte y el este enlazan con Quarry Ridge y Survey Trail. | Se recorrieron las nueve puertas y sus retornos, las dos conexiones en ambos sentidos y las interacciones interiores en Godot y Windows x64. |
| Forge | El compilador valida referencias a atlas y actores, accesos de ida y vuelta y alcanzabilidad de los eventos. Emitió un catálogo con 38 mapas. | Dos compilaciones producen los mismos bytes. El inventario efectivo registra los doce umbrales y las tres conexiones de Férrica. Pasaron las once pruebas de Forge. |
| Herramientas de batalla | Los perfiles de entrenador comparten la proyección de equipo, el RNG de entrenador, el pago y el guardado. Seedot usa una selección de movimientos que aprende a su nivel. Nosepass reutiliza el arte frontal y el cry ya integrados y usa la coordenada de caída GBA de la especie. | 3.680 pruebas xUnit, una omisión histórica del oráculo C de daño. Las capturas del desmayo y las recargas cruzadas V15 quedaron registradas. |

Evidencia local en la carpeta evidence/C003-FERRICA-GYM-1 del workspace de desarrollo. Consulta runtime-4/result.json, forge-verified-r3.json y forge-city-inventory.json. Las pruebas registraron los eventos de audio con el controlador Dummy. Los mapas al norte y este cubren los dos recorridos propios publicados en este incremento. La ampliación del resto de Hoenn sigue PARTIAL.

Los archivos de mapa incorporados por Forge conservan el manifiesto de su atlas proveedor. World resuelve los accesos y Application coordina el combate y los flags de aventura. Godot presenta esas transiciones y los resultados sin duplicar su lógica.
