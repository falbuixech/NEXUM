# Arquitectura de NEXUM

## 1. Visión general

NEXUM es un monolito de escritorio en un único proceso, multiventana, escrito en C# sobre .NET 10
y WinUI 3 (Windows App SDK 2.5.1). Cada sitio se muestra en una ventana independiente que hospeda
un control WebView2. La bandeja del sistema actúa como lanzador permanente: el proceso sigue vivo
aunque no haya ventanas visibles.

```
                     ┌──────────────────────────────────────────────┐
   Activación        │                  Nexum.exe                   │
   --open, --settings│  proceso único · sin identidad de paquete     │
   nexum://...       │                                              │
                     │  App ── contenedor de servicios (DI)          │
                     │   ├── AppConfiguration (appsettings.json)     │
                     │   ├── Settings (settings.json)                │
                     │   └── cultura y tema                          │
                     │                                              │
                     │  Ventanas            ViewModels      Servicios │
                     │  ├ BrowserWindow     ├ BrowserVM     ├ repos   │
                     │  ├ SettingsWindow    ├ SettingsVM    ├ bandeja │
                     │  └ OnboardingWindow  ├ HomeVM        ├ búsqueda│
                     │                      └ OnboardingVM  ├ favicon │
                     │                                     ├ tema    │
                     │                                     └ shell   │
                     └───────┬──────────────────────┬───────────────┘
                             │                      │
                   ┌─────────▼─────────┐   ┌────────▼──────────────┐
                   │ WebView2          │   │ %LOCALAPPDATA%\Nexum  │
                   │ 1 instancia por   │   │ Nexum.db (LiteDB)     │
                   │ ventana + JS      │   │ settings.json         │
                   └───────────────────┘   │ FaviconsCache, Logs   │
                                           └───────────────────────┘
```

## 2. Capas

| Capa | Espacio de nombres | Responsabilidad |
|---|---|---|
| Presentación | `Nexum.Views.*` | XAML, plantillas, tarjetas de ajuste |
| Presentación lógica | `Nexum.ViewModels` | Estado, comandos, validación |
| Aplicación | `Nexum.Services` | Bandeja, búsqueda, favicons, tema, arranque, accesos directos |
| Dominio | `Nexum.Models` | `WebItem`, `BookmarkFolder`, `HistoryEntry`, `WebsitePermission` |
| Infraestructura | `Nexum.Services` (repositorios, `DatabaseContext`), `Nexum.Helpers` | LiteDB, ficheros, Win32 |
| Configuración | `Nexum.Properties` | `AppConfiguration` (estática) y `Settings` (dinámica) |
| Localización | `Nexum.Localization` | Diccionarios y extensión `{loc:Loc}` |

Reglas:

- Los modelos de vista no usan tipos de WinUI salvo `ImageSource` en los elementos de lista, que es
  la representación necesaria para mostrar favicons.
- Las ventanas implementan `IBrowserHost`; el modelo de vista del navegador solo conoce ese contrato.
- Los servicios no abren ventanas: publican eventos o reciben factorías.

## 3. Composición

`App` construye el contenedor en su constructor, antes de analizar el XAML, porque la extensión de
marcado de traducción necesita el diccionario ya cargado.

Servicios registrados como singleton:

- `PathService`, `Settings`, `LogService`, `HttpClient`
- `DatabaseContext` y los cuatro repositorios
- `FaviconService`, `SearchService`, `WebCompatibilityService`, `JsExtensionsService`
- `ThemeService`, `GreetingsService`, `SnackbarManager`, `StartupService`, `DesktopShortcutService`
- `BackdropService`, `WindowPresetService`
- `TrayIconManager`
- `BrowserWindowFactory`, `SettingsWindowFactory`, `OnboardingWindowFactory`

`HotCornerService` no vive en el contenedor porque necesita el `DispatcherQueue` de la interfaz:
`App` lo crea tras construir el contenedor y lo libera al cerrar.

