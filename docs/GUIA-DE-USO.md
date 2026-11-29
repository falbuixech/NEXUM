# Guía de uso de NEXUM

## Instalación

NEXUM se puede instalar de tres formas; las tres usan los mismos datos de usuario y ofrecen la misma
aplicación:

- **Microsoft Store.** Busca NEXUM y pulsa Instalar. Las actualizaciones llegan solas.
- **Paquete MSIX con actualización automática.** Instala una vez desde el archivo `.msix` o desde un
  enlace `.appinstaller` y NEXUM se actualizará al abrirse cuando haya una versión nueva.
- **Carpeta portable.** Descomprime y ejecuta `Nexum.exe`; no requiere instalación ni permisos de
  administrador. Las actualizaciones se hacen a mano.

## Primer arranque

La primera vez que se abre NEXUM aparece un asistente de seis pasos. La barra superior muestra el
botón de volver, los puntos de progreso, minimizar y cerrar; cada paso presenta su tarjeta con icono,
título y explicación, y los ajustes como filas con su interruptor. El pie flotante permite avanzar y
retroceder en cualquier momento.

1. **Bienvenida.** Presenta la aplicación.
2. **Idioma.** Español o inglés. El cambio se aplica al reiniciar.
3. **General.** Inicio con Windows, ocultación automática de la barra y recarga tirando hacia abajo.
4. **Apariencia.** Tema claro u oscuro y uso del tema del sistema.
5. **Privacidad.** Guardado del historial y notificaciones de la aplicación.
6. **Cierre.** Mensaje final y botón **Empezar**.

Al terminar, la ventana principal queda abierta y NEXUM permanece en la bandeja del sistema.

## La ventana de navegación

La ventana es compacta por defecto (340 x 560) y se puede redimensionar arrastrando sus bordes,
hasta un máximo de 1000 x 1000. NEXUM recuerda el tamaño y la posición de cada ventana de sitio.

La ventana no muestra los botones del sistema: se arrastra desde la barra superior y se cierra u
oculta desde el menú de opciones. Toda la cabecera es una sola fila de 44 píxeles:

- **Atrás y adelante.** Iconos de navegación a la izquierda.
- **Píldora central.** Muestra el icono del sitio y su título. Al pulsarla se convierte en la barra
  de direcciones, con el texto seleccionado para escribir directamente. Se sale con Escape o
  pulsando fuera.
- **Chincheta.** Fija el sitio a la bandeja del sistema.
- **Menú de opciones.** Botón redondo a la derecha con todas las acciones de la ventana.

La barra de direcciones permanece oculta hasta que se necesita, de modo que el contenido ocupa casi
toda la ventana. Si se escribe una dirección se navega a ella; si se escribe una consulta, se envía
al motor de búsqueda configurado y las sugerencias aparecen mientras se escribe.

- **Ocultación de la barra.** El menú de opciones incluye **Ocultar barra de herramientas**. La
  barra se recoge y deja solo una franja superior: al acercar el puntero vuelve a aparecer. La
  ocultación automática tras tres segundos se activa en Ajustes, General.

### Menú de opciones

El botón redondo de la derecha abre una tarjeta flotante con las acciones agrupadas por tema. Las
entradas muestran su atajo a la derecha.

| Grupo | Acción | Efecto |
|---|---|---|
| Navegación | Nueva ventana (Ctrl+N) | Abre otra ventana, escalonada respecto a las ya abiertas |
| Navegación | Marcadores | Abre la lista de marcadores |
| Navegación | Historial | Abre el historial de navegación |
| Navegación | Descargas | Abre la página de descargas de la sesión |
| Página | Inicio | Vuelve a la página de inicio de NEXUM |
| Página | Añadir o quitar marcador | Guarda o elimina el marcador de la página actual |
| Página | Sitio | Submenú con fijar o quitar de la bandeja, abrir en el navegador, crear acceso directo, copiar enlace y herramientas de desarrollo |
| Página | Ventana | Submenú con los presets de tamaño y posición, guardar el tamaño actual, pantalla completa y ocultar la barra |
| Vista | Privacidad y seguridad | Abre Ajustes en la categoría Privacidad |
| Vista | Modo de visualización | Submenú con Claro, Oscuro y Sistema |
| Vista | Buscar en la página (Ctrl+F) | Muestra el cuadro de búsqueda dentro de la página |
| Aplicación | Ajustes (Ctrl+Shift+S) | Abre la ventana de configuración |
| Cierre | Cerrar u ocultar (Ctrl+W) | Cierra la ventana, o la oculta si es la principal; se muestra en color de aviso |

### Atajos de teclado

| Atajo | Acción |
|---|---|
| Ctrl+N | Nueva ventana |
| Ctrl+W | Cerrar u ocultar la ventana |
| Ctrl+Shift+S | Ajustes |
| Ctrl+L | Barra de direcciones |
| Ctrl+F | Buscar en la página |
| F5 | Recargar |
| F11 | Pantalla completa |

