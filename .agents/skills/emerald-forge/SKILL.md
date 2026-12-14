---
name: emerald-forge
description: Crea, edita e inspecciona mapas, atlas y eventos nativos con Emerald Forge CLI y Studio. Úsala al validar paquetes externos jugables o comprobar el recorrido de autoría entre ambas herramientas y el motor.
---

# Emerald Forge

- En una transferencia usa el mapa de la rama Arrival para resolver los actores. Verifica la rama desde Studio y con la ruta arrival de CLI.
- Usa el ID de la opción para direccionar una rama interactiva desde CLI. Verifica editar, reordenar, deshacer, reabrir y jugar el mismo paquete.
- Comprueba condiciones, ramas y cambios de entrada con el ciclo CLI → Studio → CLI → juego. Actualiza la matriz de autoría cuando añadas un contrato de contenido.
- Prueba Actor expression antes y después del grupo. Un giro sin desplazamiento requiere orientación final. Valida el mapa vecino en el juego cuando Studio solo conoce el ID externo.
- En **Events** usa **Move camera**, **Focus camera on actor** y **Restore player camera**. Para un borde conectado elige el vecino y conserva las coordenadas relativas al mapa de origen. Comprueba que el encuadre solo cambia la presentación y que la vista vuelve al protagonista. Para un Pokémon de campo usa una hoja del catálogo de **Actors**. Comparte el recibo entre **Give Pokémon** y **Nickname a gifted Pokémon** y prueba la rama de equipo lleno.
- En grupos de movimiento edita un participante, modifica el tiempo y revisa la ruta en el mapa. Guarda, reabre y prueba el paquete con el ejecutable exportado. Verifica tanto un inicio nuevo con las posiciones de entrada como una recarga asentada. Mantén las opciones de velocidad, espera y orientación en el inspector de la acción.

- Usa divulgación progresiva. Sitúa las herramientas junto a la selección en Maps, Actors, Events, Battles o Services. Revisa la captura de cada contexto afectado, el regreso al mapa, deshacer, guardar, reabrir y jugar.
- En **Events**, prueba un recorrido con varios segmentos y una copia antigua con `steps`. El trazado es una estimación. Comprueba en el juego la orientación, los bloqueos y la siguiente acción. Evita convertir las esperas de escenas coordinadas en desplazamientos.

- Para convertir servicios con DDG, revisa el informe de `project adapt-campaign` y las dependencias conservadas. Comprueba la edición de **Map services…** en una copia, la reconstrucción con `campaign build --legacy .` y el resultado en una exportación independiente. Conserva los proyectos que el propietario haya editado en la distribución.

- Usa los contratos de `Emerald.Content` y las operaciones de `Emerald.Forge.Core` desde ambas herramientas. Conserva IDs y procedencia de atlas. Genera Creekside Survey con `demo create --legacy` para probar arte integrado y servicios de campaña. Reserva el [fixture Survey Garden](../../../tests/fixtures/forge/survey-garden/project.json) para pruebas de contrato.
- Inspecciona mapas existentes con `--legacy` o **Open legacy…**. Lee geometría, terreno, entidades y atlas efectivos. Transfiere la paleta a un proyecto independiente mediante `project from-legacy` o **New project using this tileset…**. Usa referencias `campaignGraphics` y `campaignMusic` para acceder a la presentación común del juego.
- Mantén prefabs, pinceles y correcciones manuales editables en el proyecto. Compila la composición a mapas nativos habituales al crear el paquete. Verifica familias de transiciones con los datos de origen y rechaza una forma sin pieza válida. Al extraer, conserva las capas y la navegación y representa una puerta como anclaje local.
- Revisa cada prefab nuevo en tres vistas: el recorte del mapa integrado con su entorno, el prefab aislado y su colocación en un mapa representativo. Usa `map render --crop X,Y,W,H --scale 3` y `prefab inspect --scale 3`. Comprueba los límites de copa, los extremos de hileras adyacentes y las orillas visibles de los pinceles. La prueba de capas en el juego debe mostrar por dónde pasan el jugador y su seguidor.
- Edita regiones con **Paint** o `map apply`. Usa las operaciones de Forge para colocar o mover un prefab, pintar terreno y enlazar las dos entradas de una transición como un cambio. Usa `--dry-run`, la huella de `map inspect` para comparar revisiones y `world validate` antes de crear el paquete. Conserva los archivos de entrada fuera del directorio de salida.
- Para trabajar con varios mapas importados, usa `project import-legacy` desde la CLI y revisa los enlaces internos y los eventos que indica como omitidos. Usa la rama de autoría cuando esté activa e integra las entregas validadas en `main`. Los contratos nuevos conservan el [flujo compartido de CLI, Studio y juego](../../../docs/development/forge.md).
- Prueba con `content build` y `map playtest`. Para recorridos automatizados, usa el lanzador Win32 privado y los argumentos de prueba de la [guía](../../../BUILD-AND-RUN.md#emerald-forge-studio-y-cli). Comprueba el cambio de arte o terreno y su consecuencia en la exploración. Si el alcance incluye eventos, enlaces o portales, llega hasta el retorno y la recarga.
- Al cambiar una operación compartida, verifica su salida en CLI y Studio. Comprueba pintura, deshacer, rehacer, guardado y apertura cuando cambie el editor. Confirma en el juego la colisión, el paso delante y detrás de la capa elevada y la navegación de ida y vuelta. Conserva la distribución de Studio separada.
