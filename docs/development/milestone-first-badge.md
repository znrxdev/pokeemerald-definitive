# Primera medalla Ã‚Â· integraciÃƒÂ³n aprobada en verificaciÃƒÂ³n

La campaÃƒÂ±a aprobada se genera con
`forge campaign build --project content/authored/hoenn.json --legacy . --output <destino>/NativeCampaign --json`.
Para ejecutar en el editor, situar los catÃƒÂ¡logos locales de actores, mÃƒÂºsica y sprites junto a project.godot. En Windows van junto al ejecutable. Los atlas de desarrollo se conservan fuera de Git.

## Actualización del gimnasio y los pasos en hierba

La puerta de Rustboro lleva ahora a `MAP_RUSTBORO_STONE_GYM` (11 × 20), editable en `maps/RustboroGym/project.json`. El montaje `interiors` de la receta sitúa al guía, Timo e Iria y conserva los scripts, las victorias y el recibo de la MT. Dos personajes de orientación completan el recorrido. Las partidas dentro de `MAP_RUSTBORO_CITY_GYM` conservan la sala anterior con su geometría de 15 × 17 y sus dos salidas. Cuando vuelven a entrar usan la nueva sala. La descripción de seis paquetes y las huellas de abajo documentan la entrega previa.

En la prueba gráfica se cargó un guardado anterior dentro del gimnasio, se salió a la ciudad y se volvió a entrar. Se comprobó la victoria previa de Timo, el combate con Iria, la medalla y la entrega única de la MT. Otra prueba partió del centro de Rustboro antes de ambos combates. Se verificaron las dos salidas y la recarga dentro de la sala nueva.

La presentación de hierba resuelve el terreno en coordenadas del mapa conectado durante el movimiento dirigido. La animación se dibuja debajo de los actores. La prueba de Blasco verificó los pasos de ambos personajes en Ruta 102, la captura y la devolución del control sin cambiar el guion.

## IntegraciÃƒÂ³n

Se reutilizan OldaleCampaign, PetalburgServices, RustboroServices y NorthRoutes. Route104Campaign incorpora la ruta, sus dos interiores y el bosque, con sus encuentros y entrenadores. QuarryCampaign adapta el gimnasio existente y aÃƒÂ±ade la entrega de la recompensa por el guÃƒÂ­a. Los seis paquetes conservan los identificadores del manifiesto. Forge transmite las sustituciones, conexiones y portales de la receta al contrato de campaÃƒÂ±a existente.

La [topologÃƒÂ­a aprobada](../route104-topology.md) une el oeste de Petalburg con el sur de Ruta 104 y el norte con Rustboro. El acceso sur del Estuario queda abierto. El norte se abre al alcanzar VAR_PETALBURG_WOODS_STATE = 1 en legacy-route104. Ganar a woods-aqua-grunt desbloquea el paso aunque falte espacio para la Great Ball. El empleado espera para entregarla una sola vez.

Timo precede a Iria. Los combates conservan los perfiles de campaÃƒÂ±a y las banderas FLAG_PROJECT_TRAINER_QUARRY_TIMO y FLAG_PROJECT_TRAINER_QUARRY_IRIA. El guÃƒÂ­a comprueba la victoria, FLAG_BADGE01_GET y FLAG_DEFEATED_RUSTBORO_GYM antes de ofrecer la MT39 (ID 620). La pesca, el ferry, las revanchas y los combates dobles quedan fuera del hito.

## Pruebas de integraciÃ³n

El arnÃƒÂ©s de integraciÃƒÂ³n verificÃƒÂ³ la navegaciÃƒÂ³n en ambos sentidos, siete partidas anteriores, el puente y sus elevaciones, las condiciones de los portales y la recompensa de Aqua desde ambas entradas con y sin espacio, incluida la recarga. La prueba grÃƒÂ¡fica usa partida y preferencias temporales en escritorio privado. El propietario aprobÃƒÂ³ la conexiÃƒÂ³n y el gimnasio.

## Partida anterior y compatibilidad

En Godot Debug, una copia de una partida V18 con Mudkip saliÃƒÂ³ de Petalburg, venciÃƒÂ³ a Cindy y Lyle, resolviÃƒÂ³ Aqua, guardÃƒÂ³ sobre el puente en (27,15) y volviÃƒÂ³ a cargar allÃƒÂ­. LlegÃƒÂ³ al Centro PokÃƒÂ©mon de Rustboro, recuperÃƒÂ³ los PS, venciÃƒÂ³ a Timo e Iria y cobrÃƒÂ³ una MT39 tras dos consultas al guÃƒÂ­a. GuardÃƒÂ³ en (27,20) al salir. Release comprobÃƒÂ³ Continue y F9 en otro proceso. Una tercera ejecuciÃƒÂ³n leyÃƒÂ³ las banderas y el inventario, visitÃƒÂ³ al guÃƒÂ­a y a Iria de nuevo, saliÃƒÂ³ y caminÃƒÂ³ hasta (27,21).

