<p align="center"><img src="docs/logo.png" width="104" alt="AirPlayWin logo"></p>

<h1 align="center">AirPlayWin</h1>

<p align="center">
  <b>Free and open-source AirPlay receiver for Windows.</b><br>
  Mirror your iPhone or iPad screen, play its music on your PC speakers and share files — no subscriptions, no time limits.
</p>

<p align="center">
  <a href="https://github.com/Nicolas723/AirPlayWin/releases/latest"><img src="https://img.shields.io/github/v/release/Nicolas723/AirPlayWin?label=download&color=e5484d" alt="Latest release"></a>
  <a href="https://github.com/Nicolas723/AirPlayWin/releases"><img src="https://img.shields.io/github/downloads/Nicolas723/AirPlayWin/total?color=0a0a0a" alt="Downloads"></a>
  <img src="https://img.shields.io/badge/platform-Windows%20%2B%20Android-0a0a0a" alt="Windows and Android">
  <img src="https://img.shields.io/badge/.NET-10-512bd4" alt=".NET 10">
  <a href="LICENSE"><img src="https://img.shields.io/github/license/Nicolas723/AirPlayWin?color=0a0a0a" alt="License GPL-3.0"></a>
</p>

<p align="center"><b>English</b> · <a href="README.es.md">Español</a> · <a href="docs/HELP.md"><b>📖 Help & guides</b></a></p>

<p align="center"><img src="docs/screenshots/main.png" width="860" alt="AirPlayWin main window"></p>
<p align="center"><img src="docs/screenshots/mirroring.png" width="330" alt="Floating toolbar over a mirrored iPhone screen"></p>
<p align="center"><em>While mirroring: screenshot, available recording, always-on-top and full-screen controls.</em></p>

## ✨ Features

- **Screen mirroring** — GPU-accelerated (Direct3D 11) with low latency, full screen (F11), a window that adapts to the iPhone's shape and an *always on top* mode.
- **Record & screenshot** — save the mirrored screen as MP4 (`Ctrl+R`) or PNG (`Ctrl+S`), into `Videos\AirPlayWin` and `Pictures\AirPlayWin`.
- **Music** — cover art, title, artist and progress; ⏮ ⏯ ⏭ buttons that control the iPhone; PC-side volume.
- **Media keys** — the track shows up in the Windows media flyout and the keyboard's media keys control the iPhone.
- **File sharing app** — scan the QR code once and add the web app to your iPhone home screen. From then on it opens like an app, lists every AirPlayWin PC on your network and sends photos, videos or any file to the one you pick (other PCs pair with a 6-digit code). Files you drop into the PC app can be downloaded too.
- **Share sheet Shortcut** — send from *Share* in Photos or Files without opening the app (guided setup with one-tap copy).
- **Shared clipboard** — send text and links between iPhone and PC from the same web page, and open links in the PC's browser.
- **Mobile companion** — four tabs: Home, Control, Files and More. Home shows pinned actions and what's playing; Control has the touchpad, keyboard, live screen control, presentations and the actions pad; Files sends and receives files; More lists every feature with search. Screen streaming offers Smooth, Balanced, Sharp and Maximum (native monitor resolution, without an artificial FPS cap).
- **One-tap PC actions** — mute PC sound or its default microphone, save a 30-second Xbox Game Bar clip, take a screenshot, lock Windows or keep the PC awake. Pin the actions you use most to Home. Files also shows recent captures and lets you browse PC folders.
- **Redesigned PC window** — find commands with Ctrl+K, configure the quick bar from search, use the global Ctrl+Alt+M microphone shortcut, review recent events and files in the collapsible Activity column, and open Settings in a side panel. While mirroring, the floating toolbar appears when you move the pointer over the video, or press F6. F6 gives it keyboard focus (Tab/arrows to move, Enter to activate, Esc to hide it and restore focus). Its buttons take a screenshot, record when recording is available, toggle always-on-top and toggle full screen. It hides after three seconds without use unless it has keyboard focus or the pointer is over it.
- **Choose the install folder** — the installer now lets you pick where AirPlayWin goes; silent updates reuse it.
- **Android app** — turn an Android phone or TV into an AirPlay receiver for iPhone/iPad mirroring, music and video. Its redesigned dark home screen has receiver status, shortcuts to Control PC, full screen and Settings, plus Now Playing. Scan the Windows app's QR from Control PC to use the mobile remote. DRM-protected video remains restricted by providers.
- **Use it away from home** — optional **Tailscale** integration installed from the app itself (official installer, signature verified): a private network between your own devices, nothing exposed to the internet, with optional HTTPS.
- **Gallery** — photos and videos from the Photos app are shown on the PC (via mirroring).
- **Privacy & security** — everything stays on your local network; optional one-time PIN for new devices; per-session key for the file page.
- **Automatic updates** — new versions download in the background, are verified (SHA-256) and install themselves.
- **Quality of life** — system tray, start with Windows, audio output selection, recent activity.

