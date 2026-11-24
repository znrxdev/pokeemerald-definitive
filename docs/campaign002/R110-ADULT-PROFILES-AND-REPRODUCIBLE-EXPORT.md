# R110 · Beautifly, Dustox y Gust

R110 corresponde al commit `fb2a66e0f6aa3c727a8b3b89de6290f40ee53b4f` de `feature/campaign002-route102-petalburg-scott`.
La validación de este incremento es `RUNTIME_VERIFIED` para el alcance descrito.
Campaña 002 sigue `PARTIAL` y `NOT_PROMOTED`.

| Contrato | Implementación | Verificación | Evidencia del staging |
| --- | --- | --- | --- |
| Silcoon y Cascoon evolucionan al nivel 10 | Los dos perfiles reutilizan sprites, pistas y sonidos originales ya proyectados en R105 y R107. Battle, evolución, Summary y PC comparten los selectores de recursos. | Ambos perfiles evolucionan y ofrecen reemplazar un movimiento con la lista llena. Pruebas de reglas cubren las dos máscaras de habilidad posibles en cada línea. | `evidence/C002-R110-PROFILES-3` |
| Gust se aprende al evolucionar y funciona en el siguiente combate | Move 16 entra por el catálogo de Battle, conserva PP35 e integra el tornado, impacto y dos cues en el reproductor común. Compound Eyes, Swarm y Rivalry tienen pruebas de sus reglas de combate. | En Godot y Windows el turno de Gust dejó al oponente en 0 PS y pasó a 34/35 PP. Se capturaron el tornado y el impacto. El audio se verificó mediante el driver Dummy y los dos cues del motor. | `evidence/C002-R110-PROFILES-3/result.json` |
| GameSave V16 preserva el perfil después del combate | El juego guarda desde su menú normal. Las máscaras de habilidad se conservan con la ranura exacta desconocida. | Godot guardó Beautifly y Windows lo cargó. Windows guardó Dustox y Godot lo cargó. Se compararon bytes, identidad, RNG, posición, equipo y PP entre procesos. | `evidence/C002-R110-PROFILES-3/*/adult110.json` |
| Nueva Partida llega hasta el final del evento de Scott | Los controladores de prueba entregan teclas a la entrada normal. | Brendan con Torchic en Godot y May con Mudkip en Windows. Blasco capturó a Ralts, concluyó Scott y el control volvió en Petalia. Los recorridos usaron la secuencia de historia del juego. | `evidence/C002-R110-SCOTT` |
| La compilación se recupera desde Git | El export se generó a partir de `git archive` del commit publicado, restaurando los recursos y paquetes del toolchain. | .NET Debug y Publish, importación en Godot, export Release PE x64 y arranque del frontend en modo headless. Los 193 archivos del export se retiraron al finalizar. | `evidence/C002-R110-GIT-EXPORT-3/result.json` |

El archivo inicial para ambos perfiles fue una copia del V16 obtenido jugando en R109.
La validación preparó uno de los capullos al nivel 9 justo antes del siguiente nivel.
La experiencia, evolución, aprendizaje, combate y guardado se resolvieron con el juego.
Los recorridos hasta Scott fueron dirigidos. Las validaciones gráficas usaron assemblies
de R110, el pack base de R106 y recursos suplementarios originales. La reconstrucción
del export Release desde Git se verificó por separado.

Pasaron 3.622 pruebas xUnit, con una omisión histórica del oráculo C de daño.
También pasaron 245 escenarios de mundo/importación y el smoke de PoC.
Sello de recibos locales SHA-256 `30e3b8c8aab7db2148329f926499f36f1e2ced6ce380e209a7154b6d136f7450`.

## Reconstrucción

Usa Godot Mono 4.7.2, sus plantillas Windows x64, el SDK .NET 10.0.402 del global.json
y los paquetes de runtime .NET 8.0.32 del feed local de esta validación. El NuGet.Config
del repositorio resuelve el feed compartido en `../toolchains/nuget/godot-4.7.2`
respecto al checkout. Sitúa el checkout y el destino del export en un directorio temporal.
El coordinador conserva el inventario y los hashes de las plantillas y los paquetes.

1. Recupera el commit de la rama remota y extrae su árbol con `git archive`.
2. Compila `src/Emerald.Godot/Emerald.Godot.csproj` con `dotnet build` antes de importar.
3. Desde la carpeta del proyecto, importa con `Godot --headless --editor --import --quit`.
4. Exporta con `Godot --headless --export-release "Windows x64" <ruta-temporal.exe>`.
5. Valida con el host y la partida privada que correspondan. Conserva comando, commit, resultados y
   hashes. Retira los ejecutables, packs, assemblies y cachés temporales de ese intento.

La primera reconstrucción detectó que Godot intentaba cargar el autoload antes
de compilar el ensamblado. Publish detectó además la ruta ausente del feed en el
checkout temporal. Se restauraron los paquetes verificados, se centralizaron las
plantillas y se compiló antes de importar. El tercer intento arrancó el frontend
del export reconstruido desde Git.