El perfil anterior de mochila no incluÃƒÂ­a el ID 620. El perfil ampliado solo se escribe cuando hay una pila que lo exige. La ficha permite identificar la MT en el bolsillo correspondiente. EnseÃƒÂ±ar el movimiento queda pendiente. La comprobaciÃƒÂ³n de recarga de Godot usa la escena indexada de CampaignTimeline porque la proyecciÃƒÂ³n de ÃƒÂ¡rboles iniciales pierde el estado de los cultivos en crecimiento.

## Ensamblados de Windows

SHA-256 de la instalaciÃ³n anterior y de la exportaciÃ³n final. Se conservaron los binarios de Battle, World, Content y MapImport tras comparar firmas y cuerpos de los mÃƒÂ©todos. Cambian Core y Application por la mochila, y Application y Godot por el volumen y las pestaÃ±as de Opciones. Godot incluye tambiÃƒÂ©n la correcciÃƒÂ³n del verificador. La transmisiÃƒÂ³n de enlaces pertenece a Forge.Core, externo al juego.

| Ensamblado | VersiÃ³n previa | VersiÃ³n aprobada |
| --- | --- | --- |
| Emerald.Application.dll | ED5BFA5B149E31979D272D1DE3DF9BE5D8ACBDC5181C9DE80BE816F533FE1FD5 | 4893CEC8E16C71035B1A03102651E68C353209BEF81A97EF3857BAA70CE1BED5 |
| Emerald.Battle.dll | 7403DA33BF747A5241F485B64A5B6A7EBA26DB9F58341464D89FCB0376371111 | IdÃƒÂ©ntico |
| Emerald.Content.dll | 8AB0BE3BEF2FC1C56112A3D1A57FB4F047F7C01D05CA1F42693B4DD8A817430F | IdÃƒÂ©ntico |
| Emerald.Core.dll | 958206E058A8977EB0535F314E5F5E8F2F2B0FF699F42B572A4B9EEE23E54106 | 1DC6AD29926DBC31CA93A25A732A0ACED514897443335283CC45BB65DCAB0F77 |
| Emerald.Godot.dll | 036F260DDF05DF32DAAD7CEDDE875F5A5B9B679516DEBDEDF94773B582B275D1 | 87517727DC5A392FE0886DF409CD9A0C51A0F038EE704CB45A560AF5E7936F4C |
| Emerald.MapImport.dll | 344985350BF9C5FB2E2BCA605FE655E2455D7D85F8A6F9AFF92272EC9A16D3E2 | IdÃƒÂ©ntico |
| Emerald.World.dll | 20F700DBFE988F7A51020A8994CCA2F21E818A9E89631C7D64AE9D0436F7D5C0 | IdÃƒÂ©ntico |
## AutorÃ­a y distribuciÃ³n

Studio abriÃ³ los dos proyectos y el editor de eventos mediante una prueba instrumental en escritorio privado. Los manifiestos que generÃ³ coincidieron byte por byte con los de la CLI. La verificaciÃ³n de servicios de Studio edita una copia del inventario de Oldale y abre el acompaÃ±amiento del empleado desde Eventos. Se comprobÃ³ su ediciÃ³n, guardado y empaquetado.

Las compilaciones Debug y Release de la soluciÃ³n terminaron sin avisos. Las suites xUnit de Core, Battle y Application pasaron en ambas configuraciones, con la omisiÃ³n preexistente del vector histÃ³rico de crÃ­ticos. Pasaron tambiÃ©n los seis arneses de consola en Release. La comprobaciÃ³n de pestaÃ±as con Godot leyÃ³ en el campo los volÃºmenes establecidos en el tÃ­tulo y conservÃ³ los cambios del campo tras reiniciar. Se usaron entradas simuladas y audio Dummy.

## Recorrido continuo desde New Game

Se mantuvo una misma partida temporal sin Developer Mode. Las entradas dirigidas de Release cubrieron la creación del jugador, el rescate, Treecko con el apodo HOJA, el primer combate, el entrenamiento, Oldale, el rival de Ruta 103 y el regreso al laboratorio. Se comprobaron la Pokédex y cinco Poké Balls. En Debug continuaron las deportivas, Ruta 102, los servicios de Petalburg, Norman, la captura de Wally y Scott.

Desde la salida oeste, el ensayo gráfico de Debug con los seis paquetes cruzó el bosque y ganó a Aqua. Se guardó sobre el puente, se volvió a entrar por Continue y se llegó a Rustboro. Tras curarse en el centro, HOJA ganó a Timo y a Iria. El guía entregó la MT39. Se verificó una sola unidad después de repetir la consulta. El jugador salió y guardó frente a la puerta. Otro proceso Release cargó el archivo. En Debug se comprobaron las banderas, la nueva visita al guía y a Iria y la devolución del movimiento al salir. La huella del guardado se mantuvo. El ejecutable Release instalado confirmó de nuevo Continue y F9 con la misma partida. La prueba combinó procesos Debug y Release, con audio Dummy y escritorios Win32 privados.

La evidencia local de las etapas reside en `.artifacts/badge-firstpath/phases.log`. Las capturas de la ruta, la victoria, las entregas y la recarga están en `.artifacts/pipeline/m1/production/evidence`. La distribución habitual del juego y la de Studio se actualizaron después de la aprobación. El lanzador local `Probar-primera-medalla.cmd` conserva una partida separada previa a Ruta 104 para repetir el tramo.
