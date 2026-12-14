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
| Selección de Pokémon | La selección de la mochila sigue vinculada al rescate. Falta un selector de candidatos configurable para eventos independientes. |
| Entrega, apodo y equipo | Acciones nativas para regalar y apodar por recibo. Condiciones para tamaño del equipo, especie y entrega previa. |
| Cámara y actores | Panorámica con duración, encuadre o seguimiento de actor y retorno al protagonista. Actores humanos y Pokémon con el mismo catálogo de campo, aparición explícita y ritmos individuales. |
| Bordes | Colocación en suelo válido o en la franja de una conexión directa. El arranque histórico de Zigzagoon utiliza una casilla bloqueada en Ruta 101. |
| Ciclo de mapa | Transferencia nativa con rama de llegada y callbacks históricos encolados. Falta verificar la secuencia específica de activación del laboratorio. |
| Combate y progresión | Forge invoca combates de entrenador y campañas compatibles. El combate de rescate y la conversión del inicial prestado conservan sus servicios. El laboratorio todavía coordina la progresión y la Pokédex con su programa. |
| Retiro histórico | El apodo de origen y el nativo comparten una sola sesión de entrada. Los programas de rescate, mochila y laboratorio siguen teniendo consumidores en la campaña. |
| Recursos | Catalogar nuevas hojas direccionales conforme se prepare cada zona. |

La práctica de Oldale cubre las nuevas acciones en una escena editable con partida aislada. La siguiente dependencia de campaña es preparar la colocación inicial del rescate y la activación del laboratorio con el estado de entrada correcto. [Cámara, actores y regalos Pokémon](cinematic-actors.md)
