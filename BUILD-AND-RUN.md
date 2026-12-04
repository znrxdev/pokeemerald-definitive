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

Para generar el lote en una carpeta local, copia una vez el código de Forge al área de trabajo y ejecuta el compilador con un nombre de destino disponible.

```powershell
$forgeInstall = '.artifacts/forge-installation'
if (-not (Test-Path -LiteralPath $forgeInstall)) {
    Copy-Item -LiteralPath 'docs/continuity/2026-11-28/forge-installation' -Destination $forgeInstall -Recurse
}
$env:PYTHONPATH = (Resolve-Path "$forgeInstall/src").Path
& $forgePython -B tools/forge/project_maps.py . lote-mapas
```

El resultado queda bajo `.artifacts/forge-output/lote-mapas/compiled/`. La integración en una distribución requiere los catálogos del host, los recursos de mapa de Godot y una prueba de navegación. `--check` comprueba las entradas sin promover mapas.

Para revisar el catálogo que ya está en el repositorio, usa el mismo entorno de Forge.

```powershell
& $forgePython -B tools/forge/project_world_inventory.py . --check --entry MAP_LITTLEROOT_TOWN
```

La salida JSON indica los recursos presentes, las conexiones, las puertas y los bloqueos de eventos agrupados por comando. El camino desde la entrada usa el grafo estático. El acceso efectivo en campaña también depende de eventos y flags. Los programas compilados en otros paquetes se enumeran como alternativas potenciales.
