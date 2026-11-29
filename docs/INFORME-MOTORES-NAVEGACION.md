# Informe: motores de navegación evaluados

Este informe documenta por qué NEXUM muestra el contenido web con Microsoft Edge WebView2 y no con
otra alternativa, y qué compromisos acepta esa decisión. Complementa al ADR-001 de
[ARQUITECTURA.md](./ARQUITECTURA.md).

## 1. Requisitos que debe cumplir el motor

- Renderizado moderno: el producto se usa con mensajería, música, redes sociales y aplicaciones web
  que dependen de JavaScript actual, WebSockets, `IntersectionObserver`, `ResizeObserver` y
  almacenamiento local.
- Ventanas múltiples e independientes, cada una con su propio contenido y su propia sesión.
- Perfil propio y aislado del navegador del usuario, guardado en la carpeta de datos de la aplicación.
- Huella razonable en disco para una utilidad de escritorio que se instala desde la Microsoft Store.
- Instalación sin privilegios de administrador y sin servicios del sistema.
- Autoguardado y relleno de contraseñas, favicons, descargas, permisos por sitio, búsqueda en página y
  herramientas de desarrollo, sin reimplementarlos desde cero.
- Capacidad de inyectar scripts propios antes de cargar el documento para ajustar la presentación de
  sitios concretos.
- Licencia compatible con la distribución comercial en la Store.

## 2. Opciones evaluadas

| Motor | Base | Tamaño añadido | Disponibilidad | Encaje con .NET y WinUI 3 |
|---|---|---|---|---|
| Microsoft Edge WebView2 | Chromium (Edge) | Solo el control; el runtime lo aporta el sistema | Windows 10 1809 o superior; incluido en Windows 11 | Nativo: SDK oficial, eventos tipados y API de escritorio completa |
| CEF (Chromium Embedded Framework) | Chromium | 120-180 MB por arquitectura | Multiplataforma | Interoperabilidad manual, ciclo de vida y compilación propios |
| Electron | Chromium y Node | 120-200 MB | Multiplataforma | Obliga a reescribir la interfaz en tecnologías web |
| WebView clásico (MSHTML) | Trident | Muy pequeño | Windows | Motor abandonado; los sitios actuales no funcionan |
| GeckoFX | Gecko | Grande | Windows y Linux | Mantenimiento irregular y empaquetado complejo |

## 3. Decisión

Se usa **Microsoft Edge WebView2** a través del control de WinUI 3 y del paquete
`Microsoft.Web.WebView2`.

Razones:

1. **Motor moderno sin empaquetarlo.** El paquete no incluye un motor propio: se apoya en el runtime de
   Edge que Windows ya mantiene actualizado. El MSIX queda en unos 92 MB, casi todo .NET y Windows App
   SDK autocontenidos.
2. **Integración nativa con la plataforma.** El control expone eventos tipados para navegación,
   favicons, permisos, descargas y apertura de ventanas, que son exactamente las costuras que necesita
   un navegador de ventanas compactas.
3. **Sesión y perfil propios.** El perfil se crea con una ruta explícita dentro de la carpeta de datos
   de la aplicación (ver ADR-024), de modo que las cookies y las contraseñas recordadas no se mezclan
   con las del navegador del usuario y desaparecen al borrar esa carpeta.
4. **Menos código propietario que mantener.** Autoguardado de contraseñas, gestor de descargas, búsqueda
   en página y herramientas de desarrollo vienen del motor; la aplicación decide cuándo exponerlos.
5. **Compatibilidad de licencia.** El runtime de Edge se distribuye con Windows y su uso desde
   aplicaciones de escritorio está previsto por el propio SDK.

## 4. Consecuencias aceptadas

- **Dependencia del runtime.** Si el equipo no lo tiene (Windows 10 sin actualizar), la ventana muestra
  un aviso en lugar de quedarse en blanco. Windows 11 lo incluye de serie.
- **Sin control sobre la versión del motor.** No se puede fijar una versión concreta; se asume que el
  sistema mantiene Edge al día, que es precisamente la ventaja de seguridad de esta vía.
- **Atajos de teclado.** El motor consume las teclas cuando el contenido tiene el foco; las acciones de
  la aplicación se ofrecen también en el menú de opciones.
- **Scripts propios limitados.** Se inyectan antes de cargar el documento para ajustes de presentación,
  pero no se sustituye el motor ni se interceptan sus peticiones de red.

## 5. API del motor que usa la aplicación

| Necesidad | API |
|---|---|
| Ciclo de vida del motor | `CoreWebView2Environment.CreateWithOptionsAsync`, `EnsureCoreWebView2Async` |
| Navegación y estado | `NavigationStarting`, `NavigationCompleted`, `SourceChanged`, `DocumentTitleChanged` |
| Favicons de los mosaicos | `FaviconChanged`, `GetFaviconAsync(Png)` |
| Ventanas nuevas | `NewWindowRequested`, con lista blanca de esquemas |
| Permisos por sitio | `PermissionRequested` |
| Descargas | `DownloadStarting`, `CoreWebView2DownloadOperation` |
| Presentación por sitio | `AddScriptToExecuteOnDocumentCreatedAsync`, `UserAgent`, `Settings` |
| Búsqueda en página | `ExecuteScriptAsync` con `window.find` |
| Contraseñas recordadas | `IsGeneralAutofillEnabled`, `IsPasswordAutosaveEnabled` |

## 6. Conclusión

WebView2 es la única opción que cumple a la vez renderizado moderno, tamaño de distribución razonable,
integración directa con WinUI 3 y distribución en la Microsoft Store sin empaquetar un motor propio.
Las alternativas obligan a duplicar el trabajo del motor o a reescribir la interfaz, y ninguna mejora
la experiencia de ventanas compactas que define el producto.
