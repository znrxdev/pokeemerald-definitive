# Compilar y validar en Windows

Usa un SDK estable de .NET 10 y el runtime x64 de .NET 8. `global.json` selecciona el SDK 10.0 más reciente instalado a partir de 10.0.100. El proyecto mantiene `net8.0` como destino y C# 14 como versión del lenguaje. El editor y las plantillas para el host son Godot 4.7.2 **.NET**. La restauración utiliza NuGet.org. [Selección del SDK](https://learn.microsoft.com/dotnet/core/tools/global-json) · [Godot .NET 4.7.2](https://github.com/godotengine/godot-builds/releases/tag/4.7.2-stable)

Desde la raíz del repositorio, la compilación restaura sus dependencias.

```powershell
dotnet build PokemonEmeraldDefinitive.slnx -c Release
dotnet test PokemonEmeraldDefinitive.slnx -c Release --no-build
```

Para comprobar un solo cambio, apunta `dotnet test` a su proyecto xUnit y usa `--filter` si el alcance es menor. `Core`, `Battle` y `Application` tienen proyectos xUnit. Los arneses de consola conservan sus entradas e instrucciones históricas. Una extracción selectiva necesita también los datos que los `.csproj` enlazan desde `data/generated`, `src/Emerald.Godot` y los corpus de pruebas.

## Godot y distribución local

Abre `src/Emerald.Godot/project.godot` con la edición .NET del editor. La escena principal es `BootHost.tscn`. La ejecución interactiva requiere un conjunto de datos, mapas, escenas y recursos propios compatible con los catálogos del host. Aísla las pruebas de arranque pasando `-- --save-dir=RUTA_DE_PRUEBA --preferences-dir=RUTA_DE_PREFERENCIAS` al editor o al ejecutable.

Usa `build/windows-x64/` para la distribución de desarrollo vigente y `.artifacts/` para herramientas, logs y pruebas locales. Para una exportación Windows usa las plantillas .NET de la versión del editor. La guía de continuidad del 28 de noviembre documenta los recorridos históricos. [Continuidad](docs/continuity/2026-11-28/README.md)

## Mapas propios con Forge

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
& $forgePython -B tools/forge/project_maps.py . mapas-propios
```

El resultado queda bajo `.artifacts/forge-output/mapas-propios/compiled/`. La integración en una distribución requiere los catálogos del host, los recursos de mapa de Godot y una prueba de navegación. `--check` comprueba las entradas sin promover mapas.
