# Escenas interactivas y rescate

## Preguntas en Forge

En **Events → Edit events…**, añade **Choice** y escribe la pregunta. Cada opción tiene un ID estable, una etiqueta y su propia lista de acciones. Se permiten de dos a cinco opciones. La primera aparece seleccionada al abrirse el menú. Asigna **Cancel option** a la respuesta de rechazo o déjala vacía para una selección obligatoria. Tras elegir, el evento ejecuta solo esa rama y continúa con la acción siguiente. La elección es temporal. Una acción explícita de la rama puede guardar progreso.

Creekside usa la elección dentro del requisito de posesión de una poción. **Yes** intenta retirar la unidad y concede la recompensa. **No** y **Cancel** mantienen el inventario y el progreso. Si la recompensa no cabe, queda pendiente para un diálogo posterior. La CLI usa rutas `option:<id>` para editar ramas aunque se reordenen. Véase [autoría compartida](cli-conditions.md).

Para depurar, sigue `NativeWorldAdapter.LowerChoice`, `WorldEventSession.SelectAuthoredChoice` y la reanudación de `EventOpCode.Choice`. El texto se confirma antes de ceder el control al menú. La revisión invalida las confirmaciones anteriores. La ventana pertenece al mismo evento y bloquea movimiento y guardado hasta resolverlo.

## Mochila de la Ruta 101

En el proyecto NorthRoutes usa **Services → Map services… → BirchsBag → Explicit starter selection**. La acción `chooseStarter` reutiliza el selector, el alta del Pokémon, `VAR_STARTER_MON` y el combate de rescate existente. En la escena vinculada, Forge exige una única operación compatible en su posición original. Las operaciones y sus direcciones de salto conservan sus valores. El origen de la selección aparece en la ruta de la acción de Forge. Un paquete anterior con `actions: []` conserva el comportamiento de respaldo.

Para seguir el recorrido, pon puntos de interrupción en `NativeWorldAdapter.BindScene`, `WorldEventSession.Resume`, `SourceSceneSpecials` y `StarterRescueSession.ExecuteChooseStarter`. El bloqueo de entrada y el préstamo del inicial siguen bajo el mismo servicio. La entrada exige una partida nueva, protagonista inicializado, equipo vacío y el estado válido de la mochila. Los tres iniciales mantienen el orden y los valores que lee el [rival de la Ruta 103](route103.md).

## Dependencias de Campaign Ready

Ejecuta `python -B tools/forge/campaign_capabilities.py` para listar las operaciones de los lotes declarados por `Events/campaign.json`. Identifica 204 programas preparados y 16 entradas sin programa en esta revisión. El inventario cuenta el programa efectivo de cada ID antes del montaje. Distingue instrucciones sin implementar y operaciones especiales. Para comprobar equivalencia aún hacen falta el montaje y una prueba jugable.

| Familia | Situación comprobada |
| --- | --- |
| Preguntas y ramas | Elecciones nativas con varias opciones. Condiciones, entregas de objetos y acciones posteriores usan las mismas ramas. |
| Adquisición | Selección inicial vinculada al servicio de rescate. Falta exponer regalos y consultas de equipo para otras escenas. |
| Control del mundo | Los recorridos, expresiones y visibilidad de escena ya tienen acciones. El rescate todavía usa colocación de actores, fundidos, transferencia al laboratorio y condiciones originales de mapa. |
| Servicios de campaña | El combate de rescate y la conversión del inicial prestado conservan sus servicios originales. El laboratorio todavía coordina apodo, regalo del inicial y entrega de Pokédex con sus guiones. |
| Compatibilidad | Esta entrega conserva el programa vinculado de la mochila y las tablas de activación. Queda retirar el programa histórico completo cuando exista una sustitución comprobada. |
| Recursos | Catalogar actores y mapas por zona conforme se prepare el siguiente tramo jugable. |

La próxima conversión comprobable es la secuencia de colocación y salida del rescate. Requiere posición validada de actores, transición a una casilla registrada y fundido con devolución de control. Conserva el laboratorio y su guardado al sustituir esas operaciones.
