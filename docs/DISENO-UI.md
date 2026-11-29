# Diseño de interfaz de NEXUM

Este documento fija las medidas y la anatomía de las dos pantallas que definen la aplicación: el menú
de la ventana de navegación y el asistente de primera ejecución. Todos los valores viven en
`src\Nexum\Styles\Tokens.xaml`; si algo no está ahí, es un error de implementación.

## 1. Tokens

| Token | Valor | Uso |
|---|---|---|
| `NexumCardCorner` | 12 | Tarjetas, menú, cabecera del asistente |
| `NexumPillCorner` | 16 | Píldora del título, botones del pie, contenedor del pie |
| `NexumRowCorner` | 8 | Resaltado de filas de menú y botones pequeños |
| `NexumToolbarHeight` | 44 | Cabecera de la ventana de navegación |
| `NexumTileSize` | 56 | Mosaicos de la página de inicio |
| `NexumButtonSize` | 32 | Botones de la cabecera |
| `NexumDestructiveTextBrush` | claro `#C42B1C`, oscuro `#FF99A4`, alto contraste color de texto del sistema | Acción destructiva del menú, aplicada con `NexumDestructiveMenuItemStyle` |
| `NexumBrandDotBrush` | `#E81123` | Punto de marca del icono y del pie del panel de ajustes |
| `NexumMenuBackgroundBrush` | claro `#F9FFFFFF`, oscuro `#F92C2C2C` | Fondo del menú |
| `NexumMenuBorderBrush` | claro `#14000000`, oscuro `#1AFFFFFF` | Borde de 1 px del menú |
| `NexumSurfaceBrush` | blanco translúcido / blanco al 20 % | Pie flotante del asistente |

Escala tipográfica: 24 seminegrita para el título del paso, 15 seminegrita para los títulos de
sección, 13 para el cuerpo de listas, 12 para la píldora, 11 para metadatos y ayudas.

## 2. Ventana de navegación

Anatomía de la cabecera, de izquierda a derecha:

1. Atrás y adelante: 32 × 32, icono de 11 px, fondo transparente.
2. Píldora: ocupa el ancho libre, radio 16, fondo `ControlFillColorDefaultBrush`, borde de 1 px.
   Contiene favicon de 14 px, título de 12 px recortado con puntos suspensivos y cheurón de 9 px.
3. Chincheta y menú: 32 × 32; el menú es un botón redondeado con fondo sutil.

### Menú de opciones

Tarjeta flotante de 300–360 px de ancho, radio 12, borde de 1 px y sombra del sistema. Las entradas
se agrupan por tema y los grupos se separan con una línea:

| Grupo | Entradas |
|---|---|
| Navegación | Nueva ventana (Ctrl+N), Marcadores, Historial, Descargas |
| Página | Inicio, Añadir o quitar marcador, Sitio (submenú), Ventana (submenú) |
| Vista | Privacidad y seguridad, Modo de visualización (submenú), Buscar en la página (Ctrl+F) |
| Aplicación | Ajustes (Ctrl+Shift+S) |
| Cierre | Cerrar u ocultar ventana (Ctrl+W), en color de aviso |

El submenú **Sitio** contiene Fijar o quitar de la bandeja, Abrir en el navegador, Crear acceso
directo, Copiar enlace y Herramientas de desarrollo. El submenú **Ventana** contiene los presets de
tamaño y posición, Guardar posición y tamaño actuales, Pantalla completa (F11) y Ocultar barra de
herramientas. El submenú **Modo de visualización** contiene Claro, Oscuro y Sistema.

Cada preset se anuncia con su nombre, su tamaño y su esquina de anclaje, porque ahora guarda también el
sitio: «Estándar · 380×600 · Inferior derecha». Guardar la posición actual crea un preset con la
distancia real a la esquina más cercana, de modo que aplicarlo devuelve la ventana al mismo punto y no
al margen de fábrica de esa esquina.

Al abrir una ventana, la aplicación la devuelve al tamaño y al sitio donde se cerró. Esa memoria no se
impone a las órdenes explícitas: elegir un preset, una esquina activa o una ventana en cascada coloca la
ventana donde se pide. El interruptor de Ajustes, General, se llama **Recordar el tamaño y la posición
de las ventanas** y cubre las dos cosas.

