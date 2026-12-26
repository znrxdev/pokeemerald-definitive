---
name: emerald-playtesting
description: Diagnostica fallos reproducibles y verifica el comportamiento visual o interactivo con Godot. Úsala para investigar errores, probar entradas reales o validar una exportación local.
---

# Depuración y prueba en Godot

Elige el recorrido según el [impacto del cambio](../../../BUILD-AND-RUN.md#alcance-de-la-validación). Un escenario preparado verifica la capacidad. El recorrido ordinario comprueba también que esa capacidad se alcanza mediante la progresión prevista.

- Para una cámara de evento comprueba la panorámica antes de continuar, el seguimiento durante el movimiento, la posición estable del jugador y la devolución del control. En una entrega, guarda y vuelve a abrir el mismo escenario aislado. Comprueba que conserva el apodo y que el recibo evita repetir la entrega.
- Para una entrada cinematográfica comprueba el exterior con el protagonista oculto, la ocupación del umbral, el fundido, la continuación y una entrada y salida ordinarias. Comprueba por separado el rechazo del traslado.
- Reproduce el síntoma desde la entrada que lo expone con la configuración, semilla y fixture que correspondan. Reduce el caso y sigue los datos a través de Godot, Application y dominio hasta localizar el cambio de estado que falla. Instrumenta el punto que discrimina una hipótesis o usa un breakpoint. Retira las sondas al terminar.
- Convierte el caso en una prueba de regresión cuando pueda ejercer el comportamiento real. Verifica también el escenario que originó el problema. Para rendimiento, mide el mismo recorrido y configuración antes y después.
- Sigue [Compilar y ejecutar](../../../BUILD-AND-RUN.md) para iniciar `src/Emerald.Godot/project.godot` con su escena principal `BootHost.tscn` y los recursos existentes del juego. Usa `--save-dir=` y `--preferences-dir=` después del separador `--` de Godot para aislar los datos de prueba. El directorio de guardado de prueba debe estar fuera del árbol de Git, en un volumen NTFS local. Conserva las partidas y preferencias del propietario.
- Usa la ejecución sin ventana para importación y arranque. Para comprobar capas, animaciones e interacciones gráficas, usa un escritorio Win32 privado e inactivo y audio Dummy. Inyecta entradas con `Input.ParseInputEvent` y captura el viewport de Godot. El escritorio habitual, su foco, cursor, dispositivos de entrada y aplicaciones quedan fuera de las pruebas. Usa una alternativa gráfica aislada si el escritorio inactivo no renderiza y comunica qué aspectos siguen sin comprobar.
- Valida el recorrido desde su entrada habitual cuando el cambio alcance el frontend o la distribución. Las escenas de diagnóstico cubren funciones aisladas. Actualiza la distribución local cuando el incremento esté integrado y comprobado. El jugador inicia manualmente el ejecutable habitual con su ventana, audio y controles.
- Al cambiar la [introducción y el título](../../../docs/development/intro.md), observa cada escena y sus transiciones en movimiento. Revisa las capas, la alineación y la legibilidad al redimensionar. Prueba la reproducción completa, el salto en distintos momentos, el bucle del título y la repetición. Comprueba que se liberan las entradas y se detienen las animaciones y sonidos de la escena anterior.
- Contrasta los momentos clave con la forma de onda, los niveles y los límites del bucle. Distingue la escucha real de las mediciones y de la prueba con audio Dummy. Indica cómo escuchar el resultado en el ejecutable habitual.
- Usa un escenario regenerable de Developer Mode cuando permita probar directamente una mecánica. Si la prueba cambia el guardado, comprueba la recarga desde otro proceso privado. Conserva la distribución única junto al lanzador `Jugar-desarrollo.cmd` y resume los resultados por lo que se puede probar en el juego.
- En límites de entrada, registra el propietario efectivo y sigue el recorrido hasta devolverle el control al jugador. En combate confirma el resultado, la EXP, el aprendizaje y la evolución según corresponda. Después prueba un desplazamiento, una interacción y el inicio del siguiente encuentro. Si cambia el acceso a combates de desarrollo, comprueba la pausa y el atajo.
- Para una escena nativa, ejecuta cada entrada y observa desplazamientos, diálogos, victoria, regreso, recompensa y cruce posterior. Comprueba derrota, abortos, bolsa llena y cambios de dueño con pruebas enfocadas. Usa el mismo paquete en Studio y en el juego para verificar guardado y regreso sin repetir el premio.
- Prueba el desbloqueo desde una partida ordinaria, la revocación inmediata, la continuidad al recargar y el bloqueo al volver a iniciar el proceso. Usa una configuración de prueba con la propiedad histórica de desbloqueo para comprobar la compatibilidad.
- Aplica la [mejora incremental](../../../AGENTS.md#código-y-documentación) a las pruebas que edites. Usa `Playtests` para recorridos de Godot que necesiten el host. Antes de mover un script, revisa sus referencias de recursos y conserva los UID registrados y los argumentos de lanzamiento. Documenta dónde poner puntos de interrupción en el recorrido afectado.
- Después de mover scripts adjuntos o el autoload, ejecuta `python -B tools/test_godot_resources.py` y revisa el constructor aislado de mapas. Verifica la importación y el arranque desde la distribución. Para comparar sesiones mientras un menú conserva la entrada, contrasta el avance del reloj con el tiempo del host y comprueba el resto del estado por separado. [Auditoría del host](../../../docs/development/godot-audit.md)

- Para MT y MO verifica compatibilidad, cancelación, sustitución, conservación o consumo y recarga. Para Corte prueba también el rechazo, el paso sobre la casilla, el guardado en ella y la restauración al volver al mapa. Distingue una partida preparada de un recorrido narrativo continuo.
- Usa `--finish-session` antes de `--` en la última prueba privada satisfactoria. Conserva la sesión entre guardado y recarga con `--session`. Al cerrar el recorrido retira las compilaciones temporales sin procesos activos y selecciona solo las capturas relevantes. Protege siempre las partidas personales. Sigue el [cierre de entregas](../../../BUILD-AND-RUN.md#cierre-de-entregas) y el presupuesto de 2 GiB de `.artifacts`.

- Para un suelo frágil verifica la apertura, la caída y el impacto en el viewport del juego. Comprueba las coordenadas antes y después, la casilla recuperada si falla la transferencia, la devolución del control tras soltar la dirección y la recarga en el piso inferior.

- Para la curación animada de Forge, selecciona la enfermera del mapa en `healParty`. Verifica entrar por su puerta, declinar, aceptar, Poké Balls, monitor, fanfarria, PS recuperados y salida.

## Recorridos de referencia

- Para expresiones usa `sequence-expressions` y después `sequence-reload` con el mismo paquete y sesión privada. Omite `--forge-spawn` al recargar. Para el rival de Oldale usa la partida temporal del laboratorio con `--native-campaign-proof=oldale-rival`.
- Para el suelo frágil de Cueva Granito usa `granite-floor` y después `granite-floor-reload` en la misma sesión privada.
- `dewford-clinic` cubre la curación animada y `dewford-hall` comprueba la puerta de la sala, los diálogos, el cuadro y la salida.
