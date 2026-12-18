# Primera medalla · integración aprobada en verificación

La campaña aprobada se genera con
`forge campaign build --project content/authored/hoenn.json --legacy . --output <destino>/NativeCampaign --json`.
Para ejecutar en el editor, situar los catálogos locales de actores, música y sprites junto a project.godot. En Windows van junto al ejecutable. Los atlas de desarrollo se conservan fuera de Git.

## Integración

Se reutilizan OldaleCampaign, PetalburgServices, RustboroServices y NorthRoutes. Route104Campaign incorpora la ruta, sus dos interiores y el bosque, con sus encuentros y entrenadores. QuarryCampaign adapta el gimnasio existente y añade la entrega de la recompensa por el guía. Los seis paquetes conservan los identificadores del manifiesto. Forge transmite las sustituciones, conexiones y portales de la receta al contrato de campaña existente.

La [topología aprobada](../route104-topology.md) une el oeste de Petalburg con el sur de Ruta 104 y el norte con Rustboro. El acceso sur del Estuario queda abierto. El norte se abre al alcanzar VAR_PETALBURG_WOODS_STATE = 1 en legacy-route104. Ganar a woods-aqua-grunt desbloquea el paso aunque falte espacio para la Great Ball. El empleado espera para entregarla una sola vez.

Timo precede a Iria. Los combates conservan los perfiles de campaña y las banderas FLAG_PROJECT_TRAINER_QUARRY_TIMO y FLAG_PROJECT_TRAINER_QUARRY_IRIA. El guía comprueba la victoria, FLAG_BADGE01_GET y FLAG_DEFEATED_RUSTBORO_GYM antes de ofrecer la MT 620. La pesca, el ferry, las revanchas y los combates dobles quedan fuera del hito.

## Comprobaciones en curso

El arnés de integración verificó la navegación en ambos sentidos, siete partidas anteriores, el puente y sus elevaciones, las condiciones de los portales y la recompensa de Aqua desde ambas entradas con y sin espacio, incluida la recarga. La prueba gráfica usa partida y preferencias temporales en escritorio privado. El propietario aprobó la conexión y el gimnasio.

## Partida anterior y compatibilidad

En Godot Debug, una copia de una partida V18 con Mudkip salió de Petalburg, venció a Cindy y Lyle, resolvió Aqua, guardó sobre el puente en (27,15) y volvió a cargar allí. Llegó al Centro Pokémon de Rustboro, recuperó los PS, venció a Timo e Iria y cobró una MT39 tras dos consultas al guía. Guardó en (27,20) al salir. Release comprobó Continue y F9 en otro proceso. Una tercera ejecución leyó las banderas y el inventario, visitó al guía y a Iria de nuevo, salió y caminó hasta (27,21).

El perfil anterior de mochila no incluía el ID 620. El perfil ampliado solo se escribe cuando hay una pila que lo exige. La ficha permite identificar la MT en el bolsillo correspondiente. Enseñar el movimiento queda pendiente. La comprobación de recarga de Godot usa la escena indexada de CampaignTimeline porque la proyección de árboles iniciales pierde el estado de los cultivos en crecimiento.

## Ensamblados de Windows

SHA-256 del juego instalado y de la candidata. Se conservaron los binarios de Battle, World, Content y MapImport tras comparar firmas y cuerpos de los métodos. Cambian Core y Application por la mochila, y Application y Godot por las opciones de volumen. Godot incluye también la corrección del verificador. La transmisión de enlaces pertenece a Forge.Core, externo al juego.

| Ensamblado | Instalado | Candidata |
| --- | --- | --- |
| Emerald.Application.dll | ED5BFA5B149E31979D272D1DE3DF9BE5D8ACBDC5181C9DE80BE816F533FE1FD5 | 9022529E92C4F7915AE3B0E78254F5486B13AD3BFF060690A78D080714808F05 |
| Emerald.Battle.dll | 7403DA33BF747A5241F485B64A5B6A7EBA26DB9F58341464D89FCB0376371111 | Idéntico |
| Emerald.Content.dll | 8AB0BE3BEF2FC1C56112A3D1A57FB4F047F7C01D05CA1F42693B4DD8A817430F | Idéntico |
| Emerald.Core.dll | 958206E058A8977EB0535F314E5F5E8F2F2B0FF699F42B572A4B9EEE23E54106 | 648E07CA438A980D6881C5963E56D76509A05BC4AB0DA24E72A69A37873B240D |
| Emerald.Godot.dll | 036F260DDF05DF32DAAD7CEDDE875F5A5B9B679516DEBDEDF94773B582B275D1 | 2607758A3D6E4DFC4906E0E76FEFCF65ED2991DDEBCC4E38128A117857AEAB9C |
| Emerald.MapImport.dll | 344985350BF9C5FB2E2BCA605FE655E2455D7D85F8A6F9AFF92272EC9A16D3E2 | Idéntico |
| Emerald.World.dll | 20F700DBFE988F7A51020A8994CCA2F21E818A9E89631C7D64AE9D0436F7D5C0 | Idéntico |
## Continuidad

El tramo Petalburg–medalla está verificado con una partida previa. Sigue en curso la comprobación desde New Game sin saltos. Los hitos de guardado y sus huellas se escriben localmente en `.artifacts/badge-firstpath/phases.log`. El directorio de trabajo `.artifacts/pipeline/m1` contiene la copia de los ocho archivos de reanudación, el proyecto aislado de Godot, las rutas de entrada de prueba y la candidata de Windows. El lanzador local Probar-primera-medalla.cmd usa una copia previa en Petalburg, guardados y preferencias independientes. La receta habitual produjo paquetes idénticos a la candidata. Se preservan los archivos locales de ForgeStudioSmokeTest y la rama de opciones por pestañas.
