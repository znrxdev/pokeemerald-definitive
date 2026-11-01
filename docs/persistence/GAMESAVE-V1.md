# GameSave V1 canónico

Formato EmeraldDefinitive.GameSave, schemaVersion1, compatibility canonical-domain-v1. DTOs GameSaveV1/GameSaveStateV1 en Emerald.Application. No es compatible con saves GBA, SaveJSONv2 histórico ni snapshots de 067. Una versión o contrato desconocidos se rechazan sin crear partida nueva. Una migración futura tendrá que validar el formato origen y producir un candidato V1 antes de cambiar owners; no existe un motor de migraciones anticipado.

## Modelo y ownership

ApplicationGameState sigue siendo el owner de una PartyState, InventoryState, WalletState y Sfc32Random STREAM1. El DTO tiene6slots ordenados connulls; incluye personality, especie/forma por ID fuente, nivel/EXP, naturaleza,6IV,6EV, ability,HP, movimientos/PP/maxPP,estado/counters,nickname,heldItem,Pokerus. MaxHP/stats son derivados. IVs se codifican sin pérdida en base64 por byte[] de System.Text.Json; EVs son6enteros. El modelo actual no tiene OTID, nombres OT, género Pokémon o identidad nativa adicional: no se inventan.

Se reutiliza InventoryCheckpoint104 para capacidad/perfil pockets y restauración. WorldPersistentState conserva identidad de jugador,mapa/posición/facing/elevación,vars/flags,ledger de rewards/items,consumos,triggers,objetos removidos/dinámicos,metatiles y gates. NativeObjectRegistry conserva actores activos,poses,contador de ciclo y posiciones/movement types permanentes. El JSON referencia esos valores; no conserva el objeto runtime completo.

No hay segundo stream persistente: la generación local del equipo rival recibe un estado explícito temporal. No se serializan delegates ni se inventa una seed al cargar. Sin un proveedor real/dirigido, un nuevo entrenador no derrotado sigue bloqueado explícitamente por identidad; los entrenadores ya derrotados continúan por sus flags sin generar equipo ni consumir RNG.

## Estados permitidos

Mundo estable, sin evento/batalla/input lock, movimiento o warp activo ni escena con jugador oculto. Victoria con resultado confirmado y diálogo posterior cerrado. Una derrota estable puede conservar party debilitada, sin curación o whiteout inventado. El índice activo debilitado se restaura mediante Core.PartyState.FromPersistentState, que no permite seleccionarlo para una acción. La entrada neutral pendiente de UI no es progreso narrativo y se reconstruye.

Se rechazan eventos suspendidos, intro/batalla/resultado no confirmado, movimiento/warp y actores con movimiento bloqueado. No se guarda media recompensa: su commit canónico es síncrono y el guardado ocurre después de cerrar el evento.

## Escritura, integridad y recuperación

GameSaveStore escribe únicamente un slot simple .json en el directorio de datos configurable. Godot usa user://saves por defecto o --save-dir=<privado>; no escribir dentro del árbol fuente, repositorios o a través de reparse points. En Windows V1 se limita a NTFS local.

Captura validada → temporal CreateNew en mismo directorio → Flush(true) → lectura/validación de bytes y candidato completo → File.Move sin overwrite para primer guardado o File.Replace con backup único para actualización. Un lock FileShare.None serializa escritores cooperantes. No se trunca el destino ni se elimina el anterior para publicar. No se borran automáticamente backups, lockfiles vacíos o temporales fallidos. Los saves normales son pequeños y esos residuos se tratan por retención explícita, no por una limpieza del proyecto.

El SHA-256 del state JSON canónico detecta corrupción accidental; NO es firma, cifrado ni protección frente a edición deliberada. Se rechazan campos faltantes/desconocidos/duplicados y archivos superiores a2MiB. Después se validan referencias de mapa,HP/PP/especie/EXP,slots/identidades,bolsa,RNG,actores y coherencia de ledgers. La carga construye un candidato completo y Godot cambia OverworldSessionOwner solo tras éxito. Un fallo conserva la sesión activa.

Límites reales: File.Replace/ReplaceFile no se presenta como transacción universal resistente a cortes de energía. La documentación Win32 describe errores1175/1176/1177 y REPLACEFILE_WRITE_THROUGH no soportado. Se pide backup siempre. Si un fallo deja el destino ausente y el anterior en el backup, se intenta renombrar ese backup de vuelta sin overwrite; si falla, se informa su ruta y se conserva. No se sobrescribe un destino que sí exista durante la recuperación. No se promete durabilidad del directorio ante fallo físico del SSD.

Referencia primaria: https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-replacefilew . La prueba de error1177 recrea el estado de filesystem de forma controlada; no afirma provocar naturalmente ese fallo del kernel. La prueba con archivo abierto reproduce un fallo real de sustitución Windows y verifica que el anterior sigue íntegro.

## UI y reproducción

F5 guarda; F9 valida y carga, con feedback explícito. --load-save=gamesave-v1.json carga al arrancar sin iniciar una partida dirigida. --save-slot permite un nombre de slot; --save-dir el directorio. Un inicio dirigido --trainer-start existente se utiliza solo cuando se pide; no se ejecuta por cargar.

PruebaA: --gamesave-proof=write --save-dir=<nuevo privado> --evidence-dir=<A>. Usa el mismo menú/Battle real, confirma la victoria original de Rick, guarda y cierra. PruebaB en proceso nuevo: --gamesave-proof=read --save-dir=<mismo> --evidence-dir=<B>. No recibe --trainer-start. Carga el disco, habla con Rick y exige diálogo posterior,sin Battle/pago/EXP/draws adicionales; comprueba además el comandoF9 y owner real. Los lanzadores deben usar el escritorio privado inactivo; nunca el escritorio del propietario. Estos recorridos son dirigidos, no AUTONOMOUS_GAMEPLAY_VERIFIED.

## Excluido deliberadamente

Batallas/eventos suspendidos,scheduler/tokens/callbacks,input/render/nodos/trazas, contadores de diagnóstico del proceso como Tick/WarpCount/LastWarp. PC/Pokédex/badges del laboratorio no son owners del ApplicationGameState canónico actual y no se promueven aquí. Campaña/NuevaPartida, identidad nativa, IA completa, curación/whiteout general, audio y migraciones quedan fuera. Si se añaden nuevos campos persistentes al dominio, actualizar DTO/validación/contrato antes de permitir guardarlos.