Los modelos de vista se crean con `ActivatorUtilities` en el momento de construir su ventana o
página, de modo que cada ventana recibe su propia instancia.

## 4. Flujos

### Arranque

1. Se carga `appsettings.json` y se proyecta sobre `AppConfiguration`.
2. Se crea `Settings`, que lee `settings.json` y aplica valores por defecto del catálogo.
3. Se carga el diccionario del idioma preferido o del sistema.
4. Se construye el contenedor y se registra el manejador de excepciones.
5. En `OnLaunched`: se inicializa el icono principal y los sitios fijados, se configura la jump list
   (si el entorno la admite) y se decide entre asistente inicial y ventana principal.
6. Se procesan los argumentos de línea de comandos.

### Activación de un sitio fijado

1. El usuario pulsa un icono de la bandeja.
2. `TrayIconManager.ToggleSiteWindow` recupera o crea la ventana asociada.
3. Si la ventana estaba oculta, se coloca junto a la bandeja y se activa; si estaba activa, se oculta
   moviéndola fuera del escritorio visible.

### Navegación

1. La barra de direcciones interpreta la entrada con `SearchService.ResolveNavigationTarget`.
2. La ventana llama a `CoreWebView2.Navigate`.
3. `NavigationCompleted` actualiza título, dirección, botones, favicon e historial.
4. `SourceChanged` reaplica el agente de usuario y las extensiones del dominio.

### Ajustes

1. `SettingsViewModel` recorre el catálogo de `appsettings.json`.
2. Cada ajuste se traduce a un `SettingItemViewModel` con su tipo (interruptor, elección, texto,
   número, acción o información).
3. `SettingsControlBuilder` convierte el modelo en una `SettingsCard` de WinUI.
4. Cada cambio escribe en `Settings`, que persiste y publica `ValueChanged`; `App` reacciona
   aplicando el tema o refrescando la bandeja.

## 5. Decisiones de diseño

### ADR-001. WinUI 3 sobre Windows App SDK 2.5.1

Se elige el mismo stack que el producto de referencia para que los controles empleados
(`AutoSuggestBox`, `NavigationView`, `SettingsCard`, `ContentDialog`, WebView2) tengan el mismo
comportamiento. La versión se fija en 2.5.1; actualizar a 2.6.x o 2.7.x exige revisar visualmente
todas las pantallas.

### ADR-002. Catálogo declarativo de ajustes

Las categorías, secciones, títulos y descripciones viven en `appsettings.json`. Añadir un ajuste no
obliga a modificar la ventana de configuración: basta añadirlo al catálogo y resolver su
identificador en `SettingsViewModel`.

Desviación respecto del diseño inicial: el producto de referencia instancia una vista y un modelo
de vista distintos por ajuste mediante reflexión. NEXUM usa un modelo genérico con tipo de control.
Se gana robustez y se evita que un nombre de tipo mal escrito rompa la ventana; se pierde la
posibilidad de alturas y diseños radicalmente distintos por ajuste. La deuda queda registrada más
abajo.

### ADR-003. Persistencia en tres planos

- **LiteDB** (`Nexum.db`): marcadores, historial, sitios fijados y permisos. Se elige por ser
  embebida, sin servidor y con consultas suficientes.
- **JSON de preferencias** (`settings.json`): preferencias y geometría de ventanas. Al no haber
  identidad de paquete, `ApplicationData` de WinRT no está disponible; el JSON mantiene el mismo
  comportamiento y es legible.
- **Sistema de ficheros**: favicons, iconos de accesos directos y logs.

### ADR-004. Ventanas ocultas fuera de pantalla

Las ventanas de sitios fijados no se destruyen al ocultarse: se desplazan a coordenadas fuera del
escritorio. Así conservan sesión, audio y estado de formularios. El coste es memoria por ventana,
limitado por el hecho de que solo existen ventanas para los sitios abiertos o fijados.

### ADR-005. Distribución sin instalación

