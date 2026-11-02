# Correcciones de presentación y continuidad001

Se conserva la resolución lógica240x160, las imágenes originales, colisiones, Battle y los esquemas GameSave. World/intro aprovechan el máximo rectángulo de la ventana manteniendo proporción y nearest; la configuración stretch/aspect expand permite adaptar el tamaño físico.

Los actores comparten un único padre YSort en Z15, entre BG2 y BG1, con origen en los pies. La animación de9frames utiliza el ciclo fuente3/0/4/0,5/1/6/1 y7/2/8/2 con8ticks por frame. Un reloj visual por actor conserva fase a través de las fronteras de casilla y no avanza al redibujar el mismo tick.

El fundido se dibuja en CanvasLayer90 dentro del viewport; reloj101 y Battle100 conservan su prioridad. Se importan doce gráficos originales de reloj, los tilemaps32x20, dos paletas y los360 offsets de agujas. El gris4bpp se invierte conforme a gbagfx, únicamente mediante opción explícita del decoder; las entradas habituales siguen siendo estrictas. Application conserva el ajuste, confirmación y persistencia de la hora.

Las ocho referencias no resueltas del laboratorio son fondos cubiertos por512píxeles opacos de BG1: el marcador magenta de diagnóstico no corresponde al resultado de la composición. Se conserva en el visor y se oculta en campaña normal. No se alteraron mapa, atlas ni datos de colisión. El borde externo repite la matriz fuente468/469/476/477, no tapa mapas conectados y no introduce nuevas celdas transitables.

Los warps ordinarios usan el SourceDoorService y los recursos de puertas existentes: apertura previa al fade, cierre exterior y liberación limpia. Los warps y escenas mantienen sus gates de entrada neutral. Solo los callbacks de mantenimiento terminados sin suspensiones ni lock preservan la dirección retenida al cruzar una conexión; no se desbloquean diálogos, batallas ni el rescate original de Abedul.

Las verificaciones con posiciones visuales controladas se identifican como fixtures; los recorridos de apertura, inicial y caminata usan la UI normal y saves privados reales. Ninguna prueba acredita gameplay autónomo. No se rediseñaron personajes ni se usaron imágenes generativas.
