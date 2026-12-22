# Hito 03 · Medalla Dinamo

La campaña parte del cierre de la Medalla Puño en `07b293c7b`. El viaje del Sr. Arenque a Portual después de entregar la carta a Máximo sigue siendo la entrada al tramo. La obtención de la tercera medalla permanece pendiente.

## Bicicletas y terreno frágil

La propiedad vive en los objetos clave de la mochila. Las bicicletas admiten uso y registro para SELECT. La Mach Bike acelera por tres velocidades en recta y pierde impulso al frenar, girar o chocar. La Acro Bike dispone de una velocidad para desplazamiento ordinario. Los permisos de mapa, la navegación y la ocupación se verifican con el estado del mundo. La entrada a un mapa incompatible desmonta al jugador. El guardado restaura la bicicleta equipada si está en la mochila y el mapa admite su uso. La velocidad vuelve a cero al recargar.

Forge comparte `allowCycling` para permisos de mapa y `floorDrops[].crossing` para el modo, la variante, la velocidad mínima y la continuidad. En Studio, **Cycling…** edita el permiso y **Links…** edita el suelo frágil y su destino. En CLI se usan `map cycling MAP allow|deny|inherit` y `map place-floor-drop MAP TARGET --at X,Y --to X,Y --crossing cycling --bike mach --minimum-speed 3 --continuous`. Cueva Granito exige Mach Bike en tercera velocidad sostenida. Los documentos de Forge anteriores que especificaban la carrera conservan su lectura para que sus proyectos puedan reabrirse.

Las pruebas de capacidad cargaron un guardado privado, adentraron al jugador en B1F y concedieron únicamente la bicicleta de prueba. Verificaron el registro en la mochila, montar y desmontar con SELECT, montar con USE, cruzar la franja a máxima velocidad, caer a pie, recuperar el control y recargar. Las pruebas de aplicación cubren además Acro, entrada lenta, detención sobre el suelo frágil y descarte del impulso al recargar. Las bicicletas son identidades de campo del catálogo, fuera del conjunto de `ItemId` que Battle considera para el orden de turnos. La receta de actores `python -B -m tools.windows.materialize_route104_actors <salida> --base <catálogo-actual> --bicycles` instala las cuatro hojas de campo de la revisión local con sus huellas y animaciones direccionales.

## Continuidad por Portual

`tools/forge/stage_dynamo_shipyard.py` amplía la costa privada con los dos pisos del Astillero, sus portales de origen y el primer estado del encargo de Dock. La conversación remite al jugador a Babor y conserva la entrega de las mercancías como un acontecimiento posterior. El piso superior conserva la colocación histórica de un NPC sobre una casilla bloqueada y ejecuta su diálogo a través del adaptador de eventos existente. En un escritorio Win32 privado se comprobó la entrada desde Portual, la conversación con Dock, la subida al segundo piso, la bajada y el regreso al exterior. La prueba posicionó una copia temporal ante la puerta del Astillero y el diálogo se ejecutó con entradas normales.

El Museo Oceánico, Ruta 110, Malvalona, la tienda de bicis y el gimnasio se preparan con el complemento descrito en [dynamo-resources.md](dynamo-resources.md). El corpus anterior cubre la ciudad, su playa y el Astillero. Los entrenadores y encuentros nuevos se verifican contra las capacidades del ensamblado congelado de Battle. Los perfiles exactos pendientes de Cueva Granito conservan su deuda documentada. Las acrobacias de la Acro Bike, los servicios de Guardería, intercambios, concursos y contenidos secundarios de la zona siguen pendientes de su integración y verificación.

## Complemento aportado y siguiente tramo

El ZIP del propietario corresponde a la revisión de fuentes `e3ecd96adac04644015918cc891cd3261617b74e`. Se verificaron el manifiesto, las 972 entradas y los 27 mapas. La primera conversión produjo 27 geometrías, 26 documentos de callbacks y cuatro lotes de eventos completos. Al recuperar dependencias compartidas del material previamente aportado, los diagnósticos bajaron de 51 a 29. Ambos informes privados conservan los fallos por mapa y etapa. La validación del proyecto combinado cubre geometría y enlaces entre los mapas seleccionados.

La receta privada `tools/forge/stage_dynamo_bike_shop.py` toma la geometría validada y compone la elección de Rydel con el contrato nativo `exchangeItem`. Se comprobó en Godot con el paquete de Forge la primera entrega, el registro desde la Bolsa, el canje, el guardado, la recarga en otro proceso y la devolución de los controles. La CLI valida y empaqueta el proyecto y Studio permite editar, guardar, reabrir y empaquetar una copia. El gráfico adicional del dependiente se prepara con `materialize_route104_actors.py --supplement ZIP --actor MAN_5`. El proyecto y las hojas generadas permanecen en el espacio privado. Sus manuales y las acrobacias siguen pendientes.

`tools/forge/stage_dynamo_museum.py` monta ambas plantas en el proyecto costero y conserva las puertas, escaleras y el identificador de paquete. El trámite de Dock abre el Museo. El acceso cobra 50, con una excepción antes de la entrega si faltan fondos. Babor recibe la pieza después de que el motor confirme las dos victorias. Se retira una unidad de Devon Parts y se despeja Aqua de Ruta 110. Los dos equipos conservan las especies y niveles aportados y usan movimientos admitidos por el Battle congelado.

