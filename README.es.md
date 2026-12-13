<p align="center"><img src="docs/logo.png" width="104" alt="Logo de AirPlayWin"></p>

<h1 align="center">AirPlayWin</h1>

<p align="center">
  <b>Receptor AirPlay gratuito y de código abierto para Windows.</b><br>
  Duplica la pantalla del iPhone o iPad, escucha su música en los altavoces del PC y comparte archivos — sin suscripciones ni límites de tiempo.
</p>

<p align="center">
  <a href="https://github.com/Nicolas723/AirPlayWin/releases/latest"><img src="https://img.shields.io/github/v/release/Nicolas723/AirPlayWin?label=descargar&color=e5484d" alt="Última versión"></a>
  <a href="https://github.com/Nicolas723/AirPlayWin/releases"><img src="https://img.shields.io/github/downloads/Nicolas723/AirPlayWin/total?label=descargas&color=0a0a0a" alt="Descargas"></a>
  <img src="https://img.shields.io/badge/plataforma-Windows%20%2B%20Android-0a0a0a" alt="Windows y Android">
  <img src="https://img.shields.io/badge/.NET-10-512bd4" alt=".NET 10">
  <a href="LICENSE"><img src="https://img.shields.io/github/license/Nicolas723/AirPlayWin?label=licencia&color=0a0a0a" alt="Licencia GPL-3.0"></a>
</p>

<p align="center"><a href="README.md">English</a> · <b>Español</b> · <a href="docs/AYUDA.md"><b>📖 Ayuda y guías</b></a></p>

<p align="center"><img src="docs/screenshots/main.png" width="860" alt="Ventana principal de AirPlayWin"></p>
<p align="center"><img src="docs/screenshots/mirroring.png" width="330" alt="Barra flotante sobre la pantalla duplicada del iPhone"></p>
<p align="center"><em>Al duplicar: captura, grabación si está disponible, siempre encima y pantalla completa.</em></p>

## ✨ Funciones

- **Duplicar pantalla** — acelerado por GPU (Direct3D 11) y con baja latencia, pantalla completa (F11), ventana que se adapta a la forma del iPhone y modo *siempre encima*.
- **Grabar y capturar** — guarda la pantalla duplicada en MP4 (`Ctrl+R`) o PNG (`Ctrl+S`), en `Vídeos\AirPlayWin` e `Imágenes\AirPlayWin`.
- **Música** — carátula, título, artista y progreso; botones ⏮ ⏯ ⏭ que controlan el iPhone; volumen en el PC.
- **Teclas multimedia** — la canción aparece en el panel multimedia de Windows y las teclas del teclado controlan el iPhone.
- **App para compartir archivos** — escanea el QR una sola vez y añade la web app a la pantalla de inicio del iPhone. Desde entonces se abre como una app, muestra todos los PCs con AirPlayWin de tu red y envía fotos, vídeos o cualquier archivo al que elijas (otros PCs se vinculan con un código de 6 dígitos). También puedes descargar lo que arrastres a la app del PC.
- **Atajo para «Compartir»** — envía desde *Compartir* en Fotos o Archivos sin abrir la app (configuración guiada y copia con un toque).
- **Portapapeles compartido** — pasa textos y enlaces entre iPhone y PC desde la misma página, y abre enlaces en el navegador del PC.
- **Interfaz móvil** — cuatro pestañas: Inicio, Control, Archivos y Más. Inicio muestra los accesos fijados y lo que suena; Control incluye touchpad, teclado, pantalla en directo con control táctil, presentaciones y botonera; Archivos reúne transferencias, portapapeles, últimas capturas y carpetas del PC; Más lista las funciones con buscador. La transmisión de pantalla ofrece Fluida, Equilibrada, Nítida y Máximo (resolución nativa del monitor, sin límite artificial de FPS).
- **Acciones de un toque** — silenciar el sonido o el micrófono predeterminado del PC, guardar un clip de 30 s con Xbox Game Bar, hacer una captura, bloquear Windows o mantener despierto el PC. Fija en Inicio las que más uses.
- **Ventana rediseñada del PC** — busca funciones con Ctrl+K y configura la barra rápida desde los resultados; Ctrl+Alt+M alterna el micrófono aunque AirPlayWin no tenga el foco. La columna Actividad, plegable, reúne eventos y archivos recientes; Ajustes se abre en un panel lateral. Al duplicar, la barra flotante aparece al mover el puntero sobre el vídeo o pulsar F6; F6 le pasa el teclado (Tab/flechas para moverse, Enter para pulsar y Esc para ocultarla y devolver el foco). Sus botones hacen capturas, graban cuando está disponible la grabación, alternan siempre encima y alternan pantalla completa. Se oculta tras 3 s sin uso, salvo mientras tiene el teclado o el puntero encima.
- **Elige la carpeta de instalación** — el instalador te deja escoger dónde se instala AirPlayWin; las actualizaciones silenciosas la reutilizan.
- **App para Android** — convierte un móvil o televisor Android en receptor AirPlay para duplicación, música y vídeo del iPhone/iPad. La pantalla principal oscura muestra el estado del receptor y accesos a Controlar PC, pantalla completa y Ajustes, además de Sonando ahora. Desde Controlar PC, escanea el QR de Windows para usar el mando móvil. El contenido protegido por DRM sigue restringido por sus proveedores.
- **Úsala fuera de casa** — integración opcional con **Tailscale** que se instala desde la propia app (instalador oficial con firma verificada): una red privada entre tus dispositivos, sin exponer nada a internet y con HTTPS opcional.
- **Galería** — las fotos y vídeos de la app Fotos se ven en el PC (mediante duplicación).
- **Privacidad y seguridad** — todo queda en tu red local; PIN opcional para dispositivos nuevos; clave única por sesión para la página de archivos.
- **Actualizaciones automáticas** — las versiones nuevas se descargan en segundo plano, se verifican (SHA-256) y se instalan solas.
- **Comodidad** — bandeja del sistema, iniciar con Windows, elegir salida de audio, actividad reciente.

