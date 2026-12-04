---
name: emerald-playtesting
description: Diagnostica fallos reproducibles y verifica el comportamiento visual o interactivo con Godot. Úsala para investigar errores, probar entradas reales o validar una exportación local.
---

# Depuración y prueba en Godot

- Reproduce el síntoma desde la entrada que lo expone con la configuración, semilla y fixture que correspondan. Reduce el caso y sigue los datos a través de Godot, Application y dominio hasta localizar el cambio de estado que falla. Instrumenta el punto que discrimina una hipótesis o usa un breakpoint. Retira las sondas al terminar.
- Convierte el caso en una prueba de regresión cuando pueda ejercer el comportamiento real. Verifica también el escenario que originó el problema. Para rendimiento, mide el mismo recorrido y configuración antes y después.
- Sigue [Compilar y ejecutar](../../../BUILD-AND-RUN.md) para iniciar `src/Emerald.Godot/project.godot` con su escena principal `BootHost.tscn` y los recursos existentes del juego. Usa `--save-dir=` y `--preferences-dir=` después del separador `--` de Godot para aislar los datos de prueba. El directorio de guardado de prueba debe estar fuera del árbol de Git, en un volumen NTFS local. Conserva las partidas y preferencias del propietario.
- Usa la ejecución sin ventana para importación y arranque. Usa la ejecución gráfica con entradas reales para validar foco, controles, capas, animaciones y transiciones. Cuando recuperes la distribución, comprueba introducción, título, partida nueva, recarga y exploración desde su entrada habitual. Las escenas de diagnóstico cubren funciones aisladas. Actualiza la distribución de desarrollo del juego cuando el incremento esté integrado y comprobado.
