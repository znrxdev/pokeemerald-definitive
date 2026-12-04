---
name: emerald-content
description: Trabaja en la importación y validación de mapas, atlas, eventos y recursos propios. Úsala para Emerald.MapImport, Forge, formatos de contenido o integración de una zona nueva.
---

# Contenido

- Usa [content/authored](../../../content/authored) para las fuentes editables de la campaña propia. Conserva la procedencia, el permiso de uso y la licencia de cada dependencia externa. Mantén las salidas generadas separadas de sus fuentes y genera en `.artifacts/` mientras validas un lote.
- Revisa [MapImporter y MapModel](../../../src/Emerald.MapImport), `ImportedWorldAdapter` en Application y `MapResourceBuilder` en Godot antes de introducir un formato. Mantén la geometría, las colisiones, las alturas y los eventos en el contrato neutral. Los atlas y capas aportan la presentación al host.
- Usa la [guía de Forge](../../../BUILD-AND-RUN.md#mapas-propios-con-forge) para editar planos y ejecutar `--check` antes de preparar una salida. Valida con entradas sintéticas que cubran IDs únicos, recursos existentes, conexiones transitables y destinos válidos. Comprueba los pares de conexión o retorno cuando la navegación los requiera.
- Conserva identificadores persistentes de mapa y eventos mientras haya partidas que los usen. Distingue los mapas disponibles para desarrollo de los accesibles en campaña. Señala por mapa las referencias faltantes y las operaciones de evento pendientes. Un mismo insumo y configuración debe producir el mismo resultado. Deduplica atlas y usa trabajo incremental cuando el costo del lote lo justifique.
