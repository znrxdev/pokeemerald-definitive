# R112–R113 · Moxie y catálogo compartido de tiendas

R112 `2ae4745eb228108c46f041bad534703b2dd83d67` y R113 `27e234f46983ea9dc6dcdd066000eb93727bb077` avanzan sobre Campaña 002. Ambos incrementos conservan el recorrido aceptado hasta Scott. El juego completo sigue `PARTIAL`.

| Contrato | Implementación | Prueba | Estado |
| --- | --- | --- | --- |
| Moxie suma una etapa de Ataque por cada KO directo del movimiento mientras ambos equipos puedan continuar. | `BattleState` aplica el cambio una vez al final del movimiento, utiliza las reservas del dueño de la batalla y conserva las etapas al entrar un reemplazo. Cuenta el daño de área a aliados. El cálculo de daño de la misma acción conserva sus valores. | Individuales, dobles, tres KO, dos impactos sobre un mismo objetivo, KO terminal, daño ajeno, veneno, retroceso y límite de Ataque. SFC32 coincide con el control. `evidence/C002-R112-RULES-3`. | `UNIT_TESTED`. |
| El aviso y la animación de Ataque aparecen después del debilitamiento y antes del envío. | Application usa el panel, el sonido y el reproductor de etapas existentes. | Pruebas de cola visual y de conservación del panel durante la animación. `BattleVisualPlayback003Tests`. | `UNIT_TESTED` para presentación. |
| El mapa y el progreso determinan la lista y la región del registro de compras. | Core registra las cuatro listas de Pueblo Escaso y Petalia junto con las condiciones y las secciones de TV. World compara la lista publicada con el contrato. Application abre el comercio compartido. | Orden y contenido de las cuatro listas, lista adulterada, evento de otro comercio o etapa, secciones 1 y 7, transacciones y carga. `evidence/C002-R113-SHOPS-1`. | `UNIT_TESTED`. |
| Compra y recarga entre procesos en ambos hosts. | Los clientes dirigidos abren el mostrador con entradas normales y escriben en partidas privadas. | Pueblo Escaso compra Poción. Petalia compra y usa Repelente y verifica servicios de curación. Cada variante guarda en Godot y recarga en Windows, y se repite en sentido inverso. Se compararon bytes, identidad, posición, cartera, inventario y RNG. `evidence/C002-R113-MART-HOSTS-1` y `evidence/C002-R113-PETALBURG-HOSTS-1`. | `RUNTIME_VERIFIED` para estos recorridos. |
| Se reconstruye el export de Windows x64. | Export PE x64 desde una extracción del commit R113 con Godot Mono 4.7.2. | Arranque en modo headless. Los 193 archivos del export temporal fueron retirados. `evidence/C002-R113-GIT-EXPORT-1`. | `RUNTIME_VERIFIED` para la reconstrucción y el arranque. |

R112 finalizó con 3.653 pruebas xUnit correctas. R113 finalizó con 3.659. Cada ejecución conserva la omisión histórica del oráculo C de daño. Los clientes gráficos de las tiendas usaron código administrado R113 y el pack base sellado de R106. El export desde Git se verificó por separado. Las composiciones con supresión de habilidades y copias de etapas conservan una validación previa explícita.

El sello local `evidence/C002-R112-R113-VERIFICATION.json` tiene SHA-256 `0b4ed35cd6edeeb08c9759b0f46cb257f922fd773307c82672efc54c5d875290`. Campaña 002 se mantiene `NOT_PROMOTED`. La aceptación humana corresponde al tramo hasta Scott y al rendimiento R103.

## Continuidad del juego

El catálogo registra 26 mapas. El grafo estático de warps y conexiones enlaza 21 desde Villa Raíz. El camión se incorpora por su secuencia de arranque. Férrica, el Centro y los dos pisos del evento de Walda forman un componente aislado. La salida oeste de Petalia sigue buscando `MAP_ROUTE104`, ausente del catálogo. El último recorrido integral acreditado en ambos hosts es R111 hasta el cierre de Scott. [Catálogo de mapas](../../src/Emerald.Godot/WorldMaps.json)

Para abrir la siguiente campaña se necesita el diseño propio del tramo, su mapa de entrada, eventos y recursos. El perfil de final de juego requiere además compatibilidad de carga y servicios tras el desenlace. En Campaign 002 siguen los perfiles de evolución y combate de Mightyena y Linoone y la presentación de Snarl. El siguiente contrato independiente de Battle es Bide.
