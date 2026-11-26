# CampaÃ±a 003 Â· Pursuit en Battle

**Estado** `RUNTIME_VERIFIED` para aprendizaje, uso normal y recarga. `UNIT_TESTED` para intercepciÃ³n de cambios voluntarios en individuales y dobles. `OWNER_PLAYTEST_PENDING` para este incremento.

| Contrato | ImplementaciÃ³n | VerificaciÃ³n |
| --- | --- | --- |
| Movimiento normal | El catÃ¡logo resuelve tipo Siniestro, categorÃ­a fÃ­sica, potencia 40, precisiÃ³n 100 y 20 PP. El aprendizaje de Treecko al 16 usa su tabla de niveles existente. | Pruebas del catÃ¡logo, daÃ±o y PP. Ambos clientes ganaron la EXP en combate, reemplazaron Leer y usaron Pursuit en el siguiente entrenador. Contra Seedot registraron 13 PS de daÃ±o. |
| Cambio voluntario | Se intercepta antes de retirar al combatiente. La potencia base pasa a 80 y se omite la tirada de precisiÃ³n. Los estados, PresiÃ³n, daÃ±o, contacto y supervivencia siguen los servicios compartidos de Battle. | Pruebas de persistencia de PS del saliente, relevo intacto, KO y selecciÃ³n forzada posterior, PresiÃ³n y amedrentamiento del atacante. Se probÃ³ el cambio del jugador en combate salvaje y el cambio del entrenador. |
| Dobles | Los perseguidores elegibles apuntan al saliente en orden de acciones. Cada uno consume su acciÃ³n una sola vez. | Caso dirigido con dos perseguidores y objetivo originalmente distinto. |
| PresentaciÃ³n | La cola conserva la identidad saliente hasta mostrar el golpe. Ante KO muestra el desmayo y espera el cambio forzado. La adaptaciÃ³n de Godot usa un fundido oscuro propio, el impacto integrado y `SE_M_COMET_PUNCH`. | Pruebas de orden de clips, capturas del ataque normal y eventos de audio en ambos procesos con controlador Dummy. |
| Guardado | El archivo conserva el identificador 228 y los PP sin ampliar el esquema. | V15 escrito en ambos hosts y leÃ­do en el otro, con igualdad de estado y SHA-256. Carga de un V16 legal anterior en ambos hosts. |

Pasaron 3.699 pruebas de .NET, nueve del incremento. Se mantuvo una omisiÃ³n histÃ³rica del orÃ¡culo de daÃ±o C. Las corridas grÃ¡ficas partieron de una copia del guardado legal de May tras Scott con un Treecko preparado al 15, a un punto de experiencia del 16 y con Quick Attack. La preparaciÃ³n inicial es una condiciÃ³n de prueba dirigida. El progreso de combate y las decisiones de aprendizaje se ejecutaron por los controles del juego.

Las pruebas de intercepciÃ³n y sus clips se verificaron en el motor y en Application. Queda por recorrer en clientes grÃ¡ficos la intercepciÃ³n durante un cambio. Pursuit durante movimientos de pivote queda pendiente. El paso a Grovyle al 16 se aplazÃ³ explÃ­citamente porque falta su perfil de presentaciÃ³n en combate. Se conserva Treecko con la experiencia y los movimientos ganados.

Los recibos y las capturas estÃ¡n en `evidence/C003-BATTLE-PURSUIT-1` del workspace de desarrollo. Consulta `verification.json` y `runtime-3/result.json`.