## Atajos de teclado

| Atajo | Acción |
|---|---|
| `Ctrl+K` | Buscar funciones del PC y fijar o quitar accesos de la barra rápida |
| `Ctrl+Alt+M` | Silenciar o activar el micrófono predeterminado, aunque AirPlayWin no tenga el foco |
| `F6` | Muestra la barra flotante y le pasa el teclado (Esc para salir) |
| `F11` | Activar o salir de pantalla completa al duplicar (`Esc` para salir) |
| `Ctrl+R` | Iniciar o detener la grabación de la pantalla duplicada |
| `Ctrl+S` | Guardar una captura mientras duplicas |

## Usar la app desde el móvil

Escanea el QR de la ventana de Windows para abrir la app web móvil. En iPhone, añádela a la pantalla de inicio desde Safari. Tiene cuatro pestañas: **Inicio** (accesos fijados y Sonando ahora), **Control** (touchpad, pantalla en directo, presentaciones y acciones), **Archivos** (transferencias, portapapeles, últimas capturas y carpetas del PC) y **Más** (buscador de funciones). En Más, toca la estrella para fijar una función en Inicio; desde **Editar** puedes reordenar o quitar accesos. Se guardan por móvil y por PC.

**Clip 30 s** pide a Xbox Game Bar que guarde los 30 segundos anteriores con `Win+Alt+G`; antes activa la captura de Xbox Game Bar y la grabación en segundo plano en **Configuración de Windows → Juegos → Capturas**. Si Game Bar no está activa (por ejemplo, en el escritorio vacío), no graba. **Mantener despierto** está en Más y puedes fijarlo en Inicio; se desactiva al cerrar AirPlayWin.

### App para Android