## Keyboard shortcuts

| Shortcut | Action |
|---|---|
| `Ctrl+K` | Search PC functions; pin or remove actions from the quick bar |
| `Ctrl+Alt+M` | Toggle the PC's default microphone, even when AirPlayWin is not focused |
| `F6` | Show the floating toolbar and give it keyboard focus (Esc to hide it and restore focus) |
| `F11` | Toggle full screen while mirroring (`Esc` exits) |
| `Ctrl+R` | Start or stop mirroring recording |
| `Ctrl+S` | Save a screenshot while mirroring |

## Use it from your phone

Scan the QR code in the Windows app to open its mobile web app. On iPhone, add the page to the Home Screen from Safari for an app-like shortcut. The four tabs are **Home** (pinned actions and Now Playing), **Control** (touchpad, live screen, presentations and actions), **Files** (transfers, clipboard, latest captures and PC folders) and **More** (the searchable feature list). Search in More, tap a star to pin a feature to Home, and use **Edit** on Home to reorder or remove pins. Pins are saved per phone and PC.

The **30 s clip** action asks Xbox Game Bar to save the previous 30 seconds with `Win+Alt+G`; enable Xbox Game Bar capture and background recording in Windows **Settings → Gaming → Captures** first. If Game Bar isn’t active (for example, on an empty desktop), it won’t record. **Keep awake** is available from More and can be pinned to Home; it is released when AirPlayWin closes.

### Android app

The APK is both an AirPlay receiver and a way to control a Windows PC. On the same Wi-Fi, choose AirPlayWin from the iPhone's Screen Mirroring menu to receive mirroring, music or video. To control the PC, open **Control PC** in the APK and scan the QR shown by the Windows app. The native screen view can lock to landscape. DRM-protected apps remain restricted by their providers. Download the APK from [Releases](https://github.com/Nicolas723/AirPlayWin/releases/latest).

<p align="center"><img src="docs/screenshots/mobile-home.png" width="330" alt="AirPlayWin mobile companion: Home tab with pinned quick actions and the Home, Control, Files and More tabs"></p>
<p align="center"><em>Home: pinned quick actions with their state, and what's playing on the PC.</em></p>

## 📥 Download & install