Los atajos actúan cuando el foco está en la interfaz de la aplicación. Si el foco está dentro de la
página web, el sitio conserva sus propios atajos; las mismas acciones siguen disponibles en el menú.

## Fijar sitios a la bandeja

1. Abre el sitio que quieras conservar.
2. Pulsa el icono de la chincheta en la barra de título.
3. El sitio aparece como icono junto al reloj, con su favicon si está disponible.
4. Un clic en el icono abre o esconde la ventana del sitio, colocada junto a la bandeja.

El menú contextual del icono permite abrirlo, cerrar su ventana o quitarlo de la bandeja. Si se
activa la opción correspondiente en Ajustes, un doble clic también lo quita.

Los sitios fijados se restauran al volver a abrir Nexum.

## Página de inicio

Muestra los marcadores como mosaicos redondeados y, debajo, los sitios recientes en tarjetas con su
título y el tiempo transcurrido desde la última visita. El engranaje de la esquina superior abre la
ventana de ajustes; el saludo y la lista de recientes se activan o desactivan en Ajustes, General,
Página de inicio.

- **Saludo**, con variantes según la hora del día. Oculto de fábrica.
- **Mosaicos**, hasta 4 por fila, con el favicon del sitio.
- **Sitios recientes**, tomados del historial. La cantidad se configura entre 10 y 60 y se respeta
  al completo, con desplazamiento cuando no caben.
- **Marcadores**, hasta 24 en la colección y 8 en la cuadrícula de accesos.

### Iconos de los sitios

Cada sitio muestra su favicon real en los mosaicos, en las tarjetas, en la píldora de la ventana y en
el icono de la bandeja. NEXUM toma el icono que resuelve el motor de la página, incluido el que el
sitio declara en su HTML, y lo guarda en la caché local la primera vez que se visita; si aún no hay
icono, se prueba la ruta habitual del dominio. Mientras no haya ninguno, el mosaico muestra la inicial
del dominio con un color estable. Solo se guardan iconos ICO, PNG y JPEG, y cada origen conserva un
único fichero.

## Descargas

La página de descargas se abre desde el menú de opciones, en Descargas, o desde el aviso de descarga
completada.

- **Página de descargas.** Lista las descargas de la sesión con su estado, el tamaño recibido y una
  barra de progreso. Cada una permite pausar, reanudar, cancelar, abrir el archivo o abrir su carpeta.
  El botón **Quitar completadas** limpia la lista.
- **Preguntar dónde guardar.** Si se activa en Ajustes, Descargas, NEXUM pide la carpeta con el
  selector de Windows antes de cada descarga. Si se cierra el selector, la descarga se cancela sin
  dejar ficheros a medias.
- **Aviso al completar.** Muestra el nombre del archivo y un botón **Abrir archivo** que lo lanza con
  la aplicación asociada.

Las descargas viven en memoria mientras la aplicación está abierta; al cerrarla se vacía la lista,
aunque los archivos permanecen en disco.

## Segundo plano y notificaciones

- **Mantener las ventanas abiertas.** Activado, ocultar una ventana de sitio desde la bandeja solo la
  aparta: la sesión, el audio y los formularios se conservan. Desactivado, la ventana se cierra al
  ocultarla y el icono de la bandeja la vuelve a crear al abrirla.
- **Notificaciones de sitios.** Si se desactivan, NEXUM deniega los avisos de las páginas sin
  preguntar, aunque ya tuvieran permiso concedido.
- **Recarga tirando hacia abajo.** Es un gesto táctil; con el ajuste desactivado NEXUM no inyecta el
  gesto en las páginas.

## Marcadores e historial

- **Añadir un marcador.** Menú de opciones, Añadir a marcadores. Si ya existe, el mismo elemento lo
  elimina y el texto del menú cambia en consecuencia.
- **Ver marcadores.** Menú de opciones, Marcadores. Desde ahí puedes abrir o eliminar cada entrada y
  crear carpetas.
- **Historial.** Se guarda si la opción está activa en Ajustes, Privacidad. Se puede borrar entero
  con el botón **Borrar historial**, que pide confirmación.

## Ajustes

La ventana de ajustes agrupa las opciones en seis categorías:

| Categoría | Contenido |
|---|---|
| General | Tema, idioma, inicio con Windows, barra automática, recarga gestual, ventana al iniciar, enlaces externos, bandeja, página de inicio, segundo plano, material de fondo, esquinas activas y presets de ventana |
| Búsqueda | Motor por defecto |
| Privacidad | Guardado del historial, borrado de datos locales y recordar contraseñas |
| Descargas | Aviso al completar y pregunta de ubicación |
| Notificaciones | Avisos de la aplicación y de sitios web |
| Acerca de | Versión instalada |