El proyecto se publica autocontenido (`SelfContained` y `WindowsAppSDKSelfContained`). El equipo
destino no necesita instalar .NET ni el Windows App Runtime. La contrapartida es el tamaño de la
carpeta publicada. No se usa MSIX porque exigiría firma y perdería la portabilidad inmediata; las
funciones que dependen de identidad de paquete quedan fuera del alcance.

### ADR-006. Compatibilidad web por dominio

Una tabla de reglas resuelve el modo de agente de usuario y las extensiones requeridas por sufijo de
dominio. La comparación se hace sobre la parte de host, de modo que una regla para `youtube.com`
cubre `m.youtube.com` sin cubrir `notyoutube.com`.

### ADR-007. Localización por diccionarios JSON

Los textos viven en `Strings\es.json` y `Strings\en.json`. Se elige frente a `.resw` porque permite
cambiar de idioma sin recompilar y porque el catálogo se puede validar con una prueba que comprueba
que toda clave declarada existe en ambos idiomas. El cambio de idioma se aplica al reiniciar, igual
que en el producto de referencia.

### ADR-008. Material Mica con recambio automático

`BackdropService` aplica `MicaBackdrop` con variante Base o BaseAlt según el ajuste. Antes de
aplicarlo comprueba la versión del sistema, el alto contraste y la disponibilidad de efectos
avanzados; si algo falla, deja el fondo sólido de XAML visible. Cada ventana alterna un borde
`SolidBackground` y mantiene opaco el área de contenido para no interferir con la composición de
WebView2.

### ADR-009. Esquinas activas por sondeo, sin hooks

`HotCornerService` consulta la posición del cursor cada 120 ms, exige 250 ms de permanencia y se
rearma solo al salir de la zona. Se descarta el hook global de ratón por ser intrusivo y propenso a
avisos de seguridad. El servicio se suspende cuando la aplicación en primer plano ocupa el monitor
completo.

### ADR-010. Presets anclados al área de trabajo

Los presets guardan ancho y alto en unidades lógicas y un anclaje (cuatro esquinas, centro o
coordenadas libres) con márgenes. Al aplicarlos se usa el área de trabajo del monitor donde está la
ventana y el escalado de ese monitor, de modo que un cambio de resolución o de DPI no deja la
ventana fuera de pantalla. La precedencia es: preset del sitio, preset por defecto, tamaño recordado
y valores del catálogo.

### ADR-011. Cabecera compacta sin botones del sistema

La ventana de navegación oculta los botones nativos de minimizar, maximizar y cerrar
(`OverlappedPresenter.SetBorderAndTitleBar(true, false)`) y concentra toda la interacción en una fila
de 44 píxeles: navegación, píldora de título que se transforma en barra de direcciones y menú de
opciones. Se mantiene el borde del sistema para no perder el redimensionado, las esquinas redondeadas
de Windows 11 y la sombra de la ventana.

Consecuencias asumidas: se pierde el menú de la barra de tareas del sistema (Snap Layouts), que se
sustituye por los presets de tamaño y posición; cerrar y ocultar pasan al menú de opciones. La barra
de direcciones se crea oculta y solo se muestra al pulsar la píldora, de modo que el contenido web
ocupa el espacio que antes gastaba la barra permanente. Las ventanas de ajustes y del asistente usan
el mismo marco sin botones del sistema y añaden un botón de cierre propio.

Al entrar y salir de la pantalla completa Windows crea un presentador nuevo, con sus botones nativos
y sin los límites de tamaño: la ventana vuelve a aplicar `ConfigurePresenter()` después de restaurar
el modo normal. La píldora ocupa el ancho libre y recorta el título con puntos suspensivos, para que
en la ventana mínima de 300 píxeles no invada la chincheta ni el menú.

### ADR-012. Registro del tamaño exterior de la ventana

