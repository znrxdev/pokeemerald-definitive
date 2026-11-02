# Diseño y límites de la integración

## Arquitectura reutilizada

Se recuperaron Frontend/Truck/MapLifecycle/escenas de066 y la validación de entrada067 mediante adaptación selectiva. No se copió todo el host ni el motor antiguo. ApplicationGameState sigue como owner de party,inventario,moneda,identidad y stream persistente;World conserva geometría/actores/flags;WorldEventSession ejecuta los mismos programas fuente y Battle usa PartyBattleSession ya canónico. StarterRescueSession coordina la escena y sincroniza con esos owners; no declara una party o RNG independientes. TrainerBattle/Save/presentación existentes se conservaron.

La fábrica NewGame no usa fixtures privados. La semilla explícita opcional está reservada a tests;Godot normal usa entropía OS. Continue construye un template no publicado,restaura el save y no llama a NewGame/reset/identidad. La configuración semántica de entrenador solo se aplica a un save de campaña declarado;los saves legacy conservan su política existente.

Se importó InsideOfTruck y los metatiles adicionales de caja/TV/puerta para ambos1F con el importador C# existente. El cambio general reutilizable es un argumento opcional extraMetatiles;defaults sin cambio. Geometría fuente,warps y colisiones se conservaron. Actores/puertas/efectos/originales de066 tienen recibos de hash/procedencia. Sprites de combate aprobados,layout,font y modelo V1 mantienen bytes.

## Persistencia explícita

V1 y V2 de identidad no reciben campos silenciosos. La nueva variante schema2 `canonical-domain-v2-campaign-start-v1` añade un campo campaign con contrato RNG,FreshCampaign,dynamicwarp/respawn,gráficos dinámicos,árboles,origen temporal,música/metatiles fuente,reloj,PC inicial y OTID por slot. PartyPokemon incluye OTID nullable omitido cuando null en JSON legacy;SavedPokemonV1 no cambia. Se preserva la posibilidad de mon de otro OTID y el no conocimiento legacy, no se atribuye OTID al cargar V1.

No se guarda una ejecución viva de script. Se bloquean puntos inestables y se permiten estados fuente estables que despachan su callback pendiente al siguiente tick de carga. Validación de forma/integridad/destinos/slots/contratos ocurre antes del commit del candidato. Pruebas adversariales comprueban que un fallo no altera la sesión publicada.

## Laboratorio

El compilador anterior no podía aceptar todo el árbol de postgame del OnTransition. Se añadió especialización acotada por condiciones de entrada verificables,sin editar fuente ni eliminar arbitrariamente ramas. Poda literales probados y rechaza writes/efectos implícitos que invalidan las condiciones. Programas guardados exigen schema2 y backend control-flow-constraints-v1;el executor comprueba las mismas guardas antes de efectos. Programas ordinarios anteriores conservan schema1. El diálogo original de reconocer el inicial,yes/no,nickname y GoSeeRival sí se ejecuta,sube VAR_BIRCH_LAB_STATE3 y no da otro Pokemon. Postgame sigue explícitamente restringido.

## Frontera de conformidad

La inicialización de economía,party vacía,posición y flags está acreditada para este alcance. El contrato de RNG es de edición y explícito: no se reproducen todas las llamadas C auxiliares,random wander/frames,temporizadores o entropía original. No se reclama SOURCE_CONFORMANT global. Source fanfare espera la duración lógica;no hay audio MPlay. El reloj guarda minutos y no implementa progreso offline ni acredita toda la RTC original. Bayas iniciales representadas,no cultivo completo. PC tiene el Potion fuente pero no retirada/UI completa;las opciones de frontend aún no persisten. Metadatos completos dePokemon/trading siguen pendientes.

Catálogo:VillaRaíz,Ruta101,VillaEscaso,Lab,ambas casas1F/2F,Centro/MartEscaso,Ruta102 y camión. Ruta103 falta. Encuentros ordinarios aún no se disparan desde stepping normal,por lo que acabar este tutorial no equivale a una campaña completa ni a llegar legalmente a todos los entrenadores. El motor compartido de combate no se reconstruyó. La IA básica mantiene sus límites históricos.
