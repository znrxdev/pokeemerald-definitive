# Compilar y validar en Windows

Usa un SDK estable de .NET 10 y el runtime x64 de .NET 8. `global.json` selecciona el SDK 10.0 más reciente instalado a partir de 10.0.100. El proyecto mantiene `net8.0` como destino y C# 14 como versión del lenguaje. El editor y las plantillas para el host son Godot 4.7.2 **.NET**. La restauración utiliza NuGet.org. [Selección del SDK](https://learn.microsoft.com/dotnet/core/tools/global-json) · [Godot .NET 4.7.2](https://github.com/godotengine/godot-builds/releases/tag/4.7.2-stable)

### Alcance de la validación

Elige la comprobación por el comportamiento afectado. Para documentación, revisa el diff, los enlaces y los ejemplos modificados. Para C#, compila el proyecto afectado y acota xUnit con `--filter` cuando baste. Amplía a sus consumidores si cambia un contrato compartido. Para contenido nativo, valida y recompila el paquete afectado y prueba el recorrido con el juego vigente si puede cargar ese contrato. Usa headless para importación y arranque, y el [lanzador privado](#pruebas-gráficas-automatizadas) para interacción y presentación. Exporta una candidata cuando cambie un producto distribuido o cuando la comprobación dependa del ejecutable, el PCK o la instalación. Reutiliza verificaciones cuyas entradas relevantes sigan siendo las mismas.

Para una comprobación de toda la solución, ejecuta desde la raíz estos comandos después de revisar los corpus. La compilación restaura sus dependencias.

```powershell
dotnet build PokemonEmeraldDefinitive.slnx -c Release
dotnet test PokemonEmeraldDefinitive.slnx -c Release --no-build
```

`Core`, `Battle` y `Application` tienen proyectos xUnit. Antes de compilarlos en un checkout selectivo o ejecutar la solución completa, verifica las entradas de sus `.csproj`.

