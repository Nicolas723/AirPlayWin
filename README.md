<p align="center"><img src="docs/logo.png" width="96" alt="AirPlayWin"></p>

<h1 align="center">AirPlayWin</h1>

<p align="center">Receptor AirPlay gratuito y de código abierto para Windows.<br>
Duplica la pantalla del iPhone o iPad, escucha su música y comparte archivos con el PC.</p>

<p align="center"><img src="docs/screenshots/main.png" width="820" alt="Ventana principal de AirPlayWin"></p>

## Funciones

| | |
|---|---|
| **Duplicar pantalla** | Decodificación por GPU (Direct3D 11), pantalla completa (F11), ventana que se adapta a la forma del iPhone y modo "siempre encima" |
| **Grabar y capturar** | Grabación a MP4 (Ctrl+R) en `Vídeos\AirPlayWin` y capturas PNG (Ctrl+S) en `Imágenes\AirPlayWin` |
| **Fotos y vídeos de la galería** | Se muestran al enviarlos desde la app Fotos (mediante duplicación de pantalla) |
| **Música** | Carátula, título, artista, progreso; botones ⏮ ⏯ ⏭ que controlan el iPhone; volumen del PC |
| **Teclas multimedia** | La canción aparece en el panel multimedia de Windows y las teclas ⏯ ⏭ ⏮ del teclado controlan el iPhone |
| **Compartir archivos** | Escanea el QR con el iPhone: sube fotos/vídeos/archivos al PC y descarga lo que arrastres a la ventana |
| **Portapapeles compartido** | Pasa textos y enlaces entre iPhone y PC desde la misma página |
| **Seguridad** | PIN opcional para dispositivos nuevos (se recuerda), enlace de archivos con clave única por sesión |
| **Comodidad** | Bandeja del sistema, iniciar con Windows, elegir salida de audio, actividad reciente, mascota 🐶 |

<p align="center">
  <img src="docs/screenshots/web-dark.png" width="260" alt="Página de archivos en el iPhone (oscuro)">
  <img src="docs/screenshots/web-light.png" width="260" alt="Página de archivos en el iPhone (claro)">
  <img src="docs/screenshots/settings.png" width="300" alt="Ajustes">
</p>

## Instalación

1. Descarga `AirPlayWin-x.y.z-setup.exe` de *Releases* y ejecútalo. El instalador incluye todo lo necesario
   (no hace falta instalar .NET ni GStreamer) y crea la regla del Firewall de Windows.
   También hay una versión **portable** (`.zip`): descomprímela y abre `AirPlayWin.exe`.
2. El iPhone/iPad y el PC deben estar en **la misma red Wi-Fi**.
3. En el iPhone: *Centro de control → Duplicar pantalla → AirPlay-PC* (o el icono AirPlay en cualquier app de música).

> Si usas la versión portable y Windows pregunta por el acceso a la red, pulsa **Permitir**.
> Si lo cerraste por error, cambia la regla "AirPlayWin" a *Permitir* en *Firewall de Windows Defender → Reglas de entrada*.

Requisitos: Windows 10 2004 (19041) o posterior, x64. Recomendado: GPU con decodificación H.264 por hardware.

## Limitaciones conocidas

- **Retraso de audio en modo música (~1–2 s)**: lo impone iOS (envía el audio por adelantado); un HomePod o Apple TV se comportan igual.
  Al duplicar pantalla, el audio va sincronizado con el vídeo.
- **No se puede adelantar/retroceder la canción desde el PC**: iOS rechaza la orden de salto desde receptores AirPlay.
- **El volumen del PC es local**: iOS no expone su volumen a este tipo de receptor.
- **Sin modo "vídeo AirPlay" (HLS)**: los vídeos se ven por duplicación de pantalla. Las apps con DRM
  (Netflix, Crunchyroll, Disney+…) no pueden enviar su vídeo a receptores que no sean de Apple.
- La mascota se oculta durante la duplicación (la ventana de vídeo es nativa y no admite capas WPF encima).

## Compilar desde el código

Requisitos: [MSYS2](https://www.msys2.org/) en `C:\msys64`, [.NET 10 SDK](https://dotnet.microsoft.com/), Python 3 y, para el instalador, [Inno Setup 6](https://jrsoftware.org/isinfo.php).

```bash
# 1. paquetes de MSYS2 (terminal UCRT64)
pacman -S --needed mingw-w64-ucrt-x86_64-{toolchain,cmake,ninja,pkgconf,openssl,libplist,ffmpeg} \
  mingw-w64-ucrt-x86_64-gstreamer mingw-w64-ucrt-x86_64-gst-plugins-{base,good,bad} mingw-w64-ucrt-x86_64-gst-libav

# 2. UxPlay + parches de este proyecto
git clone https://github.com/FDH2/UxPlay.git third_party/UxPlay
git -C third_party/UxPlay checkout $(cat patches/UXPLAY_BASE_COMMIT)
git -C third_party/UxPlay apply ../../patches/uxplay-windows-fixes.patch

# 3. núcleo nativo (airplay_core.dll)
cmake -S native/airplay_core -B build/native -G Ninja -DCMAKE_BUILD_TYPE=RelWithDebInfo
ninja -C build/native

# 4. app (usa el GStreamer de C:\msys64 en desarrollo)
dotnet run --project src/AirPlayWin

# 5. paquete portable + instalador autocontenidos → dist/
python tools/package.py --installer
```

## Arquitectura

```
iPhone ──AirPlay──►  airplay_core.dll  (C/C++: UxPlay 1.74 parcheado — RTSP, FairPlay, emparejamiento,
                        │                 mDNS, descifrado; GStreamer: D3D11 vídeo, WASAPI audio, MP4)
                        │  API C + eventos (apc_*)
                        ▼
                     AirPlayWin.exe     (C# / WPF .NET 10: interfaz, bandeja, ajustes, DACP, SMTC,
                                         servidor web Kestrel para archivos/portapapeles, mascota)
```

- `native/airplay_core/` — DLL y API pública (`airplay_core.h`).
- `patches/uxplay-windows-fixes.patch` — correcciones a UxPlay: carrera al reiniciar el vídeo, ruta D3D11 sin copias a CPU,
  vaciado de audio en pausa, metadatos, grabación por recodificación, sin `exit()` dentro de la DLL, eventos.
- `src/AirPlayWin/` — aplicación WPF. `tools/` — icono y empaquetado. `installer/` — script de Inno Setup.

Las actualizaciones se comprueban contra GitHub Releases: rellena `UpdateChecker.Repository` (`"usuario/repositorio"`)
en `src/AirPlayWin/Services/UpdateChecker.cs` al publicar.

## Créditos y licencia

AirPlayWin se distribuye bajo **GPL-3.0** (ver [LICENSE](LICENSE)), porque incorpora
[UxPlay](https://github.com/FDH2/UxPlay) (GPL-3.0), basado a su vez en RPiPlay, shairplay y playfair.
El paquete incluye bibliotecas de [MSYS2](https://packages.msys2.org/) (GStreamer, GLib, FFmpeg, OpenSSL, libplist…) bajo sus propias licencias.

AirPlay, iPhone e iPad son marcas de Apple Inc. Este proyecto no está afiliado ni respaldado por Apple.
