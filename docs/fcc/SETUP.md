# Free Claude Code — preparación reproducible

FCC se mantiene fuera del árbol de Pokémon. La auditoría local usó:

- Repositorio: `https://github.com/Alishahryar1/free-claude-code`
- Commit: `f919f46de3aef9b1602e2dc6c164219d4b87a684`
- Versión descrita por el checkout: `v6.16.15-1-gf919f46`
- Versión instalada desde ese commit: `6.16.16.dev1+gf919f46de`

## Entorno detectado

La sesión sí está ejecutándose en Windows x64 (`Microsoft Windows NT 10.0.26300.0`), con PowerShell, Git, Python 3.12, Node.js y Codex CLI disponibles. MSYS2 sí existe en `C:\msys64`; la toolchain UCRT64 contiene `gcc`, `cpp`, `pkg-config` y `arm-none-eabi-gcc`.

## Instalación revisada

El instalador oficial `scripts/install.ps1` fue leído antes de ejecutarlo. FCC requiere Python `3.14.7` y uv `>=0.12.13`; instala lanzadores como `fcc-server` y `fcc-codex`. Se instaló FCC desde el checkout auditado mediante uv, sin modificar el proyecto Pokémon; los lanzadores quedan bajo `C:\Users\PC\.local\bin`.

Para instalar de forma explícita en Windows, después de revisar el prompt del instalador:

```powershell
& ([scriptblock]::Create((irm "https://raw.githubusercontent.com/Alishahryar1/free-claude-code/main/scripts/install.ps1")))
```

Para iniciar Codex a través del proxy FCC:

```powershell
fcc-codex
```

FCC inicia el servidor local y expone su Admin UI. El proveedor debe configurarse allí. No se guardan claves en este repositorio.

## Proveedor de coste cero

FCC documenta OpenRouter con `open_router/openrouter/free` y NVIDIA NIM con modelos gratuitos sujetos a límites. La gratuidad y los límites son variables y requieren una clave del proveedor; no se inventó ni se almacenó ninguna credencial. La primera configuración recomendada es un único proveedor gratuito, sin fallback de pago.

RTK y Headroom quedan desactivados inicialmente. Deben activarse sólo después de una prueba comparativa que confirme que no ocultan diagnósticos de compilación o regresión.

## Estado verificado (2026-10-19)

`fcc-doctor` PASS con Codex CLI `0.163.0-alpha.10.2`. La configuración activa usa
únicamente NVIDIA NIM:

- `model_routing.model=nvidia_nim/nvidia/nemotron-3-super-120b-a12b`.
- `model_fallbacks=null`.
- OpenAI, Anthropic y los demás proveedores de nube aparecen sin configurar.
- `model_discovery=nvidia_nim:ready` y `errors=[]`.

Se ejecutó una solicitud real mediante un proceso `fcc-codex` independiente en el
directorio aislado `C:\Users\PC\Documents\Codex\fcc-provider-smoke`. El modelo
leyó `input.txt`, creó `result.txt` con `PASS-FCC-TOOL-TEST` y ejecutó un comando
de terminal para imprimirlo. Los logs de `C:\Users\PC\.fcc\logs\server.log`
registraron `provider_id=nvidia_nim`, el modelo anterior y respuestas HTTP `200`
de `https://integrate.api.nvidia.com/v1/chat/completions`. Resultado: **PASS**;
no se observó fallback a OpenAI ni a un proveedor de pago.

La primera inferencia tardó aproximadamente 15 s y las siguientes entre 1,2 y
8 s. Son mediciones de esta prueba, no una garantía de disponibilidad o coste:
NVIDIA puede aplicar límites y cambiar sus condiciones. La conversación actual de
Codex no se migró; sólo se validó el proceso separado `fcc-codex exec`.

Para iniciar una sesión posterior a través de FCC:

```powershell
$env:PATH = "C:\Users\PC\.local\bin;$env:PATH"
fcc-codex
```

La clave no está almacenada en este repositorio ni aparece en los logs publicados.