- **Battle.** El proyecto copia `battle-damage-vectors.jsonl`, `battle-accuracy-vectors.jsonl` y `active-capture-067.json` desde `tests/Emerald.Battle.Tests/fixtures/`. También usa casos de `Corpus/` y los catálogos embebidos del motor en `data/generated/`.
- **Application.** El proyecto copia mapas, eventos y fixtures desde `src/Emerald.Godot`, además de `tests/fixtures/forge/survey-garden/` y sus propios `Corpus/` y `Fixtures/GameSave/`. Revisa las entradas del caso si falta un recurso local.
- **Arneses de consola.** Se ejecutan mediante `dotnet run` con las entradas que indique cada recorrido. Por ejemplo, [MapImport.Tests](docs/development/map-import-audit.md#herramientas) recibe una raíz de fuentes locales y una ruta de salida nueva. Usa entradas sintéticas para aislar el formato y contenido integrado cuando la prueba dependa de navegación o progresión.

## Godot y distribución local

Abre `src/Emerald.Godot/project.godot` con la edición .NET del editor y ejecuta el proyecto con F5. La escena principal `BootHost.tscn` inicia el frontend. `BootHost` prepara la partida, `OverworldSessionOwner` mantiene la sesión y `TraversalHost` presenta la exploración. El flujo habitual usa .NET y Godot. Python ejecuta las pruebas privadas y algunos importadores locales. La compilación nativa con MinGW-w64 se usa al regenerar los recursos que lo requieren, como los WAV históricos. Usa los datos, las escenas, los catálogos, los mapas y los recursos correspondientes a la versión existente. Si un checkout selectivo carece de archivos que ya están versionados, identifica las rutas que requiere el host.

La distribución de desarrollo se abre con `build/windows-x64/PokemonEmeraldDefinitive.exe`. Conserva juntos el ejecutable, el `.pck` y la carpeta `data_Emerald.Godot_windows_x86_64`. El inicio habitual usa las partidas de Godot en `user://saves`.

Para depurar el código fuente con Visual Studio, configura el perfil con sus propios guardados y preferencias. [Perfil de Godot aislado](docs/development/README.md#depurar-desde-visual-studio)

### Pruebas gráficas automatizadas

Ejecuta los recorridos gráficos mediante el lanzador privado desde la raíz. Este ejemplo prueba una partida nueva en la distribución Windows. Los argumentos después de `--` seleccionan el recorrido que ejecuta el propio juego.

```powershell
python -B tools/run_private_godot.py --executable build/windows-x64/PokemonEmeraldDefinitive.exe --finish-session -- --new-game-validation=opening --player-identity-seed=1
```

Para probar desde el proyecto, pasa el ejecutable principal de Godot .NET y añade `--project src/Emerald.Godot` antes de `--`. El lanzador incorpora `--audio-driver Dummy`, abre el proceso en un escritorio Win32 propio y mantiene activa la sesión del usuario. Las pulsaciones se simulan dentro de Godot y las imágenes que produce el recorrido proceden de su viewport.

La salida indica el directorio temporal con logs y capturas internas. Los guardados y preferencias de prueba se crean fuera del repositorio, en el volumen NTFS local. Para comprobar una recarga en otro proceso, usa `--session` con el identificador impreso en la primera ejecución. Agotado `--timeout`, el lanzador cierra su proceso y devuelve el código 124. [Escritorios Win32](https://learn.microsoft.com/en-us/windows/win32/winstation/desktops) · [Argumentos de Godot](https://docs.godotengine.org/en/stable/tutorials/editor/command_line_tutorial.html)

### Exportación local

Para preparar la distribución local, instala para el editor las plantillas de Godot .NET 4.7.2 y usa el preset `Windows x64` desde un checkout completo. El editor debe haber importado los recursos del proyecto.

Para jugar desde el editor, copia los directorios locales `campaign-actors` y `campaign-music` de la distribución junto a `project.godot`. Coloca un archivo vacío `.gdignore` dentro de cada copia antes de importar. Ambos catálogos se cargan desde disco. En una distribución nueva deben acompañar al ejecutable. Consulta las instrucciones de Ruta 104 para regenerarlos.

El gimnasio de Rustboro requiere el atlas local de 11 × 20 casillas. Para recuperarlo en otro checkout, compila primero `tools/Emerald.MapImport.Cli` y `tools/Emerald.Forge.Cli`. Ejecuta `python -B tools/forge/materialize_stone_gym.py` desde la raíz con Python 3.12 y la revisión histórica disponible localmente. El script comprueba la huella del atlas existente o lo genera sin descargar fuentes. El PNG permanece fuera de Git.

Prepara la [campaña de Hoenn](docs/development/data-driven.md) antes de importar y exportar. Cuando cambien sus fuentes o falte el paquete, el primer comando regenera los atlas locales que falten, valida las referencias históricas y deja la campaña compilada en `src/Emerald.Godot/NativeCampaign`. Si falla, la salida válida anterior sigue en su sitio. Exporta en un directorio privado nuevo y reúne allí el ejecutable, el PCK, los ensamblados y los catálogos auxiliares que requiera la revisión. Conserva la instalación vigente hasta comprobar la candidata.

```powershell
dotnet run --project tools/Emerald.Forge.Cli -- campaign build --project content/authored/hoenn.json --legacy . --output src/Emerald.Godot/NativeCampaign
if ($LASTEXITCODE) { throw 'Revisa los diagnósticos de Forge antes de exportar.' }
& $env:EMERALD_GODOT_EXE --headless --editor --import --path src/Emerald.Godot
if ($LASTEXITCODE) { throw 'Revisa la importación de Godot antes de exportar.' }
$buildDirectory = Join-Path $env:LOCALAPPDATA ('EmeraldDev/candidates/game-' + [guid]::NewGuid())
New-Item -ItemType Directory -Force -Path $buildDirectory | Out-Null
$buildExe = Join-Path $buildDirectory 'PokemonEmeraldDefinitive.exe'
& $env:EMERALD_GODOT_EXE --headless --path src/Emerald.Godot --export-release 'Windows x64' $buildExe
if ($LASTEXITCODE -or -not (Test-Path -LiteralPath $buildExe)) { throw 'Revisa la exportación de Windows.' }
Copy-Item -LiteralPath 'tools/windows/Jugar-desarrollo.cmd' -Destination $buildDirectory
Copy-Item -LiteralPath 'tools/windows/Jugar-Forge.cmd' -Destination $buildDirectory
```

En el ejecutable habitual, **OPTION → Enter Code** acepta `DEVMODE` durante el proceso actual. **DEV OPTIONS** en la pausa y **F10** abren las herramientas sobre la partida activa. **System → Disable Developer Mode** retira el acceso. El frontend acepta las preferencias anteriores y omite la propiedad histórica de desbloqueo.

**Scenarios** permite abrir un escenario de forma explícita y conserva en memoria la campaña activa. Cada escenario usa su propia ranura en `user://developer/saves` y sus preferencias en `user://developer/config`. Si se pasan directorios explícitos, crea allí un subdirectorio `developer`. El lanzador `Jugar-desarrollo.cmd` inicia el selector con `--developer-mode`. Los recorridos automáticos usan los directorios temporales del lanzador privado.

Usa `.artifacts/` para herramientas, logs y pruebas de componentes. Revisa el permiso de redistribución de forma independiente del arranque local. [Continuidad](docs/continuity/2026-11-28/README.md) · [Procedencia](docs/licenses/ASSET-PROVENANCE.md) · [Exportación por terminal](https://docs.godotengine.org/en/stable/tutorials/editor/command_line_tutorial.html)

### Cierre de entregas

Integra en `main` después de validar el cambio y sus consumidores afectados. Cuando cambie un producto distribuido, valida la candidata antes de instalarla en `build/windows-x64` o `build/forge-studio/windows-x64`. Studio se valida y despliega con `cli`. La instalación local y un eventual push son pasos distintos del commit de integración.

Los instaladores locales dejan la distribución desplazada en `.artifacts/pending-distributions/game` o `studio`. Una entrega pendiente bloquea la siguiente. Conserva la versión anterior hasta validar los ejecutables instalados. Si falla la prueba, recupera la distribución desplazada y guarda el diagnóstico.

Después de validar y cerrar todos los procesos, ejecuta `./tools/windows/Complete-ValidatedDeployment.ps1 -WhatIf` y después `./tools/windows/Complete-ValidatedDeployment.ps1`. Solo rota los productos presentes hacia `.artifacts/rollback`. Verifica la huella del respaldo anterior y se detiene si encuentra cambios, enlaces, partidas o proyectos. Elimina al cerrar la tarea los directorios de exportación y compilaciones privadas que creaste y ya no se usan. Comprueba el presupuesto de 2 GiB en reposo.

Usa `--finish-session` antes del separador `--` de `tools/run_private_godot.py` en el último recorrido, también para pruebas de un solo paso. En una recarga conserva el identificador con `--session`. Un cierre satisfactorio retira los datos temporales de esa sesión y deja sus informes y capturas para seleccionar la evidencia pertinente. Un fallo conserva el diagnóstico y los datos para reproducirlo.

### Paquete local de sprites de combate

El combate muestra por separado el sprite trasero del jugador y el frontal del rival. La distribución incluye ambas vistas de Treecko, Torchic, Mudkip y Marshtomp. El motor admite un catálogo de instalación en `battle-sprites/` junto al ejecutable. La distribución local usa allí las vistas traseras normales de Grovyle, Slakoth, Vigoroth, Slaking, Magikarp, Gyarados, Nincada y Ninjask, a partir de recursos históricos del repositorio.

Para regenerar ese catálogo local, usa `python -B tools/windows/materialize_battle_sprites.py build/windows-x64/battle-sprites` sobre una carpeta nueva o vacía. El script comprueba la procedencia y la huella de los PNG. Revisa los permisos de los recursos antes de compartir una exportación.

Para personalizar una vista, coloca un PNG de 64 × 64 píxeles con transparencia y un `catalog.json` en `user://battle-sprites/`. El perfil del usuario tiene precedencia por especie y vista. El ejemplo registra una vista trasera de Grovyle. Usa `"front"` para la vista del rival, `"female"` para una variante femenina y una entrada con `"Shiny": true` para variocolor.

```json
{
  "Schema": 1,
  "Sprites": [
    {
      "Species": 253, "Direction": "back", "Gender": null, "Shiny": false,
      "Image": "grovyle-back.png", "Provenance": "Fuente, autor y permiso de uso del sprite"
    }
  ]
}
```

La rama nativa histórica enumera `graphics/pokemon/grovyle/back.png` y `normal.pal`, además de `shiny.pal` para la vista variocolor. El catálogo local usa el fotograma ya preparado en RGBA. [Procedencia](docs/licenses/ASSET-PROVENANCE.md)

### Paquete local para megaevolución

El perfil de Mega Manectric usa el identificador de combate `935`, Manectite y el Mega Ring. Coloca el sprite trasero autorizado `935-back.png` de 64 × 64 píxeles con transparencia en `user://battle-forms/`. Puedes añadir `935-front.png` para la vista del rival. Para variocolor, usa `935-back-shiny.png` y `935-front-shiny.png`. Los nombres antiguos `935.png` y `935-shiny.png` identifican únicamente la vista frontal. Guarda `catalog.json` en la misma carpeta con este formato.

```json
{
  "Schema": 1,
  "Forms": [
    { "Form": 935, "Provenance": "Fuente, autor y permiso de uso de los sprites" }
  ]
}
```

Windows resuelve `user://` en `%APPDATA%\Godot\app_userdata\Pokémon Esmeralda · Beta Frontend 003`. Reinicia el juego y prepara un Manectric con la piedra y el anillo desde las opciones de desarrollo. Abre un combate individual, elige **FIGHT**, pulsa la tecla asignada a **SELECT** y confirma un movimiento. La opción requiere la vista trasera de la apariencia actual. El paquete se carga desde el perfil local y la exportación incluye el código y las reglas de combate. [Datos de Manectric](https://github.com/rh-hideout/pokeemerald-expansion/blob/master/src/data/pokemon/species_info/gen_3_families.h) · [Reglas de transformación y piedra](https://github.com/rh-hideout/pokeemerald-expansion/blob/master/src/data/pokemon/form_change_tables.h) · [Orden de acciones](https://github.com/rh-hideout/pokeemerald-expansion/blob/master/include/config/battle.h)

## Emerald Forge Studio y CLI

Abre `build/forge-studio/windows-x64/EmeraldForgeStudio.exe`. Para compilarlo desde el código, abre `src/Emerald.Forge.Studio/project.godot` con Godot .NET 4.7.2. Al exportar con el preset **Windows x64**, elige una carpeta privada nueva. Reúne el ejecutable, el PCK, el directorio de ensamblados y la CLI para comprobar la candidata antes del despliegue.

En Studio, **Open legacy…** recibe la raíz del repositorio. Abre Ruta 101, Petalburg u otro mapa integrado para inspeccionar BG1–BG3, colisión, elevación y entidades. Haz clic sobre una celda para tomar su metatile o búscalo en la paleta. **New project using this tileset…** crea un proyecto local en la carpeta vacía que elijas y conserva la selección. La paleta conserva el atlas de origen y sus IDs de metatile.

**Open project…** abre un `project.json` nativo. Selecciona un mapa y una capa, elige tesela, terreno o altura y pinta. Usa el scroll para ampliar y el botón central para desplazar el lienzo. **Undo**, **Redo**, **Validate** y **Save** operan sobre el mismo proyecto que la CLI. **Build package…** prepara una salida jugable a partir del proyecto guardado. Puedes iniciar Studio desde terminal con `-- --project=<ruta absoluta>` o `-- --legacy=<raíz del checkout>`. **Trainers…** edita las definiciones del proyecto y permite ordenar sus integrantes; **Encounters…** gestiona en cada mapa los slots terrestres, pesos y rangos de nivel inclusivos. Ambos cambios usan la validación compartida de NativeContent antes de aplicarse.

La paleta ofrece **Raw tiles**, **Prefabs** y **Terrain brushes**. Usa **Prefabs** para colocar una huella completa y **Inspect** para moverla, sustituirla o retirarla. En un mapa legado, **Extract prefab…** exporta la región que arrastres, incluidas capas, colisión, elevación y anclajes locales de puertas. Importa la definición en un proyecto con el mismo tileset. **Paint manual overrides** edita el resultado de una composición sin cambiar su definición. **Clear cell overrides** recupera la composición de esa celda.

**Standalone Tree** incluye la punta de la copa, el tronco y la sombra en una huella de 2 × 3. El jugador y su seguidor pueden pasar detrás de la copa. Para una hilera de bosque usa **Left End**, tantos tramos **Middle** como necesites y **Right End**. La vista aislada y la referencia integrada se pueden ampliar por vecino más cercano con `--scale`.

**Pond Water** resuelve el centro, los cuatro lados y las cuatro esquinas exteriores. Al pintar o borrar se recalculan las celdas vecinas. Studio y CLI rechazan la pincelada completa cuando una forma requiere una pieza que el tileset no contiene. Para el estanque de Petalburg, el proyecto usa el banco completo de `content/original` si el paquete local está disponible.

**Sand Path** usa bordes y esquinas de Petalburg. Pinta al menos dos celdas de ancho. El pincel usa el mismo grupo de conexión en Creekside y Orchard para conservar la orilla al cruzar de un mapa a otro.

Selecciona una celda y abre **NPC at selected cell…** para buscar y previsualizar un sprite del catálogo de campaña, definir su posición, orientación, condición de visibilidad y evento. **Events…** edita acciones y ramas, incluido el movimiento por pasos y la orientación o presencia de actores, combates y condiciones por entrenador derrotado. **Step triggers…** dentro de Events permite crear, cambiar y retirar disparadores por coordenada, evento, variable y valor. **Links…** muestra la alineación de bordes y crea conexiones o puertas recíprocas. Seleccionar el anclaje de una casa rellena el origen de la puerta.

La distribución de Studio incluye la CLI en `build/forge-studio/windows-x64/cli/forge.exe`. También puedes compilarla con `dotnet build tools/Emerald.Forge.Cli/Emerald.Forge.Cli.csproj` y usar el ejecutable en `tools/Emerald.Forge.Cli/bin/Debug/net8.0/`. Ejecuta `forge --help` para ver los subcomandos y añade `--json` para consumir sus resultados.

```powershell
$forge = 'build/forge-studio/windows-x64/cli/forge.exe'
$project = '.artifacts/forge/creekside-composition/project.json'
& $forge map inspect MAP_ROUTE101 --legacy . --json
& $forge demo create --legacy . --output .artifacts/forge/creekside-composition
& $forge prefab inspect hoenn-tree --project $project --scale 3 --output .artifacts/tree-preview.png
& $forge map render MAP_RUSTBORO_CITY --legacy . --crop 25,25,4,5 --scale 3 --output .artifacts/tree-reference.png
& $forge map paint-terrain MAP_FORGE_CREEK pond-water --region 15,7,2,3 --project $project --dry-run
& $forge map cell MAP_FORGE_CREEK 3 4 --project $project --json
& $forge map render MAP_FORGE_CREEK --project $project --scale 3 --output .artifacts/creekside-preview.png
& $forge world validate --project $project
& $forge map playtest MAP_FORGE_CREEK --project $project
```

`demo create` prepara los mapas en una carpeta nueva o vacía. `Jugar-Forge.cmd` crea la demostración si hace falta y abre el juego. Usa **Z** con el guía, sigue la senda hacia Orchard Lookout y usa la puerta del taller para ir y volver. Abre **BAG**, **SAVE**, **OPTION** y **DEV OPTIONS** desde la pausa habitual. El paquete arranca mediante `BootHost` con los servicios, el diálogo, la tipografía, las animaciones y el audio de campaña. La geometría revisada usa el ID `forge-creekside-composition` y tiene sus propios guardados y preferencias bajo `developer/saves/forge` y `developer/config/forge`.

Reconstruye el paquete y reinicia el juego para ensayar una edición. `map playtest` abre el mapa seleccionado en su entrada. Al abrir un manifiesto guardado sin `--forge-spawn`, el juego retoma la posición guardada. La sesión Forge permite las herramientas de la partida activa. Los escenarios manuales se abren desde `Jugar-desarrollo.cmd`.

**Creekside Ranger Trial** se abre con `Jugar-Prueba-Nativa.cmd` en la distribución local. Al aparecer junto al estanque, da un paso hacia arriba o primero a la izquierda y después hacia arriba. Confirma el diálogo y el combate. Sigue el camino hacia el este hasta la hierba de Orchard Lookout. La prueba tiene su propio guardado. Consulta los pasos de compilación del paquete y los ejemplos de autoría en el [contrato de campaña nativa](docs/forge-native-campaign.md).

**Ruta 104 y Petalburg Woods** forman parte del recorrido al oeste de Petalburg. También se abren con `Jugar-Ruta104.cmd` en la distribución local. Empiezas en el sur de la ruta con un equipo de prueba y un guardado separado. Sigue el sendero hacia el oeste para encontrar a Cindy cerca de la entrada al bosque. Puedes combatir por ambas entradas de la escena de Aqua, cruzar el puente hacia el norte y guardar sobre el tablero. Los NPC usan sus patrones ambientales y las pistas de la ruta y del bosque se cargan desde `campaign-music/`. La conexión con Petalburg y Rustboro queda pendiente de la aprobación de los enlaces. [Proyecto editable](content/authored/maps/Route104Campaign/README.md) · [Propuesta de conexiones](docs/route104-topology.md)

La distribución local recupera las hojas de campo que necesita ese paquete con `python -B -m tools.windows.materialize_route104_actors <salida>/campaign-actors`. Requiere Pillow y la revisión histórica del repositorio.

#### Música local de la campaña costera

`campaign-music` va junto al ejecutable del juego. Contiene los WAV de `MUS_ROUTE104`, `MUS_PETALBURG_WOODS`, `MUS_DEWFORD`, `MUS_SAILING`, `MUS_ENCOUNTER_AQUA` y `MUS_SLATEPORT`, un catálogo con sus bucles en muestras y la procedencia de las secuencias y los bancos de instrumentos originales. Los interiores de Ruta 104 usan `MUS_PETALBURG` del catálogo de campaña. El pueblo y el Salón de Azuliza usan `MUS_DEWFORD`. Los eventos de transporte y del encuentro de Aqua seleccionan su pista y la restauran al terminar. Regenerar los WAV requiere Python, las fuentes históricas, el renderizador fijado y un `ucrt64/bin` de MinGW-w64 con `gcc`, `g++`, `as`, `objdump` y `objcopy`. El parámetro `--toolchain` apunta a los ejecutables directamente. La distribución utiliza los WAV ya materializados desde la carpeta junto al ejecutable. [Revisión de gba-audio-tools](https://github.com/mudassarzahid/gba-audio-tools/tree/f58aa998d5b65bb7034333b623ce6c50bb1927da)

```powershell
$renderer = 'C:/ruta/gba-audio-tools'
$ucrt64 = 'C:/ruta/msys64/ucrt64/bin'
python -B tools/windows/materialize_route104_music.py build/windows-x64/campaign-music --renderer $renderer --toolchain $ucrt64
& 'build/forge-studio/windows-x64/cli/forge.exe' music list --legacy . --game build/windows-x64/PokemonEmeraldDefinitive.exe --json
```

Usa una carpeta de salida nueva o vacía. `provenance.json` registra la revisión y las huellas de las fuentes, el renderizador y las marcas de bucle. La CLI devuelve las pistas instaladas después de verificar la huella y el formato de cada WAV. Si falta una pista del paquete, restaura la carpeta con su ID original. Revisa los permisos antes de compartir los WAV generados.

### Editar y preparar paquetes

Un disparador de paso puede llamar a un evento nativo al pisar una celda válida con el valor indicado de una variable. En Orchard Lookout aparece un aviso al primer paso sobre la celda `(1,5)`. Se configura con `map apply` o desde **Step triggers…** y se localiza en **Objects** y en el inspector de Studio. El evento puede actualizar la variable para limitarse a la primera visita.

- El documento `project.json` usa `schemaVersion: 1`. Cada mapa tiene teselas por capa, terreno y altura por celda, en orden de izquierda a derecha y de arriba abajo. Las teselas de los atlas tienen 16 × 16 píxeles y se identifican por ID. Un valor nulo deja una celda visual transparente. Las alturas omitidas valen 3.
- `project init` crea un proyecto con un descriptor de tileset y su PNG ya en la carpeta del proyecto. `project from-legacy MAP --legacy . --output CARPETA` parte de un atlas integrado. `project import-legacy MAP... --legacy . --output CARPETA` reúne mapas del catálogo importado en un proyecto nativo, conserva geometría, arte, terreno, colisión, elevación y enlaces internos, y deja los enlaces no recíprocos como unidireccionales. Omite actores, eventos fuente, encuentros y enlaces externos para edición posterior. `map create` añade un mapa a un proyecto existente. `map apply` admite cambios de tamaño, nombre, capas, spawn, actores, eventos, conexiones, portales y una lista `paint` de rectángulos inclusivos. Usa `world apply` para validar ambos extremos de un enlace en una sola operación.
- `actors list --legacy . --json` lista los gráficos de actores disponibles. Usa `campaignGraphics` en un actor nativo para tomar el sprite y sus poses del catálogo del juego. `campaignMusic` selecciona una pista existente por ID. El atlas local incluye el ciclo de flores donde la fuente tiene su programa ejecutable. El resto de los metatiles nuevos usa su imagen de base.
- Los eventos de NPC admiten diálogo, flags, variables, condiciones, orientación y movimiento de actores, visibilidad, ramas por entrenador derrotado, combate de entrenador, entrega de objetos y curación de equipo. Usa páginas de hasta 84 caracteres separadas por `\f` en el texto JSON. El juego divide el texto según su tipografía y sus cuadros de diálogo habituales. El formato admite detección visual de entrenadores y encuentros de Surf. Studio conserva esos datos al aplicar formularios. Los combates dobles, las revanchas, las tiendas y la pesca quedan pendientes.
- `map apply --dry-run` comprueba cambios sin guardarlos. Usa `--expected-hash` con la huella devuelta por `map inspect` para aplicar una operación sobre una revisión concreta. Studio y la CLI detectan cambios en disco antes de guardar.

Ejemplo de parche para `map apply MAP_FORGE_CREEK changes.json --project <ruta>`.

```json
{
  "paint": [
    {
      "from": { "x": 1, "y": 8 },
      "to": { "x": 1, "y": 8 },
      "terrain": "blocked"
    }
  ]
}
```

Para una prueba privada del juego, construye la salida con `content build` y pasa el manifiesto absoluto. El lanzador asigna sus propios guardados y preferencias. Usa `--session` con el identificador de la primera ejecución para probar la recarga en un segundo proceso. Omite `--forge-spawn` para recuperar la posición guardada.

```powershell
& $forge content build --project $project --output .artifacts/forge/creekside-proof
$manifest = (Resolve-Path .artifacts/forge/creekside-proof/forge-package.json).Path
python -B tools/run_private_godot.py --executable build/windows-x64/PokemonEmeraldDefinitive.exe -- --developer-mode "--forge-package=$manifest" --forge-proof=write
```

Para la prueba privada de Studio desde el arte integrado, usa el mismo lanzador y pasa `--forge-studio-legacy-proof=<raíz del checkout>`. `--forge-studio-proof=<project.json absoluto>` comprueba edición, guardado y construcción de un proyecto existente. Los recorridos escriben sus copias y paquetes en el espacio de evidencia.

## Mapas de proyecto con Forge

El adaptador de extensiones existentes usa Python 3.12 y Pillow. La comprobación en lote abre los mapas registrados en `WorldExtensions.json`, verifica los recursos y las conexiones y descubre borradores por carpeta. `content/authored/maps` contiene las especificaciones editables de esas extensiones.

```powershell
python -m venv .artifacts/forge-venv
$forgePython = '.artifacts/forge-venv/Scripts/python.exe'
& $forgePython -m pip install -r tools/requirements-validation.txt
$env:PYTHONPATH = (Resolve-Path 'docs/continuity/2026-11-28/forge-installation/src').Path
& $forgePython -B tools/forge/project_maps.py . --check
& $forgePython -B -m unittest discover -s tools/forge
```

Cada `map.json` puede expresar su geometría con `rows` o apuntar a un archivo contiguo con `"tiled_map": "terreno.tmj"`. En Tiled crea un mapa ortogonal finito con celdas de 16 × 16, un tileset y una capa de teselas llamada `Terrain`. Guarda el JSON con datos de capa sin comprimir. El ID local de la tesela se corresponde con `tiles[*].index`. El PNG o atlas declarado en `map.json` aporta el arte, y `tiles` conserva las colisiones y los comportamientos de terreno. La primera versión admite una capa completa con teselas sin transformaciones. Los actores, carteles, puertas y enlaces se definen en los campos habituales de Forge. [Formato JSON de Tiled](https://doc.mapeditor.org/en/stable/reference/json-map-format/) · [IDs de teselas](https://doc.mapeditor.org/en/stable/reference/global-tile-ids/)

### Preparar e integrar un lote

Copia una vez el código de Forge al área de trabajo y compila el host en Debug. Usa la variable `EMERALD_GODOT_EXE` de la guía de exportación y un nombre de lote disponible.

```powershell
$forgeInstall = '.artifacts/forge-installation'
if (-not (Test-Path -LiteralPath $forgeInstall)) {
    Copy-Item -LiteralPath 'docs/continuity/2026-11-28/forge-installation' -Destination $forgeInstall -Recurse
}
$env:PYTHONPATH = (Resolve-Path "$forgeInstall/src").Path
dotnet build src/Emerald.Godot/Emerald.Godot.csproj -c Debug
& $forgePython -B tools/forge/project_map_batch.py . lote-mapas --godot $env:EMERALD_GODOT_EXE
```

Forge compila los mapas de `WorldExtensions.json`. El lote compara conexiones y puertas con el catálogo integrado, construye las escenas y los TileSets con el constructor del juego en un proyecto headless aislado y valida el manifiesto. La salida queda en `.artifacts/forge-output/lote-mapas/`. Si contiene cambios, `integrate.patch` incluye los archivos generados y pasa `git apply --check`. Revisa el parche y aplícalo en el checkout con las mismas entradas mediante `git apply .artifacts/forge-output/lote-mapas/integrate.patch`. Prueba desde `BootHost.tscn` el cruce de cada entrada afectada antes de exportar.

Para usar Emerald.MapImport con un paquete local, añade `--source` y una opción `--map` por mapa. Este ejemplo reimporta dos mapas registrados con las fuentes del repositorio.

```powershell
& $forgePython -B tools/forge/project_map_batch.py . lote-fuente-local --godot $env:EMERALD_GODOT_EXE --source content/original --map Route101 --map OldaleTown
```

El importador conserva las pistas animadas y los metatiles adicionales de mapas registrados y comprueba que su cabecera se mantenga. Para mapas nuevos, el lote prepara el registro, los callbacks y los programas en los catálogos que el juego ya carga. El compilador rechaza el parche si faltan destinos, retornos de conexiones, gráficos de actores o servicios de eventos que el host pueda ejecutar. Un mapa nuevo requiere las dependencias de su paquete, incluyendo tilesets y scripts compartidos. Revisa las condiciones de uso del paquete antes de compartir la salida. [Procedencia](docs/licenses/ASSET-PROVENANCE.md)

### Revisar el catálogo integrado

Para revisar el catálogo que ya está en el repositorio, usa el mismo entorno de Forge.

```powershell
& $forgePython -B tools/forge/project_world_inventory.py . --check --entry MAP_LITTLEROOT_TOWN
```

La salida JSON indica los recursos presentes, las conexiones, las puertas y los bloqueos de eventos agrupados por comando. El camino desde la entrada usa el grafo estático. El acceso efectivo en campaña también depende de eventos y flags. Los programas compilados en otros paquetes se enumeran como alternativas potenciales.

| Pendiente | Dependencia comprobada |
| --- | --- |
| Ruta 104 y Petalburg Woods | El historial conserva cabeceras, scripts, geometría y tablas de encuentros. Los PNG, metatiles y los trece bancos de paleta que necesita el importador para General/Rustboro están en el checkout y coinciden con el historial. Los atlas exteriores pueden regenerarse con esos datos. La floristería y los recursos de Dewford para Ruta 105 siguen en el historial y requieren revisar permisos. La unión a campaña debe mantener el acceso a Estuary Trail, resolver las puertas de los interiores y enlazar los encuentros y disparadores de la escena de Aqua. [Rama nativa](https://github.com/znrxdev/pokeemerald-definitive/tree/phase2/native-runtime) |
| Eventos de Ruta 104 | El importador acepta callbacks de transición y por variable y `trainerbattle_single` con un cuarto argumento para saltar a un guion después de ganar. El guion histórico usa también `PlayerFaceTrainerAfterBattle`, `trainerbattle_double`, `trainerbattle_rematch`, `ShouldTryRematchBattle`, `IsTrainerRegistered` y `register_matchcall`. Los dobles de entrenador y el servicio de contactos y revanchas de la fuente necesitan integración con los catálogos del host. Noa ofrece una revancha propia de la edición con un segundo equipo y una victoria persistente. [Guion técnico de referencia](https://github.com/rh-hideout/pokeemerald-expansion/blob/master/data/maps/Route104/scripts.inc) |
| Destinos de puertas y Ruta 103 | Los tres centros requieren `data/maps/{OldaleTown,PetalburgCity,RustboroCity}_PokemonCenter_2F` y comparten `data/layouts/PokemonCenter_2F`. El otro warp requiere `AlteringCave` y el enlace este de Ruta 103 requiere `Route110`, ambos con sus propias carpetas de mapa y layout. La política de mantenimiento cubre las tres escaleras en la campaña. |
| Atlas de Villa Raíz | Las celdas `(4, 13)` y `(5, 13)` usan los metatiles 586 y 587. La capa inferior referencia los índices locales 288–291 y 304–307, que no están en `data/tilesets/secondary/petalburg/tiles.png`. El archivo `palettes/14.pal` existe, pero el cargador normal usa los bancos 0–12. Se necesitan los píxeles indexados de esas ocho teselas y una fuente que confirme cómo se cargan junto con el banco 14. La referencia a `NativeLittlerootVisuals_LoadTiles` en `src/fieldmap.c` del paquete local carece de su implementación. |

### Estructura del paquete local de mapas

Coloca el paquete autorizado en una carpeta como `.artifacts/fuente-hoenn/` y pasa esa raíz a `--source`. Para cada mapa, incluye `data/maps/<Mapa>/map.json` y `scripts.inc`. El layout debe figurar en `data/layouts/layouts.json` con `layout_version: "emerald"` y rutas a `map.bin` y `border.bin`. Los bloques son palabras de 16 bits little-endian con los metatiles, la colisión y la altura de la fuente.

El árbol necesita los PNG indexados, las paletas JASC de 16 colores, `metatiles.bin` y `metatile_attributes.bin` de los tilesets que declare el layout. Conserva en la misma revisión sus declaraciones en `src/data/tilesets/{headers,graphics,metatiles}.h`, `src/graphics.c` y `src/tileset_anims.c`, y los contratos de `include/fieldmap.h`, `include/global.fieldmap.h`, `include/constants/metatile_behaviors.h`, `src/fieldmap.c` y `src/field_camera.c`. Para eventos, incluye también `data/scripts/std_msgbox.inc`, los scripts compartidos y sus macros originales. El lote verifica registros y recursos de actores. Los perfiles de entrenador, recursos de batalla y datos de encuentros deben estar activos en sus catálogos para comprobar la zona jugable.

La referencia de Expansion sirve para comprobar formatos y comandos. La redistribución de cada plano, imagen y guion requiere su propio permiso. El lote puede prepararse con un paquete local que el propietario pueda usar y deja los resultados fuera de la distribución vigente. [Herramientas y formatos de Expansion](https://github.com/rh-hideout/pokeemerald-expansion/blob/master/INSTALL.md) · [Procedencia](docs/licenses/ASSET-PROVENANCE.md)
