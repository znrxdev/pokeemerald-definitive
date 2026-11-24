# Campaña 003 · Centro y servicios de Férrica

**Código verificado** `aba1930f222e72fc51cb1e178d4ed724a47f05bf`. **Centro y recarga** `RUNTIME_VERIFIED`. **Ciudad y campaña completa** `PARTIAL`.

| Requisito | Implementación | Prueba y evidencia |
| --- | --- | --- |
| Activar un Centro desde los datos del mapa | `ProjectPokemonCenters` comprueba la puerta exterior, el punto de recuperación y la enfermera de un Centro estándar. Enlaza el mismo programa de curación usado en Petalia. Férrica se configura declarando su ubicación de recuperación. | En Pueblo Escaso, Petalia y Férrica, la prueba del ejecutor cubrió Sí y No, PS, PP, estados, identidad, RNG, bolas y animación. |
| Entrar, curar y salir | La enfermera ejecuta el servicio normal con movimiento, efecto, fanfarria y diálogo. El mapa selecciona su punto de recuperación al entrar. | Dos recorridos dirigidos desde partidas privadas posteriores a Scott. Se canceló la primera curación y se aceptó la segunda. Ambos hosts registraron el efecto, los eventos de audio y la devolución de control. |
| PC y mantenimiento | La consola se resuelve con el mismo menú de PC. El segundo piso conserva al científico del servicio de mantenimiento compartido. | Se abrió y cerró el PC y se completó el diálogo del científico en Godot y Windows. |
| Acceso a Walda desde el nuevo tramo | La puerta y la escalera conducen a los interiores ya integrados. | En ambos hosts se llegó al padre de Walda por la puerta y se regresó a la calle. El recorrido declinó introducir una frase. |
| Guardado y recuperación | El punto de recuperación se serializa mediante el contrato de GameSave existente. | Dos escrituras V15 en Férrica seguidas de dos recargas cruzadas. Coincidieron party, posición, punto de recuperación, el progreso de Scott, RNG, dinero, inventario y datos de Walda. El recorrido no provocó una derrota. |
| Auditoría de Forge | `project_world_inventory.py` confronta puertas con índice de retorno y aplica las conexiones efectivas del proyecto. Verifica el SHA-256 de los archivos de mapa que lee y publica el recibo mediante Forge. | Dos informes idénticos. Con 27 mapas registrados, Férrica tiene dos puertas exteriores con retorno registrado, diez sin destino y dos conexiones salientes sin mapa. La auditoría es estática. |

La solución pasó 3.665 pruebas xUnit y registró una omisión histórica del vector C independiente. Los recorridos gráficos usaron `Dummy` como controlador de audio. El export Release Windows x64 se construyó desde este commit y pasó el arranque headless. Los ejecutables de validación fueron temporales. Aceptación humana de este incremento `OWNER_PLAYTEST_PENDING`.

## Reproducción de la auditoría

Con el `PYTHONPATH` apuntando al `src` de la instalación verificada de Forge y un destino candidato libre, ejecuta `python -B tools/forge/project_world_inventory.py <raíz-del-juego> <candidato> MAP_RUSTBORO_CITY`. El informe distingue mapas ausentes, índices inválidos, retornos registrados y warps dinámicos. Las pruebas gráficas complementan lo que puede certificar el grafo.

Durante la auditoría, la copia profunda de todos los mapas alcanzó el límite de longitud de ruta de Windows. La herramienta final coteja directamente los bytes con el plan de Forge y retiene el encabezado de cada mapa en memoria. El manifiesto y el inventario contienen las entradas necesarias para repetir la comprobación.

El workspace conserva `evidence/C003-FERRICA-CENTER-1/ferrica-verification.json`, los logs, el inventario y las capturas. La ubicación siguiente que mayor servicio reutiliza es la tienda de Férrica, con puerta y retorno por verificar y catálogo propio.
