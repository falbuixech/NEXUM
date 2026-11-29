# Historial de cambios

Todas las versiones siguen el versionado semántico. Las fechas están en formato ISO 8601.

## 2.2.0 - 2026-11-29

Las ventanas vuelven al sitio donde se cerraron y los presets guardan la posición de verdad.

### Memoria de posición

- Nuevo recuerdo de geometría por ventana: tamaño en unidades lógicas y distancia a la esquina del área
  de trabajo. Al abrirla, la ventana reaparece donde se cerró, también las ventanas de sitios fijados a
  la bandeja, que mantienen su propia geometría.
- La memoria no contradice las órdenes explícitas: elegir un preset, una esquina activa o la cascada
  coloca la ventana donde se pide.
- Nunca se guarda una posición que no se ve: se descartan la ventana oculta, la minimizada, la de
  pantalla completa y el aparcamiento fuera de escritorio de la bandeja.
- Al restaurar se acota al área de trabajo, de modo que una geometría guardada en un monitor que ya no
  existe no deja la ventana perdida.
- El interruptor de Ajustes pasa a llamarse «Recordar el tamaño y la posición de las ventanas».
- Los perfiles anteriores conservan su tamaño: la primera vez se convierte el tamaño guardado en
  geometría completa, anclada abajo a la derecha con los márgenes de la bandeja.

### Presets

- «Guardar tamaño actual» pasa a «Guardar posición y tamaño actuales» y captura la distancia real a la
  esquina más cercana. Antes se guardaban los márgenes de fábrica y el preset solo recordaba el tamaño:
  al aplicarlo, la ventana saltaba al margen estándar de esa esquina.
- Los presets se anuncian con su esquina: «Estándar · 380×600 · Inferior derecha».
- 126 pruebas correctas, con casos nuevos para el formato guardado, el rechazo de geometrías inválidas,
  la captura con sus márgenes reales en las cuatro esquinas y el escalado por resolución.

## 2.1.0 - 2026-11-29

Carga de páginas más resistente: menos fallos intermitentes, reintentos acotados y certificados
internos tratados sin bloquear el sitio.

### Navegación

- El agente de usuario se aplica antes de pedir el documento y el valor por defecto pasa a escritorio.
  Antes se cambiaba después de lanzar la petición y los sitios que miran el agente recibían un navegador
  Android en la primera carga: era la causa principal de que algunas páginas internas no cargaran.
- Los fallos de navegación se clasifican en transitorios, de certificado, de credenciales y definitivos.
  Solo los transitorios se reintentan, dos veces y con espera creciente.
- Los certificados no verificados se muestran con emisor, validez y motivo, y la decisión se recuerda por
  origen. La aplicación ya no falla en silencio ante un certificado interno.
- El botón Reintentar vuelve a mostrar el contenido web: antes recargaba por detrás de la página de error
  y parecía no hacer nada.
- Si la dirección se escribió sin esquema y HTTPS no responde, se prueba una vez por HTTP. El catálogo
  permite fijar el esquema por dominio.
- Los permisos se guardan por origen y no por URL completa, y los tipos que la aplicación no sabe
  explicar se resuelven sin abrir un diálogo en mitad de la carga.
- Se retira `--disable-blink-features=WebAuth`, que rompía el acceso con passkeys.
- 106 pruebas correctas, con casos nuevos para la clasificación de errores, la política de reintento y
  el origen de los permisos.

## 2.0.1 - 2026-11-27

Corrección de los hallazgos de la revisión de la 2.0.0 y de los defectos detectados al usar la
aplicación. El icono de la aplicación pasa a ser un punto rojo.

### Barra de herramientas

- Corregido el parpadeo continuo de la barra: al recogerse, la franja de agarre quedaba bajo el cursor
  y volvía a desplegarla sin fin. Ahora la franja se rearma solo cuando el puntero se aleja del borde
  superior, y la posición se sigue con el movimiento sobre la raíz de la ventana.
