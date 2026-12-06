@echo off
setlocal
set "manifest=%~dp0forge-packages\creekside-ranger\forge-package.json"
if not exist "%manifest%" (
    echo The Creekside Ranger Trial package is missing from this distribution.
    pause
    exit /b 1
)
start "" "%~dp0PokemonEmeraldDefinitive.exe" -- --developer-mode "--forge-package=%manifest%"
