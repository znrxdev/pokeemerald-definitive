# Validación y export057

Desde csharp/game, usar un run-id nuevo con prefijo move-057. El run validado es move-057-r4; export move-057-r4-r1.

```powershell
python -X utf8 tools/project.py build --run-id move-057-NUEVO
python -X utf8 tools/project.py test --run-id move-057-NUEVO
./tools/run-runtime.ps1 -RunId move-057-NUEVO -Mode movement -RenderFps 60
./tools/run-runtime.ps1 -RunId move-057-NUEVO -Mode movement -RenderFps 30
./tools/run-runtime.ps1 -RunId move-057-NUEVO -Mode traversal -RenderFps 60
./tools/run-runtime.ps1 -RunId move-057-NUEVO -Mode events -RenderFps 60
./tools/run-runtime.ps1 -RunId move-057-NUEVO -Mode interiors -RenderFps 60
./tools/run-runtime.ps1 -RunId move-057-NUEVO -Mode interior-visuals -RenderFps 60
python -X utf8 tools/project.py export --run-id move-057-NUEVO --attempt r1
```

Repetir movement/traversal/events/interiors/interior-visuals con -Exported -Executable apuntando al EXE registrado en portable-copy.json. Generar oracle y oracle-portable con la herramienta visual_oracle.py de054, usando Python/Pillow y salidas nuevas bajo evidence057. No regenerar mapas ni modificar054. tools/independent_movement057.py comprueba por separado la semántica y la presentación de la secuencia; el verificador lo invoca automáticamente:

```powershell
python -X utf8 tools/project.py verify --run-id move-057-NUEVO
```

Para compilar una etiqueta de movimiento nueva mediante la CLI existente, seleccionar un output nuevo y usar --timed-movement --event=<etiqueta>, después de los argumentos bundle/output/mapa. Solo el catálogo057 usa estos payloads y capacidades; no sobrescribir source-events.json052 ni interior-events-054.json.

El replay nuevo usa una posición inicial diagnóstica enOldale1,10 y entrada de teclado del motor. No simula NewGame. Las ejecuciones automáticas usan Hidden/NoFocus. El EXE manual mantiene el inicio normal enVillaRaíz; abrirlo muestra una ventana.

# Ejecución y verificación054

Desde el directorio canónico csharp/game, con un run-id nuevo prefijado warp-054:

```powershell
python -X utf8 tools/project.py build --run-id warp-054-NUEVO
python -X utf8 tools/project.py test --run-id warp-054-NUEVO
./tools/run-runtime.ps1 -RunId warp-054-NUEVO -Mode interiors -RenderFps 60
./tools/run-runtime.ps1 -RunId warp-054-NUEVO -Mode interiors -RenderFps 30
./tools/run-runtime.ps1 -RunId warp-054-NUEVO -Mode traversal -RenderFps 60
./tools/run-runtime.ps1 -RunId warp-054-NUEVO -Mode events -RenderFps 60
./tools/run-runtime.ps1 -RunId warp-054-NUEVO -Mode interior-visuals -RenderFps 60
python -X utf8 tools/project.py export --run-id warp-054-NUEVO --attempt r1
```

Repetir los modos interiors/traversal/events/interior-visuals con -Exported -Executable apuntando al EXE registrado por portable-copy.json. El oráculo gráfico se ejecuta con Python/Pillow (runtime dependencias), herramienta development/EMERALD-HOENN-INTERIORS-WARP-IMPLEMENTATION-054/tools/visual_oracle.py, argumentos: directorio de output nuevo y directorio de capturas. Generar oracle y oracle-portable bajo el run antes de:

```powershell
python -X utf8 tools/project.py verify --run-id warp-054-NUEVO
```

No hace falta regenerar mapas para usar o compilar el producto. WorldMaps.json registra recursos; los destinos se obtienen del header original en World. Si se añade otro interior, seleccionar su bundle, usar la CLI MapImport existente, importar assets de Godot y generar solo recursos interiores con --build-interior-resources. No ejecutar --build-map-resources sobre checkpoints históricos. La CLI de eventos admite nombres de mapas después de sus dos argumentos anteriores.

El run final validado es warp-054-final; export054/warp-054-final-r1. Conservar todas las evidencias y el checkpointP0 warp-054-p0b-p0. Los procesos automáticos usan Hidden/NoFocus. Para prueba manual abrir el EXE solo cuando se desee una ventana del juego.

# Flujo vigente052

Usar IDs nuevos con prefijo `event-052`, por ejemplo `event-052-dev1`. Los comandos canónicos build/test/export seleccionan automáticamente evidence/EMERALD-GODOT-EVENT-LIFECYCLE-INTEGRATION-052 y releases/052 para ese prefijo. No se modifica el source de los checkpoints.

