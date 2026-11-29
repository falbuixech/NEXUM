# Publicación de NEXUM

NEXUM se distribuye por tres canales que comparten el mismo código: Microsoft Store, paquete MSIX con
actualización automática e instalación portable. Este documento describe cómo generar cada artefacto,
cómo firmarlo y qué pasos dependen del titular de la cuenta.

## 1. Resumen de canales

| Canal | Artefacto | Firma | Actualización | Arranque con Windows |
|---|---|---|---|---|
| Microsoft Store | `.msixupload` | Microsoft | Automática por la Store | Tarea de inicio del manifiesto |
| Instalación directa | `.msix` + `.appinstaller` | Certificado de código propio | `.appinstaller` | Tarea de inicio del manifiesto |
| Portable | Carpeta `dist\Nexum` | No requiere | Manual | Clave `Run` del usuario |

Los tres canales usan identidad de datos distinta: el paquete guarda en `ApplicationData\LocalFolder` y
el portable en `%LOCALAPPDATA%\Nexum`. En el primer arranque empaquetado se copian los datos de la
carpeta portable y, si venían de la versión anterior del producto, los de `%LOCALAPPDATA%\Lumon`.
La instancia única también está separada por canal: el mutex y la tubería llevan el sufijo `packaged`
o `desktop`, de modo que una copia portable abierta no cierra la instalada ni al revés.

## 2. Compilar la aplicación

```powershell
dotnet restore
dotnet build Nexum.slnx
dotnet test tests\Nexum.Tests\Nexum.Tests.csproj
```

## 3. Generar el paquete MSIX

```powershell
dotnet build src\Nexum\Nexum.csproj -c Release -r win-x64 -p:PackageMsix=true -p:Platform=x64
```

Salida: `dist\msix\Nexum_<version>_x64_Test\Nexum_<version>_x64.msix`.

Notas:

- La firma está desactivada en la compilación (`AppxPackageSigningEnabled=false`) para que el
  proyecto compile sin certificado. La Store firma el paquete al publicarlo y el canal directo lo
  firma en el paso siguiente.
- El paquete es autocontenido: incluye .NET y Windows App SDK. Pesa alrededor de 92 MB.
- El manifiesto está en `src\Nexum\Package.appxmanifest` y declara `runFullTrust`,
  `internetClient`, `privateNetworkClientServer`, la tarea de inicio `NexumStartup` y el protocolo
  `nexum`. Los identificadores del manifiesto usan la forma `NEXUM`; el nombre visible es `NEXUM`.

## 4. Firmar para instalación directa

```powershell
$cert = New-SelfSignedCertificate -Type Custom -Subject "CN=falbuixech" `
    -KeyUsage DigitalSignature -CertStoreLocation "Cert:\CurrentUser\My" `
    -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3","2.5.29.19={text}")

Export-PfxCertificate -Cert $cert -FilePath Nexum.pfx -Password (Read-Host -AsSecureString)
Export-Certificate  -Cert $cert -FilePath Nexum.cer

& "$env:ProgramFiles(x86)\Windows Kits\10\bin\10.0.26100.0\x64\signtool.exe" `
    sign /fd SHA256 /f Nexum.pfx /p <contraseña> dist\msix\...\Nexum_2.2.0.0_x64.msix
