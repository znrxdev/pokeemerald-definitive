---
name: emerald-architecture
description: Diseña o refactoriza contratos C# entre dominio, sesiones y Godot. Úsala al cambiar límites de módulos, propiedad del estado o compatibilidad de partidas.
---

# Arquitectura y persistencia

- Ubica la regla en [Core](../../../src/Emerald.Core), [Battle](../../../src/Emerald.Battle) o [World](../../../src/Emerald.World). [Application](../../../src/Emerald.Application) coordina sesiones y flujo. [Godot](../../../src/Emerald.Godot) recibe entradas, representa el estado y adapta las dependencias del host. Mantén la dirección de dependencias al refactorizar.
- Revisa los llamadores y las pruebas de comportamiento del contrato. Expón una operación que resuelva un caso de uso completo y deja los pasos internos en el módulo. Haz explícitos sus datos requeridos, el orden relevante y el resultado cuando se rechaza una operación. Inyecta dependencias cuando el límite tenga una necesidad concreta de sustitución.
- Conserva el flujo desde `BootHost`, que coordina el frontend y el inicio o la carga de la partida. Usa `TraversalSession` para el estado y las transiciones del jugador, `OverworldSessionOwner` para el ciclo de vida de la sesión en Godot y `TraversalHost` para la exploración. Si cambia el guardado, revisa `GameSaveStore`, `GameSaveJson` y `GameSaveValidation` como un flujo. Usa fixtures de prueba para comprobar lectura de partidas anteriores, guardado y carga y rechazo de datos inválidos.
- Genera los escenarios de Developer Mode con los constructores y catálogos de campaña vigentes. Añade los permisos de campo y hitos que el escenario necesita. Valida sus entradas y guarda con `GameSaveStore` en el espacio de desarrollo. Deja que la petición explícita del jugador restaure el estado inicial.
- Mantén el acceso de desarrollo en `OverworldSessionOwner`, con vida útil del proceso. Consulta ese acceso al ejecutar cada herramienta en la sesión activa. Estaciona la campaña personal solo al entrar deliberadamente en un escenario y enlaza sus adaptadores de presentación cuando se reanude.
- Deriva la pausa y los diálogos de su propietario activo. Al iniciar un combate, evolución o viaje desde un modal, entrega el control y la presentación al siguiente propietario. Cada resultado de combate debe permitir confirmar y continuar, incluidos los casos de aprendizaje incompleto.
- Si la estructura impide cubrir el comportamiento, separa primero el refactor que preserva el contrato cuando eso facilite revisarlo. Registra el motivo de una decisión difícil de revertir en la documentación del sistema al que afecta.
