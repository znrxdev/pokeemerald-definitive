@echo off
setlocal
pushd "%~dp0..\.." || exit /b 1
set "forge=build\forge-studio\windows-x64\cli\forge.exe"
set "demo=.artifacts\forge\creekside-composition"
if not exist "%forge%" (
    echo Forge CLI was not found beside the Studio distribution.
    goto failure
)
if not exist "%demo%\project.json" (
    "%forge%" demo create --legacy . --output "%demo%"
    if errorlevel 1 goto failure
)
"%forge%" map playtest MAP_FORGE_CREEK --project "%demo%\project.json"
if errorlevel 1 goto failure
popd
exit /b 0

:failure
popd
pause
exit /b 1
