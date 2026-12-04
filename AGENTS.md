# Guía del repositorio

Trabaja desde este repositorio en el motor C# y Godot, las herramientas y el contenido original del proyecto. Usa diseños propios para campañas, personajes y mapas. Comprueba la procedencia y los permisos de los recursos externos antes de usarlos o publicarlos.

[README](README.md) presenta el código y su estado. [Compilar y ejecutar](BUILD-AND-RUN.md) explica el entorno, las dependencias y la distribución vigente. [Hoja de ruta](ROADMAP.md) recoge los pendientes. Usa los documentos de continuidad como referencia histórica.

## Trabajo y validación

- Comprueba el estado de Git antes de editar y conserva los cambios del propietario. Usa commits descriptivos por cambio coherente. Revisa el diff y ejecuta las comprobaciones pertinentes antes de publicar. Mantén las partidas, las credenciales, las rutas privadas y los artefactos regenerables fuera de Git.
- Completa incrementos que se puedan probar por su entrada habitual. Reutiliza servicios y contratos existentes. Registra dependencias si afectan al orden de trabajo y delega cuando dos tareas puedan progresar de forma independiente. Mantén el backlog al día y usa Git para recuperar trabajo previo.
- Empieza por la comprobación más directa que cubra el cambio. Amplía cuando afecte a contratos, guardado o sistemas compartidos. Reutiliza resultados satisfactorios mientras sus entradas relevantes sigan iguales. Para cambios de interacción o presentación, verifica el comportamiento en Godot con datos de prueba.

Usa el SDK .NET 10 estable y el runtime .NET 8 para el destino `net8.0`. El host usa Godot .NET 4.7.2. Desde la raíz puedes compilar el host y ejecutar las comprobaciones enfocadas en código.

```powershell
dotnet build src/Emerald.Godot/Emerald.Godot.csproj
dotnet test tests/Emerald.Core.Tests/Emerald.Core.Tests.csproj
```

La solución de referencia es `PokemonEmeraldDefinitive.slnx`. Antes de compilarla completa o probar `Emerald.Battle.Tests` y `Emerald.Application.Tests`, comprueba los prerrequisitos de sus corpus en la guía de compilación. Usa `dotnet test` con el proyecto y `--filter` para acotar xUnit a un caso o una familia. `tests/Emerald.MapImport.Tests` es un arnés histórico ejecutado con `dotnet run` que recibe un paquete local y una ruta de salida. Para validar contenido propio, usa entradas sintéticas y las comprobaciones del importador que correspondan al cambio.

## Skills del proyecto

- [Arquitectura y persistencia](.agents/skills/emerald-architecture/SKILL.md) para contratos, sesiones, refactorizaciones y partidas.
- [Combate](.agents/skills/emerald-battle/SKILL.md) para resolución de turnos, RNG, efectos e IA.
- [Contenido](.agents/skills/emerald-content/SKILL.md) para importación, mapas, eventos y recursos propios.
- [Depuración y prueba en Godot](.agents/skills/emerald-playtesting/SKILL.md) para reproducciones, ejecución visual y verificación de la build.

## Referencias de trabajo

- Validación proporcional de VS Code, guía breve de Ollama y trabajo incremental de Addy Osmani y Karpathy Guidelines. [VS Code AGENTS.md](https://github.com/microsoft/vscode/blob/main/AGENTS.md) · [Instrucciones de VS Code](https://github.com/microsoft/vscode/blob/main/.github/copilot-instructions.md) · [Ollama](https://github.com/ollama/ollama/blob/main/AGENTS.md) · [Addy Osmani](https://github.com/addyosmani/agent-skills) · [Karpathy Guidelines](https://github.com/multica-ai/andrej-karpathy-skills/blob/main/skills/karpathy-guidelines/SKILL.md)
- Contratos y pruebas de comportamiento de Matt Pocock, diagnóstico y verificación de Superpowers. [Matt Pocock](https://github.com/mattpocock/skills) · [Superpowers](https://github.com/obra/superpowers)
- Formato y carga progresiva de las instrucciones. [AGENTS.md en Codex](https://learn.chatgpt.com/docs/agent-configuration/agents-md) · [Skills en Codex](https://learn.chatgpt.com/docs/build-skills) · [Skill Creator](https://github.com/openai/skills/blob/main/skills/.system/skill-creator/SKILL.md)
