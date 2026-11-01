# Movimiento narrativo 057

El host canónico incorpora ejecución temporizada de un evento original por coordenadas: OldaleTown_EventScript_BlockedPath, en Pueblo Escaso(0,10). El jugador y el hombre de las huellas se mueven en paralelo, el diálogo original mantiene sus tres páginas y el NPC regresa antes de devolver el control. Se reutilizan executor, scheduler, importadores y WorldState.

Estado del slice: RUNTIME_VERIFIED en Godot30/60 y portable x64. El NPC conserva un marcador diagnóstico; no se acredita animación gráfica completa ni campaña. Los modos049/052/054 mantienen sus perfiles y fixtures. Ver BUILD-AND-RUN y development/EMERALD-GODOT-COORDINATE-EVENT-MOVEMENT-CONTINUATION-057.

# Interiores y warps054

El proyecto canónico incorpora siete interiores originales: laboratorio, ambas casas y plantas superiores de Villa Raíz, Centro Pokémon1F y tienda de Pueblo Escaso. Se entra caminando por sus puertas; flechas/WASD mueven, Z/Enter/Espacio interactúan. Soltar la dirección después del warp restaura el siguiente comando. El producto usa un perfil diagnóstico de visibilidad fuente (Bruno), sin simular campaña.

Estado del slice: RUNTIME_VERIFIED. Fondos estáticos de los siete interiores verificados por oráculo independiente. NPC sin sprite siguen como marcadores; callbacks narrativos y animación de puertas completa pendientes. Documentación/evidencia en csharp/development y csharp/evidence/EMERALD-HOENN-INTERIORS-WARP-IMPLEMENTATION-054. Ver BUILD-AND-RUN para repetir controles sin sobrescribir outputs.

# Estado vigente — eventos052

El proyecto activo sigue en esta carpeta. Ya ejecuta los diálogos originales del niño de Villa Raíz y carteles mediante el EventScriptExecutor recuperado. Z/Enter/Espacio: interactuar o continuar. X/Escape solicita cancelación, rechazada en estos mensajes. La continuación conserva el control hasta finalizar; las teclas direccionales retenidas requieren neutral antes de volver a caminar.

Ver ../development/EMERALD-GODOT-EVENT-LIFECYCLE-INTEGRATION-052/12_CODEX-HANDOFF.md. El juego completo sigue PARTIAL; los triggers con servicios ausentes se diagnostican sin simular efectos. El replay049/051 se ejecuta en perfil narrativo desactivado y sus fixtures no cambian.

## Documentación previa051 conservada

# Pokémon Esmeralda Edición Definitiva — proyecto principal

Proyecto activo Godot .NET + C#, promovido desde049 y validado por051 el 2026-10-26T16:43:08.269100+00:00. La promoción está completa; el juego global continúa PARTIAL y conserva los límites049.

- Solución principal: [PokemonEmeraldDefinitive.slnx](PokemonEmeraldDefinitive.slnx), diez proyectos existentes, sin assemblies duplicados.
- Godot: [src/Emerald.Godot/project.godot](src/Emerald.Godot/project.godot).
- Solución efectiva del editor: [src/Emerald.Godot/Emerald.Godot.sln](src/Emerald.Godot/Emerald.Godot.sln), cinco proyectos fuente y referencias transitivas explícitas.
- Guía completa: [BUILD-AND-RUN.md](BUILD-AND-RUN.md).
- Ownership: [../README.md](../README.md).
- Resultado051: [../documentation/EMERALD-GODOT-CANONICAL-PROMOTION-051/11_FINAL-REPORT.json](../documentation/EMERALD-GODOT-CANONICAL-PROMOTION-051/11_FINAL-REPORT.json).

Código real en src; tests, datos embebidos Core, fixtures y herramientas residen aquí. No es un índice hacia049. La solución histórica Emerald.Godot.Poc.slnx se conserva como entrada compatible; la principal es PokemonEmeraldDefinitive.slnx. Namespaces y assemblies permanecen intactos. Las etiquetas043/044/049 dentro de la UI indican el origen de funciones conservadas, no dependencias de código externas.

Build habitual: `python tools/project.py build --run-id <id-nuevo>` y `python tools/project.py test --run-id <mismo-id>`. No se regenera el juego para compilar. Se excluyeron bootstrap049/port_world/prepare_traversal: pertenecen a recuperación histórica, no al flujo diario. Consultar BUILD-AND-RUN para export y replays.

El producto conserva tres mapas, avatar y cámara, colisión/elevación y conexiones originales; flechas/WASD, F2 visor y F3 estadísticas. Sin historia/combate/persistencia completa/interiores; ocho SourceGaps de Villa Raíz, animación ambiental estática y NPC diagnósticos. No hay prueba manual física del propietario ni campaña autónoma acreditada.

No escribir en C congelado, C# histórico ni043/044/049. Las nuevas tareas parten de esta carpeta. NEXT_EXACT_TASK: EMERALD-GODOT-EVENT-LIFECYCLE-INTEGRATION-052, sin ejecutarla como parte de051.