El tamaño recordado se guarda y se restaura en unidades lógicas del tamaño exterior de la ventana
(`AppWindow.Size` dividido por el escalado), no del área de cliente. Guardar el cliente restaba el
grosor del marco en cada arranque y la ventana se encogía unos píxeles cada vez. Con el tamaño
exterior el ciclo guardar-restaurar es estable en cualquier DPI.

### ADR-013. Política de enlaces externos

Una página puede pedir abrir una ventana nueva con cualquier esquema y Windows resuelve algunos con
manejadores locales (`file:`, `ms-settings:`, protocolos registrados). `ExternalLinkPolicy` acepta
únicamente `http` y `https`; el resto se bloquea y se registra. Es una lista blanca, no una lista
negra: un esquema nuevo no se abre por olvido, y la decisión se puede probar sin ventanas.

### ADR-014. Preferencias con escritura diferida y atómica

`Settings` mantiene los valores en memoria y agrupa los cambios en una sola escritura 500 ms después
del último. El volcado se fuerza con `Flush()` al cerrar la aplicación y en las pruebas. La escritura
usa un fichero temporal y `File.Replace`, de modo que un cierre inesperado no deja el JSON a medias.
El motivo es el redimensionado de ventanas: antes cada fotograma del arrastre escribía el fichero
completo en el hilo de interfaz.

### ADR-015. Presets acotados a los límites del catálogo

Los presets se acotan con `MinimumWidth`, `MinimumHeight`, `MaximumWidth` y `MaximumHeight` del
catálogo, que son los mismos límites que aplica el presentador de la ventana. Al arrancar se corrigen
los presets integrados que se crearon con límites anteriores, para que la medida que anuncia el menú
sea la que se aplica. Se descartó dejar que el presentador recortara: la etiqueta mentiría.

### ADR-016. Favicon desde el motor y caché única por origen

El icono se obtiene de dos fuentes: el que resuelve WebView2 para la página visitada
(`FaviconChanged` + `GetFaviconAsync` en PNG, que respeta el `link rel="icon"` del HTML y convierte
cualquier formato) y, como respaldo, la descarga desde rutas habituales del propio dominio
(`/favicon.ico`, `/favicon.png`, `/apple-touch-icon.png`). Se descarta recurrir a un servicio externo
de iconos porque enviaría los dominios visitados a un tercero.

La caché guarda un único fichero por origen, con el nombre derivado del hash de la autoridad. Solo se
admiten ICO, PNG y JPEG, validados por firma de bytes: el SVG no lo puede dibujar `Image` y una página
de error servida como icono dejaría un hueco en blanco. La página de inicio pide en segundo plano los
iconos que falten, de modo que un marcador recién añadido acaba mostrando el icono real aunque no se
haya abierto desde Nexum.

### ADR-017. MSIX de proyecto único en lugar de un proyecto de empaquetado

El paquete se genera desde el mismo proyecto de aplicación con `-p:PackageMsix=true`, que activa
`EnableMsixTooling`, `WindowsPackageType=MSIX` y la generación del paquete. Se descarta el proyecto
`.wapproj` clásico: exige la carga de trabajo de empaquetado, duplica propiedades y complica la
compilación diaria. La compilación normal y la carpeta portable no cambian porque todas las
propiedades del paquete están en un grupo condicionado.

Consecuencias: la firma queda desactivada en la compilación; la Store firma al publicar y el canal
directo firma con `signtool` antes de distribuir. El manifiesto declara `runFullTrust`,
`internetClient`, `privateNetworkClientServer`, la tarea de inicio `NexumStartup` y el protocolo
`nexum`.

### ADR-018. Capa de entorno para los dos modos de ejecución

`IAppEnvironment` expone si hay identidad de paquete, la carpeta raíz de datos y el registro del
arranque. `DesktoppedAppEnvironment` usa `%LOCALAPPDATA%\Nexum` y la clave `Run`;
`PackagedAppEnvironment` usa `ApplicationData\LocalFolder` y la tarea de inicio del manifiesto. La
elección se hace una vez en el arranque consultando `Package.Current`.