```powershell
python tools/project.py build --run-id event-052-dev1
python tools/project.py test --run-id event-052-dev1
python tools/project.py export --run-id event-052-dev1 --attempt primary
./tools/run-runtime.ps1 -RunId event-052-dev1 -Mode events -RenderFps 30
./tools/run-runtime.ps1 -RunId event-052-dev1 -Mode events -RenderFps 60
./tools/run-runtime.ps1 -RunId event-052-dev1 -Mode events -RenderFps 60 -Exported -Executable 'RUTA_EXACTA_DEL_EXE_PORTABLE'
./tools/run-runtime.ps1 -RunId event-052-dev1 -Mode traversal -RenderFps 60
./tools/run-runtime.ps1 -RunId event-052-dev1 -Mode traversal -RenderFps 60 -Exported -Executable 'RUTA_EXACTA_DEL_EXE_PORTABLE'
./tools/run-runtime.ps1 -RunId event-052-dev1 -Mode map -RenderFps 30 -Exported -Executable 'RUTA_EXACTA_DEL_EXE_PORTABLE'
./tools/run-runtime.ps1 -RunId event-052-dev1 -Mode stats -RenderFps 30 -Exported -Executable 'RUTA_EXACTA_DEL_EXE_PORTABLE'
python tools/project.py verify --run-id event-052-dev1
```

El test nuevo es Emerald.Events.Tests. En el ciclo inicial052 se registraron 35 escenarios; la ampliación final de condiciones/router tiene 37, sin sumarlos como 72. El directorio events-headless-refined conserva ese resultado final de la misma implementación. Los siguientes ciclos normales escriben los 37 en events-headless.

El contenido ejecutable está en src/Emerald.Godot/Events/source-events.json. El importador histórico se expone mediante tools/Emerald.EventImport.Cli: `dotnet run --project tools/Emerald.EventImport.Cli -- content/original RUTA_NUEVA_JSON`. No sobrescribe contenido existente ni modifica el bundle fuente. No hace falta regenerarlo para compilar. El runtime carga IR/texto empaquetados, nunca el checkout C.

## Guía051 preservada — herramientas y dependencias

# Desarrollo, ejecución y exportación

Ubicación activa: `C:\Users\PC\Documents\Codex\2026-10-17\fase-experimental-integraci-n-de-pokeemerald\csharp\game`. Abrir una terminal aquí. El proyecto es una copia física independiente de049, no requiere su source para build o runtime.

## Herramientas

.NET SDK10.0.402, fijado por global.json; target net8.0; Godot .NET4.7.2. .NET SDK debe estar instalado previamente y `dotnet --version` debe resolver10.0.402 desde esta carpeta. La solución y las referencias de proyecto son relativas.

NuGet.Config usa `../toolchains/nuget/godot-4.7.2` con cuatro paquetes oficiales recuperados y verificados, más nuget.org para dependencias Microsoft/tests. No lee el cache de043. Restore utiliza cache privado regenerable `.local/packages`.

config/toolchain.local.json registra el EXE y dos plantillas existentes bajo043, usados exclusivamente como herramienta externa de solo lectura. No se copió el motor completo. Su ubicación actual aparece en el registro, no en source C# ni en NuGet.Config. Para usar otra instalación equivalente, copiar config/toolchain.example.json a config/toolchain.local.json y registrar rutas reales; también se admiten EMERALD_GODOT_EXE, EMERALD_GODOT_DEBUG_TEMPLATE y EMERALD_GODOT_RELEASE_TEMPLATE. La carpeta externa Godot debe conservar sus componentes GodotSharp. No mover el toolchain043 mientras el registro lo utilice.

Python3.12 probado; build/test/export usan biblioteca estándar. El oráculo visual opcional requiere Pillow12.3.0, fijado en tools/requirements-validation.txt. Puede crearse un venv local (`py -3.12 -m venv .local/validation`) e instalar el requirements allí; 051 utilizó Python3.12.14 y Pillow12.3.0 ya disponibles, sin instalaciones globales.

## Compilar y probar

```powershell
python tools/project.py build --run-id dev-001
python tools/project.py test --run-id dev-001
```

Build compila PokemonEmeraldDefinitive.slnx y la .sln efectiva de Godot, y ejecuta importación de recursos con editor headless. No regenera PNG, mapas, fixtures ni World. Test conserva las cuatro baterías y compara cada estado lógico con tests/fixtures/promotion-049-replay.json. Evidencias: `../evidence/EMERALD-GODOT-CANONICAL-PROMOTION-051/<run-id>/`. Usar un ID nuevo para otro ciclo: los logs existentes se protegen contra sobreescritura.

