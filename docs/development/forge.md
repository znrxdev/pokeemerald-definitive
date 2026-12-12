# De un proyecto de Forge a un mapa jugable

Un `NativeProject` agrupa mapas y recursos. Cada mapa define identidad, tamaño, terreno, elevaciones y capas de dibujo. Los actores enlazan con eventos o entrenadores, y las tablas de encuentros describen la aparición de Pokémon. Las capas son la presentación. El terreno y la elevación se usan para resolver la navegación. [Contrato de contenido](../../src/Emerald.Content/NativeContent.cs)

[ForgeWorkspace](../../src/Emerald.Forge.Core/ForgeWorkspace.cs) es la entrada compartida por la [CLI](../../tools/Emerald.Forge.Cli/Program.cs) y [Studio](../../src/Emerald.Forge.Studio/StudioMain.cs). Para entender un pincel, sigue `Paint` desde cualquiera de las dos entradas. Para un NPC, sigue `PutActor`. Al pulsar guardar, Studio conserva el proyecto editable. Al construir un paquete, `ForgeAuthoringCompiler.Compile` materializa las operaciones de autoría. `NativeContentValidation` verifica las referencias y `NativePackage.Build` escribe el manifiesto y sus recursos.

El host abre paquetes con `ForgeLaunch` para pruebas aisladas. Para paquetes instalados en campaña, `NativeCampaignWorld.Mount` valida las identidades y los enlaces. `NativeWorldAdapter.Adapt` convierte mapas y eventos en los objetos que ya usan las sesiones. En campaña, las variables y banderas propias del paquete reciben un prefijo estable. [Carga en campaña](../native-campaign-deployment.md)

## Recorrido para probar una edición

Abre una copia editable de Ruta 104 con sus atlas locales. Cambia una casilla o la orientación de un actor, guarda, cierra y abre de nuevo. Construye el paquete y pruébalo en el juego con su ranura aislada. Para una edición de conectividad, realiza el cruce en los dos sentidos y después recarga la partida.

```powershell
$forge = 'build/forge-studio/windows-x64/cli/forge.exe'
$project = 'content/authored/maps/Route104Campaign/project.json'
& $forge world validate --project $project
& $forge content build --project $project --output '.artifacts/forge/ruta104'
& $forge map playtest MAP_ROUTE104 --project $project
```

Pon un breakpoint en `ForgeWorkspace.Validate` para seguir un diagnóstico, en `Build` para inspeccionar el proyecto compilado y en `NativeWorldAdapter.Adapt` para ver qué recibe el juego. [Preparar los recursos de Ruta 104](../../content/authored/maps/Route104Campaign/README.md) · [Flujo de CLI y Studio](../../BUILD-AND-RUN.md#emerald-forge-studio-y-cli)
