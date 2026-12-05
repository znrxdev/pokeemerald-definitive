# Procedencia de contenido conservado

Las licencias de Godot y .NET recuperadas de los paquetes previos se conservan en esta carpeta con sus avisos originales. El feed mínimo de compilación contiene los paquetes oficiales originales sin modificar.

El contenido Pokémon seleccionado conserva la procedencia documentada en `content/provenance/`, los metadatos de mapas y los bundles originales. La promoción 051 no concede una licencia nueva sobre ese contenido ni le aplica automáticamente la licencia del motor. Los manifiestos distinguen origen gráfico, código recuperado y herramientas.

Los datos embebidos Core, World y actores se promovieron de la copia verificada 049; no se copió un repositorio completo ni se reasignaron licencias. La información histórica permanece en sus informes originales.

Creekside Survey define mapas y eventos nuevos. Forge construye sus atlas de desarrollo mediante copia local de los metatiles integrados de Petalburg, Ruta 102 y un interior de Oldale. El descriptor de cada copia registra el atlas y su huella. El runtime usa los recursos de actores, diálogo y audio que ya trae el juego. Los proyectos y paquetes generados van fuera de Git.

`tests/fixtures/forge/survey-garden` conserva una prueba sintética con geometría, diálogo y atlas creados para validar el formato.
