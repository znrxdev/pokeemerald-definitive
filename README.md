# Pokémon Esmeralda Edición Definitiva

Proyecto nativo para Windows x64 basado en los datos y recursos de Pokémon Emerald Expansion. El juego vigente utiliza Godot .NET y un motor compartido en C#. La rama histórica `phase2/native-runtime` conserva el trabajo anterior de C/SDL.

**Pausa de desarrollo** · El [checkpoint del 28 de noviembre de 2026](docs/continuity/2026-11-28/README.md) recoge el recorrido posterior a Scott, el estado de Battle y los pasos para reanudar.

## Estado funcional

La beta permite empezar desde el menú, crear la identidad del jugador y recorrer la apertura de Villa Raíz, conseguir el inicial, combatir, visitar Pueblo Escaso y continuar hasta el primer rival de Ruta 103.

El código incluye encuentros salvajes desde el movimiento, combates de entrenador y salvajes, persistencia versionada, mochila, Party y Summary, Centro Pokémon, PC, tienda y sus transacciones. Las interfaces y el contenido del tramo reutilizan los recursos de Expansion. La intro original, las opciones, el mapeo de teclas y Continue forman parte del mismo host.

Battle conserva las capacidades compartidas integradas de 067, con mecánicas de individuales y dobles. La cobertura de toda Expansion sigue parcial. Los recorridos de validación de campaña son dirigidos. El gameplay autónomo sigue pendiente.

## Compilar y ejecutar

El SDK fijado en `global.json` es .NET 10.0.402. Los proyectos producen ensamblados `net8.0`, x64, y utilizan C# 14. El host requiere la edición .NET de Godot 4.7.2.

El feed relativo de Godot de `NuGet.Config` corresponde a una instalación local. Para restaurar desde otro directorio, suministrar explícitamente la carpeta que contiene los paquetes NuGet de esa misma edición de Godot y el feed público.

```powershell
dotnet restore src/Emerald.Godot/Emerald.Godot.csproj --source "RUTA_A_PAQUETES_GODOT_4.7.2" --source "https://api.nuget.org/v3/index.json"
dotnet build src/Emerald.Godot/Emerald.Godot.csproj --no-restore
& "RUTA_A_GODOT_MONO.exe" --path src/Emerald.Godot
```

La entrada normal es `BootHost.tscn`, ya configurada en `project.godot`. La partida comienza en New Game o se recupera mediante Continue. Enter abre el menú del mundo, Z confirma e interactúa, X cancela y flechas/WASD mueven. Las opciones permiten reasignar controles. Alt+F11 alterna el modo de ventana.

La exportación Windows requiere las plantillas .NET de la misma versión de Godot y las licencias correspondientes. El preset de `src/Emerald.Godot/export_presets.cfg` conserva el formato x64 con PCK separado.

## Código y recursos

- `src/Emerald.Core` contiene modelos, inventario, party y RNG.
- `src/Emerald.Battle` contiene las reglas compartidas de combate.
- `src/Emerald.World` contiene mapas, movimiento y eventos.
- `src/Emerald.Application` contiene sesiones, servicios, progresión y guardado.
- `src/Emerald.MapImport` contiene el importador reutilizable.
- `src/Emerald.Godot` contiene la presentación y la entrada normal del juego.
- `data/generated` y `content/original` conservan datos y procedencia utilizados por el producto.

Las builds, cachés, partidas personales y evidencias voluminosas se almacenan fuera del control de versiones. Los avisos y la procedencia de los recursos se encuentran en `docs/licenses` y `content/provenance`. Cada recurso conserva sus condiciones originales.

La publicación integra el canónico local `221622f106c667b2dcd901c6a4514b1e3cdb05eb`, cuyo contenido aprobado procede del staging R14 `a0cc37c09c2b87efef0e5bb8e0668953be121ee6`.