1. Download **`AirPlayWin-x.y.z-setup.exe`** from the [latest release](https://github.com/Nicolas723/AirPlayWin/releases/latest) and run it.
   Everything is bundled (no .NET or GStreamer install needed) and the Windows Firewall rule is created for you.
   Prefer no installer? Grab the **portable `.zip`**, extract it and run `AirPlayWin.exe`.
2. Connect the iPhone/iPad and the PC to **the same Wi-Fi network**.
3. On the iPhone:
   - **Screen:** Control Center → *Screen Mirroring* → **AirPlay-PC**
   - **Music:** tap the AirPlay icon in any music app → **AirPlay-PC**
   - **Files:** scan the QR code in AirPlayWin once, then *Share → Add to Home Screen*
4. On Android 7 or later, install `AirPlayWin-1.5.0-android.apk` from the [latest release](https://github.com/Nicolas723/AirPlayWin/releases/latest). On the iPhone, choose **AirPlayWin** from *Screen Mirroring*. To control the Windows PC, open **Control PC** in the APK and scan the QR shown in the Windows app.

**Requirements:** Windows 10 version 2004 (build 19041) or later, x64. A GPU with H.264 hardware decoding is recommended.

📖 **Step-by-step guides** (file app, iOS Shortcut, settings, troubleshooting): [docs/HELP.md](docs/HELP.md)

<details>
<summary><b>Troubleshooting</b></summary>

- **The PC shows up on the iPhone but it never connects** — Windows Firewall is blocking the app (common with the portable version if the network prompt was dismissed).
  Open *Windows Defender Firewall → Inbound rules*, find **AirPlayWin** and set it to *Allow*, or reinstall with the setup.
- **The PC doesn't show up at all** — make sure both devices are on the same network and that the network isn't isolating clients (guest networks often do).
- **Black video window** — update your GPU driver. On PCs with several GPUs/virtual displays, the app already uses a Direct3D 11 path that avoids most issues.
- **Logs** — `%LOCALAPPDATA%\AirPlayWin\logs\` (`core.log` for the receiver, `app.log` for the app).
</details>

## ⚠️ Known limitations

- **Music has ~1–2 s of delay** when you press play/pause: iOS sends audio ahead of time (a HomePod or Apple TV behaves the same). Mirrored video and its audio stay in sync.
- **Seeking a song from the PC isn't possible** — iOS rejects seek requests from AirPlay receivers. Volume is PC-side because iOS doesn't expose its own.
- **No AirPlay "video mode"** — videos are shown through mirroring. Apps with DRM (Netflix, Disney+, Crunchyroll…) only send their video to Apple-certified receivers.

## 🛠️ Engineering highlights

AirPlayWin is a native C/C++ AirPlay core embedded in a modern C# / WPF desktop app. Some of the problems solved along the way:

- **Native core as a DLL** — [UxPlay](https://github.com/FDH2/UxPlay) (AirPlay 2 protocol, FairPlay handshake, pairing, mDNS) compiled into `airplay_core.dll` with a small C API and an event stream consumed through P/Invoke.
- **Zero-copy GPU video** — all-Direct3D 11 decode → convert → present path. The CPU `videoconvert/videoscale` stage caused late frames, and auto-selected D3D12 rendered a black window on multi-GPU machines.
- **Upstream bug fixes** (kept as a patch in [`patches/`](patches/)) — a race between the mirror thread and the renderer reset (SIGSEGV), an empty audio *flush* that kept playing ~1.7 s after pause, `exit()` inside the library killing the host, metadata only stored with cover-art rendering, a `GString` freed with `g_free`…
- **Clean recordings mid-session** — AirPlay sends almost no keyframes, so muxing the raw stream produced garbage. Recording tees the decoded picture into a hardware H.264 encoder (Media Foundation, on the GPU) and forces an IDR at each start.
- **Remote control without an API** — play/pause/next via DACP: the iPhone's control service is found with a hand-written mDNS SRV query and driven over HTTP; play state is inferred from the audio packet flow.
- **Windows integration** — System Media Transport Controls (media flyout + keys), custom `WindowChrome` title bar, tray, per-user autostart.
- **Embedded web app** — Kestrel server with a per-session key, streaming uploads, path-traversal-safe downloads, shared clipboard and a responsive light/dark page.
- **PC remote over the LAN** — Windows Core Audio (incl. the undocumented `IPolicyConfig` to change the default output), live `wasapi2sink` device switching inside the running GStreamer pipeline, GSMTC media sessions, `SendInput` over a WebSocket touchpad, and a flow-controlled JPEG screen stream captured on a per-monitor-DPI-aware thread.
- **Android receiver** — native UxPlay AirPlay/RAOP service, Android MediaCodec video/audio decoding, and a QR-linked WebView for Windows PC control. The Android receiver derives from [android-airplay-server](https://github.com/jqssun/android-airplay-server); component licenses and notices are in [`android/`](android/).
- **Self-contained packaging** — a script resolves the transitive DLL closure of the GStreamer plugins actually used (~180 MB instead of a full GStreamer install) and builds an Inno Setup installer with the firewall rule.

```
iPhone ──AirPlay──► airplay_core.dll   C/C++ · UxPlay (patched) · GStreamer (D3D11, WASAPI, MP4, Media Foundation)
                         │  C API + events (apc_*)
                         ▼
                    AirPlayWin.exe     C# · WPF · .NET 10 · Kestrel · WinRT (SMTC) · DACP client
```

## 🧑‍💻 Build from source

Requirements: [MSYS2](https://www.msys2.org/) at `C:\msys64`, [.NET 10 SDK](https://dotnet.microsoft.com/), Python 3 and (for the installer) [Inno Setup 6](https://jrsoftware.org/isinfo.php).

To build the Android APK, install JDK 17 and Android SDK API 36 with NDK 27 and CMake 3.22, then run:

```powershell
git submodule update --init --recursive
cd android
.\gradlew.bat assembleRelease
```

The APK is under `android/app/build/outputs/apk/release/`. Release builds are signed with the private key configured in the ignored `android/local.properties`; keep that key for future app updates.

```bash
# 1. MSYS2 packages (UCRT64 shell)
pacman -S --needed mingw-w64-ucrt-x86_64-{toolchain,cmake,ninja,pkgconf,openssl,libplist,ffmpeg} \
  mingw-w64-ucrt-x86_64-gstreamer mingw-w64-ucrt-x86_64-gst-plugins-{base,good,bad} mingw-w64-ucrt-x86_64-gst-libav

# 2. UxPlay + this project's patches
git clone https://github.com/FDH2/UxPlay.git third_party/UxPlay
git -C third_party/UxPlay checkout $(cat patches/UXPLAY_BASE_COMMIT)
git -C third_party/UxPlay apply ../../patches/uxplay-windows-fixes.patch

# 3. native core
cmake -S native/airplay_core -B build/native -G Ninja -DCMAKE_BUILD_TYPE=RelWithDebInfo
ninja -C build/native

# 4. run the app (uses the GStreamer from C:\msys64 during development)
dotnet run --project src/AirPlayWin

# 5. self-contained portable zip + installer → dist/
python tools/package.py --installer
```

| Folder | Contents |
|---|---|
| [`native/airplay_core/`](native/airplay_core/) | Native DLL and its public API ([`airplay_core.h`](native/airplay_core/airplay_core.h)) |
| [`patches/`](patches/) | Fixes and hooks applied to UxPlay |
| [`src/AirPlayWin/`](src/AirPlayWin/) | WPF application |
| [`tools/`](tools/) · [`installer/`](installer/) | Icon generator, packaging script, Inno Setup script |

## 🤝 Contributing

Bug reports and pull requests are welcome. When reporting a problem, please attach the logs from `%LOCALAPPDATA%\AirPlayWin\logs\` and your iOS version.

## 📄 License & credits

AirPlayWin is licensed under **GPL-3.0** (see [LICENSE](LICENSE)) because it builds on [UxPlay](https://github.com/FDH2/UxPlay) (GPL-3.0), itself based on RPiPlay, shairplay and playfair.
The release bundles libraries from [MSYS2](https://packages.msys2.org/) (GStreamer, GLib, FFmpeg, OpenSSL, libplist…) under their own licenses.

AirPlay, iPhone and iPad are trademarks of Apple Inc. This project is not affiliated with or endorsed by Apple.

## 👤 Author

Made by **Nicolas Baron Ortiz** — [@Nicolas723](https://github.com/Nicolas723). If AirPlayWin is useful to you, a ⭐ on the repo helps a lot!