- La barra ya no se recoge mientras el usuario escribe en la dirección, ve sugerencias o tiene el
  puntero encima; la cuenta atrás se rearma y se recoge cuando deja de interactuar.
- Corregido el cierre de la barra de direcciones al empezar a escribir: se comprobaba el foco del
  `AutoSuggestBox`, que se declara sin foco porque el foco real lo tiene su cuadro de texto interno;
  ahora se consulta el árbol visual desde el elemento enfocado. El buscador vuelve a admitir escritura.
- `Ctrl+W` y la entrada de cierre del menú comparten la misma acción: ocultar en la bandeja la ventana
  principal y cerrar el resto.

### Descargas

- Las descargas terminadas, canceladas o interrumpidas se quedan en la lista con su estado final y sus
  acciones: antes desaparecían en el mismo instante en que dejaban de estar activas, de modo que nunca
  se podía abrir el archivo desde la página ni ver una cancelación.
- Solo se retiran al pulsar «Quitar completadas» o al superar cien filas terminadas; una descarga activa
  no se descarta nunca.
- El aviso de descarga completada se engancha al modelo de vista y se desengancha al terminar: ya no
  queda una suscripción viva por cada descarga.

### Menú de opciones

- La entrada destructiva y el presentador del menú heredan del estilo implícito de WinUI. Sin esa
  herencia el control perdía su plantilla y la entrada de cierre quedaba vacía.

### Ajustes y entorno

- El arranque automático avisa y revierte el interruptor si Windows rechaza el cambio, y refresca su
  estado real al abrir la categoría en lugar de confiar solo en el valor cacheado.
- Al arrancar se retira el valor `Run` del nombre anterior del producto, que apuntaba a un ejecutable
  inexistente; la intención de arrancar con Windows se conserva.
- Las ventanas comparten un único entorno de WebView2 por proceso en lugar de crear uno por ventana.
- Eliminadas las claves de idioma que ya no usaba ninguna pantalla.
- 88 pruebas correctas, con casos nuevos para la migración del arranque, la política de la lista de
  descargas y los nombres de instancia por canal.

### Identidad

- Icono de la aplicación y recursos de la Store con un punto rojo sobre fondo transparente.
- El pie del panel de ajustes muestra ese mismo punto en lugar del nombre del producto, que se
  recortaba cuando el panel se estrecha. El rojo de marca queda como token (`NexumBrandDotBrush`) y el
  nombre sigue disponible para lectores de pantalla.

### Interfaz

- La página de error de navegación apila sus dos botones en vertical y los estira al ancho disponible.
  Antes iban en una fila que no cabía en una ventana compacta: se recortaba el borde izquierdo y los
  botones parecían mal redondeados.
- Los estilos de botón propios heredan del estilo implícito de WinUI. Sin esa herencia perdían la
  plantilla del control, y con ella el redondeo y el contenido.

## 2.0.0 - 2026-11-28

Cambio de nombre del producto a **NEXUM** y corrección de los hallazgos de la revisión de la 1.2.0.

### Identidad

- El producto pasa a llamarse NEXUM. El nombre visible aparece en la interfaz, en el título de las
  ventanas, en la bandeja, en la ficha del paquete y en la documentación.
- Ensamblado, espacio de nombres, solución y proyectos pasan a `NEXUM`; el ejecutable es
  `Nexum.exe` y la carpeta de datos `%LOCALAPPDATA%\Nexum`.
- Manifiesto del paquete: identidad `Falbuixech.Nexum`, nombre visible `NEXUM`, tarea de inicio
  `NexumStartup` y protocolo `nexum://`.
- Los datos de la versión anterior se migran una sola vez desde `%LOCALAPPDATA%\Lumon`, tanto en el
  canal portable como en el empaquetado.

### Correcciones de la revisión

- Los logotipos de la Store se declaran como contenido del proyecto, así que viajan dentro del
  paquete en lugar de quedarse fuera.
