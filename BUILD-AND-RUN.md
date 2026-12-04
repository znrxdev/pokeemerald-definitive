# Compilar y validar en Windows

Usa un SDK estable de .NET 10 y el runtime x64 de .NET 8. `global.json` selecciona el SDK 10.0 más reciente instalado a partir de 10.0.100. El proyecto mantiene `net8.0` como destino y C# 14 como versión del lenguaje. El editor y las plantillas para el host son Godot 4.7.2 **.NET**. La restauración utiliza NuGet.org. [Selección del SDK](https://learn.microsoft.com/dotnet/core/tools/global-json) · [Godot .NET 4.7.2](https://github.com/godotengine/godot-builds/releases/tag/4.7.2-stable)

Desde la raíz del repositorio, la compilación restaura sus dependencias.

```powershell
dotnet build PokemonEmeraldDefinitive.slnx -c Release
dotnet test PokemonEmeraldDefinitive.slnx -c Release --no-build
```

Para comprobar un solo cambio, apunta `dotnet test` a su proyecto xUnit y usa `--filter` si el alcance es menor. `Core`, `Battle` y `Application` tienen proyectos xUnit. Los arneses de consola conservan sus entradas e instrucciones históricas. Una extracción selectiva necesita también los datos que los `.csproj` enlazan desde `data/generated`, `src/Emerald.Godot` y los corpus de pruebas.

## Godot y distribución local

Abre `src/Emerald.Godot/project.godot` con la edición .NET del editor y ejecuta el proyecto con F5. La escena principal `BootHost.tscn` inicia el frontend. `BootHost` prepara la partida, `OverworldSessionOwner` mantiene la sesión y `TraversalHost` presenta la exploración. Usa los datos, las escenas, los catálogos, los mapas y los recursos correspondientes a la versión existente. Si un checkout selectivo carece de archivos que ya están versionados, identifica las rutas que requiere el host. Para dependencias externas al checkout, contrasta su procedencia con las copias históricas de desarrollo y la documentación de continuidad.

La distribución de desarrollo se abre con `build/windows-x64/PokemonEmeraldDefinitive.exe`. Conserva juntos el ejecutable, el `.pck` y la carpeta `data_Emerald.Godot_windows_x86_64`. El inicio habitual usa las partidas de Godot en `user://saves`.

### Pruebas gráficas automatizadas

Ejecuta los recorridos gráficos mediante el lanzador privado desde la raíz. Este ejemplo prueba una partida nueva en la distribución Windows. Los argumentos después de `--` seleccionan el recorrido que ejecuta el propio juego.

```powershell
python -B tools/run_private_godot.py --executable build/windows-x64/PokemonEmeraldDefinitive.exe -- --new-game-validation=opening --player-identity-seed=1
```

Para probar desde el proyecto, pasa el ejecutable principal de Godot .NET y añade `--project src/Emerald.Godot` antes de `--`. El lanzador incorpora `--audio-driver Dummy`, abre el proceso en un escritorio Win32 propio y mantiene activa la sesión del usuario. Las pulsaciones se simulan dentro de Godot y las imágenes que produce el recorrido proceden de su viewport.

La salida indica el directorio temporal con logs y capturas internas. Los guardados y preferencias de prueba se crean fuera del repositorio, en el volumen NTFS local. Para comprobar una recarga en otro proceso, usa `--session` con el identificador impreso en la primera ejecución. Agotado `--timeout`, el lanzador cierra su proceso y devuelve el código 124. [Escritorios Win32](https://learn.microsoft.com/en-us/windows/win32/winstation/desktops) · [Argumentos de Godot](https://docs.godotengine.org/en/stable/tutorials/editor/command_line_tutorial.html)

### Exportación local

Para preparar la distribución local, instala para el editor las plantillas de Godot .NET 4.7.2 y usa el preset `Windows x64` desde un checkout completo. El editor debe haber importado los recursos del proyecto.

```powershell
& $env:EMERALD_GODOT_EXE --headless --editor --import --path src/Emerald.Godot
$buildDirectory = Join-Path (Get-Location).Path 'build/windows-x64'
New-Item -ItemType Directory -Force -Path $buildDirectory | Out-Null
$buildExe = Join-Path $buildDirectory 'PokemonEmeraldDefinitive.exe'
& $env:EMERALD_GODOT_EXE --headless --path src/Emerald.Godot --export-release 'Windows x64' $buildExe
```

Usa `.artifacts/` para herramientas, logs y pruebas de componentes. Revisa el permiso de redistribución de forma independiente del arranque local. [Continuidad](docs/continuity/2026-11-28/README.md) · [Procedencia](docs/licenses/ASSET-PROVENANCE.md) · [Exportación por terminal](https://docs.godotengine.org/en/stable/tutorials/editor/command_line_tutorial.html)

## Mapas de proyecto con Forge

Forge usa Python 3.12 y Pillow. La comprobación en lote abre los mapas registrados en `WorldExtensions.json`, verifica los recursos y las conexiones y descubre borradores por carpeta. `content/authored/maps` contiene las especificaciones editables.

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
| Ruta 104 | El checkout declara su layout y conserva sus tilesets General y Rustboro. La referencia histórica `origin/phase2/native-runtime` enumera las cabeceras, bloques y scripts de la ruta y sus interiores. El clon parcial activo carece de la cabecera, del bloque principal y de los scripts de Ruta 104. Las conexiones de Petalia y Férrica se desvían hoy hacia EstuaryTrail mediante `WorldExtensions.json`. Integrar una ruta que las use requiere revisar esos enlaces y los retornos, junto con los interiores y el bosque. [Rama nativa](https://github.com/znrxdev/pokeemerald-definitive/tree/phase2/native-runtime) |
| Eventos de Ruta 104 | La referencia de Expansion incluye callbacks de transición y por variable, combates dobles de entrenadores, combates con continuación, revanchas y registro de contactos. El importador acepta los dos tipos de callback, pero su IR de entrenador admite combates individuales básicos y sin introducción. Quedan por vincular `trainerbattle_double`, la variante de cuatro argumentos de `trainerbattle_single`, `trainerbattle_rematch` y `register_matchcall`. Falta comprobar el guion de la revisión local cuando se disponga de un paquete autorizado. [Guion técnico de referencia](https://github.com/rh-hideout/pokeemerald-expansion/blob/master/data/maps/Route104/scripts.inc) |
| Destinos de puertas y Ruta 103 | Faltan los segundos pisos de los Centros Pokémon de Oldale, Petalia y Férrica, la entrada a Altering Cave y el enlace este de Ruta 103 hacia Ruta 110. La política de mantenimiento cubre las tres escaleras en la campaña. Los mapas destino figuran en la rama nativa, con sus bloques principales ausentes del checkout actual. |
| Atlas de Villa Raíz | Las celdas `(4, 13)` y `(5, 13)` usan los metatiles 586 y 587. Ocho referencias de su capa inferior apuntan a teselas fuera de la hoja secundaria declarada y al banco 14, fuera de los 13 bancos que carga el tileset normal. Siguen marcadas como huecos mientras no se identifique una fuente válida para esa capa. Las celdas y su colisión se preservan. |

La referencia de Expansion sirve para comprobar formatos y comandos. La redistribución de cada plano, imagen y guion requiere su propio permiso. El lote puede prepararse con un paquete local que el propietario pueda usar y deja los resultados fuera de la distribución vigente. [Herramientas y formatos de Expansion](https://github.com/rh-hideout/pokeemerald-expansion/blob/master/INSTALL.md) · [Procedencia](docs/licenses/ASSET-PROVENANCE.md)
