---
name: emerald-playtesting
description: Diagnostica fallos reproducibles y verifica el comportamiento visual o interactivo con Godot. Úsala para investigar errores, probar entradas reales o validar una exportación local.
---

# Depuración y prueba en Godot

- Reproduce el síntoma desde la entrada que lo expone con la configuración, semilla y fixture que correspondan. Reduce el caso y sigue los datos a través de Godot, Application y dominio hasta localizar el cambio de estado que falla. Instrumenta el punto que discrimina una hipótesis o usa un breakpoint. Retira las sondas al terminar.
- Convierte el caso en una prueba de regresión cuando pueda ejercer el comportamiento real. Verifica también el escenario que originó el problema. Para rendimiento, mide el mismo recorrido y configuración antes y después.
- Sigue [Compilar y ejecutar](../../../BUILD-AND-RUN.md) para iniciar el host con el contenido de prueba. Usa un directorio aislado para la prueba. `BootHost` admite `--save-dir=` y `--preferences-dir=` después del separador `--` de Godot. Conserva las partidas y preferencias del propietario.
- Usa la ejecución sin ventana para importación y arranque. Usa la ejecución gráfica con entradas reales para validar foco, controles, capas, animaciones y transiciones. Comprueba la build Windows cuando el cambio afecte recursos empaquetados, arranque o exportación. Actualiza la distribución de desarrollo vigente cuando el incremento esté integrado y comprobado.