- El perfil del motor WebView2 se guarda en la carpeta de datos de la aplicación: era una carpeta
  compartida por fuera del paquete en la versión instalada.
- Una descarga cancelada por el usuario se muestra como cancelada y no como interrumpida.
- La migración de datos usa los nombres de carpeta del catálogo de configuración; antes buscaba una
  carpeta de accesos directos que ya no existía.
- El arranque automático usa la tarea de inicio del manifiesto en la versión empaquetada y la clave
  `Run` en la portable, sin bloquear el hilo de interfaz.
- El color de la acción destructiva del menú se adapta al tema y al alto contraste.
- El menú de opciones baja a trece entradas: sitio y ventana agrupan las acciones poco frecuentes y
  desaparece la entrada duplicada de copiar enlace.
- Las descargas se dejan de seguir al terminar, con un tope de cien entradas simultáneas.
- Los tokens de tamaño se aplican de verdad en la barra, los botones y los mosaicos de inicio.
- Se eliminan claves de texto sin uso y se documenta el estado real de la verificación del paquete.
- 82 pruebas correctas, con casos nuevos para el estado de las descargas y la migración de datos.

## 1.2.0 - 2026-11-27

Ajuste de la interfaz a las referencias visuales y distribución por Microsoft Store, además del
ejecutable y la carpeta portable.

### Menú de la ventana

- Tarjeta flotante con presentador propio: fondo del tema, borde de 1 px, radio 12 y ancho fijo de
  300 a 360 píxeles.
- Entradas agrupadas por navegación, página, vista y aplicación, con iconos de línea y separadores.
- Submenú **Sitio**: fijar o quitar de la bandeja, abrir en el navegador, crear acceso directo en el
  escritorio y copiar enlace.
- Submenú **Modo de visualización**: claro, oscuro y sistema, aplicado al instante en todas las
  ventanas.
- Entrada **Privacidad y seguridad** que abre Ajustes directamente en esa categoría.
- Acción de cierre al final, separada y en color de aviso.
- Atajos reales con su etiqueta a la derecha: Ctrl+N, Ctrl+W, Ctrl+Shift+S, Ctrl+L, Ctrl+F, F5 y F11.

### Descargas

- Nueva página de descargas en la ventana, accesible desde el menú.
- Progreso en vivo, tamaño recibido, pausa, reanudación, cancelación, apertura del archivo y de su
  carpeta, y limpieza de las completadas.
- El aviso de descarga completada usa el mismo registro que la página.

### Asistente de primera ejecución

- Barra de título con flecha atrás, título, puntos de progreso y botones de minimizar y cerrar.
- Tarjeta de cabecera por paso, con icono sobre fondo de acento, título de 24 píxeles y descripción.
- Filas de ajuste con icono, título, descripción e interruptor con etiqueta Sí o No.
- Pie flotante translúcido con Anterior y Siguiente o Empezar, siempre visible sobre el contenido.
- Nombres accesibles en los botones del pie y en el grupo de progreso.

### Distribución

- Paquete MSIX de proyecto único para Microsoft Store e instalación directa, generado con
  `-p:PackageMsix=true`, con manifiesto, capacidades, tarea de inicio y protocolo `nexum://`.
- Recursos gráficos de Store en todos los tamaños exigidos.
- Capa `IAppEnvironment` con implementaciones empaquetada y de escritorio para carpeta de datos y
  arranque con Windows, y migración de datos desde la carpeta portable de la versión anterior.
- Plantilla `deploy\Nexum.appinstaller` para el canal de actualización directa.
- Documentación nueva: `docs/PUBLICACION.md` y `docs/DISENO-UI.md`.

### Calidad

- Tokens visuales centralizados en `Styles/Tokens.xaml`.
- 77 pruebas correctas, con una nueva para la elección del entorno de ejecución.

## 1.1.0 - 2026-11-27

