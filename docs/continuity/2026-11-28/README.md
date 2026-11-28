# Pausa del proyecto Â· 28 de noviembre de 2026

El propietario pidiÃ³ pausar el desarrollo. La rama de desarrollo conserva el cÃ³digo, los recursos de ejecuciÃ³n y las pruebas de cada incremento. El canÃ³nico publicado en `main` corresponde a `7041b9f85917cc8d2d0092373cc541a163084a4b`. El desarrollo posterior estÃ¡ en `feature/campaign002-route102-petalburg-scott`.

## Estado del juego

- El propietario aceptÃ³ el recorrido de CampaÃ±a 001 y el de CampaÃ±a 002 hasta Scott. La ingenierÃ­a integral posterior sigue `PARTIAL`.
- DespuÃ©s de Scott, la ruta pasa por el Sendero del Estuario, FÃ©rrica, Survey Trail y Survey Camp. El circuito de Timo e Iria concede la primera medalla. El jugador puede visitar Survey Camp antes de ganarla. Noa comprueba la victoria sobre Iria antes de ofrecer el combate. Godot y Windows x64 verificaron el combate contra Shroomish y Taillow, el pago Ãºnico de 800, las dos vÃ­as de paso y el guardado con recarga cruzada.
- Battle conserva Bide y Pursuit. Los dos clientes confirmaron aprendizaje y uso normal de Pursuit, con recarga V15 y lectura de V16. La intercepciÃ³n de cambios voluntarios se verificÃ³ con tests de Battle y Application. Quedan pendientes la intercepciÃ³n durante movimientos de pivote y los recursos de presentaciÃ³n que habilitan el paso de Treecko a Grovyle.
- CampaÃ±a 003 y juego completo siguen `PARTIAL`. La aceptaciÃ³n del nuevo contenido corresponde al propietario. Las corridas de este checkpoint usaron entradas dirigidas y audio Dummy.

## ReanudaciÃ³n

1. Abre esta rama y consulta los informes de [CampaÃ±a 002](../../campaign002) y [CampaÃ±a 003](../../campaign003), junto al [recibo de verificaciÃ³n](verification.json).
2. Reconstruye con el SDK que fija `global.json` y Godot .NET 4.7.2 con sus plantillas Windows. Las instrucciones para el feed y la compilaciÃ³n estÃ¡n en el [README](../../../README.md) y en [BUILD-AND-RUN](../../../BUILD-AND-RUN.md).
3. Conserva la separaciÃ³n entre las reglas de Core/Battle, las sesiones de Application, las colisiones y eventos de World y la presentaciÃ³n de Godot. Prueba en un directorio de guardado privado. Usa la fuente C/ASM congelada en lectura estÃ¡tica.
4. Trabaja desde las entradas de [Forge](../../../content/authored) y comprueba las conexiones recÃ­procas con el [compilador de mapas](../../../tools/forge/project_maps.py). Survey Camp usa el atlas ya integrado de Petalia y el catÃ¡logo comÃºn de entrenadores.
5. Cuando se reanude el desarrollo, completa el perfil de Grovyle con recursos de batalla disponibles, verifica la evoluciÃ³n al 16 y prueba Pursuit despuÃ©s de cargar. El siguiente avance de World partirÃ¡ de Survey Camp.

El recibo acredita las ejecuciones ya efectuadas. El checkpoint conserva los archivos probados y el mÃ©todo para reconstruirlos.

## Forge para reconstruir los mapas

La [copia de trabajo de Emerald Forge](forge-installation/) conserva los módulos Python usados para preparar los mapas y sus manifiestos. [SHA-256 de la instalación](forge-installation/SHA256.json) · [Historial de uso en Campaña 002](FORGE-CAMPAIGN-002.md).

Para generar mapas desde un clon, copia `forge-installation` a un directorio de trabajo privado y sin junctions. Con Python y Pillow disponibles, añade el directorio `src` de esa copia a `PYTHONPATH`. Ejecuta `python -B tools/forge/project_maps.py . candidato` desde la raíz del clon. La política incluida sitúa la salida en `forge-output` junto a la carpeta `forge-installation`. La generación usa los atlas integrados y las entradas versionadas, y tiene un destino nuevo por candidato.
