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

La receta privada `tools/forge/stage_dynamo_bike_shop.py` toma la geometría validada y compone la elección de Rydel con el contrato nativo `exchangeItem`. Se comprobó en Godot con el paquete de Forge la primera entrega, el registro desde la Bolsa, el canje, el guardado, la recarga en otro proceso y la devolución de los controles. La CLI valida y empaqueta el proyecto y Studio permite editar, guardar, reabrir y empaquetar una copia. El gráfico adicional del dependiente se prepara con `materialize_route104_actors.py --supplement ZIP --actor MAN_5`. El proyecto y las hojas generadas permanecen en el espacio privado. La tienda queda pendiente de conectar a la campaña normal, y sus manuales y las acrobacias siguen pendientes.

En el Museo, los formularios históricos de cobro y presentación del saldo requieren un contrato de cartera. La entrega a Babor necesita adaptar la retirada de Devon Parts y la continuación tras las dos victorias. Los perfiles ejecutables de Carvanha y Zubat ya pueden utilizarse en entrenadores de Forge con movimientos admitidos y tienen una prueba de turno. Esto todavía no verifica los equipos completos ni la escena. La MT de Ladrón y la entrevista continúan pendientes. En Ruta 110 faltan las ramas del rival y el desbloqueo ligado a la entrega. En el gimnasio de Malvalona siguen pendientes las barreras eléctricas y la verificación de los equipos y la recompensa con Battle congelado. La distribución habitual todavía contiene el tramo validado hasta el Astillero.

El complemento ya recibido se conserva para los siguientes incrementos. El procedimiento de empaquetado incluye ahora los directorios de animación de los tilesets seleccionados y las dependencias de verificación de los eventos de entrenador y objetos de campo.

### Preparar el complemento autorizado

El propietario puede ejecutarlo sobre el directorio local y adjuntar los ZIP generados. El empaquetador aplica el inventario y manifiesta el origen y SHA-256 de cada entrada. La salida predeterminada es `%LOCALAPPDATA%\EmeraldForge\m3\owner-input\zip`.

```powershell
& 'C:\Users\PC\.codex\worktrees\em-main\pokeemerald-definitive\tools\windows\Prepare-DynamoSupplement.ps1' -Source 'C:\Users\PC\Desktop\emerald-historic-source'
```