Correcciones derivadas de la revisión completa de la versión 1.0.0.

### Seguridad

- Los enlaces externos solo se abren con los esquemas `http` y `https`. Se bloquea cualquier otro
  esquema (`file:`, `ms-settings:`, protocolos registrados) para que el contenido de una página no
  pueda lanzar manejadores locales.

### Comportamiento corregido

- "Nueva ventana" desde el menú de la bandeja abre una ventana visible y en cascada; antes creaba una
  ventana invisible con su proceso de WebView2.
- Salir de la pantalla completa vuelve a aplicar el marco sin botones del sistema y los límites de
  tamaño de la ventana.
- La píldora del título ocupa el ancho disponible y recorta el título con puntos suspensivos: en la
  ventana mínima de 300 píxeles ya no se solapa con la chincheta ni con el menú.
- Las búsquedas de marcadores e historial no distinguen mayúsculas.
- El escalonado de ventanas reinicia el ciclo cuando no cabe otro escalón y nunca deja la ventana
  fuera del área de trabajo.
- Un error no controlado en la interfaz se registra, se avisa una vez y la navegación continúa; antes
  cerraba la aplicación con todas sus ventanas.
- Los avisos internos se muestran en una sola ventana, aunque la que los origina no tenga el foco.
- El texto del buscador interno se serializa como literal de JavaScript: comillas y saltos de línea
  ya no rompen la búsqueda.

### Ajustes que ahora funcionan

- **Preguntar dónde guardar**: pide la carpeta con el selector de Windows y cancela la descarga si se
  cierra el diálogo.
- **Mantener las ventanas abiertas**: al desactivarlo, ocultar una ventana de sitio la cierra en lugar
  de conservarla oculta.
- **Notificaciones de sitios**: al desactivarlo se deniegan los avisos de las páginas sin preguntar.
- **Recarga tirando hacia abajo**: el gesto se activa o desactiva de verdad en cada documento.
- **Sitios recientes en inicio**: se respeta la cantidad configurada entre 10 y 60; antes se recortaba
  a 8.
- Se retiran los ajustes que no tenían efecto: "Mostrar buscador" y "Mostrar fondo".

### Página de inicio

- El engranaje de la cabecera abre la ventana de ajustes en la categoría General. Las opciones de
  saludo y sitios recientes pasan a Ajustes, General, Página de inicio.
- Los mosaicos y las tarjetas muestran el favicon real del sitio. Se captura el icono que resuelve el
  motor de WebView2 (incluido el declarado en el HTML), se descarga el que falte al abrir la página de
  inicio y se conserva un único icono por origen. La inicial del dominio solo aparece mientras no hay
  icono.
- El aviso de descarga completada incorpora el botón **Abrir archivo**.

### Rendimiento y mantenimiento

- Las preferencias se escriben con retardo de 500 ms y de forma atómica: redimensionar una ventana ya
  no provoca una escritura de disco por fotograma.
- Los presets integrados se acotan a los límites del catálogo y se corrigen al arrancar: "Compacto"
  pasa de 338 × 300 a 340 × 420.
- Los favicons solo se guardan si son ICO, PNG o JPEG válidos; se descarta el SVG, que la interfaz no
  puede dibujar.
- Los mosaicos y las tarjetas de la página de inicio calculan su pincel e imagen una sola vez.
- Los registros de más de siete días se borran al primer registro de cada sesión.
- El catálogo de ajustes deja de declarar tipos de vista y de modelo de vista que no existían.
- Las ventanas ocultas se aparcan con una posición fuera de pantalla documentada y se elimina código
  sin uso.

### Pruebas

- 76 pruebas correctas, 26 más que en la versión anterior: política de enlaces, tiempo relativo,
  escalonado, búsquedas sin distinguir mayúsculas, límites de presets, composición de la página de
  inicio y caché de favicons (formato válido, rechazo de contenido que no es imagen y un icono por
  origen).