Se descarta el uso disperso de compilación condicional porque multiplica combinaciones y rompe la
prueba unitaria. `PathService` recibe la raíz del entorno y el resto de servicios no cambia. La
primera vez que arranca cada canal se copian los datos de las carpetas anteriores que existan —la
portable de esta versión y la carpeta del nombre antiguo del producto—, con una marca por origen para
no repetir la migración y sin borrar el origen, de modo que la versión portable sigue funcionando en
el mismo equipo. Las carpetas que se migran se leen del catálogo de configuración, no de literales.

La lectura del estado del arranque automático nunca bloquea el hilo de interfaz: el registro
empaquetado mantiene un valor cacheado que se refresca en segundo plano, la activación es asíncrona
(porque en modo empaquetado la confirma Windows) y el ajuste se consulta además al abrir la categoría
para no mostrar un valor desactualizado. Si Windows rechaza el cambio, el interruptor vuelve solo a su
estado anterior y se avisa al usuario.

Al arrancar se retira el valor `Run` del nombre anterior del producto, que quedaba apuntando a un
ejecutable inexistente; la intención de arrancar con Windows se conserva apuntando al ejecutable
actual. La migración está aislada en `StartupValueMigration` para poder probarla sin tocar el registro.

### ADR-019. Menú de opciones con presentador propio y atajos declarados una sola vez

El menú mantiene `MenuFlyout` por su accesibilidad y navegación por teclado ya resueltas, pero se
estiliza el presentador (tarjeta redondeada, borde de 1 px, ancho fijo) y cada entrada lleva icono,
atajo visible y color de aviso cuando es destructiva. Los atajos se registran en una única función y
el texto del menú se rellena con la misma tabla, de modo que etiqueta y comportamiento no se separan.

El menú principal se limita a trece entradas: las acciones del sitio (incluidas copiar enlace y las
herramientas de desarrollo) y las de la ventana (presets, pantalla completa y ocultar la barra) viven
en submenús, y la acción de cierre va separada al final. El color de aviso se aplica con un estilo
que referencia un recurso de tema, de modo que se adapta al tema claro, al oscuro y al alto contraste.

Los atajos actúan con el foco en la interfaz de la aplicación. Con el contenido web enfocado, el
sitio conserva sus propios atajos; se descarta el gancho de teclado global por intrusivo.

### ADR-020. Tokens visuales en un único diccionario

Radios, alturas, tipografía, fondos del menú y color destructivo viven en `Styles/Tokens.xaml` y se
consumen por nombre desde todas las ventanas. Cambiar el aspecto de la aplicación consiste en editar
ese archivo. Los valores derivan de las imágenes de referencia: tarjetas de 12, píldoras de 16,
resaltados de 8, barra de 44, mosaicos de 56 y botones de 32, y se aplican realmente en la barra, los
mosaicos de inicio y los botones de título.

### ADR-021. Pie flotante en el asistente

El asistente coloca Anterior y Siguiente en una capa superpuesta al contenido, con fondo translúcido
y radio de píldora, en lugar de reservar una fila de la rejilla. El contenido deja 96 px de relleno
inferior. Así los botones quedan siempre visibles aunque un paso tenga más ajustes de los que caben
en las 650 px de alto por defecto.

### ADR-022. Un paquete para la Store y para la instalación directa

El mismo `.msix` se envía a la Store y se sirve con `.appinstaller` en el canal directo. Se descarta
mantener dos empaquetados: duplicaría manifiesto, recursos y pruebas. El canal directo aporta
actualización automática sin infraestructura propia; la Store la aporta sin configuración.

### ADR-023. Identidad del producto centralizada y renombrado a NEXUM

