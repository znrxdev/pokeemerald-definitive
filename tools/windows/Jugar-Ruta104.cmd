@echo off
setlocal
set "manifest=%~dp0forge-packages\route104-woods\forge-package.json"
if not exist "%manifest%" (
    echo The Route 104 and Petalburg Woods package is missing from this distribution.
    pause
    exit /b 1
)
start "" "%~dp0PokemonEmeraldDefinitive.exe" -- --developer-mode "--forge-package=%manifest%"
