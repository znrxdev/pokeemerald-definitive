# Cómo se conserva el contenido histórico

[La campaña](../../src/Emerald.Godot/Events/campaign.json) enumera solo los documentos que consume el arranque ordinario. [HistoricalCampaign.Load](../../src/Emerald.World/Campaign/HistoricalCampaign.cs) admite un lector de bytes. [TraversalHost](../../src/Emerald.Godot/Traversal/TraversalHost.WorldLoading.cs) lee directamente desde `res://Events/`. Una herramienta puede pasar `name => File.ReadAllBytes(Path.Combine(eventsRoot, name))`.

## Qué se conserva

| Responsabilidad | Ejemplos de la revisión |
| --- | --- |
| Datos que ya ejecuta el motor | Los 48 lotes aportan 220 eventos y 317 diálogos finales. Los ocho archivos de ciclo dan las condiciones y llamadas de 14 mapas. El orden está en el manifiesto. |
| Importación histórica | `source-events.json`, `interior-events-054.json` y `movement-events-057.json` contienen textos, scripts y movimientos de la primera zona. Los nombres se conservan como procedencia. |
| Historia de la campaña | `new-game-events-065.json`, `mother-events-066.json`, `story-events-066.json` y `lab-start-events-001.json` describen la llegada, la familia y el laboratorio. `petalburg-world-002.json` y `wally-tutorial-002.json` extienden el tramo occidental. |
| Capacidades compartidas | `EventScriptExecutor`, `WorldEventSession` y `NativeMovementScheduler` resuelven ejecución, pausas, movimiento y reanudación. El combate sigue a cargo del motor de batalla. |
| Integración todavía específica | `ProjectPokemonCenters.Bind` enlaza la enfermera de Rustboro con la plantilla de Petalburg y verifica el regreso tras una derrota. `PokemonCenterMaintenance` conserva el científico que bloquea la planta superior de todos los Centros Pokémon por la política single-player. Cable Club, Sala Unión, Regalo Misterioso conectado e intercambios y combates entre jugadores quedan excluidos. Los intercambios con NPC continúan dentro de la campaña. Las altas de servicios deben tener IDs nuevos. |
| Adaptadores de compatibilidad | `SourceCampaignServiceLowering001`, `SourceItemBallLowering002`, `SourceTelevisionLowering002` y `SourceSurfLowering002` traducen servicios revisados. Conservan restricciones de origen, contexto y progreso. |
| Pruebas y diagnóstico | El recorrido independiente de `TraversalHost.Standalone.cs` carga lotes aislados. Los archivos de Oldale `oldale-entrance-001.json` y `oldale-lifecycle-001.json`, junto con `trainer-events-098-r1.json` y `trainers-breakthrough-001.json`, quedan fuera de la selección ordinaria. Se conservan como corpus. |
| Retirado | Las dos listas de archivos en C# y la fusión implícita por último ID. [La prueba de equivalencia](../../tests/Emerald.Application.Tests/HistoricalCampaignTests.cs) comprueba la secuencia anterior y la definición ganadora de cada ID. |

## Revisar una incorporación

1. Para un mapa antiguo, `LegacyWorkspace.InitializeMapProject` recupera atlas, capas, geometría, elevaciones, música y enlaces internos. Revisa el informe de portales, conexiones, actores y eventos omitidos antes de publicar. Los índices de puerta y los identificadores de actores son especialmente sensibles a cambios en partidas existentes.
2. Para recuperar texto, programas, movimiento y ciclo de mapa existen `SourceDialogueImporter`, `NativeSourceScriptCompiler`, `NativeSourceMovementCompiler` y `SourceMapScriptImporter`. Conserva la ruta y la huella de origen. `UnsupportedCommands` y `BlockReason` indican qué falta traducir. Revisa por separado equipos, encuentros, condiciones de historia, servicios y recompensas.
3. Si incorporas un lote histórico, declara su archivo y SHA-256 en `campaign.json`. Para un ID repetido, anota en `replacesEvents` o `replacesDialogues` el ID y el archivo que lo proporcionaba justo antes. Hay 49 reemplazos de eventos y 49 de textos, incluidos duplicados idénticos. El cambio de proveedor, una sustitución sobrante o una referencia sin declarar detienen la carga.
4. Un destino incondicional debe existir. `pendingConditions` enumera nueve destinos históricos condicionales todavía ausentes, como la ampliación de la Pokédex. Los 16 eventos bloqueados conservan su motivo de rechazo. Al recuperar un destino, retíralo también de la lista de pendientes. No se inventan instrucciones para completar una escena.
5. Inspecciona `HistoricalCampaign.Merged`, luego [EventContentCatalog.PrepareScript](../../src/Emerald.World/Campaign/EventContentCatalog.cs) y `GetExecutable`. El primero prepara las instrucciones una vez por catálogo. El segundo comprueba los requisitos de esa partida en cada intento. Para editar texto, `WithDialogueText` conserva la identificación y la procedencia. Los controles `\n`, `\p` y `\l` representan línea, página y desplazamiento.

La huella de un documento histórico se calcula con finales LF. La huella de procedencia dentro del documento sigue identificando el insumo de la importación. Para revisar un cambio deliberado y ejecutar la regresión desde la raíz usa estos comandos.

```powershell
python -c "import hashlib,pathlib,sys; print(hashlib.sha256(pathlib.Path(sys.argv[1]).read_bytes().replace(b'\r\n',b'\n')).hexdigest())" src/Emerald.Godot/Events/source-events.json
dotnet test tests/Emerald.Application.Tests/Emerald.Application.Tests.csproj --filter FullyQualifiedName~HistoricalCampaignTests
```

Para autoría habitual usa [Forge](forge.md) y su proyecto nativo. El manifiesto anterior documenta el tramo importado y su compatibilidad con las partidas.
