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

## Estado

`fcc-doctor` ejecutó correctamente y detectó Codex CLI `0.163.0-alpha.10.2`. `fcc-server` arrancó y respondió en `http://127.0.0.1:8082/admin`; después se detuvo el proceso de prueba. No hay proveedor configurado (`configuration.status=missing`, `model_discovery=unavailable`). Por tanto, el enrutamiento a un modelo gratuito y una solicitud real siguen **PENDING**: requieren que el usuario configure una clave propia en Admin UI.
