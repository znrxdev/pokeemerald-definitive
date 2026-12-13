# Carga de paquetes en la campaña

La exportación de Windows carga `res://NativeCampaign/campaign-packages.json` desde el PCK. El preset declara `built_in_campaign` y el arranque informa de un error si falta el manifiesto. La [guía de autoría y compilación](development/data-driven.md) explica cómo generarlo en `src/Emerald.Godot/NativeCampaign` a partir de `content/authored/hoenn.json`. Cada entrada identifica su paquete y declara en `adaptMaps` qué mapas ya registrados puede adaptar sin cambiar sus IDs.

Las pruebas externas de Studio se abren explícitamente con `--forge-package` y su propio guardado. El montaje normal da prioridad a la campaña del PCK. Una carpeta junto al ejecutable solo se consulta en versiones de desarrollo sin manifiesto integrado ni marca `built_in_campaign`. En ese caso se conserva el arranque histórico si tampoco hay una carpeta instalada.

## Despliegue de desarrollo por carpeta

Los paquetes los compila `forge content build`. Coloca cada carpeta de salida, incluida su carpeta `assets`, bajo `NativeCampaign`. Usa únicamente archivos locales cuya procedencia esté revisada. El manifiesto identifica los paquetes esperados por ID y por SHA-256 del `forge-package.json`. El juego valida la versión del despliegue y las versiones, rutas e integridad de los paquetes y sus imágenes.

## Enlaces de integración

`connections` añade un cruce de borde recíproco. Cada registro contiene `from`, `to`, `direction` y opcionalmente `offset`. El desplazamiento usa casillas y la misma orientación que las conexiones de Forge. El registro necesita un paso transitable en ambos sentidos con elevaciones compatibles.

```json
{ "from": "MAP_LEGACY_TEST", "to": "MAP_NATIVE_TEST", "direction": "right", "offset": 1 }
```

`replacedConnections` identifica pares de bordes instalados que el despliegue sustituye. Cada registro usa `from`, `to`, `direction` y `offset`. Ambos extremos existentes deben coincidir con la dirección, el destino y el desplazamiento recíprocos. El motor retira el par del catálogo del despliegue antes de validar y colocar los enlaces nuevos. Los mapas y coordenadas conservan su identidad de guardado.

`warps` añade un par de portales recíprocos. Cada extremo identifica un mapa y las coordenadas `at`. Se requiere suelo libre y un acceso transitable en ambos extremos. El anexo mantiene los índices de warps existentes. Los portales se someten a las mismas transiciones de entrada, guardado y devolución de control que usa el juego.

Un portal puede declarar `condition` con `package`, `variable` y `value`. El motor lee la variable persistente en el espacio del paquete en ambos sentidos y vuelve a evaluarla antes de confirmar el cruce. Hasta cumplir la condición, el extremo se puede pisar y abandonar como suelo habitual, incluso al recuperar un guardado anterior situado allí.

```json
{ "package": "legacy-route104", "variable": "VAR_PETALBURG_WOODS_STATE", "value": 1 }
```

El siguiente manifiesto pertenece al recorrido privado con una compilación de Creekside Survey. Calcula de nuevo el SHA-256 si el archivo que vas a probar difiere.

```json
{
  "schemaVersion": 1,
  "packages": [
    {
      "id": "forge-creekside-composition",
      "manifest": "creekside/forge-package.json",
      "sha256": "db76846e63d68057d312041e17a8b653a545b2c07a817e954f526d00465cd853"
    }
  ],
  "warps": [
    {
      "from": { "map": "MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB", "at": { "x": 6, "y": 6 } },
      "to": { "map": "MAP_FORGE_CREEK", "at": { "x": 2, "y": 4 } }
    }
  ]
}
```

Los enlaces nuevos requieren al menos un mapa nativo y extremos registrados en el catálogo resultante. Los mapas, direcciones y casillas ocupados, las referencias antiguas que quedarían habilitadas indirectamente y las disposiciones incompatibles se rechazan. Las conexiones internas de un paquete siguen declarándose en su propio proyecto.

El juego mantiene los mapas y eventos en el catálogo de la partida. La campaña usa su ranura, preferencias y estado habitual de Developer Mode. Las banderas y variables de producción incluyen el ID del paquete, por lo que dos paquetes pueden definir sus propios nombres y conservarlos en el mismo guardado. Los perfiles aislados de Forge mantienen sus rutas y claves anteriores. Conserva los IDs y la ubicación de los mapas publicados y mantén instalado el paquete si algún guardado termina en él.

## Verificación privada

El ejemplo de enlaces anterior requiere una exportación de desarrollo sin la marca `built_in_campaign` y sin campaña en el PCK. Usa una copia con el manifiesto externo y otra sin él para crear la partida de prueba. Conserva la misma sesión temporal en las ejecuciones siguientes. Para la distribución actual, sigue el [recorrido de Oldale](development/data-driven.md#verificar-la-exportación).

```powershell
python -B tools/run_private_godot.py --executable $baseGame -- --new-game-validation=opening --player-identity-seed=1
python -B tools/run_private_godot.py --session $session --executable $baseGame --timeout 180 -- --new-game-validation=story
python -B tools/run_private_godot.py --session $session --executable $game -- --native-campaign-proof=write
python -B tools/run_private_godot.py --session $session --executable $game -- --native-campaign-proof=read
```

La prueba usa una partida de campaña que ya recibió su inicial en el laboratorio. Desde **Continue**, cruza del laboratorio a Creekside, habla con el guía y guarda desde la pausa. La recarga comprueba la ubicación y el progreso del diálogo y permite regresar al laboratorio. Los enlaces de esa demostración son temporales y se definen en la copia privada de la exportación.

La campaña comprueba que todos los sprites de NPC y las pistas especificadas estén disponibles. Los sprites de campo históricos que faltan en la instalación se cargan desde `campaign-actors/catalog.json` y sus hojas PNG junto al juego. Haz una prueba aislada con `--forge-package` si todavía faltan pistas. Ese modo conserva sus IDs y deja en silencio el mapa correspondiente.
