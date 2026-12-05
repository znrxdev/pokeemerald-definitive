---
name: emerald-forge
description: Crea, edita e inspecciona mapas, atlas y eventos nativos con Emerald Forge CLI y Studio. Úsala al validar paquetes externos jugables o comprobar el recorrido de autoría entre ambas herramientas y el motor.
---

# Emerald Forge

- Usa los contratos de `Emerald.Content` y las operaciones de `Emerald.Forge.Core` desde ambas herramientas. Conserva IDs y procedencia de atlas. Genera Creekside Survey con `demo create --legacy` para probar arte integrado y servicios de campaña. Reserva el [fixture Survey Garden](../../../tests/fixtures/forge/survey-garden/project.json) para pruebas de contrato.
- Inspecciona mapas existentes con `--legacy` o **Open legacy…**. Lee geometría, terreno, entidades y atlas efectivos. Transfiere la paleta a un proyecto independiente mediante `project from-legacy` o **New project using this tileset…**. Usa referencias `campaignGraphics` y `campaignMusic` para acceder a la presentación común del juego.
- Edita regiones con **Paint** o `map apply`. Edita enlaces recíprocos en una operación `world apply`. Usa `--dry-run`, la huella de `map inspect` para comparar revisiones y `world validate` antes de crear el paquete. Conserva los archivos de entrada fuera del directorio de salida.
- Prueba con `content build` y `map playtest`. Para recorridos automatizados, usa el lanzador Win32 privado y los argumentos de prueba de la [guía](../../../BUILD-AND-RUN.md#emerald-forge-studio-y-cli). Comprueba el cambio de arte o terreno y su consecuencia en la exploración. Si el alcance incluye eventos, enlaces o portales, llega hasta el retorno y la recarga.
- Al cambiar una operación compartida, verifica su salida en CLI y Studio. Confirma que el juego abre el paquete construido desde ese proyecto. Usa la campaña vigente solo como fixture independiente y conserva la distribución de Studio separada.
