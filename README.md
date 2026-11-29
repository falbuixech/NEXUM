# NEXUM

Navegador compacto para el escritorio de Windows. NEXUM abre tus sitios favoritos en ventanas
independientes y redimensionables, accesibles desde el área de notificación y la barra de tareas,
sin obligarte a mantener abierta la ventana de un navegador tradicional.

## Descarga

Los ejecutables se publican en la página de versiones: https://github.com/falbuixech/NEXUM/releases/latest

- **Carpeta portable** (`Nexum-2.2.0-win-x64-portable.zip`): descomprimir y ejecutar `Nexum.exe`. No
  requiere instalación ni permisos de administrador.
- **Paquete MSIX** (`Nexum_2.2.0.0_x64.msix`): instalación por paquete firmado. Este paquete de
  desarrollo va sin firmar, así que para instalarlo a mano hay que confiar antes en el certificado de
  desarrollo; el canal de Microsoft Store lo entrega firmado por la tienda.

## Qué hace

- **Ventanas compactas por sitio.** Cada sitio vive en su propia ventana de 340 x 560 por defecto,
  redimensionable entre 300 x 420 y 1000 x 1000, que recuerda su tamaño y su posición.
- **Acceso desde la bandeja.** Fija un sitio y quedará como icono junto al reloj; al pulsarlo se
  abre su ventana junto a la bandeja. El sitio conserva la sesión aunque la ventana esté oculta.
- **Cabecera mínima.** Una sola fila de 44 píxeles sin botones del sistema, con una píldora central
  que muestra el sitio y se convierte en barra de direcciones al pulsarla.
- **Menú de opciones agrupado.** Tarjeta flotante redondeada con grupos de navegación, página, vista y
  aplicación, atajos visibles, submenús de sitio, ventana y tema, y la acción de cierre en color de
  aviso que se adapta al alto contraste.
- **Atajos de teclado**: Ctrl+N, Ctrl+W, Ctrl+Shift+S, Ctrl+L, Ctrl+F, F5 y F11, con el mismo texto en
  el menú y en la ventana.
- **Barra de herramientas autoocultable.** Se recoge a los tres segundos y vuelve al acercar el
  puntero, o manualmente desde el menú de opciones, dejando el contenido a la vista.
- **Página de inicio.** Mosaicos de marcadores y tarjetas de sitios recientes con el favicon real del
  sitio y su antigüedad; el engranaje de la cabecera abre los ajustes y los bloques se activan o
  desactivan desde Ajustes, General, Página de inicio.
- **Buscador con proveedores.** Google, Bing, Brave, DuckDuckGo y Wolfram Alpha, con sugerencias en
  vivo, marcadores e historial mezclados por prioridad.
- **Marcadores e historial.** Almacenados en una base LiteDB local, con borrado por elemento, borrado
  completo del historial y permisos por origen.
- **Compatibilidad por sitio.** Agente de usuario móvil por defecto y de escritorio para YouTube,
  WhatsApp Web, Discord, GitHub, Reddit, X/TikTok y Copilot; scripts inyectados para barra de
  desplazamiento propia, audio en segundo plano y recarga tirando hacia abajo.
- **Tema claro, oscuro o del sistema**, con cambio inmediato en todas las ventanas.
- **Material Mica** en Windows 11, con variante Mica Alt y vuelta automática a fondo sólido cuando
  el sistema no lo admite, hay alto contraste o los efectos avanzados están desactivados.
- **Esquinas activas**: al acercar el cursor a la esquina elegida aparece la ventana principal o la
  última utilizada, con zona y tiempo de permanencia pensados para evitar disparos accidentales.
- **Presets de tamaño y posición**: cuatro integrados (Compacto, Estándar, Amplio y Columna), creación
  de presets propios, captura del tamaño actual y asignación por sitio fijado. Los presets respetan
  siempre los límites de tamaño configurados.
- **Ventanas nuevas en cascada**: cada ventana se abre escalonada respecto a la anterior para que sus
  bordes sigan visibles.
- **Recordar contraseñas** mediante el autoguardado y relleno del motor WebView2, activable por el
  usuario y desactivado de fábrica.
- **Descargas controladas**: página propia con progreso, pausa, reanudación y cancelación; carpeta
  elegida por el usuario si se pide y aviso al completar con acceso directo al archivo.
- **Notificaciones de sitios** y **recarga tirando hacia abajo** gobernadas por sus propios ajustes;
  si se desactivan, la aplicación lo aplica sin preguntar y sin inyectar el gesto.
- **Comportamiento en segundo plano**: las ventanas de sitio se conservan ocultas para no perder la
  sesión, o se cierran al ocultarlas si el usuario prefiere ese modo.
- **Ajustes declarativos.** Las categorías, secciones y ajustes se declaran en `appsettings.json`;
  la ventana de configuración se construye a partir de ese catálogo (31 ajustes) y permite buscar.
- **Asistente de primera ejecución** de seis pasos, con barra de título propia, puntos de progreso,
  tarjeta de cabecera por paso y pie flotante con Anterior y Siguiente.
- **Dos idiomas** (español e inglés) mediante diccionarios intercambiables.
- **Instancia única por canal.** Abrir un acceso directo o lanzar de nuevo el ejecutable reutiliza el
  proceso y la bandeja existentes; la segunda instancia le pasa sus argumentos y termina. El mutex y
  la tubería llevan el sufijo del canal (`packaged` o `desktop`), así que la copia portable y la
  instalación de la Store conviven en el mismo equipo sin cerrarse la una a la otra.