El cuadro de búsqueda de la parte superior filtra los ajustes por título o descripción. Si la
ventana es estrecha, el cuadro se oculta para dejar sitio al contenido.

## Material de fondo

En Ajustes, General, Ventanas, Material de fondo se elige entre Sólido, Mica y Mica Alt. Mica es el
valor de fábrica. Mica solo se aplica en Windows 11 con efectos de transparencia activos; en
cualquier otro caso NEXUM mantiene el fondo sólido sin mostrar errores. El contenido web permanece
opaco: el material se ve en la barra de herramientas y en las páginas de inicio, marcadores e
historial.

## Esquinas activas

1. Activa **Esquinas activas** en Ajustes, General, Ventanas.
2. Elige la esquina: superior o inferior, izquierda o derecha.
3. Elige qué ventana aparece: la principal o la última que utilizaste.

Al acercar el cursor a la esquina y mantenerlo allí un cuarto de segundo, la ventana aparece en esa
esquina. No se repite mientras el cursor siga en la zona: hay que salir y volver a entrar. La
función se suspende cuando otra aplicación ocupa la pantalla completa.

Las esquinas inferiores pueden coincidir con la esquina de Mostrar escritorio de Windows; si se
activan, conviene comprobar que no interfiere con el uso habitual.

## Tamaños y posiciones predefinidas

NEXUM incluye cuatro presets: Compacto (340 × 420), Estándar (380 × 600), Amplio (620 × 900) y
Columna (380 × 1000). Los presets se acotan siempre a los límites de tamaño configurados, de modo que
la medida que anuncia el menú es la que se aplica.

- **Aplicar un preset a la ventana actual.** Menú de opciones, Tamaño y posición, y elige uno.
- **Guardar el tamaño actual.** En el mismo submenú, Guardar tamaño actual. El preset toma el ancho,
  el alto y la esquina más cercana a la posición de la ventana.
- **Gestionar presets.** Ajustes, General, Ventanas, Tamaños y posiciones. Desde ahí se crean y se
  eliminan presets propios; los cuatro integrados no se pueden borrar.
- **Preset por defecto.** Ajustes, General, Ventanas, Tamaño y posición por defecto. Se aplica a las
  ventanas nuevas que no tengan uno propio.
- **Preset por sitio.** Si aplicas un preset a una ventana de un sitio fijado, ese sitio lo recordará
  en las próximas aperturas desde la bandeja.

## Contraseñas

En Ajustes, Privacidad, Contraseñas se puede activar **Recordar contraseñas**. NEXUM delega en el
motor WebView2 el guardado y el relleno, de modo que las credenciales quedan bajo la protección del
perfil del navegador en este equipo. El cambio se aplica a las ventanas nuevas.

La opción está desactivada de fábrica. NEXUM no envía credenciales a ningún servicio y no incluye
sincronización entre equipos. Para borrar lo guardado, usa Borrar datos de navegación en la misma
categoría.


## Acceso directo en el escritorio

El menú de opciones permite crear un acceso directo al sitio actual. El acceso se crea en el
escritorio con el título del sitio y, si se pudo descargar, su icono. Al abrirlo, NEXUM muestra el
sitio en una ventana nueva reutilizando la instancia que ya está en ejecución.

## Idioma

NEXUM incluye español e inglés. El idioma se elige en Ajustes, General, Idioma de la interfaz y se
aplica al reiniciar. Si el idioma elegido no existe, se usa el del sistema y, en último término, el
español.

## Datos y privacidad

Todo se guarda en `%LOCALAPPDATA%\Nexum`. No hay servicios en la nube ni cuentas de usuario.

- El historial solo se registra si el ajuste está activo.
- Los permisos de los sitios se guardan por origen y por tipo de permiso.
- Los favicons se descargan del propio sitio.
- El registro de errores se escribe en `Logs` y nunca sale del equipo.

## Solución de problemas

**La ventana no aparece.** Pulsa el icono de NEXUM en la bandeja. Si se cerró la ventana principal,
sigue viva en la bandeja mientras la aplicación esté en segundo plano.

**Una página no carga.** Comprueba la conexión. La pantalla de error ofrece **Reintentar** y un
acceso a la configuración de red.

**El contenido web no se muestra.** Comprueba que Microsoft Edge WebView2 Runtime está instalado.
Windows 11 lo incluye de serie; en Windows 10 se instala una vez desde el instalador oficial.

**Un sitio se ve como en el móvil.** Es el comportamiento por defecto. Los dominios de la lista de
compatibilidad (YouTube, WhatsApp Web, Discord, GitHub, Reddit, X, TikTok y Copilot) se muestran en
modo escritorio automáticamente.

**Quiero empezar de cero.** Cierra NEXUM y borra la carpeta `%LOCALAPPDATA%\Nexum`. La próxima
ejecución volverá a mostrar el asistente inicial.