Compilación directa equivalente, configurando DOTNET_CLI_HOME/NUGET_PACKAGES locales si se desea: `dotnet build PokemonEmeraldDefinitive.slnx -c Debug`. Los comandos ejecutados y cwd constan en las evidencias. La solución raíz anterior permanece disponible; no genera otro juego.

## Abrir y ejecutar

Abrir src/Emerald.Godot/project.godot en el gestor Godot4.7.2.NET. `tools/open-godot.ps1 -ShowWindow` inicia el editor visible cuando el propietario lo solicita manualmente; sin esa opción lo inicia oculto. Este helper no fue usado para robar el foco durante051. El editor se validó con import headless y el host con ejecución gráfica real desde esta ruta.

Desde editor: ejecutar la escena principal TraversalHost.tscn. Desde release: abrir EmeraldDefinitive051.exe manteniendo PCK y carpeta data. Flechas/WASD caminan/giran; F2 visor; F3 estadísticas. Volver al recorrido desde el visor crea nueva sesión de diagnóstico. No se usa save del propietario.

## Export y validación portable

```powershell
python tools/project.py export --run-id dev-001 --attempt primary
```

Salida nueva bajo `../releases/051/dev-001-primary/`. El helper verifica longitud de rutas Windows (<250 para la DLL más larga), se niega a sobrescribir exports, aplica las plantillas registradas a export_presets.cfg temporalmente y restaura exactamente sus bytes al terminar. El preset base no contiene rutas043. No ejecutar exportaciones concurrentes sobre la misma copia: el preset temporal y el cache de Godot son locales compartidos.

La copia portable queda bajo `%LOCALAPPDATA%/EmeraldDefinitive/portable-checks/<run-id>-<attempt>/`; su ruta/hash se registran en portable-copy.json. El runtime es autocontenido .NET8.0.32 Windows x64; no necesita el SDK, Godot instalado ni sources043/044/049. No se acreditó otro equipo/VM limpio, sino la carpeta externa del mismo Windows.

```powershell
./tools/run-runtime.ps1 -RunId dev-001 -Mode traversal -RenderFps 60
./tools/run-runtime.ps1 -RunId dev-001 -Mode traversal -RenderFps 60 -Exported -Executable 'RUTA_EXACTA_DEL_EXE_PORTABLE'
./tools/run-runtime.ps1 -RunId dev-001 -Mode map -RenderFps 30 -Exported -Executable 'RUTA_EXACTA_DEL_EXE_PORTABLE'
./tools/run-runtime.ps1 -RunId dev-001 -Mode stats -RenderFps 30 -Exported -Executable 'RUTA_EXACTA_DEL_EXE_PORTABLE'
python tools/project.py verify --run-id dev-001
```

Las pruebas se lanzan Hidden/NoFocus, sin teclado del SO. El input replay entra por Input.ParseInputEvent y el pipeline real del producto. verify consume el manifiesto051 y baseline049 que se conservan como procedencia; si se desarrolla gameplay nuevo, su aceptación debe declarar qué expectativas cambian en una tarea posterior. No modificar fixtures para ocultar fallos.

El gate histórico de protección dentro de `verify` comprueba intencionadamente las rutas originales registradas en 051 y corresponde a esta promoción en este equipo. Esa auditoría necesita sus originales; compilar, probar los cuatro grupos y ejecutar/exportar el juego no necesita el source de 043/044/049. En otra máquina se registra un toolchain equivalente y se genera una auditoría de procedencia propia, sin cambiar el juego para satisfacer rutas históricas.

## Recursos, procedencia y mantenimiento

src/Emerald.Godot/Imported contiene los tres mapas/TileMaps/atlas/metadata; Actors contiene los sprites. content/original son datos y referencias de formato seleccionados, no un checkout completo C; content/original-committed son las fuentes de actores; content/provenance conserva hashes y diff del port. data/generated contiene los cuatro recursos JSON de Core. El JSON047 en references es requerido por tests. Licencias: docs/licenses y releases.

Las próximas modificaciones se integran en este proyecto. Experimentos peligrosos pueden usar copias con plan de integración y validación. Mantener un manifiesto de cambios, compilar, probar y generar release/evidencia nuevas; conservar checkpoints de origen. No volver a ejecutar un bootstrap histórico ni generar desde el C congelado. Si se necesita reimportar contenido nuevo, usar el CLI existente con un bundle seleccionado y salida nueva, tras revisar su alcance.
