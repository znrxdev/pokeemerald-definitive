# Cámara, actores y regalos Pokémon

Abre **Oldale — Visita a la casa** en Forge Studio y pulsa **Build & Play**. Desde el punto inicial de una partida Forge nueva, da un paso hacia abajo para iniciar la práctica de mensajería, o hacia arriba para entrar a la casa. La práctica desplaza la cámara, sigue a Zigzagoon mientras una entrenadora corre detrás y vuelve al protagonista. Después puedes aceptar un Zigzagoon de nivel 5 y darle un apodo usando el cuadro de nombre habitual. El guardado de Forge conserva su apodo y su recibo. La práctica se puede repetir y la entrega se concede una vez.

## Editar la escena

En **Events → Edit events… → courier-practice**, cambia el destino o la duración de **Move camera**, el actor de **Focus camera on actor** o la posición de **Restore player camera** en la lista de acciones. El evento espera mientras la cámara se desplaza. Luego mantiene el encuadre o sigue al actor si se activó **Follow actor**. Al finalizar, abortar o cambiar de contexto se libera la cámara. El jugador y las activaciones de mapa siguen en su posición real.

En **Actors**, busca `ZIGZAGOON` en el catálogo de gráficos de campaña. La escena usa una hoja direccional disponible y el mismo sistema de actores que una persona. Empieza con el actor oculto, colócalo y muéstralo explícitamente. Para un borde conectado, elige el mapa vecino y da coordenadas con respecto al mapa de origen. La franja admite hasta siete casillas. El motor comprueba la conexión, el terreno, los portales y la ocupación al revelar al actor. El protagonista conserva el cruce ordinario.

En **Coordinated movement**, cada participante tiene su ruta, ritmo y espera inicial. Los ritmos `slow`, `normal`, `fast` y `faster` usan 31, 16, 8 y 4 ticks por casilla. La acción siguiente empieza cuando terminan todos. El ritmo modifica el tiempo de desplazamiento. Los actores que solo tienen fotogramas de caminata utilizan los fotogramas direccionales disponibles.

En la rama **Take a partner**, edita **Give Pokémon** y su recibo. **Nickname a gifted Pokémon** busca al miembro actual por ese recibo. El espacio libre de equipo se comprueba antes de insertar al Pokémon y se puede usar **If unavailable** para la respuesta alternativa. La entrega conserva su recibo si posteriormente el jugador deposita o libera al Pokémon. **Species in party** comprueba los miembros actuales y excluye los huevos.

## CLI

```powershell
python -B tools/forge_house_demo.py --forge $forge --output .artifacts/oldale-visit
$project = (Resolve-Path .artifacts/oldale-visit/project.json).Path
& $forge catalog contracts --json
& $forge catalog species Zigzagoon --json
& $forge actors list --legacy . --json
& $forge map event MAP_OLDALE_TOWN courier-practice --project $project
& $forge world validate --project $project
& $forge content build --project $project --output .artifacts/oldale-visit-package
```

Usa `map put-event` y `map put-actor` para editar las definiciones. `map inspect` devuelve conexiones y activaciones. En `map set-dialogue`, las ramas de una entrega fallida o un Pokémon ausente se ubican en `ifUnavailable`.

## Dependencias de campaña

La colocación local de un NPC durante un evento acepta terreno bloqueado si la casilla puede representarse. El actor deja libre su posición anterior y obtiene ocupación al alcanzar suelo válido. Si termina la escena y sigue en esa posición temporal, recupera su posición anterior. Si alguien ocupa la casilla de retorno, el evento recupera las posiciones que controlaba y libera la entrada. La comprobación de navegación del jugador sigue usando terreno transitable.

El mapa importado de Ruta 101 conserva la colisión 1 y la elevación 0 de (0, 16). La casilla contigua (0, 15) conserva la colisión 0 y la elevación 3. La preparación histórica coloca a Zigzagoon en la primera y después lo mueve a la segunda. Los programas de rescate y laboratorio siguen ejecutando ese recorrido. La mochila usa el controlador de selección compartido y `StarterRescueSession.ExecuteChooseStarter` continúa preparando su combate particular. Los servicios y los programas del laboratorio conservan el apodo y la progresión vigentes. [Contratos de selección y combate](interactive.md)
