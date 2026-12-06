# Propuesta de enlaces para Ruta 104

Propongo que la salida oeste de Petalburg y la salida sur de Rustboro recuperen el camino principal por Ruta 104 y Petalburg Woods. Estuary Trail seguiría como un desvío con acceso desde la mitad sur de Ruta 104 y una salida de regreso al lado norte. La decisión de conexiones se aplica después de validar el paquete jugable y acordar los cruces con el propietario.

## Cruces del recorrido principal

| Cruce | Cambio propuesto | Condición de integración |
| --- | --- | --- |
| Petalburg oeste ↔ Ruta 104 sur | Enlace cardinal histórico. El tramo sur sigue siendo parte de `MAP_ROUTE104`. | Comprobar el desfase de origen y el paso desde las casillas transitables de ambos bordes. |
| Ruta 104 sur ↔ Petalburg Woods ↔ Ruta 104 norte | Mantener las entradas interiores recuperadas en el paquete de Copilot. | La primera ruta hacia el norte pasa por una de las entradas válidas de la escena de Aqua. Probar ambas casillas y la continuidad después de derrota. |
| Ruta 104 norte ↔ Rustboro sur | Enlace cardinal histórico. | Probar ambos sentidos y la llegada al mismo camino de Rustboro. |
| Estuary Trail ↔ Ruta 104 | Añadir dos accesos de ida y vuelta en las bifurcaciones existentes del sendero. Las salidas de Rustboro y Petalburg mantienen acceso a Estuary Trail por el camino principal. | Abrir el acceso sur desde el inicio. Habilitar la salida hacia la mitad norte cuando la escena de Aqua haya concluido. Mantener un regreso al sur disponible desde cualquier guardado en Estuary Trail. |
| Ruta 104 ↔ Ruta 105 | Mantener pendiente hasta tener ambos extremos jugables. | Probar salida, llegada, regreso y requisitos de Surf o ferry cuando estén disponibles. |

La propuesta conserva los IDs y coordenadas de los mapas integrados. Una partida guardada en Estuary Trail puede reanudarse en su casilla y salir hacia el sur aunque la escena de Aqua siga pendiente. Para partidas que ya llegaron a Rustboro, probar salida y regreso desde el lado norte con el estado de campaña anterior y con la escena completada. Cualquier criterio para reconocer ese progreso previo debe derivarse de un hito guardado que ya exista y aprobarse con el diseño de integración.

## Variante con portales aditivos

Conservar los actuales enlaces cardinales por Estuary Trail y señalizar accesos explícitos a Ruta 104 desde Petalburg y Rustboro. Esta opción aprovecha los pares de portales del cargador de campaña y deja los tránsitos existentes disponibles. La ruta alternativa por Estuary comunicaría ambas ciudades antes de Aqua. Si se exige que toda primera visita a Rustboro pase por Aqua, esa variante necesita también una condición sobre el acceso norte o un cambio de conexiones acordado.

Las casillas definitivas se eligen en la revisión del paquete completo. Verificar colisión, elevación, orden visual del seguidor, retorno de interiores y guardados en ambos lados. Usa una partida anterior al cambio, una nueva antes de Aqua y otra posterior a la victoria. [Handoff de geometría y alcance del paquete](https://github.com/znrxdev/pokeemerald-definitive/tree/content/route104-petalburg-woods)
