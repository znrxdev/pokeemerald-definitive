# Hito 02 · Recursos locales y cobertura

Inventario de metadatos sobre la base de campaña de `31f4458`. La copia histórica local `e3ecd96adac04644015918cc891cd3261617b74e` incluye los 46 mapas de la tabla. Se verificó la presencia y tamaño no nulo de cada mapa, guion, plano, borde y recursos estáticos de los 17 tilesets. Cada plano ocupa dos bytes por casilla. La revisión pública de contraste es [pret/pokeemerald](https://github.com/pret/pokeemerald/tree/6794a61d4d2d1efdc5a8002bd0fd05ac2a06f516). Mantener separadas las revisiones y sus permisos.

## Qué se puede reutilizar

- El subconjunto `content/original` carece de 271 rutas únicas de este conjunto de entradas. La copia histórica tiene esas entradas. `content/original-committed` solo aporta gráficos. La preparación `.artifacts/gym-source/source` del hito anterior solo contiene el mapa del gimnasio de Férrica.
- El paquete previo de Ruta 104 y los proyectos `Route104Campaign`, `RustboroGym`, `RustboroServices` y `RustboroWorkshopCampaign` son puntos de integración. En `src/Emerald.Godot/Imported` figuran Férrica, las dos plantas de Flat1 y la planta baja del centro, además de extensiones. Revisar la identidad del interior antes de conectarlo.
- En `data/generated` ya existen `trainer-metadata-campaign.json`, `trainer-metadata-complete.json`, `trainer-parties.json`, `trainer-rewards.json`, `wild-species.json` y `move-machines.json`. Contrastar los identificadores con `src/data/trainers.party` y `src/data/wild_encounters.json` de la fuente autorizada. La presencia de una especie en un catálogo no garantiza su encuentro ni su presentación en combate.

## Entradas por mapa

La columna **Faltan** indica exclusivamente ausencias en el subconjunto `content/original`. M y E corresponden a `data/maps/<Mapa>/map.json` y `scripts.inc`. F y B corresponden a `data/layouts/<Plano>/map.bin` y `border.bin`. Los archivos adicionales de cada pareja de tilesets figuran más abajo. El guion largo indica que la comparación no detectó ausencias en esa columna.

Las dos últimas columnas señalan identificadores sin coincidencia literal en los catálogos de actores `Actors*/catalog.json` y `campaign-actors/catalog.json`, o en los manifiestos de audio `Audio*/manifest.json` y `campaign-music/catalog.json` de Godot. Se omite el prefijo `OBJ_EVENT_GFX_`. Revisar por separado actores dinámicos, árboles de bayas, recursos compartidos y pistas con alias. Esta comprobación estática no certifica el renderizado ni la ejecución de guiones.

| Mapa | Tamaño | Plano | Tilesets | Faltan | Música por resolver | Actores por resolver |
|---|---|---|---|---|---|---|
| DewfordTown | 20 × 20 | DewfordTown | General / Dewford | MEFB | MUS_DEWFORD | MR_BRINEYS_BOAT |
| DewfordTown_Gym | 18 × 28 | DewfordTown_Gym | Building / DewfordGym | MEFB | — | BLACK_BELT, BRAWLY, SAILOR |
| DewfordTown_Hall | 17 × 9 | DewfordTown_Hall | Building / GenericBuilding | MEFB | MUS_DEWFORD | PSYCHIC_M |
| DewfordTown_House1 | 10 × 8 | House3 | Building / GenericBuilding | MEFB | MUS_DEWFORD | WOMAN_3, ZIGZAGOON_2 |
| DewfordTown_House2 | 10 × 9 | House4 | Building / GenericBuilding | MEFB | MUS_DEWFORD | — |
| DewfordTown_PokemonCenter_1F | 14 × 9 | PokemonCenter_1F | Building / PokemonCenter | ME | — | — |
| DewfordTown_PokemonCenter_2F | 14 × 10 | PokemonCenter_2F | Building / PokemonCenter | MEFB | — | MYSTERY_GIFT_MAN, TEALA |
| GraniteCave_1F | 42 × 15 | GraniteCave_1F | General / Cave | MEFB | — | HIKER |
| GraniteCave_B1F | 32 × 26 | GraniteCave_B1F | General / Cave | MEFB | — | — |
| GraniteCave_B2F | 32 × 26 | GraniteCave_B2F | General / Cave | MEFB | — | BREAKABLE_ROCK |
| GraniteCave_StevensRoom | 15 × 14 | GraniteCave_StevensRoom | General / Cave | MEFB | — | STEVEN |
| PetalburgWoods | 48 × 44 | PetalburgWoods | General / Rustboro | MEFB | — | — |
| Route104 | 40 × 80 | Route104 | General / Rustboro | MEFB | — | BERRY_TREE, MR_BRINEYS_BOAT, VAR_0 |
| Route104_MrBrineysHouse | 12 × 9 | Route104_MrBrineysHouse | Building / GenericBuilding | MEFB | — | — |
| Route104_PrettyPetalFlowerShop | 15 × 9 | Route104_PrettyPetalFlowerShop | Building / PrettyPetalFlowerShop | MEFB | — | — |
| Route105 | 40 × 80 | Route105 | General / Dewford | MEFB | — | HIKER, MAN_5, SWIMMER_F, SWIMMER_M |
| Route106 | 80 × 20 | Route106 | General / Dewford | MEFB | — | SWIMMER_F, SWIMMER_M |
| Route107 | 60 × 20 | Route107 | General / Dewford | MEFB | — | SWIMMER_F, SWIMMER_M, TUBER_M_SWIMMING |
| Route108 | 60 × 20 | Route108 | General / Slateport | MEFB | — | SAILOR, SWIMMER_F, SWIMMER_M |
| Route109 | 40 × 63 | Route109 | General / Slateport | MEFB | — | MAN_5, MR_BRINEYS_BOAT, OLD_MAN, SAILOR, SWIMMER_F, SWIMMER_M, TUBER_F, TUBER_M, ZIGZAGOON_2 |
| Route109_SeashoreHouse | 15 × 10 | Route109_SeashoreHouse | Building / SeashoreHouse | MEFB | MUS_DEWFORD | BEAUTY, SAILOR, TUBER_M |
| Route115 | 40 × 80 | Route115 | General / Fallarbor | MEFB | — | BERRY_TREE, BLACK_BELT, BREAKABLE_ROCK, RUNNING_TRIATHLETE_F |
| Route116 | 100 × 20 | Route116 | General / Rustboro | MEFB | — | BERRY_TREE, BLACK_BELT, HIKER |
| Route116_TunnelersRestHouse | 10 × 9 | Route116_TunnelersRestHouse | Building / GenericBuilding | MEFB | — | — |
| RustboroCity | 40 × 60 | RustboroCity | General / Rustboro | E | — | VAR_0 |
| RustboroCity_CuttersHouse | 11 × 9 | RustboroCity_CuttersHouse | Building / GenericBuilding | MEFB | — | — |
| RustboroCity_DevonCorp_1F | 19 × 9 | RustboroCity_DevonCorp_1F | Building / Facility | MEFB | — | WOMAN_3 |
| RustboroCity_DevonCorp_2F | 19 × 9 | RustboroCity_DevonCorp_2F | General / Facility | MEFB | — | — |
| RustboroCity_DevonCorp_3F | 19 × 9 | RustboroCity_DevonCorp_3F | Building / Facility | MEFB | — | — |
| RustboroCity_Flat1_1F | 14 × 8 | RustboroCity_Flat1_1F | Building / GenericBuilding | — | — | — |
| RustboroCity_Flat1_2F | 14 × 8 | RustboroCity_Flat1_2F | Building / GenericBuilding | — | — | — |
| RustboroCity_Flat2_1F | 14 × 9 | RustboroCity_Flat2_1F | Building / GenericBuilding | MEFB | — | OLD_WOMAN, SKITTY |
| RustboroCity_Flat2_2F | 14 × 9 | RustboroCity_Flat2_2F | Building / GenericBuilding | MEFB | — | OLD_MAN |
| RustboroCity_Flat2_3F | 14 × 9 | RustboroCity_Flat2_3F | Building / GenericBuilding | MEFB | — | WOMAN_1 |
| RustboroCity_Gym | 11 × 20 | RustboroCity_Gym | Building / RustboroGym | MEFB | — | HIKER, ROXANNE |
| RustboroCity_House1 | 13 × 8 | RustboroCity_House1 | Building / GenericBuilding | MEFB | — | CAMPER, HIKER |
| RustboroCity_House2 | 12 × 9 | RustboroCity_House | Building / GenericBuilding | MEFB | — | — |
| RustboroCity_House3 | 12 × 9 | RustboroCity_House | Building / GenericBuilding | MEFB | — | OLD_MAN, OLD_WOMAN, PIKACHU |
| RustboroCity_Mart | 11 × 8 | Mart | Building / Shop | ME | — | — |
| RustboroCity_PokemonCenter_1F | 14 × 9 | PokemonCenter_1F | Building / PokemonCenter | — | — | — |
| RustboroCity_PokemonCenter_2F | 14 × 10 | PokemonCenter_2F | Building / PokemonCenter | MEFB | — | MYSTERY_GIFT_MAN, TEALA |
| RustboroCity_PokemonSchool | 12 × 11 | RustboroCity_PokemonSchool | Building / PokemonSchool | MEFB | MUS_SCHOOL | GAMEBOY_KID |
| RusturfTunnel | 36 × 24 | RusturfTunnel | General / RusturfTunnel | MEFB | — | BLACK_BELT, BREAKABLE_ROCK, HIKER |
| SlateportCity | 40 × 60 | SlateportCity | General / Slateport | MEFB | MUS_SLATEPORT | AQUA_MEMBER_F, CAMERAMAN, COOK, MAN_5, OLD_WOMAN, REPORTER_F, SAILOR |
| SlateportCity_SternsShipyard_1F | 21 × 15 | SlateportCity_SternsShipyard_1F | General / Facility | MEFB | MUS_SLATEPORT | — |
| SlateportCity_SternsShipyard_2F | 17 × 15 | SlateportCity_SternsShipyard_2F | General / Facility | MEFB | MUS_SLATEPORT | — |

## Archivos de tileset

Cada carpeta bajo `data/tilesets/` aporta `tiles.png`, `metatiles.bin`, `metatile_attributes.bin` y las paletas declaradas en `src/data/tilesets/graphics.h`. El importador usa los bancos 0 a 5 del primario y 6 a 12 del secundario. Esta tabla identifica las ausencias en `content/original` mediante rutas relativas a cada carpeta.

| Símbolo sin gTileset_ | Carpeta | Faltan en el subconjunto |
|---|---|---|
| General | primary/general | — |
| Dewford | secondary/dewford | tiles.png, metatiles.bin, metatile_attributes.bin, palettes/06.pal, palettes/07.pal, palettes/08.pal, palettes/09.pal, palettes/10.pal, palettes/11.pal, palettes/12.pal |
| Building | primary/building | — |
| DewfordGym | secondary/dewford_gym | tiles.png, metatiles.bin, metatile_attributes.bin, palettes/06.pal, palettes/07.pal, palettes/08.pal, palettes/09.pal, palettes/10.pal, palettes/11.pal, palettes/12.pal |
| GenericBuilding | secondary/generic_building | — |
| PokemonCenter | secondary/pokemon_center | — |
| Cave | secondary/cave | tiles.png, metatiles.bin, metatile_attributes.bin, palettes/06.pal, palettes/07.pal, palettes/08.pal, palettes/09.pal, palettes/10.pal, palettes/11.pal, palettes/12.pal |
| Rustboro | secondary/rustboro | — |
| PrettyPetalFlowerShop | secondary/pretty_petal_flower_shop | tiles.png, metatiles.bin, metatile_attributes.bin, palettes/06.pal, palettes/07.pal, palettes/08.pal, palettes/09.pal, palettes/10.pal, palettes/11.pal, palettes/12.pal |
| Slateport | secondary/slateport | tiles.png, metatiles.bin, metatile_attributes.bin, palettes/06.pal, palettes/07.pal, palettes/08.pal, palettes/09.pal, palettes/10.pal, palettes/11.pal, palettes/12.pal |
| SeashoreHouse | secondary/seashore_house | tiles.png, metatiles.bin, metatile_attributes.bin, palettes/06.pal, palettes/07.pal, palettes/08.pal, palettes/09.pal, palettes/10.pal, palettes/11.pal, palettes/12.pal |
| Fallarbor | secondary/fallarbor | tiles.png, metatiles.bin, metatile_attributes.bin, palettes/06.pal, palettes/07.pal, palettes/08.pal, palettes/09.pal, palettes/10.pal, palettes/11.pal, palettes/12.pal |
| Facility | secondary/facility | tiles.png, metatiles.bin, metatile_attributes.bin, palettes/06.pal, palettes/07.pal, palettes/08.pal, palettes/09.pal, palettes/10.pal, palettes/11.pal, palettes/12.pal |
| RustboroGym | secondary/rustboro_gym | tiles.png, metatiles.bin, metatile_attributes.bin, palettes/06.pal, palettes/07.pal, palettes/08.pal, palettes/09.pal, palettes/10.pal, palettes/11.pal, palettes/12.pal |
| Shop | secondary/shop | — |
| PokemonSchool | secondary/pokemon_school | tiles.png, metatiles.bin, metatile_attributes.bin, palettes/06.pal, palettes/07.pal, palettes/08.pal, palettes/09.pal, palettes/10.pal, palettes/11.pal, palettes/12.pal |
| RusturfTunnel | secondary/rusturf_tunnel | tiles.png, metatiles.bin, metatile_attributes.bin, palettes/06.pal, palettes/07.pal, palettes/08.pal, palettes/09.pal, palettes/10.pal, palettes/11.pal, palettes/12.pal |

## Paquetes ZIP privados del propietario

Ejecutar desde la raíz del checkout con Python 3.10 o superior y el SDK de .NET de la guía. Usa una carpeta de destino nueva, separada de la fuente, del repositorio y de la distribución. El proceso es local y no envía archivos. Revisa los permisos de los materiales y la lista de archivos de `manifest.json` antes de compartir las partes.

```powershell
$Source = Read-Host 'Raíz del material autorizado'
$Output = Join-Path $env:LOCALAPPDATA 'EmeraldForge\Milestone02'
python -B tools/forge/package_local_maps.py --source "$Source" --inventory docs/development/knuckle-resources.md --output "$Output" --include-sources --include-intermediates --max-mib 64
```

- `--include-sources` incluye las entradas de los mapas seleccionados y las dependencias registradas por los importadores durante esta ejecución. `--include-intermediates` ejecuta la preparación y añade las etapas validadas. Se puede elegir una opción o ambas. Los productos intermedios también pueden contener material sujeto a permisos.
- `--map NOMBRE` se puede repetir. Sin filtros se usan todas las filas. Para otra selección de proyecto usa `--inventory` con las mismas dos tablas de mapas y tilesets. `--revision ETIQUETA` permite indicar una revisión de origen externa. Por defecto se registra el HEAD local cuando existe, o `unversioned`. Las huellas reflejan los bytes reales incluidos, incluso si hay cambios locales.
- Con fuentes activadas, repite `--extra RUTA_RELATIVA` para dependencias adicionales, por ejemplo un archivo de entrenadores, una tabla de encuentros, un diálogo compartido, una animación o una carpeta de música autorizada. La selección de una carpeta incluye los archivos de formatos admitidos de sus subdirectorios. Evita elegir directorios amplios. Los recursos que los importadores no registren requieren selección expresa. Se excluyen rutas ocultas y se rechazan enlaces y rutas externas.
- La carpeta `zip` contiene las únicas partes que se adjuntan, desde `forge-001.zip` hasta la última. Cada una es un ZIP independiente. Se comprueba el tamaño final y el CRC de las entradas. `--max-mib` permite de 1 a 1024 MiB. Si una entrada necesita fragmentarse, concatena sus fragmentos binarios siguiendo `parts` en el manifiesto y verifica el SHA-256 del archivo reconstruido. El propio índice está en el último ZIP o, si excede el límite, en `_chunks/manifest.json.NNNNN` por orden numérico.
- En la raíz quedan las copias de `manifest.json` y `report.json`, las huellas de los ZIP en `SHA256SUMS` y, si se importó, el directorio `work`. El manifiesto cubre cada archivo de carga, incluidos sus fragmentos. El informe también queda dentro de los ZIP. No adjuntes `work` ni `pending`.
- El código 0 indica preparación completa para las opciones elegidas. Con código 1 y carpeta `zip` hay resultados parciales y diagnósticos. Sin carpeta `zip` no se completó el empaquetado. Usa otro destino nuevo al reintentar. La validación del paquete no acredita que la historia esté enlazada en el juego.
- Prueba independiente con Pillow instalado y las herramientas del proyecto mediante `python -B -m unittest discover -s tools/forge -p "test_*local_maps.py" -v`.

## Preparación local para material propio o autorizado

Desde la raíz del checkout, proporciona el directorio que contiene `data`, `src`, `include` y `asm`. Requiere Python 3.10 o superior y el SDK de .NET indicado en la guía. Elige una salida nueva fuera de Git y de la fuente. Las rutas con espacios se pasan como argumentos independientes.

```powershell
$Source = Read-Host 'Directorio de material autorizado'
$Output = Join-Path $env:LOCALAPPDATA ("EmeraldForge/Local/" + [guid]::NewGuid().ToString("N"))
python -B tools/forge/prepare_local_maps.py --source "$Source" --output "$Output" --check
if ($LASTEXITCODE) { throw 'Revisa las rutas indicadas' }
python -B tools/forge/prepare_local_maps.py --source "$Source" --output "$Output"
```

La selección predeterminada usa ambas tablas de este documento. Se puede repetir `--map NOMBRE` en las dos invocaciones para limitar el trabajo. Mantén nombres, tamaños y rutas de las tablas sincronizados con la revisión elegida. El comando de comprobación revisa las entradas estáticas, identidad, tamaño de plano y pares de tilesets. Los importadores comprueban las dependencias adicionales durante la conversión.

La ejecución completa compila las tres CLI en Release. Escribe el catálogo independiente en `catalogue`, los documentos de eventos y callbacks bajo `events/<nombre>`, el proyecto editable en `projects/combined/project.json` y el paquete en `packages/combined/forge-package.json`. Abre el proyecto en Studio. Si la conversión conjunta falla, se intentan proyectos individuales y se mantiene el estado de fallo. Los proyectos individuales pierden las conexiones externas. El informe `report.json` identifica cada fallo por etapa y conserva las huellas. Cada salida contiene una exclusión local de Git.

Un código de salida cero certifica la preparación del conjunto seleccionado. La conversión de Forge conserva geometría, terreno, colisiones y enlaces internos admitidos. Los documentos de eventos son independientes. Su validación estática no los enlaza a la campaña ni instala actores, audio, transportes o recompensas. La distribución y la partida quedan al margen. Antes de integrar hay que autorizar los recursos, completar los enlaces y probar las escenas en el juego. Para probar los importadores sin recursos comerciales, ejecutar `python -B tools/forge/test_prepare_local_maps.py` con Pillow disponible.

## Diagnóstico manual de una etapa

1. Usar una raíz externa sin mezclar revisiones. Conservar `data/layouts/layouts.json`, `src/data/tilesets/{headers,graphics,metatiles}.h`, `src/graphics.c`, `src/tileset_anims.c`, `include/fieldmap.h`, `include/global.fieldmap.h` e `include/constants/metatile_behaviors.h`. Mantener las imágenes de animación referenciadas, las macros de `asm/macros/event.inc`, los guiones comunes en `data/scripts/` y las constantes compartidas. Verificar los archivos por mapa y tileset anteriores. La raíz recortada de un incremento anterior puede necesitar la tabla de layouts completa.
2. Desde el checkout, con `$Source` apuntando a la raíz autorizada y `$Map` al nombre de la primera columna, crear una salida aislada por ejecución. Estas herramientas ya existen.

```powershell
$Scratch = Join-Path $env:TEMP ([guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $Scratch | Out-Null
dotnet run --project tools/Emerald.MapImport.Cli -- $Source $Map "$Scratch/map" --timed-source-animations
if ($LASTEXITCODE) { throw 'Map import failed' }
dotnet run --project tools/Emerald.EventImport.Cli -- map-callbacks $Source $Map "$Scratch/callbacks.json"
if ($LASTEXITCODE) { throw 'Map callbacks failed' }
dotnet run --project tools/Emerald.EventImport.Cli -- $Source "$Scratch/events.json" $Map --timed-movement --require-executable
if ($LASTEXITCODE) { throw 'Check unsupported events' }
```

3. Revisar los hashes en `manifest.json`, el atlas, los callbacks de animación y sus transferencias. Un fallo por un comando o temporización desconocidos requiere revisar el adaptador. Evitar habilitar huecos silenciosos. Una compilación válida del evento aún requiere verificar entrada, continuación y salida.
4. Para los actores, comprobar punteros, metadatos, tablas de fotogramas, animaciones y paletas bajo `src/data/object_events/`. Por ejemplo, se verificó la presencia local de `graphics/object_events/pics/misc/mr_brineys_boat.png`, `people/steven.png` y `people/gym_leaders/brawly.png` bajo la misma raíz de imágenes. La pista `sound/songs/midi/mus_dewford.mid` también existe. Faltan resolver su presentación, banco de instrumentos, bucle y registro en los catálogos. Un primer fotograma no verifica movimiento.
5. Mantener la salida local hasta comprobar los permisos. Para mapas ya registrados en un catálogo local validado usar `forge project adapt-campaign MAP --legacy CHECKOUT --output NEW_FOLDER`, editar condiciones, eventos, destinos y recompensas en Forge y validar la receta en una salida separada. Verificar en escritorio privado el recorrido por cada frontera, la vuelta, la recarga y el acceso narrativo. No se importaron recursos nuevos durante esta inspección.