`tools/forge/stage_dynamo_route_link.py` integra el paso peatonal desde Portual, los pasos bajo el puente, la salida norte a Malvalona y la puerta de la tienda de bicicletas. El acceso occidental desde Ruta 103 sigue pendiente de su enlace recíproco por Surf. La receta de despliegue privado conserva esa conexión desactivada hasta que se verifique. El combate del rival, los encuentros, los servicios secundarios, la MT de Ladrón, la entrevista, la música propia del Museo y de Ruta 110 y el gimnasio quedan pendientes.

La prueba de campaña abre Continue con una partida desechable preparada para Portual. Desde el Astillero usa los controles habituales para pagar, vencer a ambos reclutas, entregar las piezas y guardar fuera del Museo. En otro proceso recarga la entrega, cruza a pie los dos pasos inferiores de Ruta 110, entra en Malvalona y recibe la Mach Bike de Rydel. Se verificó también la edición y el empaquetado del proyecto con Studio y CLI.

El complemento ya recibido se conserva para los siguientes incrementos. El procedimiento de empaquetado incluye ahora los directorios de animación de los tilesets seleccionados y las dependencias de verificación de los eventos de entrenador y objetos de campo.

### Preparar el complemento autorizado

El propietario puede ejecutarlo sobre el directorio local y adjuntar los ZIP generados. El empaquetador aplica el inventario y manifiesta el origen y SHA-256 de cada entrada. La salida predeterminada es `%LOCALAPPDATA%\EmeraldForge\m3\owner-input\zip`.

```powershell
& 'C:\Users\PC\.codex\worktrees\em-main\pokeemerald-definitive\tools\windows\Prepare-DynamoSupplement.ps1' -Source 'C:\Users\PC\Desktop\emerald-historic-source'
```

## Incremento de Surf, Acro Bike y mecanismos de campo

Se verificó la conexión recíproca Ruta 103–Ruta 110 con desplazamiento vertical -60 desde el oeste. El circuito costero aprobado tiene una disposición global incompatible con ese borde. El manifiesto marca este enlace como `separateView`, conserva las coordenadas y la navegación de ambos extremos y cambia el encuadre con un fundido breve. Los demás enlaces mantienen la comprobación geométrica normal. La receta privada `stage_dynamo_museum.py` retira la antigua referencia unilateral y declara el enlace explícito.

En una partida temporal abierta por Continue, se concedió mediante acceso de desarrollo la quinta medalla y se preparó un Pokémon con Surf. Después se usó el diálogo ordinario de Surf, se cruzó el río, se desmontó en la orilla y se transitó entre las dos rutas en ambos sentidos. La Acro Bike muestra las secuencias del actor aportado al mantener B: caballito y salto repetido. El umbral de 40 ticks es provisional hasta disponer de la implementación de referencia. El dominio reconoce pendientes y barandillas direccionales e impide el acceso incompatible y desmontar en ellas. El salto lateral entre barandillas separadas y la verificación visual en terrenos específicos siguen pendientes. Se comprobó guardar y recargar con la Acro Bike montada y sin conservar el truco. La prueba de capacidad no adelanta el desbloqueo narrativo de Surf.

Forge admite `cellVariants` con una bandera persistente, colisión alternativa y una casilla de atlas por capa. La CLI permite editar la variante y Studio permite editarla, guardar, reabrir y empaquetar. Los ensayos de colisión usan una habitación sintética. Se preparó el mecanismo genérico para los interruptores del gimnasio; sus estados, secuencias eléctricas y recorridos reales quedan pendientes.

`stage_dynamo_rival.py` genera en un proyecto privado tres disparadores y seis equipos condicionales según el avatar y el inicial de la partida. Usa especies y niveles del material aportado con movimientos admitidos por Battle. El paquete actualizado está activo en la distribución local de Windows. Se verificaron la escena, el combate de tres Pokémon, la entrega única de Itemfinder, la vuelta al campo y la recarga. Una prueba de la candidata partió de la entrega guardada a Babor y siguió a pie por Ruta 110, venció al rival y llegó a la tienda de Malvalona. La prueba gráfica usó una partida temporal con Treecko como inicial y el equipo preparado para ganar. El contrato que lee el inicial se comprobó con las tres selecciones. El servicio de búsqueda del Itemfinder permanece pendiente.

### Dependencias concretas del gimnasio y Acro Bike

El complemento aportado contiene geometría, actores y scripts del gimnasio. Faltan `src/field_specials.c` (especiales del interruptor y desactivación), `data/tilesets/secondary/mauville_gym/anim/electric_gates/0.png`, `1.png` y `src/bike.c` (comportamiento de saltos y barandillas). El propietario puede preparar únicamente esas dependencias con el procedimiento existente, sin volver a reunir los 27 mapas:

```powershell
& 'C:\Users\PC\.codex\worktrees\em-main\pokeemerald-definitive\tools\windows\Prepare-DynamoSupplement.ps1' -Source 'C:\Users\PC\Desktop\emerald-historic-source' -FieldDependenciesOnly -Output "$env:LOCALAPPDATA\EmeraldForge\m3\field-owner-input"
```

Los ZIP quedan en `%LOCALAPPDATA%\EmeraldForge\m3\field-owner-input\zip`. El equipo original del líder presenta incompatibilidades con el Battle congelado (Magneton carece de perfil ejecutable y Autodestrucción no tiene la resolución necesaria). La adaptación de equipos, los recorridos del gimnasio y la recompensa de la tercera medalla todavía no se han validado. Continúan asimismo los encuentros, los interiores pendientes, Guardería, intercambios con NPC, actividades secundarias, PokéNav y el uso del Itemfinder. El hito permanece abierto.
