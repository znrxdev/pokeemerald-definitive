---
name: emerald-content
description: Trabaja en la importación y validación de mapas, atlas, eventos y catálogos. Úsala para Emerald.MapImport, Forge, formatos de contenido o integración de zonas.
---

# Contenido

- Al cambiar la [importación histórica](../../../docs/development/map-import-audit.md), compara los documentos y atlas con los de la revisión anterior sobre la misma raíz. Para animaciones verifica también el orden de transferencias y el reinicio. Conserva la reproducción compartida por Forge y Godot libre de lecturas de fuentes originales.
- [ImportedWorldAdapter](../../../src/Emerald.MapImport/ImportedWorldAdapter.cs) convierte ImportedMap a WorldMap dentro de MapImport. Entrega mapas validados a Application. Comprueba las conexiones y la ocupación en el catálogo resultante, incluidos los destinos de las extensiones.

- Las condiciones consultan el estado al alcanzarlas. Mantén la retirada de objetos como una acción separada y comprueba que una retirada insuficiente impide las acciones posteriores.
- Clasifica los actores heredados por ID, script y motivo. Comprueba que el mapa compilado conserva su orden, sus interacciones y las coordenadas de historia. Un guion ausente en el catálogo requiere trabajo explícito antes de poder declarar jugable su interacción.

- En DDG, compón la escena con los contratos existentes antes de ampliar el motor. En movimientos nuevos usa `path` con dirección y distancia. Conserva el lector de `steps`, los identificadores y la procedencia de errores. Prueba los mapas vecinos y las condiciones de entrada, regreso y reaparición con los enlaces reales de campaña.

- Revisa `WorldMaps.json` y `WorldExtensions.json` para distinguir el catálogo de mapas integrados y las extensiones. [content/authored](../../../content/authored) conserva las fuentes editables de estas últimas. Para pruebas locales, usa los archivos existentes del proyecto según sus condiciones de uso. Conserva la procedencia de los recursos, usa importación local cuando corresponda y comprueba aparte su redistribución antes de publicar. Mantén las salidas generadas separadas de sus fuentes y genera en `.artifacts/` mientras validas un lote.
- Crea contenido nuevo en el [modelo nativo](../../../src/Emerald.Content), con capas visuales independientes del terreno, colisión y altura. Usa operaciones declarativas que correspondan a servicios del motor. Para ampliar el vocabulario, verifica qué acción y resultado del motor necesita el jugador y añade una capacidad reutilizable.
- Usa [Forge](../emerald-forge/SKILL.md) para editar y probar mapas nativos. Para extender revisiones históricas, consulta `ImportedWorldAdapter`, `MapResourceBuilder` y los [importadores opcionales](../../../BUILD-AND-RUN.md#mapas-de-proyecto-con-forge). Usa entradas sintéticas para aislar formatos y comprueba las conexiones reales cuando cambie la navegación.
- Conserva identificadores persistentes de mapa y eventos mientras haya partidas que los usen. Distingue los mapas disponibles para desarrollo de los accesibles en campaña. Señala por mapa las referencias faltantes y las operaciones de evento pendientes. Un mismo insumo y configuración debe producir el mismo resultado. Deduplica atlas y usa trabajo incremental cuando el costo del lote lo justifique.
- Entrega mapas, eventos y recursos editables desde la rama de contenido cuando haya autoría independiente. Mientras Codex también mantenga el contenido, parte de las entregas publicadas, conserva sus ramas y publica incrementos de contenido en commits propios de la rama canónica. En el handoff indica revisión, procedencia, enlaces interiores y exteriores y servicios pendientes. Conserva el orden y los pesos de los encuentros y prueba cada disparador hasta su continuación y recarga. Usa los [contratos publicados](../../../docs/forge-native-campaign.md).
- Comprueba que los viajes de desarrollo usan recursos integrados, casillas transitables y la altura correcta. Conserva los hitos de campaña y ofrece un escenario preparado si el mapa necesita un estado de historia específico.
