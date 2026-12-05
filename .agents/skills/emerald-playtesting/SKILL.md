---
name: emerald-playtesting
description: Diagnostica fallos reproducibles y verifica el comportamiento visual o interactivo con Godot. Úsala para investigar errores, probar entradas reales o validar una exportación local.
---

# Depuración y prueba en Godot

- Reproduce el síntoma desde la entrada que lo expone con la configuración, semilla y fixture que correspondan. Reduce el caso y sigue los datos a través de Godot, Application y dominio hasta localizar el cambio de estado que falla. Instrumenta el punto que discrimina una hipótesis o usa un breakpoint. Retira las sondas al terminar.
- Convierte el caso en una prueba de regresión cuando pueda ejercer el comportamiento real. Verifica también el escenario que originó el problema. Para rendimiento, mide el mismo recorrido y configuración antes y después.
- Sigue [Compilar y ejecutar](../../../BUILD-AND-RUN.md) para iniciar `src/Emerald.Godot/project.godot` con su escena principal `BootHost.tscn` y los recursos existentes del juego. Usa `--save-dir=` y `--preferences-dir=` después del separador `--` de Godot para aislar los datos de prueba. El directorio de guardado de prueba debe estar fuera del árbol de Git, en un volumen NTFS local. Conserva las partidas y preferencias del propietario.
- Usa la ejecución sin ventana para importación y arranque. Para comprobar capas, animaciones e interacciones gráficas, usa un escritorio Win32 privado e inactivo y audio Dummy. Inyecta entradas con `Input.ParseInputEvent` y captura el viewport de Godot. El escritorio habitual, su foco, cursor, dispositivos de entrada y aplicaciones quedan fuera de las pruebas. Usa una alternativa gráfica aislada si el escritorio inactivo no renderiza y comunica qué aspectos siguen sin comprobar.
- Valida el recorrido desde su entrada habitual cuando el cambio alcance el frontend o la distribución. Las escenas de diagnóstico cubren funciones aisladas. Actualiza la distribución local cuando el incremento esté integrado y comprobado. El jugador inicia manualmente el ejecutable habitual con su ventana, audio y controles.
- Usa un escenario regenerable de Developer Mode cuando permita probar directamente una mecánica. Si la prueba cambia el guardado, comprueba la recarga desde otro proceso privado. Conserva la distribución única junto al lanzador `Jugar-desarrollo.cmd` y resume los resultados por lo que se puede probar en el juego.
- En límites de entrada, registra el propietario efectivo y sigue el recorrido hasta devolverle el control al jugador. Empieza los combates de desarrollo desde la pausa además del atajo. Después del resultado, prueba un desplazamiento, una interacción y reabre la pausa para empezar otro encuentro.
- Prueba el desbloqueo desde una partida ordinaria, la revocación inmediata, la continuidad al recargar y el bloqueo al volver a iniciar el proceso. Usa una configuración de prueba con la propiedad histórica de desbloqueo para comprobar la compatibilidad.
