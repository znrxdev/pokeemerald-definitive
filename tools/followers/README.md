# Recursos de acompañantes

El juego busca gráficos de exploración por ID nativo de especie, forma, variante, género y condición variocolor. Una entrada con `Gender: null` comparte sus gráficos entre géneros. `Shiny: null` identifica exclusivamente partidas antiguas cuya apariencia variocolor se desconoce. Las entradas de forma o paleta distinta se resuelven por su propia clave. La partida guarda la personalidad del acompañante y el catálogo consulta su especie actual tras una evolución.

El [catálogo integrado](../../src/Emerald.Godot/Followers/catalog.json) reutiliza el actor direccional de Zigzagoon normal. Los muñecos de los iniciales, sus iconos y retratos, y los Vigoroth de la mudanza carecen de una hoja direccional apropiada para su uso como acompañantes. Las opciones se habilitan a medida que se incorporan hojas compatibles con su procedencia.

El árbol histórico `phase2/native-runtime` enumera las hojas y paletas de los tres iniciales, sus evoluciones y varias especies tempranas. Una lectura ordinaria de Git recuperó el blob faltante de la hoja de Treecko en el almacén del clon parcial. Es un PNG indexado de 192 × 32 píxeles. En la misma carpeta se listan `overworld_normal.pal` y `overworld_shiny.pal`. La carpeta de Torchic también lista `overworldf.png`. Los créditos históricos consultados no identifican el permiso aplicable a estas hojas concretas y la búsqueda en las copias de desarrollo y respaldos disponibles no encontró un paquete acreditado. [Rama histórica](https://github.com/znrxdev/pokeemerald-definitive/tree/phase2/native-runtime)

## Importar un paquete local

`import_pack.py` requiere Python y Pillow. Toma un manifiesto y ruta de salida nueva. Cada `Image` es un PNG local junto al manifiesto o en una subcarpeta. La herramienta lee la rejilla de izquierda a derecha y de arriba abajo, valida los fotogramas en uso y la transforma en una tira horizontal. Conserva las huellas SHA-256 y el campo `Provenance` con el origen y las condiciones de cada hoja.

En un paquete autorizado que use hojas indexadas, añade `Palette` con el nombre del archivo JASC-PAL contiguo o en una subcarpeta. El importador admite 16 colores, convierte cada canal a RGB5 expandido y trata el índice 0 como transparente. Para una apariencia normal y su versión variocolor, declara dos entradas con su propio ID, condición `Shiny` y paleta. Pueden compartir el mismo PNG y las definiciones de animación. Una variante de género con hoja propia usa su propio PNG y animaciones.

```powershell
python -B tools/followers/import_pack.py ruta/al/manifiesto.json --out .artifacts/followers
```

Copia la carpeta `followers` generada a la carpeta de datos de usuario del juego, junto a `saves`. Puedes abrirla con **Proyecto → Abrir carpeta de datos de usuario** en el editor. Se carga en el siguiente arranque. El juego consulta primero el paquete local y después el catálogo integrado. Las texturas locales se leen directamente de `user://followers/images` y la exportación a `.pck` usa los recursos del proyecto. [Carpetas de datos de Godot](https://docs.godotengine.org/en/stable/tutorials/io/data_paths.html#accessing-persistent-user-data-user)

### Manifiesto de ejemplo

Esta entrada representa una hoja de ejemplo de 32 × 32 píxeles por fotograma. `AnchorX` y `AnchorY` indican el punto de apoyo desde la esquina superior izquierda, en la orientación sin reflejar. El motor ajusta el anclaje horizontal cuando `FlipH` es verdadero. Las cuatro animaciones `ANIM_STD_FACE_*` son obligatorias. Las secuencias `ANIM_STD_GO_*` y `ANIM_RUN_*` se usan al caminar y correr si están disponibles para cada dirección. Al correr se reutiliza la marcha cuando falta su secuencia, y se conserva la postura direccional si tampoco hay marcha.

```json
{
  "Schema": 1,
  "Entries": [
    {
      "Id": "fixture",
      "Species": 263,
      "Form": "base",
      "Variant": "default",
      "Gender": null,
      "Shiny": false,
      "Image": "fixture.png",
      "Width": 32,
      "Height": 32,
      "AnchorX": 16,
      "AnchorY": 32,
      "Provenance": "Autor, origen o revisión y términos de uso de la hoja",
      "Animations": {
        "ANIM_STD_FACE_SOUTH": [{ "Frame": 0, "Ticks": 8, "FlipH": false }],
        "ANIM_STD_FACE_NORTH": [{ "Frame": 1, "Ticks": 8, "FlipH": false }],
        "ANIM_STD_FACE_WEST": [{ "Frame": 2, "Ticks": 8, "FlipH": false }],
        "ANIM_STD_FACE_EAST": [{ "Frame": 2, "Ticks": 8, "FlipH": true }]
      }
    }
  ]
}
```

El juego usa `base` y `default` con los IDs actuales de especie, incluidos los IDs propios de formas regionales. El catálogo también admite claves con forma y variante explícitas.

### Referencias y procedencia

- `pokeemerald-expansion` registra gráficos de exploración en las fichas de especie, con paletas propias para variocolor. La versión 1.9 documenta a los colaboradores que aportaron hojas y la opción de ocultar un seguidor si su especie carece de gráficos. [Datos de especie de Expansion](https://github.com/rh-hideout/pokeemerald-expansion/blob/master/src/data/pokemon/species_info.h) · [Cambios de Expansion 1.9](https://github.com/rh-hideout/pokeemerald-expansion/blob/master/docs/changelogs/1.9.x/1.9.0.md)
- Pokémon Essentials publica su repositorio bajo CC BY-NC-SA 4.0 y se instala sobre una base de RPG Maker XP. Following Pokémon EX publica sus propias indicaciones de créditos y agrupa las hojas normales y variocolor en directorios separados, usando el identificador interno en los nombres. [Licencia de Essentials](https://github.com/Maruno17/pokemon-essentials/blob/master/LICENSE) · [Following Pokémon EX en Eevee Expo](https://eeveeexpo.com/resources/516/)
- SpriteCollab documenta la licencia CC BY-NC 4.0 y distingue los gráficos originales de Chunsoft en su repositorio. Los permisos de aportes comunitarios cubren los derechos que puedan licenciar sus titulares. Conserva los créditos específicos de cada hoja y comprueba el permiso de redistribución del arte antes de empaquetarlo. [Términos y reglas de SpriteCollab](https://github.com/PMDCollab/SpriteCollab/blob/master/README.md) · [Licencia de SpriteCollab](https://github.com/PMDCollab/SpriteCollab/blob/master/LICENSE.md)