El nombre del producto aparece en la interfaz, en la carpeta de datos, en la clave `Run`, en el
mutex, en la tubería de instancia única, en el manifiesto y en los argumentos de protocolo. Repetirlo
como literal en cada archivo hizo costoso el cambio de nombre anterior, así que la parte que el código
necesita se concentra en `AppIdentity`: carpeta de datos, carpeta heredada y canal de ejecución. El
nombre visible vive donde se muestra —diccionarios de idioma, `appsettings.json` y manifiesto—, porque
no es un valor que el código tenga que calcular.

Convención de escritura: los identificadores usan `NEXUM` y el nombre visible usa `NEXUM`. Los datos
de la versión con el nombre anterior se migran una sola vez al arrancar, sin borrar el origen.

### ADR-024. Carpeta explícita para el perfil del motor WebView2

El motor guarda cookies, almacenamiento y contraseñas recordadas en un perfil en disco. Se crea con
una ruta explícita dentro de la carpeta de datos de la aplicación (`WebView2\`) en lugar de dejar la
ruta por defecto: en modo empaquetado esa ruta queda fuera de la carpeta local del paquete y Windows
puede bloquear la escritura. Como efecto secundario, borrar la carpeta de datos elimina también la
sesión web, que es lo que el usuario espera al desinstalar.

### ADR-025. Instancia única separada por canal de distribución

El mutex y la tubería con nombre llevan el sufijo del canal (`packaged` o `desktop`). Sin ese sufijo,
abrir la copia portable cerraría la aplicación instalada y le robaría los argumentos, perdiendo sus
ventanas y su icono de bandeja. El canal se resuelve una sola vez con la identidad de paquete.

### ADR-026. Barra autoocultable con histéresis

La barra se recoge sola y vuelve al acercar el cursor al borde superior. El retorno se resuelve con un
sondeo del cursor cada 120 ms mientras la barra está recogida, no con eventos de puntero: la franja
vive bajo la zona de redimensionado del sistema y esos movimientos llegan como mensajes de zona no
cliente, así que XAML no los ve. El mismo criterio de sondeo que ya usa `HotCornerService` evita un
hook global.

El disparo es de flanco: solo cuenta la entrada en la franja. Si el cursor ya estaba dentro cuando la
barra se recogió, hay que salir y volver para desplegarla; sin esa histéresis, al recogerse la barra la
franja quedaría bajo un cursor quieto y se desplegaría otra vez, con un parpadeo continuo. El arrastre
de la ventana recogida se mantiene con una franja de seis píxeles en el borde superior que sí es región
de título, separada de la franja sensible al cursor.

La recogida tampoco ocurre mientras el usuario está escribiendo en la dirección, viendo sugerencias o
con el puntero sobre la barra; en esos casos la cuenta atrás se rearma. Para saber si el foco sigue en
la barra de direcciones no se usa `FocusState` del `AutoSuggestBox` —el foco real lo tiene su cuadro de
texto interno y el control compuesto se declara sin foco—, sino el árbol visual desde
`FocusManager.GetFocusedElement`.

### ADR-027. Las descargas terminadas se quedan en la lista

Dejar de escuchar el motor y retirar la fila son dos responsabilidades distintas. Al llegar a un estado
terminal solo se sueltan los controladores de eventos; la fila permanece con su estado final para que
el usuario pueda abrir el archivo o su carpeta, y solo desaparece al pulsar «Quitar completadas» o al
superar el tope de cien filas terminadas. Nunca se retira una descarga activa de la lista: el motor
seguiría descargando algo que el usuario ya no ve.

### ADR-028. Un único entorno de WebView2 por proceso

`WebViewEnvironmentProvider` crea el entorno del motor una sola vez y lo comparte entre ventanas. Antes
cada ventana creaba el suyo sobre la misma carpeta de datos: funcionaba, pero multiplicaba objetos
nativos y trabajo de arranque del motor en cada ventana nueva. Si la creación falla, el intento
siguiente lo vuelve a intentar, de modo que un fallo transitorio (perfil bloqueado por otra copia) no
obliga a reiniciar la aplicación.

### ADR-029. La geometría recordada se guarda normalizada

Una ventana recuerda su tamaño en unidades lógicas y su distancia a la esquina del área de trabajo que
le sirve de referencia, no sus coordenadas absolutas. Con coordenadas absolutas, cambiar la escala del
monitor o su resolución deja la ventana desplazada o directamente fuera de la pantalla; con esquina y
márgenes, la posición se recalcula sobre el área de trabajo vigente. El formato es una sola línea de
texto (`esquina;margenX;margenY;ancho;alto`) en una única clave `BrowserWindow:{identidad}:Geometry`,
de modo que no puedan quedar estados intermedios entre un tamaño nuevo y una posición vieja.

Limitación conocida: no se guarda en qué monitor estaba la ventana, así que la geometría se resuelve
sobre el monitor donde nace la ventana. En un equipo con varias pantallas, una ventana cerrada en la
secundaria puede reaparecer en la principal, en la esquina equivalente. Está anotado en la deuda
técnica; resolverlo exige guardar el identificador del monitor y buscarlo al restaurar.

### ADR-030. La memoria no contradice a las órdenes explícitas

Al abrir una ventana por primera vez en la sesión se aplica la geometría recordada. Las acciones que
eligen sitio a propósito —esquina activa, cascada, elegir un preset en el menú— mandan siempre, y a
partir de la primera presentación la memoria deja de imponerse. Sin esa precedencia, el usuario pediría
la esquina inferior derecha y la ventana volvería a su sitio anterior en el acto.

### ADR-031. Nunca se guarda una posición que no se ve

La captura se descarta mientras la ventana está oculta, minimizada o a pantalla completa, y también
cuando su posición coincide con el aparcamiento fuera de escritorio que usa la bandeja
(`-20000, -20000`). Guardar ese aparcamiento haría que la próxima apertura colocara la ventana fuera de
la pantalla, que es exactamente lo que la memoria de posición debe evitar.

### ADR-032. Al restaurar se acota al área de trabajo

La restauración pasa por el mismo camino que aplica un preset, que recorta tamaño y posición a los
límites del catálogo y al área de trabajo del monitor. Una geometría guardada en un monitor que ya no
existe termina dentro de la pantalla en lugar de quedar inaccesible.

### ADR-033. Un preset guarda posición y tamaño, no solo tamaño

Guardar un preset captura ahora la distancia real a la esquina deducida. Antes se dejaban los márgenes
de fábrica y el preset solo recordaba el tamaño: al aplicarlo, la ventana saltaba al margen estándar de
esa esquina. La esquina se elige entre las cuatro del área de trabajo y nunca el centro, porque los
márgenes no reproducen el centrado.

Los márgenes del preset se guardan en píxeles físicos, mientras que su tamaño va en unidades lógicas. Es
una mezcla heredada que se conserva a propósito: cambiarla alteraría la colocación de los presets ya
guardados y de los cuatro integrados. La geometría que recuerda cada ventana sí guarda sus márgenes en
unidades lógicas y los escala al aplicarlos.

## 6. Deuda técnica y diferencias conocidas

| Tema | Estado | Motivo y siguiente paso |
|---|---|---|
| Memoria de posición en varios monitores | Parcial | La geometría se guarda normalizada por esquina, pero no se guarda qué monitor era: al restaurar se usa el del nacimiento de la ventana. Siguiente paso: persistir el identificador del monitor y resolver su área de trabajo al abrir. |
| Notificaciones de Windows | No implementadas | Requieren identidad de paquete o registro COM. Se sustituyen por avisos `InfoBar` dentro de la ventana. Siguiente paso: registrar AUMID y usar `AppNotificationManager`. |
| Bóveda propia de contraseñas | No implementada | La primera entrega usa el autoguardado y relleno nativos de WebView2. Una bóveda propia exigiría DPAPI, AES-GCM, captura por mensajes y un gestor; queda como evolución separada. |
| Share target y tarea de inicio del manifiesto | Disponibles solo con identidad | La tarea de inicio se declara en el manifiesto y se usa en modo empaquetado; sin identidad, el arranque con Windows se resuelve con la clave `Run` del usuario. |
| Protocolo `nexum://` | Solo en el paquete | La versión instalada lo registra desde el manifiesto; la portable usa argumentos (`--settings`) para no escribir en el registro. |
| Jump list | Implementada con degradación | `JumpList` requiere identidad de paquete; si no está disponible se ignora sin afectar al arranque. |
| Vistas de ajuste por tipo | Sustituidas por tarjeta genérica | Ver ADR-002. El catálogo ya no declara tipos de vista ni de modelo de vista: solo título, descripción e icono, y el identificador se resuelve en `SettingsViewModel`. |
| Árbol de carpetas de marcadores | Modelo y creación disponibles, sin árbol arrastrable | La vista actual es una lista; el siguiente paso es un `TreeView` con arrastre. |
| Gestor visual de permisos por sitio | Sin pantalla propia | Los permisos se guardan y se preguntan al navegar; falta la lista editable. |
| Panel de descargas | En memoria | La página muestra progreso, pausa, reanudación y cancelación; al terminar, la fila se queda con su estado final y se deja de escuchar el motor. No se persiste entre sesiones y se conservan como máximo cien filas terminadas. |
| Verificación del paquete | Parcial | El paquete se genera, se firma con certificado de prueba y se inspecciona su contenido. Falta la instalación en un equipo limpio con el certificado confiado y la ejecución del Windows App Certification Kit. |
| Fondos de la página de inicio | Sin imágenes incluidas | El modelo conserva la ruta de imagen por compatibilidad, pero la página ya no dibuja fondo: no se incluyen recursos gráficos de terceros. |
| Idioma en caliente | Requiere reinicio | Coherente con el producto de referencia; se avisa al usuario. |
| Cobertura de pruebas | Servicios puros y configuración | Se cubren política de enlaces, tiempo relativo, escalonado, búsquedas sin distinguir mayúsculas, límites de presets y composición de la página de inicio. Faltan pruebas de interfaz automatizadas; la verificación de ventanas se hace con UI Automation. |
| Retención de registros | Siete días | Los ficheros de log se borran al primer registro de cada sesión si superan la retención. No hay límite por tamaño dentro del día. |
| Notificaciones del sistema | Avisos internos | Con identidad de paquete se puede migrar a `AppNotificationManager` sin cambiar los llamadores; hoy se usa `InfoBar` en ambos modos. |
| Compartir contenido | No implementado | Requiere el interop COM de `DataTransferManager` en WinUI 3 de escritorio. El submenú del sitio ofrece copiar el enlace como alternativa. |
| Descargas y sesión | En memoria | La lista de descargas se vacía al cerrar la aplicación; los archivos permanecen en disco. Persistir el historial de descargas es una evolución aparte. |
| Atajos con foco en la web | Solo con foco en la interfaz | El motor consume las teclas cuando el contenido tiene el foco; las mismas acciones están en el menú. Se descarta el gancho global. |
| Carga de la página de inicio | En el hilo de interfaz | `HomeViewModel.Load` comprueba los favicons en caché con `File.Exists` para cada elemento; son pocas llamadas y rápidas, pero lo correcto es moverlo a un paso asíncrono previo cuando la lista crezca. |

## 7. Criterios de calidad aplicados

- Un único punto de entrada para rutas de datos: `PathService`.
- Ningún servicio abre ventanas ni conoce WebView2 salvo la ventana que lo hospeda.
- Los errores de red, favicon y permisos no interrumpen la aplicación.
- Todo texto visible pasa por el diccionario; las claves se validan por prueba.
- Los tamaños de ventana se limitan con los valores del catálogo y se recuerdan por tipo o por sitio.
- El registro de errores es local y nunca bloquea la ejecución.
