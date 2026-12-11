# Ruta 104 y Petalburg Woods

`project.json` conserva los mapas, las capas, la elevación y las puertas de Ruta 104, Petalburg Woods, la casa de Mr. Briney y la floristería. Ruta 104 tiene una sola identidad de mapa. La distribución local abre el paquete independiente con `Jugar-Ruta104.cmd`.

El proyecto conserva las tablas terrestres de 12 entradas, la tabla de Surf de Ruta 104 con cinco entradas, las dos aproximaciones al encuentro de Aqua y sus recompensas. El puente usa `bridgeDeck` en las 38 casillas históricas de elevación 3. Diez actores aplican sus patrones ambientales. Los entrenadores por visión conservan sus direcciones iniciales y radios. Los dos exteriores y los dos interiores usan sus pistas de campaña.

Quedan pendientes el combate doble de Gina y Mia, la pesca, las revanchas y el evento de la florista de White Herb. La florista aparece en la fuente después de conocer a la dueña de la tienda y obtener la tercera medalla. El montaje exterior se decide con la propuesta de Estuary Trail. [Propuesta de enlaces](../../../../docs/route104-topology.md)

## Arte local y paquete

Los atlas locales se regeneran desde una copia autorizada de la revisión histórica `e3ecd96adac04644015918cc891cd3261617b74e` y se mantienen fuera de Git. El materializador usa la CLI de la rama actual y coteja la geometría y los recursos gráficos antes de copiar los atlas. Ejecuta desde la raíz del repositorio.

```powershell
$sourceBundle = 'C:/ruta/a/la/copia/historica'
./content/authored/maps/Route104Campaign/materialize.ps1 -SourceBundle $sourceBundle
$project = 'content/authored/maps/Route104Campaign/project.json'
$forge = 'build/forge-studio/windows-x64/cli/forge.exe'
& $forge world validate --project $project
& $forge content build --project $project --output '.artifacts/route104-local'
```
