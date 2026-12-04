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

Para hacer pruebas, usa directorios de guardado y preferencias temporales fuera del repositorio. El guardado requiere una ruta local en NTFS fuera del árbol del código. Puedes configurar estos argumentos en el editor o ejecutar el proyecto desde PowerShell.

```powershell
$testRoot = Join-Path ([IO.Path]::GetTempPath()) ('EmeraldDefinitive-playtest-' + [Guid]::NewGuid().ToString('N'))
$saveDir = Join-Path $testRoot 'saves'
$preferencesDir = Join-Path $testRoot 'preferences'
& $env:EMERALD_GODOT_EXE --path src/Emerald.Godot -- "--save-dir=$saveDir" "--preferences-dir=$preferencesDir"
```

El ejemplo usa `EMERALD_GODOT_EXE` para indicar la ruta del binario de Godot .NET. Desde el título, comprueba una nueva partida y la carga de una partida de prueba compatible en ese directorio. Para una comprobación interactiva completa, revisa imagen y sonido en el frontend, navegación y un combate en el juego. Los datos de prueba se mantienen separados de las partidas y preferencias personales.

La distribución de desarrollo se abre con `build/windows-x64/PokemonEmeraldDefinitive.exe`. Conserva juntos el ejecutable, el `.pck` y la carpeta `data_Emerald.Godot_windows_x86_64`. El inicio habitual usa las partidas de Godot en `user://saves`. Los argumentos de prueba también funcionan con el ejecutable exportado.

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
