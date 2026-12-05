---
name: emerald-content
description: Trabaja en la importación y validación de mapas, atlas, eventos y catálogos. Úsala para Emerald.MapImport, Forge, formatos de contenido o integración de zonas.
---

# Contenido

- Revisa `WorldMaps.json` y `WorldExtensions.json` para distinguir el catálogo de mapas integrados y las extensiones. [content/authored](../../../content/authored) conserva las fuentes editables de estas últimas. Para pruebas locales, usa los archivos existentes del proyecto según sus condiciones de uso. Conserva la procedencia de los recursos, usa importación local cuando corresponda y comprueba aparte su redistribución antes de publicar. Mantén las salidas generadas separadas de sus fuentes y genera en `.artifacts/` mientras validas un lote.
- Revisa [MapImporter y MapModel](../../../src/Emerald.MapImport), `ImportedWorldAdapter` en Application y `MapResourceBuilder` en Godot antes de introducir un formato. Mantén la geometría, las colisiones, las alturas y los eventos en el contrato neutral. Los atlas y capas aportan la presentación al host.
- Usa la [guía de Forge](../../../BUILD-AND-RUN.md#mapas-de-proyecto-con-forge) para editar planos y ejecutar `--check` antes de preparar una salida. Usa entradas sintéticas para aislar el formato y verifica las conexiones del catálogo integrado para cambios de navegación. Comprueba IDs únicos, recursos existentes, conexiones transitables y destinos válidos, incluyendo los pares de conexión o retorno cuando correspondan.
- Conserva identificadores persistentes de mapa y eventos mientras haya partidas que los usen. Distingue los mapas disponibles para desarrollo de los accesibles en campaña. Señala por mapa las referencias faltantes y las operaciones de evento pendientes. Un mismo insumo y configuración debe producir el mismo resultado. Deduplica atlas y usa trabajo incremental cuando el costo del lote lo justifique.
- Comprueba que los viajes de desarrollo usan recursos integrados, casillas transitables y la altura correcta. Conserva los hitos de campaña y ofrece un escenario preparado si el mapa necesita un estado de historia específico.
