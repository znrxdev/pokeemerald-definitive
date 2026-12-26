# Guía del repositorio

Emerald Engine reúne los servicios de juego en C# y Godot .NET. Pokémon Esmeralda Edición Definitiva es su primera campaña y conserva el tramo jugable de Hoenn y sus extensiones. Emerald Forge Studio y su CLI comparten el modelo de contenido, las operaciones de autoría y la validación.

Parte de la versión jugable existente y verifica los cambios desde la entrada normal, con `src/Emerald.Godot/project.godot` y la escena principal `BootHost.tscn`. Las escenas y mapas de prueba sirven para validar componentes. La base anterior a la reanudación se conserva en el historial. [Commit de referencia](https://github.com/znrxdev/pokeemerald-definitive/commit/4909f2599851fcdfd382c232ae1a6cc70e5e42cf)

[README](README.md) presenta el proyecto. Esta guía fija los requisitos permanentes. La [guía de desarrollo](docs/development/README.md) explica dónde seguir cada sistema y [Compilar y ejecutar](BUILD-AND-RUN.md) recoge los procedimientos vigentes. Consulta la [hoja de ruta](ROADMAP.md) y la [guía de recuperación](docs/development/recovery.md) para ubicar la entrega activa. Los documentos de continuidad describen el alcance y la evidencia de su revisión.

## Development Phase — Save Compatibility and Content Fidelity

Durante el desarrollo activo, las partidas son datos de prueba. La compatibilidad entre incrementos será obligatoria cuando exista una distribución pública estable. Hasta entonces, prioriza la calidad, la fidelidad del contenido y la mantenibilidad. Puedes revisar geometría, coordenadas, identificadores, actores, conexiones, variables y banderas cuando el diseño lo justifique. No mantengas mapas incorrectos, composiciones provisionales ni implementaciones deficientes por partidas antiguas. Evita migraciones destinadas solo a conservar guardados de desarrollo.

GameSave V18 y sus lectores históricos se mantienen mientras sean útiles. En la misma versión comprueba posición válida, equipo, inventario, variables, banderas, recompensas, historia y entrenadores al guardar y recargar. Conserva pruebas históricas útiles y documenta los cambios de expectativas por sustituciones legítimas. Si el contenido invalida un guardado, crea otro temporal. Nunca modifiques ni elimines partidas personales sin autorización explícita.

## Identificadores de contenido

Reserva los identificadores originales para sus mapas y recursos correspondientes. Asigna identificadores semánticos propios a las extensiones personalizadas. Conserva por defecto los IDs de autoría y de progreso al editar o migrar. Cuando el diseño requiera cambiar una identidad, actualiza sus referencias y documenta el efecto sobre el contenido y los guardados de desarrollo. Declara los desvíos de conexiones y puertas en el manifiesto de integración, conserva la procedencia y verifica ambos sentidos sin modificar la identidad de la fuente.

## Original Game as Content Reference

Pokémon Emerald es la referencia principal visual, espacial, narrativa y funcional de la campaña. Usa los materiales originales disponibles y autorizados. Respeta dimensiones, geometría, metatiles, capas, elevaciones, edificios, interiores, conexiones, posiciones de actores y entrenadores, eventos, condiciones, diálogos, recompensas, ambientación y música. No improvises sustitutos de contenido recuperable. Documenta limitaciones técnicas. Las desviaciones deben responder a decisiones de diseño deliberadas. Conserva las extensiones personalizadas aprobadas. En caso de conflicto entre fidelidad y guardados de desarrollo prevalece el diseño.

## Alcance permanente · campaña single-player

- Pokémon Esmeralda Edición Definitiva es una experiencia exclusivamente single-player.
- Cable Club, Sala Unión, Regalo Misterioso mediante conectividad, intercambios entre jugadores y combates entre jugadores quedan fuera del alcance del proyecto.
- Todos los Centros Pokémon de campaña deben conservar el científico de mantenimiento bloqueando físicamente la escalera de acceso a la segunda planta. Reutiliza `PokemonCenterMaintenance`, su actor y su diálogo. Comprueba el bloqueo desde las casillas accesibles, la curación y el regreso al campo.
- Estas exclusiones son decisiones deliberadas de diseño y no constituyen deuda técnica ni pendientes de fidelidad. Los intercambios con NPC en la campaña single-player siguen dentro del alcance.

## Motor, Forge y campaña

- DDG es el principio central. El motor implementa capacidades reutilizables y Forge las compone mediante datos. Comprueba primero si el contenido se puede expresar con los contratos existentes. Si falta una capacidad, amplía el módulo que posee la regla y expón su configuración en Forge cuando corresponda. Conserva la dirección de dependencias y la propiedad del estado. Introduce capas, abstracciones o patrones solo cuando resuelvan una necesidad concreta. [Arquitectura DDG](docs/development/data-driven.md)
- Los hitos delimitan la progresión narrativa. Desarrolla las capacidades compartidas cuando las necesite el trabajo de campaña. Usa Developer Mode o partidas temporales para comprobarlas y conserva las condiciones legítimas de obtención y uso. Sustituye las reglas provisionales cuando la capacidad definitiva esté disponible.
- La congelación de `Emerald.Battle` sigue vigente mientras la mantenga el propietario. Core, Application, World, Content y Forge pueden avanzar de forma independiente. Aplica el límite al efecto jugable del cambio, incluidos los perfiles, catálogos y adaptadores que consume Battle. Conserva sus reglas y las validaciones que detectan contenido incompatible. Registra la causa, el impacto, la adaptación activa y la prueba de cierre en [Dependencias de combate de la campaña](docs/development/campaign-battle-backlog.md).
- Prioriza la producción de campaña y sus sistemas de exploración. Los experimentos artísticos, rediseños visuales generales, prototipos independientes y proyectos secundarios requieren autorización expresa del propietario. Conserva la rama `experiment/visual-lab` como referencia histórica y la dirección gráfica vigente de campaña.
- Distingue las pruebas de capacidad con estados preparados de las pruebas narrativas mediante progresión legítima. Un escenario puede adelantar la disponibilidad de un servicio para comprobarlo. La partida ordinaria conserva sus condiciones de historia.

- Para escenas DDG usa el reloj de campo y conserva la separación entre colocación, navegación y ocupación. Verifica las transiciones y la devolución del control según el recorrido afectado. Las comprobaciones por tipo de escena están en las guías de [control del mundo](docs/development/world-control.md) y [escenas interactivas](docs/development/interactive.md) y en la [skill de playtesting](.agents/skills/emerald-playtesting/SKILL.md).
- Al ampliar un contrato DDG, comprueba su edición en Studio, su inspección y escritura desde CLI y su ejecución en el juego. Mantén la matriz de [autoría compartida](docs/development/cli-conditions.md) y distingue qué identificadores históricos siguen siendo necesarios.
- Aplica la divulgación progresiva en Studio. Mantén visibles las acciones de proyecto y muestra herramientas según la tarea, el mapa y la selección. Conserva el documento, el historial y la posición del lienzo al cambiar de espacio. Comprueba la edición hasta el juego.
- Distingue las acciones nativas de las escenas que aún enlazan programas históricos. Al sustituir un programa, prueba el arranque sin cargar el respaldo y comprueba el guardado y la recarga. Conserva el recurso histórico cuando existan consumidores activos.

- `main` es la rama de integración. Mantén cada entrega validada al día en esa rama. Usa ramas de alcance corto cuando faciliten el trabajo independiente. Conserva el historial y los checkouts del propietario.
- Mantén responsabilidades separadas para motor, Forge, contenido y verificación. Cuando haya autoría o implementación independiente, coordina por archivos y contratos y conserva las ramas de trabajo existentes.
- Usa un handoff cuando el trabajo pase a otro responsable, dependa de una entrega independiente o deba retomarse desde una revisión y unos insumos concretos. Si ya existe un espacio de handoff acordado, registra allí estado, dependencias y entregas en `status/`, `requests/` y `results/`. Identifica el commit y los insumos o contratos necesarios. Para un encargo individual que se completa en la misma rama bastan los commits y el resultado de la validación. Continúa el trabajo independiente mientras una dependencia esté abierta.
- Integra por entregas comprobables desde el juego. Acuerda con el propietario cualquier cambio de las conexiones de campaña ya aceptadas y conserva las extensiones aprobadas como contenido intencional.

## Trabajo y validación

- Tras el [cierre de las seis auditorías](docs/development/godot-audit.md), aplica la Boy Scout Rule en el código que toques durante la producción de campaña. Reserva las auditorías independientes para problemas concretos. Content y Forge quedan fuera del programa de consolidación.

- Comprueba el estado de Git antes de editar y conserva los cambios del propietario. Usa commits descriptivos por cambio coherente. Revisa el diff y ejecuta las comprobaciones pertinentes antes de publicar. Mantén las partidas, las credenciales, las rutas privadas y los artefactos regenerables fuera de Git.
- Conserva la procedencia de los recursos existentes. Para la ejecución local usa los archivos del proyecto y las copias de desarrollo disponibles, según las condiciones de uso aplicables. Reserva los mecanismos de importación local para las dependencias que deban permanecer en el equipo. Antes de publicar, comprueba por separado qué recursos están autorizados para redistribución.
- Usa los importadores históricos como adaptadores cuando aporten contenido útil. Comprueba la fidelidad del comportamiento jugable con el motor vigente y conserva las rutas de campaña aceptadas. Aplica la [política de identidades y guardados](#identificadores-de-contenido) al integrar cambios de contenido.
- Completa incrementos que se puedan probar por su entrada habitual. Reutiliza servicios y contratos existentes. Registra dependencias si afectan al orden de trabajo y delega cuando dos tareas puedan progresar de forma independiente. Mantén el backlog al día y usa Git para recuperar trabajo previo.
- Completa los pasos autorizados e integra en `main` el incremento tras validar el comportamiento afectado. Haz push cuando el encargo incluya publicación remota. Actualiza `build/windows-x64` o `build/forge-studio/windows-x64` cuando cambie el producto distribuido y la candidata esté validada. Comunica qué se puede probar, cómo acceder y qué impedimentos siguen abiertos. [Cierre de entregas](BUILD-AND-RUN.md#cierre-de-entregas)
- Empieza por la comprobación más directa que cubra el cambio. Amplía cuando afecte a contratos, guardado o sistemas compartidos y reutiliza resultados mientras sus entradas relevantes sigan iguales. Para cambios de interacción o presentación, verifica el comportamiento en Godot con datos de prueba. Una edición documental se valida con su diff, referencias y ejemplos afectados. [Alcance de la validación](BUILD-AND-RUN.md#alcance-de-la-validación)
- Añade escenarios reproducibles para probar nuevas mecánicas desde Developer Mode. Genera los estados con el motor vigente y utiliza sus guardados propios. Mantén separadas la campaña personal, las partidas manuales de desarrollo y las pruebas automatizadas.
- Developer Mode concede acceso durante el proceso de juego. Abre **DEV OPTIONS** sobre la sesión activa y conserva su estado, guardado y preferencias. El selector de escenarios requiere una acción deliberada y conserva en memoria la campaña personal que deja en pausa. El código y **Disable Developer Mode** cambian únicamente el acceso.
- Verifica los recorridos afectados de principio a fin con entradas normales. Comprueba el resultado, la devolución del control y la siguiente acción del jugador. Usa las comprobaciones específicas de la [skill de playtesting](.agents/skills/emerald-playtesting/SKILL.md) cuando afectes sus recorridos.
- Para una edición de contenido, valida el paquete y el recorrido afectado con guardados propios. Para un contrato u operación compartida, prueba también una edición representativa entre CLI, Studio y juego. Reutiliza recursos de juego integrados para las demostraciones y usa fixtures sintéticos para pruebas acotadas.
- Ejecuta toda prueba gráfica automatizada en un escritorio Win32 privado e inactivo o en un entorno gráfico aislado equivalente. Usa audio Dummy, entradas dentro del motor, capturas del viewport y guardado y preferencias de prueba. Mantén el foco, el cursor, el teclado, el escritorio activo, el audio y las aplicaciones del propietario fuera de la automatización. La prueba headless cubre lógica y arranque. Si el entorno aislado no renderiza, registra qué aspecto visual queda pendiente.

## Retención de artefactos

- Limita los temporales a la tarea que los genera. Al validar, elimina exportaciones intermedias, compilaciones privadas y partidas de prueba tras su última recarga. Conserva las evidencias gráficas que documenten un resultado relevante o difícil de reproducir.
- Mantén las distribuciones actuales y como máximo un respaldo anterior por producto si hace falta. Studio incluye la CLI. Usa una sola zona de despliegue pendiente y rota el respaldo al validar. Evita crear directorios sucesivos `previous-distributions-*`.
- Protege las partidas personales, los proyectos de autoría, los recursos fuente no regenerables y las dependencias de trabajo abiertas. Comprueba procesos, rutas reales y enlaces antes de limpiar. Si un proceso usa los artefactos, aplaza su eliminación hasta que termine.
- El objetivo en reposo para `.artifacts` es **2 GiB**. Si se supera, documenta el motivo, tamaño y condición para retirarlo. El presupuesto nunca justifica borrar contenido de procedencia incierta. Sigue el [cierre de entregas](BUILD-AND-RUN.md#cierre-de-entregas).

## Auditorías de arquitectura

- En cada proyecto revisa juntos archivos C#, tipos, métodos, JSON, recursos embebidos, catálogos, perfiles, configuraciones y contratos serializados. Rastrea generadores, importadores, consumidores y dependencias. Comprueba la compatibilidad histórica antes de retirar datos o código.
- Nombra implementaciones y recursos operativos por responsabilidad. Justifica las excepciones para identificadores persistentes, versiones de esquema, procedencia o compatibilidad. Evita los sufijos de antiguos incrementos.
- En el Explorador de soluciones agrupa los JSON embebidos en `Data`. Para archivos externos usa `Link="Data\nombre.json"` en `EmbeddedResource`, conserva una sola copia física y verifica el `LogicalName` en el ensamblado y en los lectores. Añade subcarpetas solo si ayudan a navegar por el volumen de datos.

## Código y documentación

- En cada funcionalidad o corrección, revisa la legibilidad del código afectado y déjalo más fácil de entender. Limita la limpieza al trabajo en curso para mantener el ritmo de desarrollo. Dedica commits independientes al formato y, cuando sea práctico, a los cambios mecánicos de mayor alcance.
- Aplica [.editorconfig](.editorconfig) al C# que edites. Escribe una instrucción por línea, simplifica expresiones difíciles y usa nombres descriptivos. Retira los sufijos numéricos históricos prescindibles y conserva las versiones, los ID y otros valores con significado propio. Comenta en español el motivo de las decisiones difíciles de deducir.
- Organiza archivos por responsabilidad y conserva el dueño de cada estado. Prefiere métodos claros y tipos explícitos para estados y contratos. Extrae componentes cuando posean una responsabilidad propia.
- Verifica los consumidores directos e indirectos antes de retirar código. Conserva las pruebas útiles y los UID de Godot registrados al mover scripts. Mantén los [recorridos de desarrollo](docs/development/README.md) al día con los cambios de arquitectura y depuración.

Usa el SDK .NET 10 estable y el runtime .NET 8 para el destino `net8.0`. El host usa Godot .NET 4.7.2. Desde la raíz puedes compilar el host y ejecutar las comprobaciones enfocadas en código.

```powershell
dotnet build src/Emerald.Godot/Emerald.Godot.csproj
dotnet test tests/Emerald.Core.Tests/Emerald.Core.Tests.csproj
```

La solución de referencia es `PokemonEmeraldDefinitive.slnx`. Consulta [Compilar y validar en Windows](BUILD-AND-RUN.md#alcance-de-la-validación) para elegir el proyecto, verificar los corpus y ejecutar xUnit o los arneses de consola.

## Skills del proyecto

- [Arquitectura y persistencia](.agents/skills/emerald-architecture/SKILL.md) para contratos, sesiones, refactorizaciones y partidas.
- [Combate](.agents/skills/emerald-battle/SKILL.md) para resolución de turnos, RNG, efectos e IA.
- [Contenido](.agents/skills/emerald-content/SKILL.md) para importación, catálogos, mapas y eventos.
- [Forge](.agents/skills/emerald-forge/SKILL.md) para edición compartida, paquetes y recorridos de autoría a juego.
- [Depuración y prueba en Godot](.agents/skills/emerald-playtesting/SKILL.md) para reproducciones, ejecución visual y verificación de la build.

## Referencias de trabajo

- Validación proporcional de VS Code, guía breve de Ollama y trabajo incremental de Addy Osmani y Karpathy Guidelines. [VS Code AGENTS.md](https://github.com/microsoft/vscode/blob/main/AGENTS.md) · [Instrucciones de VS Code](https://github.com/microsoft/vscode/blob/main/.github/copilot-instructions.md) · [Ollama](https://github.com/ollama/ollama/blob/main/AGENTS.md) · [Addy Osmani](https://github.com/addyosmani/agent-skills) · [Karpathy Guidelines](https://github.com/multica-ai/andrej-karpathy-skills/blob/main/skills/karpathy-guidelines/SKILL.md)
- Contratos y pruebas de comportamiento de Matt Pocock, diagnóstico y verificación de Superpowers. [Matt Pocock](https://github.com/mattpocock/skills) · [Superpowers](https://github.com/obra/superpowers)
- Formato y carga progresiva de las instrucciones. [AGENTS.md en Codex](https://learn.chatgpt.com/docs/agent-configuration/agents-md) · [Skills en Codex](https://learn.chatgpt.com/docs/build-skills) · [Skill Creator](https://github.com/openai/skills/blob/main/skills/.system/skill-creator/SKILL.md)
