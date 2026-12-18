# GuÃ­a del repositorio

Emerald Engine reÃºne los servicios de juego en C# y Godot .NET. PokÃ©mon Esmeralda EdiciÃ³n Definitiva es su primera campaÃ±a y conserva el tramo jugable de Hoenn y sus extensiones. Emerald Forge Studio y su CLI comparten el modelo de contenido, las operaciones de autorÃ­a y la validaciÃ³n.

Parte de la versiÃ³n jugable existente y verifica los cambios desde la entrada normal, con `src/Emerald.Godot/project.godot` y la escena principal `BootHost.tscn`. Las escenas y mapas de prueba sirven para validar componentes. La base anterior a la reanudaciÃ³n se conserva en el historial. [Commit de referencia](https://github.com/znrxdev/pokeemerald-definitive/commit/4909f2599851fcdfd382c232ae1a6cc70e5e42cf)

[README](README.md) presenta el cÃ³digo y su estado. La [guÃ­a de desarrollo](docs/development/README.md) explica cÃ³mo depurar y dÃ³nde seguir cada sistema. [Compilar y ejecutar](BUILD-AND-RUN.md) y la [hoja de ruta](ROADMAP.md) recogen el entorno y los pendientes. Usa los documentos de continuidad como referencia histÃ³rica.

## Development Phase — Save Compatibility and Content Fidelity

Durante el desarrollo activo, las partidas son datos de prueba. La compatibilidad entre incrementos será obligatoria cuando exista una distribución pública estable. Hasta entonces, prioriza la calidad, la fidelidad del contenido y la mantenibilidad. Puedes revisar geometría, coordenadas, identificadores, actores, conexiones, variables y banderas cuando el diseño lo justifique. No mantengas mapas incorrectos, composiciones provisionales ni implementaciones deficientes por partidas antiguas. Evita migraciones destinadas solo a conservar guardados de desarrollo.

GameSave V18 y sus lectores históricos se mantienen mientras sean útiles. En la misma versión comprueba posición válida, equipo, inventario, variables, banderas, recompensas, historia y entrenadores al guardar y recargar. Conserva pruebas históricas útiles y documenta los cambios de expectativas por sustituciones legítimas. Si el contenido invalida un guardado, crea otro temporal. Nunca modifiques ni elimines partidas personales sin autorización explícita.

## Identificadores de contenido

Reserva los identificadores originales para sus mapas y recursos correspondientes. Asigna identificadores semánticos propios a las extensiones personalizadas. Declara los desvíos de conexiones y puertas en el manifiesto de integración, conserva la procedencia y verifica ambos sentidos sin modificar la identidad de la fuente.

## Original Game as Content Reference

Pokémon Emerald es la referencia principal visual, espacial, narrativa y funcional de la campaña. Usa los materiales originales disponibles y autorizados. Respeta dimensiones, geometría, metatiles, capas, elevaciones, edificios, interiores, conexiones, posiciones de actores y entrenadores, eventos, condiciones, diálogos, recompensas, ambientación y música. No improvises sustitutos de contenido recuperable. Documenta limitaciones técnicas. Las desviaciones deben responder a decisiones de diseño deliberadas. Conserva las extensiones personalizadas aprobadas. En caso de conflicto entre fidelidad y guardados de desarrollo prevalece el diseño.

## Motor, Forge y campaÃ±a

- Para escenas DDG usa el reloj de campo, tambiÃ©n para expresiones y grupos. Comprueba los accesos, un bloqueo a mitad de camino, el cruce de borde, la devoluciÃ³n del control y la recarga con el premio recibido sin forzar la posiciÃ³n inicial. MantÃ©n visibles en Forge solo los controles de la acciÃ³n elegida. Al sustituir un programa, prueba el arranque sin abrir su recurso histÃ³rico y conserva el respaldo si lo necesitan proyectos anteriores.

- La colocaciÃ³n de actores, la navegaciÃ³n y la ocupaciÃ³n fÃ­sica tienen responsabilidades distintas. Un NPC de un evento puede aparecer en terreno local no transitable si la casilla estÃ¡ representada. La salida de esa posiciÃ³n valida el destino, la altura y la direcciÃ³n. Conserva la navegaciÃ³n ordinaria y usa la colocaciÃ³n existente al componer escenas.
- Las escenas pueden separar la entrada visual y el traslado. Verifica puerta, ocupaciÃ³n, oscuridad, devoluciÃ³n de control y regreso por el portal ordinario. [Puertas y transferencias](docs/development/world-control.md)
- Para decisiones interactivas, verifica confirmaciÃ³n, rechazo, cancelaciÃ³n, devoluciÃ³n de entrada y guardado. MantÃ©n los identificadores de las opciones al reordenarlas. [Escenas interactivas](docs/development/interactive.md)
- Al ampliar un contrato DDG, comprueba su ediciÃ³n en Studio, su inspecciÃ³n y escritura desde CLI y su ejecuciÃ³n en el juego. MantÃ©n la matriz de [autorÃ­a compartida](docs/development/cli-conditions.md) y distingue quÃ© identificadores histÃ³ricos siguen siendo necesarios.
- Aplica la divulgaciÃ³n progresiva en Studio. MantÃ©n visibles las acciones de proyecto y muestra herramientas segÃºn la tarea, el mapa y la selecciÃ³n. Conserva el documento, el historial y la posiciÃ³n del lienzo al cambiar de espacio. Comprueba la ediciÃ³n hasta el juego.
- En DDG, expresa el contenido ordinario con los contratos disponibles. Distingue las acciones nativas de las escenas que aÃºn enlazan programas histÃ³ricos. Retira un programa solo tras comprobar sus consumidores y el guardado y la recarga en la versión vigente.

- Sigue la [arquitectura DDG](docs/development/data-driven.md). El motor implementa capacidades reutilizables y Forge convierte, edita, valida y compila las definiciones de campaÃ±a. Antes de aÃ±adir C# especÃ­fico de una escena, comprueba si puede componerse con los servicios existentes. Conserva el ID de progreso de cada interacciÃ³n migrada y documenta las dependencias histÃ³ricas activas.

- `main` es la rama de integraciÃ³n. MantÃ©n cada entrega validada al dÃ­a en esa rama. Usa ramas de alcance corto cuando faciliten el trabajo independiente. Conserva el historial y los checkouts del propietario.
- Mientras Copilot estÃ© fuera de servicio, Codex tambiÃ©n integra el contenido y la autorÃ­a desde las entregas publicadas. Conserva sus ramas y su investigaciÃ³n para retomar el trabajo independiente cuando vuelva.
- MantÃ©n responsabilidades separadas para motor, Forge, contenido y verificaciÃ³n aun cuando trabajen en la misma rama. Cuando delegues, asigna archivos y contratos distintos y reÃºne las entregas en el checkout canÃ³nico.
- Trabaja con los commits publicados que identifique el handoff. Registra el estado por responsable en `status/`, las dependencias concretas en `requests/` y los contratos o entregas listos con su revisiÃ³n en `results/`. ContinÃºa el trabajo independiente mientras una dependencia estÃ© abierta.
- Integra por entregas comprobables desde el juego. Acuerda con el propietario cualquier cambio de las conexiones de campaÃ±a ya aceptadas y conserva las extensiones aprobadas como contenido intencional.

## Trabajo y validaciÃ³n

- Tras el [cierre de las seis auditorÃ­as](docs/development/godot-audit.md), aplica la Boy Scout Rule en el cÃ³digo que toques durante la producciÃ³n de campaÃ±a. Reserva las auditorÃ­as independientes para problemas concretos. Content y Forge quedan fuera del programa de consolidaciÃ³n.

- Comprueba el estado de Git antes de editar y conserva los cambios del propietario. Usa commits descriptivos por cambio coherente. Revisa el diff y ejecuta las comprobaciones pertinentes antes de publicar. MantÃ©n las partidas, las credenciales, las rutas privadas y los artefactos regenerables fuera de Git.
- Conserva la procedencia de los recursos existentes. Para la ejecuciÃ³n local usa los archivos del proyecto y las copias de desarrollo disponibles, segÃºn las condiciones de uso aplicables. Reserva los mecanismos de importaciÃ³n local para las dependencias que deban permanecer en el equipo. Antes de publicar, comprueba por separado quÃ© recursos estÃ¡n autorizados para redistribuciÃ³n.
- Prefiere datos nativos y servicios reutilizables para mapas y eventos nuevos. Usa los importadores histÃ³ricos como adaptadores cuando aporten contenido Ãºtil. Comprueba la fidelidad del comportamiento jugable con el motor vigente. Conserva IDs, partidas y rutas de campaÃ±a al integrar contenido.
- Completa incrementos que se puedan probar por su entrada habitual. Reutiliza servicios y contratos existentes. Registra dependencias si afectan al orden de trabajo y delega cuando dos tareas puedan progresar de forma independiente. MantÃ©n el backlog al dÃ­a y usa Git para recuperar trabajo previo.
- Gestiona los encargos del incremento sin pedir confirmaciÃ³n entre pasos autorizados. Publica commits coherentes e integra en `main` al validar el incremento. MantÃ©n una distribuciÃ³n del juego en `build/windows-x64` y otra de Studio en `build/forge-studio/windows-x64`. Al comunicar la entrega, prioriza lo que el jugador puede probar, cÃ³mo acceder y los impedimentos que afectan al juego.
- Empieza por la comprobaciÃ³n mÃ¡s directa que cubra el cambio. AmplÃ­a cuando afecte a contratos, guardado o sistemas compartidos. Reutiliza resultados satisfactorios mientras sus entradas relevantes sigan iguales. Para cambios de interacciÃ³n o presentaciÃ³n, verifica el comportamiento en Godot con datos de prueba.
- AÃ±ade escenarios reproducibles para probar nuevas mecÃ¡nicas desde Developer Mode. Genera los estados con el motor vigente y utiliza sus guardados propios. MantÃ©n separadas la campaÃ±a personal, las partidas manuales de desarrollo y las pruebas automatizadas.
- Developer Mode concede acceso durante el proceso de juego. Abre **DEV OPTIONS** sobre la sesiÃ³n activa y conserva su estado, guardado y preferencias. El selector de escenarios requiere una acciÃ³n deliberada y conserva en memoria la campaÃ±a personal que deja en pausa. El cÃ³digo y **Disable Developer Mode** cambian Ãºnicamente el acceso.
- Verifica los recorridos de principio a fin. En un combate, confirma la victoria, EXP, aprendizaje y evoluciÃ³n cuando correspondan. Comprueba la devoluciÃ³n del control al mundo, un desplazamiento, una interacciÃ³n y el comienzo del siguiente combate. Usa entradas normales y comprueba el propietario de entrada si una transiciÃ³n queda pendiente.
- Para cÃ¡mara y actores de evento, comprueba la posiciÃ³n del jugador durante el encuadre y el regreso de la entrada al campo. Para regalos PokÃ©mon, prueba la rama de equipo lleno y la recarga del recibo con el apodo.
- Prueba cada ediciÃ³n representativa de Forge entre CLI, Studio y juego. Carga los paquetes en la presentaciÃ³n habitual, con guardados propios. Reutiliza recursos de juego integrados para las demostraciones y usa fixtures sintÃ©ticos para pruebas acotadas.
- Ejecuta toda prueba grÃ¡fica automatizada en un escritorio Win32 privado e inactivo o en un entorno grÃ¡fico aislado equivalente. Usa audio Dummy, entradas dentro del motor, capturas del viewport y guardado y preferencias de prueba. MantÃ©n el foco, el cursor, el teclado, el escritorio activo, el audio y las aplicaciones del propietario fuera de la automatizaciÃ³n. La prueba headless cubre lÃ³gica y arranque. Si el entorno aislado no renderiza, registra quÃ© aspecto visual queda pendiente.

## AuditorÃ­as de arquitectura

- En cada proyecto revisa juntos archivos C#, tipos, mÃ©todos, JSON, recursos embebidos, catÃ¡logos, perfiles, configuraciones y contratos serializados. Rastrea generadores, importadores, consumidores y dependencias. Comprueba la compatibilidad histÃ³rica antes de retirar datos o cÃ³digo.
- Nombra implementaciones y recursos operativos por responsabilidad. Justifica las excepciones para identificadores persistentes, versiones de esquema, procedencia o compatibilidad. Evita los sufijos de antiguos incrementos.
- En el Explorador de soluciones agrupa los JSON embebidos en `Data`. Para archivos externos usa `Link="Data\nombre.json"` en `EmbeddedResource`, conserva una sola copia fÃ­sica y verifica el `LogicalName` en el ensamblado y en los lectores. AÃ±ade subcarpetas solo si ayudan a navegar por el volumen de datos.

## CÃ³digo y documentaciÃ³n

- En cada funcionalidad o correcciÃ³n, revisa la legibilidad del cÃ³digo afectado y dÃ©jalo mÃ¡s fÃ¡cil de entender. Limita la limpieza al trabajo en curso para mantener el ritmo de desarrollo. Dedica commits independientes al formato y, cuando sea prÃ¡ctico, a los cambios mecÃ¡nicos de mayor alcance.
- Aplica [.editorconfig](.editorconfig) al C# que edites. Escribe una instrucciÃ³n por lÃ­nea, simplifica expresiones difÃ­ciles y usa nombres descriptivos. Retira los sufijos numÃ©ricos histÃ³ricos prescindibles y conserva las versiones, los ID y otros valores con significado propio. Comenta en espaÃ±ol el motivo de las decisiones difÃ­ciles de deducir.
- Organiza archivos por responsabilidad y conserva el dueÃ±o de cada estado. Prefiere mÃ©todos claros y tipos explÃ­citos para estados y contratos. Extrae componentes cuando posean una responsabilidad propia.
- Verifica los consumidores directos e indirectos antes de retirar cÃ³digo. Conserva las pruebas Ãºtiles y los UID de Godot registrados al mover scripts. MantÃ©n los [recorridos de desarrollo](docs/development/README.md) al dÃ­a con los cambios de arquitectura y depuraciÃ³n.

Usa el SDK .NET 10 estable y el runtime .NET 8 para el destino `net8.0`. El host usa Godot .NET 4.7.2. Desde la raÃ­z puedes compilar el host y ejecutar las comprobaciones enfocadas en cÃ³digo.

```powershell
dotnet build src/Emerald.Godot/Emerald.Godot.csproj
dotnet test tests/Emerald.Core.Tests/Emerald.Core.Tests.csproj
```

La soluciÃ³n de referencia es `PokemonEmeraldDefinitive.slnx`. Antes de compilarla completa o probar `Emerald.Battle.Tests` y `Emerald.Application.Tests`, comprueba los prerrequisitos de sus corpus en la guÃ­a de compilaciÃ³n. Usa `dotnet test` con el proyecto y `--filter` para acotar xUnit a un caso o una familia. `tests/Emerald.MapImport.Tests` es un arnÃ©s histÃ³rico ejecutado con `dotnet run` que recibe un paquete local y una ruta de salida. Usa entradas sintÃ©ticas para aislar el comportamiento del importador y prueba el contenido integrado cuando cambie la navegaciÃ³n o la progresiÃ³n.

## Skills del proyecto

- [Arquitectura y persistencia](.agents/skills/emerald-architecture/SKILL.md) para contratos, sesiones, refactorizaciones y partidas.
- [Combate](.agents/skills/emerald-battle/SKILL.md) para resoluciÃ³n de turnos, RNG, efectos e IA.
- [Contenido](.agents/skills/emerald-content/SKILL.md) para importaciÃ³n, catÃ¡logos, mapas y eventos.
- [Forge](.agents/skills/emerald-forge/SKILL.md) para ediciÃ³n compartida, paquetes y recorridos de autorÃ­a a juego.
- [DepuraciÃ³n y prueba en Godot](.agents/skills/emerald-playtesting/SKILL.md) para reproducciones, ejecuciÃ³n visual y verificaciÃ³n de la build.

## Referencias de trabajo

- ValidaciÃ³n proporcional de VS Code, guÃ­a breve de Ollama y trabajo incremental de Addy Osmani y Karpathy Guidelines. [VS Code AGENTS.md](https://github.com/microsoft/vscode/blob/main/AGENTS.md) Â· [Instrucciones de VS Code](https://github.com/microsoft/vscode/blob/main/.github/copilot-instructions.md) Â· [Ollama](https://github.com/ollama/ollama/blob/main/AGENTS.md) Â· [Addy Osmani](https://github.com/addyosmani/agent-skills) Â· [Karpathy Guidelines](https://github.com/multica-ai/andrej-karpathy-skills/blob/main/skills/karpathy-guidelines/SKILL.md)
- Contratos y pruebas de comportamiento de Matt Pocock, diagnÃ³stico y verificaciÃ³n de Superpowers. [Matt Pocock](https://github.com/mattpocock/skills) Â· [Superpowers](https://github.com/obra/superpowers)
- Formato y carga progresiva de las instrucciones. [AGENTS.md en Codex](https://learn.chatgpt.com/docs/agent-configuration/agents-md) Â· [Skills en Codex](https://learn.chatgpt.com/docs/build-skills) Â· [Skill Creator](https://github.com/openai/skills/blob/main/skills/.system/skill-creator/SKILL.md)