- **Accesos directos en el escritorio** hacia un sitio concreto.
- **Tres canales de distribución con el mismo código**: paquete MSIX para Microsoft Store, paquete
  MSIX con actualización automática por `.appinstaller` y carpeta portable autocontenida.
- **Memoria de posición**: cada ventana, incluida la de cada sitio fijado, vuelve al tamaño y al sitio
  donde se cerró, sin imponerse a las órdenes explícitas como elegir un preset o una esquina activa.

## Requisitos

- Windows 10 versión 1809 o superior, o Windows 11.
- Microsoft Edge WebView2 Runtime. Windows 11 lo incluye; en Windows 10 se instala una vez desde el
  instalador oficial de Microsoft.
- Para compilar: .NET 10 SDK y las herramientas de Windows App SDK incluidas por NuGet.

## Compilar y ejecutar

El historial de versiones está en [CHANGELOG.md](./CHANGELOG.md).

```powershell
dotnet restore
dotnet build src\Nexum\Nexum.csproj
dotnet run --project src\Nexum\Nexum.csproj
```

Para generar una carpeta portable:

```powershell
dotnet publish src\Nexum\Nexum.csproj -c Release -r win-x64 --self-contained true -o dist\Nexum
dist\Nexum\Nexum.exe
```

Para generar el paquete MSIX (Microsoft Store o instalación directa):

```powershell
dotnet build src\Nexum\Nexum.csproj -c Release -r win-x64 -p:PackageMsix=true -p:Platform=x64
dist\msix\Nexum_2.2.0.0_x64_Test\Nexum_2.2.0.0_x64.msix
```

El detalle de firma, publicación en la Store y canal de actualización directa está en
[docs/PUBLICACION.md](./docs/PUBLICACION.md).

Pruebas:

```powershell
dotnet test tests\Nexum.Tests\Nexum.Tests.csproj
```

## Argumentos de línea de comandos

| Argumento | Efecto |
|---|---|
| `--open <dirección>` | Abre una ventana con esa dirección |
| `--new-window` | Abre una ventana vacía en la página de inicio |
| `--settings` | Abre la ventana de ajustes |
| `nexum://settings` | Igual que `--settings` |
| `nexum://newWindow` | Igual que `--new-window` |

## Dónde se guardan los datos

Todo vive en un único directorio, de modo que la desinstalación consiste en borrarlo:

```
%LOCALAPPDATA%\Nexum\
├─ Nexum.db                 marcadores, historial, sitios fijados y permisos
├─ settings.json            preferencias y geometría de las ventanas
├─ FaviconsCache\           iconos descargados
├─ DesktopShortcutIcons\    iconos de accesos directos
├─ Logs\                    registro de la aplicación
└─ WebView2\                perfil del motor: cookies, almacenamiento y contraseñas recordadas
```

En la versión empaquetada (Microsoft Store o MSIX instalado) ese mismo contenido vive en la carpeta
local del paquete (`ApplicationData\LocalFolder`). En el primer arranque se copia lo que hubiera en
`%LOCALAPPDATA%\Nexum`, de modo que cambiar de canal no pierde marcadores ni historial. Si el equipo
venía de la versión anterior del producto, también se recoge una sola vez la carpeta
`%LOCALAPPDATA%\Lumon` antes de esa primera puesta en marcha.

## Estructura del proyecto

```
Nexum.slnx
src\Nexum\
├─ App.xaml.cs              composición, activación y ciclo de vida
├─ appsettings.json         catálogo de ajustes, compatibilidad web y búsqueda
├─ Package.appxmanifest     identidad, capacidades y extensiones del paquete MSIX
├─ Platform\                entorno de ejecución: datos, arranque y canal de instancia única
├─ Properties\              configuración tipada y preferencias del usuario
├─ Localization\            servicio de textos y extensión de marcado {loc:Loc}
├─ Models\                  elementos web, historial, permisos y avisos
├─ Services\                repositorios, búsqueda, favicons, bandeja, tema, arranque
├─ ViewModels\              modelos de vista por ventana, página y ajuste
├─ Views\
│  ├─ Windows\              navegador, ajustes y asistente
│  ├─ Pages\                inicio, marcadores, historial, descargas y error de navegación
│  └─ SettingsViews\        constructor de tarjetas de ajuste
├─ Styles\                  tokens visuales, estilos y colores de tema
├─ Helpers\                 colocación de ventanas junto a la bandeja
├─ Assets\                  icono, scripts inyectados y logotipos del paquete
└─ Strings\                 diccionarios es.json y en.json
tests\Nexum.Tests\          pruebas de heurísticas, configuración, entorno y preferencias
deploy\                     plantilla .appinstaller del canal de actualización directa
docs\                       arquitectura, publicación, diseño y guía de uso
```

La arquitectura, las decisiones de diseño y la deuda técnica pendiente están documentadas en
[docs/ARQUITECTURA.md](docs/ARQUITECTURA.md). La guía de uso está en
[docs/GUIA-DE-USO.md](docs/GUIA-DE-USO.md).

## Estado

La aplicación es funcional en su totalidad principal: navegación, ventanas múltiples, bandeja,
marcadores, historial, buscador, ajustes, asistente, idiomas y accesos directos. Las diferencias
conocidas respecto del producto de referencia, junto con su justificación, se enumeran en la
sección de deuda técnica de la documentación de arquitectura.

## Autor

falbuixech.
