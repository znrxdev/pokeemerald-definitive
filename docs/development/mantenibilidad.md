# Convenciones y deuda técnica

Usa cuatro espacios, una instrucción ejecutable por línea y nombres que describan lo que hace cada método. Separa los pasos de una operación con líneas en blanco. Si una expresión deja de leerse de un vistazo, dale nombre a su valor intermedio o usa un `switch`. Conserva expresiones breves cuando aclaren la intención. Para campos privados usa `_camelCase` y para constantes `PascalCase`. [Configuración del editor](../../.editorconfig)

Nombra el código nuevo por responsabilidad. Los números de una iteración de desarrollo se pueden retirar cuando basta un nombre semántico. Un número que identifica un formato, un mapa, un recurso o un elemento del juego forma parte de su contrato. Antes de mover un script de Godot, busca su ruta en escenas, recursos, configuración y herramientas, y conserva su archivo `.uid` si está registrado.

Aplica el formato a la parte que vayas a revisar. Usa commits separados para formato, movimientos de archivos y cambios de lógica. Excluye las salidas generadas y utiliza los nombres e interoperaciones que ya ofrece el motor.

```powershell
dotnet format whitespace PokemonEmeraldDefinitive.slnx --include src/Emerald.Application/TraversalSession.cs
```

## Auditoría del primer incremento

La revisión inicial localizó archivos con varias instrucciones en una línea y agrupó candidatos por ensamblado. Se inspeccionaron en detalle los recorridos de movimiento, navegación, drenaje y las pruebas movidas.

| Clasificación | Resultado |
| --- | --- |
| Activo | `TraversalSession` conserva el ciclo de campo, con el paso y los portales en sus archivos por responsabilidad. |
| Pruebas y diagnóstico | Las pruebas trasladadas conservan sus nombres de opciones y sus UID registrados. Las galerías siguen disponibles. |
| Compatibilidad | Se conservaron los nombres de fase en snapshots, `EventOpCode.WarpToPosition`, `drain-067.json` y las referencias del manifiesto histórico de animaciones. |
| Sustituido y sin llamadas | Se retiraron `WorldState.WarpTo` y `WorldState.WarpToPosition`. Solo lanzaban excepciones y las rutas actuales pasan por el resolutor y `TryCommitWarp`. |
| Requiere otra revisión | `BootHost`, el intérprete de eventos y los coordinadores de presentación de batalla aún combinan varios recorridos. Quedan sufijos de subsistemas y diagnósticos con referencias indirectas. |

Para retirar código, comprueba referencias C#, recursos y escenas, nombres de argumentos, formatos serializados, herramientas y pruebas. Para separar una clase, busca primero un tramo con propósito y entradas claros. Mantén la posición en World, la coordinación en Application y la presentación en Godot.