El APK sirve tanto de receptor AirPlay como de mando para un PC con Windows. En la misma Wi-Fi, elige AirPlayWin en *Centro de control → Duplicar pantalla* para recibir duplicación, música o vídeo. Para controlar el PC, abre **Controlar PC** en el APK y escanea el QR de la app de Windows. La vista nativa de pantalla puede fijar la orientación horizontal. Las apps con DRM siguen restringidas por sus proveedores. Descarga el APK desde [Releases](https://github.com/Nicolas723/AirPlayWin/releases/latest).

<p align="center"><img src="docs/screenshots/mobile-home.png" width="330" alt="Interfaz móvil de AirPlayWin: pestaña Inicio con los accesos rápidos fijados y las pestañas Inicio, Control, Archivos y Más"></p>
<p align="center"><em>Inicio: los accesos rápidos fijados con su estado y lo que suena en el PC.</em></p>

## 📥 Descarga e instalación

1. Descarga **`AirPlayWin-x.y.z-setup.exe`** de la [última versión](https://github.com/Nicolas723/AirPlayWin/releases/latest) y ejecútalo.
   Incluye todo lo necesario (no hace falta instalar .NET ni GStreamer) y crea la regla del Firewall de Windows.
   ¿Prefieres sin instalador? Descarga el **`.zip` portable**, descomprímelo y abre `AirPlayWin.exe`.
2. Conecta el iPhone/iPad y el PC a **la misma red Wi-Fi**.
3. En el iPhone:
   - **Pantalla:** Centro de control → *Duplicar pantalla* → **AirPlay-PC**
   - **Música:** icono de AirPlay en cualquier app de música → **AirPlay-PC**
   - **Archivos:** escanea una vez el QR de AirPlayWin y luego *Compartir → Añadir a pantalla de inicio*
4. En Android 7 o posterior, instala `AirPlayWin-1.5.0-android.apk` desde la [última versión](https://github.com/Nicolas723/AirPlayWin/releases/latest). En el iPhone, elige **AirPlayWin** en *Duplicar pantalla*. Para controlar el PC con Windows, abre **Controlar PC** en el APK y escanea el QR de la app de Windows.

**Requisitos:** Windows 10 versión 2004 (compilación 19041) o posterior, x64. Se recomienda una GPU con decodificación H.264 por hardware.

📖 **Guías paso a paso** (app de archivos, Atajo de iOS, ajustes, solución de problemas): [docs/AYUDA.md](docs/AYUDA.md)

<details>
<summary><b>Solución de problemas</b></summary>

- **El PC aparece en el iPhone pero nunca conecta** — el Firewall de Windows está bloqueando la app (pasa con la versión portable si se cerró el aviso de red).
  Abre *Firewall de Windows Defender → Reglas de entrada*, busca **AirPlayWin** y ponla en *Permitir*, o reinstala con el instalador.
- **El PC no aparece** — comprueba que ambos estén en la misma red y que la red no aísle a los clientes (las redes de invitados suelen hacerlo).
- **Ventana de vídeo en negro** — actualiza el driver de la GPU. En PCs con varias GPU o pantallas virtuales la app ya usa una ruta Direct3D 11 que evita la mayoría de problemas.
- **Registros** — `%LOCALAPPDATA%\AirPlayWin\logs\` (`core.log` del receptor y `app.log` de la app).
</details>

## ⚠️ Limitaciones conocidas

- **La música tiene ~1–2 s de retraso** al pausar o reanudar: iOS envía el audio por adelantado (un HomePod o Apple TV se comportan igual). Al duplicar, vídeo y audio van sincronizados.
- **No se puede adelantar la canción desde el PC** — iOS rechaza esa orden desde receptores AirPlay. El volumen es del PC porque iOS no expone el suyo.
- **Sin "modo vídeo" de AirPlay** — los vídeos se ven por duplicación. Las apps con DRM (Netflix, Disney+, Crunchyroll…) solo envían su vídeo a receptores certificados por Apple.

## 🛠️ Aspectos técnicos destacados

AirPlayWin integra un núcleo AirPlay nativo en C/C++ dentro de una app de escritorio moderna en C# / WPF. Algunos de los problemas resueltos:

- **Núcleo nativo como DLL** — [UxPlay](https://github.com/FDH2/UxPlay) (protocolo AirPlay 2, FairPlay, emparejamiento, mDNS) compilado como `airplay_core.dll` con una API C y un flujo de eventos consumido mediante P/Invoke.
- **Vídeo por GPU sin copias** — decodificación, conversión y presentación íntegramente en Direct3D 11. La etapa por CPU (`videoconvert/videoscale`) producía fotogramas tardíos y D3D12 automático mostraba una ventana negra en equipos con varias GPU.
- **Correcciones a UxPlay** (en [`patches/`](patches/)) — condición de carrera entre el hilo de vídeo y el reinicio del renderizador (SIGSEGV), *flush* de audio vacío que seguía sonando ~1,7 s tras pausar, `exit()` dentro de la librería que cerraba la app, metadatos que solo se guardaban con la carátula activa, un `GString` liberado con `g_free`…
- **Grabaciones limpias a mitad de sesión** — AirPlay casi no envía fotogramas clave, así que grabar el flujo crudo daba basura. La grabación toma la imagen ya decodificada y la recodifica con el codificador H.264 por hardware (Media Foundation, en la GPU), forzando un IDR al empezar.
- **Control remoto sin API oficial** — reproducir/pausar/siguiente vía DACP: el servicio de control del iPhone se localiza con una consulta mDNS SRV propia y se controla por HTTP; el estado de reproducción se deduce del flujo de paquetes de audio.
- **Integración con Windows** — System Media Transport Controls (panel multimedia y teclas), barra de título propia con `WindowChrome`, bandeja y arranque automático.
- **App web integrada** — servidor Kestrel con clave por sesión, subidas en streaming, descargas protegidas contra *path traversal*, portapapeles compartido y página adaptable clara/oscura.
- **Mando del PC por la red local** — Core Audio de Windows (incluida la interfaz no documentada `IPolicyConfig` para cambiar la salida predeterminada), cambio de dispositivo de `wasapi2sink` en caliente dentro del pipeline de GStreamer, sesiones multimedia GSMTC, `SendInput` desde un touchpad por WebSocket y un flujo de pantalla JPEG con control de flujo capturado en un hilo con DPI por monitor.
- **Receptor Android** — servicio UxPlay AirPlay/RAOP nativo, decodificación de vídeo y audio con MediaCodec y una WebView vinculada por QR para controlar el PC. El receptor deriva de [android-airplay-server](https://github.com/jqssun/android-airplay-server); licencias y avisos de componentes están en [`android/`](android/).
- **Empaquetado autocontenido** — un script resuelve el cierre transitivo de DLL de los plugins de GStreamer que realmente se usan (~180 MB en lugar de un GStreamer completo) y genera un instalador Inno Setup con la regla del firewall.

```
iPhone ──AirPlay──► airplay_core.dll   C/C++ · UxPlay (parcheado) · GStreamer (D3D11, WASAPI, MP4, Media Foundation)
                         │  API C + eventos (apc_*)
                         ▼
                    AirPlayWin.exe     C# · WPF · .NET 10 · Kestrel · WinRT (SMTC) · cliente DACP
```

## 🧑‍💻 Compilar desde el código

Requisitos: [MSYS2](https://www.msys2.org/) en `C:\msys64`, [.NET 10 SDK](https://dotnet.microsoft.com/), Python 3 y (para el instalador) [Inno Setup 6](https://jrsoftware.org/isinfo.php).

Para compilar el APK de Android, instala JDK 17 y Android SDK API 36 con NDK 27 y CMake 3.22, y ejecuta:

```powershell
git submodule update --init --recursive
cd android
.\gradlew.bat assembleRelease
```

El APK queda en `android/app/build/outputs/apk/release/`. Las versiones de lanzamiento se firman con la clave privada configurada en el archivo ignorado `android/local.properties`; conserva esa clave para poder actualizar el APK más adelante.

```bash
# 1. paquetes de MSYS2 (terminal UCRT64)
pacman -S --needed mingw-w64-ucrt-x86_64-{toolchain,cmake,ninja,pkgconf,openssl,libplist,ffmpeg} \
  mingw-w64-ucrt-x86_64-gstreamer mingw-w64-ucrt-x86_64-gst-plugins-{base,good,bad} mingw-w64-ucrt-x86_64-gst-libav

# 2. UxPlay + parches de este proyecto
git clone https://github.com/FDH2/UxPlay.git third_party/UxPlay
git -C third_party/UxPlay checkout $(cat patches/UXPLAY_BASE_COMMIT)
git -C third_party/UxPlay apply ../../patches/uxplay-windows-fixes.patch

# 3. núcleo nativo
cmake -S native/airplay_core -B build/native -G Ninja -DCMAKE_BUILD_TYPE=RelWithDebInfo
ninja -C build/native

# 4. ejecutar la app (en desarrollo usa el GStreamer de C:\msys64)
dotnet run --project src/AirPlayWin

# 5. paquete portable + instalador autocontenidos → dist/
python tools/package.py --installer
```

## 🤝 Contribuir

Los reportes de errores y *pull requests* son bienvenidos. Al reportar un problema, adjunta los registros de `%LOCALAPPDATA%\AirPlayWin\logs\` y tu versión de iOS.

## 📄 Licencia y créditos

AirPlayWin se distribuye bajo **GPL-3.0** (ver [LICENSE](LICENSE)) porque se basa en [UxPlay](https://github.com/FDH2/UxPlay) (GPL-3.0), a su vez basado en RPiPlay, shairplay y playfair.
La versión publicada incluye bibliotecas de [MSYS2](https://packages.msys2.org/) (GStreamer, GLib, FFmpeg, OpenSSL, libplist…) bajo sus propias licencias.

AirPlay, iPhone e iPad son marcas de Apple Inc. Este proyecto no está afiliado ni respaldado por Apple.

## 👤 Autor

Hecho por **Nicolas Baron Ortiz** — [@Nicolas723](https://github.com/Nicolas723). Si AirPlayWin te resulta útil, una ⭐ en el repositorio ayuda mucho.