El color de aviso del cierre se declara en los diccionarios de tema y se aplica mediante un estilo,
de modo que el alto contraste del sistema sigue siendo legible.

Cada entrada muestra su atajo a la derecha en gris. El atajo que se muestra y el que se registra en
la ventana son la misma fuente de verdad: la tabla de aceleradores de `BrowserWindow`.

### Atajos

| Atajo | Acción |
|---|---|
| Ctrl+N | Nueva ventana |
| Ctrl+W | Cerrar u ocultar la ventana |
| Ctrl+Shift+S | Ajustes |
| Ctrl+L | Barra de direcciones |
| Ctrl+F | Buscar en la página |
| F5 | Recargar |
| F11 | Pantalla completa |

Los atajos actúan cuando el foco está en la interfaz de la aplicación. Con el contenido web enfocado,
el sitio conserva sus propios atajos y las mismas acciones siguen disponibles en el menú.

### Página de descargas

Lista de tarjetas con nombre del archivo, estado, tamaño recibido, barra de progreso y acciones:
Pausar, Reanudar, Cancelar, Abrir archivo y Abrir carpeta. La cabecera incluye Quitar completadas y
la página muestra un estado vacío cuando no hay descargas.

### Página de error de navegación

Icono de aviso, título, mensaje y dos botones de píldora apilados en vertical y estirados al ancho
disponible. En una ventana compacta de 300 px los dos botones no caben en una fila, y la fila se salía
del marco: se recortaba el borde izquierdo y los botones parecían rotos. Apilados, el redondeo es
simétrico en cualquier ancho. El mensaje depende de la clase de fallo: red transitoria, certificado,
credenciales o dirección inexistente.

## 3. Asistente de primera ejecución

Ventana de 850 × 650 por defecto, sin botones del sistema.

Barra de título propia de 40 px: flecha atrás, título "Bienvenido a NEXUM", **puntos de progreso**
centrados (un punto alargado de 16 × 6 para el paso actual y puntos de 6 × 6 para el resto) y botones
de minimizar y cerrar.

Cuerpo: columna de 640 px como máximo, con desplazamiento vertical.

1. **Tarjeta de cabecera**: radio 12, borde de 1 px, relleno 24 × 22. Icono de 44 px sobre fondo de
   acento al 14 %, título de 24 px seminegrita y descripción secundaria centrada.
2. **Filas de ajuste**: una tarjeta por ajuste con icono de línea, título, descripción de hasta dos
   líneas y control a la derecha. Los interruptores muestran la etiqueta Sí o No junto al mando.

Pie flotante: contenedor translúcido de radio 16 que se superpone al contenido, con los botones
Anterior (secundario) y Siguiente o Empezar (acento). El contenido reserva 96 px de relleno inferior
para no quedar oculto tras el pie en ventanas pequeñas.

## 4. Materiales y temas

- Fondo Mica heredado del sistema cuando está disponible; fondo sólido del tema como respaldo.
- Tarjetas con `CardBackgroundFillColorDefaultBrush` y borde `CardStrokeColorDefaultBrush`.
- El contenido web siempre es opaco: el material se ve en la cabecera, las páginas locales y el
  asistente.
- Todos los colores de texto salen de los recursos del tema; solo el color destructivo y los fondos
  del menú están fijados en los tokens anteriores.

## 5. Accesibilidad

- Cada botón de icono lleva `AutomationProperties.Name` y, cuando aplica, descripción emergente.
- Los botones cuyo contenido es una pila de icono y texto reciben el nombre accesible desde el código
  para que siga el texto visible cuando cambie, como el botón Siguiente o Empezar.
- Los atajos se exponen en el menú con `KeyboardAcceleratorTextOverride`, que los lectores de
  pantalla anuncian junto al nombre de la entrada.
- Los puntos de progreso del asistente se agrupan bajo el nombre "Progreso del asistente".
- Contraste mínimo de 4,5:1 en texto normal; el modo de alto contraste sustituye los fondos del menú
  por los colores del sistema.
