# Guía del repositorio

Emerald Engine reúne los servicios de juego en C# y Godot .NET. Pokémon Esmeralda Edición Definitiva es su primera campaña y conserva el tramo jugable de Hoenn y sus extensiones. Emerald Forge Studio y su CLI comparten el modelo de contenido, las operaciones de autoría y la validación.

Parte de la versión jugable existente y verifica los cambios desde la entrada normal, con `src/Emerald.Godot/project.godot` y la escena principal `BootHost.tscn`. Las escenas y mapas de prueba sirven para validar componentes. La base anterior a la reanudación se conserva en el historial. [Commit de referencia](https://github.com/znrxdev/pokeemerald-definitive/commit/4909f2599851fcdfd382c232ae1a6cc70e5e42cf)

[README](README.md) presenta el código y su estado. La [guía de desarrollo](docs/development/README.md) explica cómo depurar y dónde seguir cada sistema. [Compilar y ejecutar](BUILD-AND-RUN.md) y la [hoja de ruta](ROADMAP.md) recogen el entorno y los pendientes. Usa los documentos de continuidad como referencia histórica.

## Development Phase — Save Compatibility and Content Fidelity

Durante el desarrollo activo, las partidas son datos de prueba. La compatibilidad entre incrementos será obligatoria cuando exista una distribución pública estable. Hasta entonces, prioriza la calidad, la fidelidad del contenido y la mantenibilidad. Puedes revisar geometría, coordenadas, identificadores, actores, conexiones, variables y banderas cuando el diseño lo justifique. No mantengas mapas incorrectos, composiciones provisionales ni implementaciones deficientes por partidas antiguas. Evita migraciones destinadas solo a conservar guardados de desarrollo.

GameSave V18 y sus lectores históricos se mantienen mientras sean útiles. En la misma versión comprueba posición válida, equipo, inventario, variables, banderas, recompensas, historia y entrenadores al guardar y recargar. Conserva pruebas históricas útiles y documenta los cambios de expectativas por sustituciones legítimas. Si el contenido invalida un guardado, crea otro temporal. Nunca modifiques ni elimines partidas personales sin autorización explícita.

## Identificadores de contenido

Reserva los identificadores originales para sus mapas y recursos correspondientes. Asigna identificadores semánticos propios a las extensiones personalizadas. Declara los desvíos de conexiones y puertas en el manifiesto de integración, conserva la procedencia y verifica ambos sentidos sin modificar la identidad de la fuente.

## Original Game as Content Reference

Pokémon Emerald es la referencia principal visual, espacial, narrativa y funcional de la campaña. Usa los materiales originales disponibles y autorizados. Respeta dimensiones, geometría, metatiles, capas, elevaciones, edificios, interiores, conexiones, posiciones de actores y entrenadores, eventos, condiciones, diálogos, recompensas, ambientación y música. No improvises sustitutos de contenido recuperable. Documenta limitaciones técnicas. Las desviaciones deben responder a decisiones de diseño deliberadas. Conserva las extensiones personalizadas aprobadas. En caso de conflicto entre fidelidad y guardados de desarrollo prevalece el diseño.

## Alcance permanente · campaña single-player

- Pokémon Esmeralda Edición Definitiva es una experiencia exclusivamente single-player.
- Cable Club, Sala Unión, Regalo Misterioso mediante conectividad, intercambios entre jugadores y combates entre jugadores quedan fuera del alcance del proyecto.
- Todos los Centros Pokémon de campaña deben conservar el científico de mantenimiento bloqueando físicamente la escalera de acceso a la segunda planta. Reutiliza `PokemonCenterMaintenance`, su actor y su diálogo. Comprueba el bloqueo desde las casillas accesibles, la curación y el regreso al campo.
- Estas exclusiones son decisiones deliberadas de diseño y no constituyen deuda técnica ni pendientes de fidelidad. Los intercambios con NPC en la campaña single-player siguen dentro del alcance.

## Motor, Forge y campaña

- Los hitos delimitan la progresión narrativa, mientras que las capacidades reutilizables del motor pueden desarrollarse antes de que la historia permita obtenerlas. Si una ubicación integrada necesita una mecánica, implementa el subsistema compartido y expón su configuración en Forge cuando corresponda. Usa Developer Mode, escenarios independientes o partidas temporales para comprobarlo y conserva las condiciones legítimas de obtención y utilización durante la campaña. Sustituye las reglas provisionales cuando la capacidad definitiva esté disponible. La congelación de Emerald.Battle sigue vigente mientras el propietario la mantenga.
- Registra cada dependencia de combate que bloquee o altere contenido de campaña en [Dependencias de combate de la campaña](docs/development/campaign-battle-backlog.md). Anota el caso afectado, la causa comprobada, la adaptación activa y la prueba que permitirá cerrar la entrada cuando el propietario autorice retomar Battle.
- Prioriza la producción de campaña y sus sistemas de exploración. Los experimentos artísticos, rediseños visuales generales, prototipos independientes y proyectos secundarios requieren autorización expresa del propietario. Conserva la rama `experiment/visual-lab` como referencia histórica y la dirección gráfica vigente de campaña.
- Distingue las pruebas de capacidad con estados preparados de las pruebas narrativas mediante progresión legítima. Un escenario puede adelantar la disponibilidad de un servicio para comprobarlo. La partida ordinaria conserva sus condiciones de historia.

- Para escenas DDG usa el reloj de campo, también para expresiones y grupos. Comprueba los accesos, un bloqueo a mitad de camino, el cruce de borde, la devolución del control y la recarga con el premio recibido sin forzar la posición inicial. Mantén visibles en Forge solo los controles de la acción elegida. Al sustituir un programa, prueba el arranque sin abrir su recurso histórico y conserva el respaldo si lo necesitan proyectos anteriores.

- La colocación de actores, la navegación y la ocupación física tienen responsabilidades distintas. Un NPC de un evento puede aparecer en terreno local no transitable si la casilla está representada. La salida de esa posición valida el destino, la altura y la dirección. Conserva la navegación ordinaria y usa la colocación existente al componer escenas.
- Las escenas pueden separar la entrada visual y el traslado. Verifica puerta, ocupación, oscuridad, devolución de control y regreso por el portal ordinario. [Puertas y transferencias](docs/development/world-control.md)
- Para decisiones interactivas, verifica confirmación, rechazo, cancelación, devolución de entrada y guardado. Mantén los identificadores de las opciones al reordenarlas. [Escenas interactivas](docs/development/interactive.md)
- Al ampliar un contrato DDG, comprueba su edición en Studio, su inspección y escritura desde CLI y su ejecución en el juego. Mantén la matriz de [autoría compartida](docs/development/cli-conditions.md) y distingue qué identificadores históricos siguen siendo necesarios.
- Aplica la divulgación progresiva en Studio. Mantén visibles las acciones de proyecto y muestra herramientas según la tarea, el mapa y la selección. Conserva el documento, el historial y la posición del lienzo al cambiar de espacio. Comprueba la edición hasta el juego.
- En DDG, expresa el contenido ordinario con los contratos disponibles. Distingue las acciones nativas de las escenas que aún enlazan programas históricos. Retira un programa solo tras comprobar sus consumidores y el guardado y la recarga en la versión vigente.

- Sigue la [arquitectura DDG](docs/development/data-driven.md). El motor implementa capacidades reutilizables y Forge convierte, edita, valida y compila las definiciones de campaña. Antes de añadir C# específico de una escena, comprueba si puede componerse con los servicios existentes. Conserva el ID de progreso de cada interacción migrada y documenta las dependencias históricas activas.

- `main` es la rama de integración. Mantén cada entrega validada al día en esa rama. Usa ramas de alcance corto cuando faciliten el trabajo independiente. Conserva el historial y los checkouts del propietario.
- Mientras Copilot esté fuera de servicio, Codex también integra el contenido y la autoría desde las entregas publicadas. Conserva sus ramas y su investigación para retomar el trabajo independiente cuando vuelva.
- Mantén responsabilidades separadas para motor, Forge, contenido y verificación aun cuando trabajen en la misma rama. Cuando delegues, asigna archivos y contratos distintos y reúne las entregas en el checkout canónico.
- Trabaja con los commits publicados que identifique el handoff. Registra el estado por responsable en `status/`, las dependencias concretas en `requests/` y los contratos o entregas listos con su revisión en `results/`. Continúa el trabajo independiente mientras una dependencia esté abierta.
- Integra por entregas comprobables desde el juego. Acuerda con el propietario cualquier cambio de las conexiones de campaña ya aceptadas y conserva las extensiones aprobadas como contenido intencional.

## Trabajo y validación

- Tras el [cierre de las seis auditorías](docs/development/godot-audit.md), aplica la Boy Scout Rule en el código que toques durante la producción de campaña. Reserva las auditorías independientes para problemas concretos. Content y Forge quedan fuera del programa de consolidación.

- Comprueba el estado de Git antes de editar y conserva los cambios del propietario. Usa commits descriptivos por cambio coherente. Revisa el diff y ejecuta las comprobaciones pertinentes antes de publicar. Mantén las partidas, las credenciales, las rutas privadas y los artefactos regenerables fuera de Git.
- Conserva la procedencia de los recursos existentes. Para la ejecución local usa los archivos del proyecto y las copias de desarrollo disponibles, según las condiciones de uso aplicables. Reserva los mecanismos de importación local para las dependencias que deban permanecer en el equipo. Antes de publicar, comprueba por separado qué recursos están autorizados para redistribución.
- Prefiere datos nativos y servicios reutilizables para mapas y eventos nuevos. Usa los importadores históricos como adaptadores cuando aporten contenido útil. Comprueba la fidelidad del comportamiento jugable con el motor vigente. Conserva IDs, partidas y rutas de campaña al integrar contenido.
- Completa incrementos que se puedan probar por su entrada habitual. Reutiliza servicios y contratos existentes. Registra dependencias si afectan al orden de trabajo y delega cuando dos tareas puedan progresar de forma independiente. Mantén el backlog al día y usa Git para recuperar trabajo previo.
- Gestiona los encargos del incremento sin pedir confirmación entre pasos autorizados. Publica commits coherentes e integra en `main` al validar el incremento. Mantén una distribución del juego en `build/windows-x64` y otra de Studio en `build/forge-studio/windows-x64`. Al comunicar la entrega, prioriza lo que el jugador puede probar, cómo acceder y los impedimentos que afectan al juego.
- Empieza por la comprobación más directa que cubra el cambio. Amplía cuando afecte a contratos, guardado o sistemas compartidos. Reutiliza resultados satisfactorios mientras sus entradas relevantes sigan iguales. Para cambios de interacción o presentación, verifica el comportamiento en Godot con datos de prueba.
- Añade escenarios reproducibles para probar nuevas mecánicas desde Developer Mode. Genera los estados con el motor vigente y utiliza sus guardados propios. Mantén separadas la campaña personal, las partidas manuales de desarrollo y las pruebas automatizadas.
- Developer Mode concede acceso durante el proceso de juego. Abre **DEV OPTIONS** sobre la sesión activa y conserva su estado, guardado y preferencias. El selector de escenarios requiere una acción deliberada y conserva en memoria la campaña personal que deja en pausa. El código y **Disable Developer Mode** cambian únicamente el acceso.
- Verifica los recorridos de principio a fin. En un combate, confirma la victoria, EXP, aprendizaje y evolución cuando correspondan. Comprueba la devolución del control al mundo, un desplazamiento, una interacción y el comienzo del siguiente combate. Usa entradas normales y comprueba el propietario de entrada si una transición queda pendiente.
- Para cámara y actores de evento, comprueba la posición del jugador durante el encuadre y el regreso de la entrada al campo. Para regalos Pokémon, prueba la rama de equipo lleno y la recarga del recibo con el apodo.
- Prueba cada edición representativa de Forge entre CLI, Studio y juego. Carga los paquetes en la presentación habitual, con guardados propios. Reutiliza recursos de juego integrados para las demostraciones y usa fixtures sintéticos para pruebas acotadas.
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

La solución de referencia es `PokemonEmeraldDefinitive.slnx`. Antes de compilarla completa o probar `Emerald.Battle.Tests` y `Emerald.Application.Tests`, comprueba los prerrequisitos de sus corpus en la guía de compilación. Usa `dotnet test` con el proyecto y `--filter` para acotar xUnit a un caso o una familia. `tests/Emerald.MapImport.Tests` es un arnés histórico ejecutado con `dotnet run` que recibe un paquete local y una ruta de salida. Usa entradas sintéticas para aislar el comportamiento del importador y prueba el contenido integrado cuando cambie la navegación o la progresión.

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
