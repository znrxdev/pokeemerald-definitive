# Convenciones y deuda técnica

Usa cuatro espacios, una instrucción ejecutable por línea y nombres que describan lo que hace cada método. Separa los pasos de una operación con líneas en blanco. Si una expresión deja de leerse de un vistazo, dale nombre a su valor intermedio o usa un `switch`. Conserva expresiones breves cuando aclaren la intención. Para campos privados usa `_camelCase` y para constantes `PascalCase`. [Configuración del editor](../../.editorconfig)

Nombra el código nuevo por responsabilidad. Los números de una iteración de desarrollo se pueden retirar cuando basta un nombre semántico. Un número que identifica un formato, un mapa, un recurso o un elemento del juego forma parte de su contrato. Antes de mover un script de Godot, busca su ruta en escenas, recursos, configuración y herramientas, y conserva su archivo `.uid` si está registrado.

Aplica el formato a la parte que vayas a revisar. Usa commits separados para formato, movimientos de archivos y cambios de lógica. Excluye las salidas generadas y utiliza los nombres e interoperaciones que ya ofrece el motor.

```powershell
dotnet format whitespace PokemonEmeraldDefinitive.slnx --include src/Emerald.Application/Traversal/TraversalSession.cs
```

## Qué se ha revisado

La revisión inicial localizó archivos con varias instrucciones en una línea y agrupó candidatos por ensamblado. Se inspeccionaron en detalle los recorridos de movimiento, navegación, drenaje, arranque, interacción, presentación de combate y restauración de partidas.

| Clasificación | Resultado |
| --- | --- |
| Activo | `TraversalSession` conserva el ciclo de campo, con el paso y los portales en sus archivos por responsabilidad. |
| Activo | `EventProductCommands.Activate` se usa desde el teclado del juego. Tiene un archivo propio fuera de los recorridos de prueba. `WorldEventSession` coordina el intérprete y separa las interacciones y el diálogo. |
| Pruebas y diagnóstico | `Emerald.Application/Playtests` contiene los recorridos de historia y sus entradas. `Emerald.Godot/Playtests` recoge la verificación de controles, escenas y capturas. El registro de teclas de campo queda limitado a recorridos y ejecuciones con evidencias. |
| Compatibilidad | Se conservaron los UID registrados, los argumentos de lanzamiento, los nombres de fase en snapshots, `EventOpCode.WarpToPosition`, `drain-067.json` y las rutas del manifiesto histórico de animaciones. Entre ellas está `TraversalHost.BattleVisual003.cs`, aunque sus métodos ya tienen nombres semánticos. |
| Sustituido y sin llamadas | Se retiraron `WorldState.WarpTo` y `WorldState.WarpToPosition`. Solo lanzaban excepciones y las rutas actuales pasan por el resolutor y `TryCommitWarp`. |
| Sustituido | La traducción de teclas de combate se concentra en `BattleCommandFor`. Los recorridos de interiores, movimiento y eventos comparten `ReplayKeys`. |
| Sustituido | [El arranque del campo](arranque.md) distingue qué sesión abrir, qué mapas y eventos cargar y cómo presentarlos. El host adapta cada mapa una sola vez. Los recorridos independientes preparan sus propios eventos. |
| Requiere otra revisión | Quedan las fases de menús representadas por cadenas, nombres históricos como `StoryReplay` y las herramientas de edición de Studio. |

Para retirar código, comprueba referencias C#, recursos y escenas, nombres de argumentos, formatos serializados, herramientas y pruebas. Para separar una clase, busca primero un tramo con propósito y entradas claros. Mantén la posición en World, la coordinación en Application y la presentación en Godot.