```

Para que el equipo del usuario instale el paquete, el certificado debe estar en
`Cert:\LocalMachine\TrustedPeople` (requiere permisos de administrador). En equipos gestionados,
distribuye el `.cer` antes del `.msix`.

Con el `.msix` publicado en un servidor, edita `deploy\Nexum.appinstaller` con las direcciones
reales y publica ambos ficheros. El usuario instala una vez y recibe las actualizaciones con
`OnLaunch`.

## 5. Publicar en Microsoft Store

Los siguientes pasos los realiza el titular de la cuenta; no se pueden automatizar desde el
repositorio:

1. Crear una cuenta de desarrollador en el Centro de partners.
2. Reservar el nombre **NEXUM** y anotar el **nombre para mostrar del editor** y el **editor**
   (`CN=...`) que asigna Microsoft.
3. Sustituir en `Package.appxmanifest` el `Publisher` provisional `CN=falbuixech` por el que asigne
   el Centro de partners. La identidad `Falbuixech.Nexum` debe coincidir con la reservada.
4. Añadir capturas de pantalla de la ventana compacta, la página de inicio con iconos, el menú de
   opciones y el asistente; la Store exige al menos una de escritorio.
5. Rellenar la ficha: categoría Productividad, descripción, notas de la versión y política de
   privacidad (obligatoria porque la aplicación accede a la web).
6. Completar el cuestionario de clasificación por edades y las declaraciones de capacidades:
   navegación web, conexión a Internet, datos locales y arranque con Windows.
7. Ejecutar el **Windows App Certification Kit** sobre el paquete instalado en un equipo limpio.
8. Subir `Nexum_<version>_x64.msixupload` y enviar a certificación.

Puntos que la Store revisa y conviene tener preparados en las notas para el revisor:

- La aplicación no es un envoltorio de un sitio web: aporta bandeja del sistema, ventanas por sitio,
  esquinas activas, presets y asistente de configuración.
- Todos los permisos son capacidades estándar de escritorio; no se solicita elevación.
- El contenido web se muestra con Microsoft Edge WebView2; no se incluye motor propio.
- Los iconos y capturas son propios.

## 6. Generar la carpeta portable

```powershell
dotnet publish src\Nexum\Nexum.csproj -c Release -r win-x64 --self-contained true -o dist\Nexum
dist\Nexum\Nexum.exe
```

## 7. Verificación realizada

Comprobado en el equipo de desarrollo:

- Compilación de la solución sin errores ni advertencias y 88 pruebas en verde.
- Paquete MSIX generado y descomprimido con `makeappx unpack`: contiene `Nexum.exe`,
  `AppxManifest.xml`, `resources.pri` con los recursos XAML compilados y los seis logotipos de la
  Store (`Assets\Package\*.png`).
- Paquete firmado con certificado de prueba; `signtool verify` informa únicamente de que el
  certificado raíz no es de confianza, comportamiento esperado con un certificado autofirmado.
- Carpeta portable publicada y arrancada: crea su carpeta de datos, escribe el registro y carga las
  vistas XAML.

Pendiente de verificar en un equipo limpio antes de publicar (no se puede completar en el equipo de
desarrollo):

- Instalación real del `.msix` con el certificado en `Cert:\LocalMachine\TrustedPeople` y el modo
  desarrollador activo, o bien con el paquete firmado por la Store. En este equipo la instalación
  falla con `0x800B0109` / `0x80073CFF` por falta de confianza en el certificado y por tener el modo
  desarrollador desactivado, no por un defecto del paquete.
- Arranque de la aplicación instalada: comprobar que la carpeta de datos es
  `ApplicationData\LocalFolder`, que la migración desde `%LOCALAPPDATA%\Nexum` y
  `%LOCALAPPDATA%\Lumon` se ejecuta una sola vez y que el perfil de WebView2 se crea en
  `WebView2\` dentro de esa carpeta.
- Activación por protocolo `nexum://settings` y `nexum://newWindow` con el paquete instalado.
- Activación y desactivación del arranque automático desde Ajustes, General: debe usar la tarea de
  inicio del manifiesto, no la clave `Run`.
- Convivencia de la copia portable y la instalada: cada canal tiene su propio mutex y su propia
  tubería, de modo que abrir una no cierra la otra.
- Ejecución del **Windows App Certification Kit** sobre el paquete instalado.

## 8. Limitaciones conocidas del empaquetado

- Las notificaciones emergentes del sistema siguen siendo avisos internos de la ventana en ambos
  modos; con identidad se puede migrar a `AppNotificationManager` sin cambiar los llamadores.
- El menú "Compartir" del producto de referencia no está implementado: requiere el interop COM de
  `DataTransferManager` en WinUI 3 de escritorio. El submenú del sitio ofrece copiar el enlace.
- Los atajos de teclado actúan cuando el foco está en la interfaz de la aplicación. Con el contenido
  web enfocado, el sitio conserva sus propios atajos y las mismas acciones están en el menú.
