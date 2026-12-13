# AirPlayWin Help

<p><b>English</b> · <a href="AYUDA.md">Español</a> · <a href="../README.md">Back to README</a></p>

A complete guide to installing, setting up and getting the most out of AirPlayWin. If something isn't working, jump to [Troubleshooting](#troubleshooting).

**Contents**
1. [Installation](#installation)
2. [Getting started](#getting-started)
3. [PC window and keyboard shortcuts](#the-redesigned-pc-window-and-keyboard-shortcuts)
4. [Screen mirroring](#screen-mirroring)
5. [Music & audio](#music--audio)
6. [File sharing app on the iPhone](#file-sharing-app-on-the-iphone)
7. [iOS Shortcut: send from the Share sheet](#shortcut)
8. [Settings](#settings)
9. [Security & privacy](#security--privacy)
10. [Troubleshooting](#troubleshooting)
11. [FAQ](#faq)
12. [Logs & bug reports](#logs--bug-reports)
---

## Installation

**Requirements:** Windows 10 version 2004 (build 19041) or later, 64-bit. Recommended: a GPU with H.264 hardware decoding (any recent NVIDIA, AMD or Intel).

| Option | When to use it |
|---|---|
| **Installer** `AirPlayWin-x.y.z-setup.exe` | Recommended. Creates shortcuts, the Windows Firewall rule and (optionally) start with Windows. |
| **Portable** `AirPlayWin-x.y.z-portable.zip` | No install: extract and run `AirPlayWin.exe`. Windows asks for network access the first time — click **Allow**. |

Download them from [Releases](https://github.com/Nicolas723/AirPlayWin/releases/latest). Everything is bundled: no .NET or GStreamer install needed.

> **SmartScreen warning:** the installer isn't code-signed yet, so Windows may show "Windows protected your PC". Click **More info → Run anyway**.

**Install folder:** the installer lets you choose the folder (default `C:\Program Files\AirPlayWin`). Silent updates reuse the folder you chose.

**Uninstall:** *Windows Settings → Apps → AirPlayWin → Uninstall*. The firewall rule is removed automatically. Your settings stay in `%APPDATA%\AirPlayWin` in case you reinstall.

## Getting started

1. Open AirPlayWin. You'll see the receiver name (default **AirPlay-PC**) and "online · ready to receive".
2. Connect the iPhone/iPad and the PC to **the same Wi-Fi network** (the PC may be wired to the same router).
3. Closing the window keeps AirPlayWin **running in the system tray**. To quit: right-click the tray icon → **Exit**.

Rename the receiver under **Receiver name → Save and restart**.

## The redesigned PC window and keyboard shortcuts

The main window puts receiver status and search in the top bar, with a configurable quick bar beside them. When idle, the main area shows the receiver name, mobile QR code and pairing code. **Activity** combines recent connections, actions and files; use its fold button to collapse or reopen the column. The gear button opens **Settings** in a right-side panel inside the main window, not a separate window.

| Shortcut | Action |
|---|---|
| `Ctrl+K` | Open function search. Type to filter; use Up/Down and Enter to choose a result, or Esc to close. Each result's pin control adds or removes it from the quick bar. |
| `Ctrl+Alt+M` | Toggle the default Windows microphone from anywhere. |
| `F6` | Show the floating toolbar while mirroring. It has screenshot, recording, full-screen, always-on-top and exit-full-screen controls; it can also appear when the pointer moves over the video and hides after three seconds without use. |
| `F11` | Toggle full screen while mirroring; Esc exits. |
| `Ctrl+R` | Start or stop recording the mirrored screen. |
| `Ctrl+S` | Save a screenshot of the mirrored screen. |

The quick bar starts with **Sound, Microphone, 30 s clip, Screenshot and Record**. Open search with Ctrl+K and pin or unpin commands to customize it. The global microphone shortcut may be unavailable if another app has registered the same key combination.

## Screen mirroring

**On the iPhone:** open **Control Center** → **Screen Mirroring** → pick your PC.

| Action | How |
|---|---|
| Full screen | **F11** or the title bar button · **Esc** to leave |
| Always on top | Pin button in the title bar (shown while mirroring) |
| Record | Record button or **Ctrl+R** · saved to `Videos\AirPlayWin` (MP4) |
| Screenshot | Camera button or **Ctrl+S** · saved to `Pictures\AirPlayWin` (PNG) |

- The window adapts to the iPhone's shape (portrait/landscape). Turn it off in **Settings → Fit window to the iPhone**.
- **Photos and videos from the gallery** are shown the same way: open them in Photos while mirroring.
- You can start recording at any point of the session; recordings always start clean.

## Music & audio

**On the iPhone:** tap the **AirPlay** icon in any music app and pick your PC.

- Cover art, title, artist and progress are shown.
- **⏮ ⏯ ⏭** buttons control the iPhone's playback.
- Keyboard **media keys** and the Windows media flyout control it too.
- The volume slider sets the **PC-side** volume.
- Choose specific speakers/headphones in **Settings → Audio output**, or from the iPhone in the file app (**PC audio**).

> There's **~1–2 s of delay** on play/pause in music mode — iOS sends audio ahead of time (a HomePod or Apple TV behaves the same).

## File sharing app on the iPhone

Send photos, videos and files between iPhone and PC and share the clipboard — no cables, no third-party apps.

### Install it (once)

1. On the PC, scan the **QR code** in the **File sharing** card with the iPhone camera.
2. Safari opens and shows **"Device paired"**.
3. Tap **Share** → **Add to Home Screen** → **Add**.

From then on open **AirPlayWin** from its icon, like an app — no more scanning.

### Use it

- **Send to:** the AirPlayWin PCs on your network are listed at the top. Tap the one you want.
- **Send to the PC:** photos, videos or any file, saved to `Downloads\AirPlayWin` on the chosen PC.
- **Clipboard:** type/paste text and tap **Send to PC**, or **Get from PC** to receive what you copied on the PC.
- **On the PC:** the files in that folder, ready to download. To send files from the PC to the iPhone, drop them on the PC app's *File sharing* card or use **Add**.

### The tabs: Home · Control · Files · More

The app has four tabs at the bottom; each one remembers where you were and the phone's or browser's *back* button returns to the previous screen.

- **Home:** your pinned quick actions (by default **Sound, Microphone, 30 s clip, Screenshot, Lock and View screen**) and what's playing on the PC. Each shows an icon, a name and its state as text ("On", "Muted"...), never just a colour.
- **Control:** big cards for **Mouse and keyboard**, **View screen** and **Presentation**, and the **Actions** pad below.
- **Files:** **Send to the PC**, **On the PC**, **Latest captures**, the clipboard and **Browse the PC** to walk through its folders.
- **More:** every feature (audio, windows, tasks, brightness, power, status...) grouped by section, with a **search box** on top.

### Search, pin and edit pins

- **Search:** in **More**, type in the search box ("volume", "shut down", "mute"...). It ignores accents and capitals and matches names as well as related words. Tap a result to open it.
- **Pin:** in the **More** list, tap a feature's star to pin it to **Home** (or **Add** in Home to jump to More).
- **Edit pins:** in **Home** tap **Edit**. Use the arrows to reorder and the **✕** to take one off Home; tap **Done** when finished. If none are left, the six defaults return. Pins are stored per device and per PC.
- If **Allow controlling the PC** is off on the PC, features that need it disappear from search and More, and their pins show as disabled with "Disabled on the PC".

### Quick actions

Tap them from **Home** (or **More**); they act on the PC instantly. Toggles (Sound, Microphone, Keep awake) confirm the new state with a short message ("Keep awake: on"), and in **More** their row shows the current state. Only the six defaults are on Home at first: pin any other one (e.g. **Keep awake**) with its star in **More**.

- **Sound:** mutes or unmutes the PC's overall sound.
- **Microphone:** mutes or unmutes Windows' default microphone.
- **Keep awake:** stops the PC from sleeping or turning the screen off while on. It clears when AirPlayWin closes.
- **Screenshot:** takes a screenshot of the PC screen.
- **Lock:** locks the Windows session.
- **30 s clip:** saves the last 30 seconds of what happened on the PC (see below).

If the PC runs an older AirPlayWin, the quick actions with a state show as disabled with "Update AirPlayWin on that PC"; the rest keep working.

### 30-second clip

**30 s clip** uses the **Xbox Game Bar** background recording in Windows (`Win+Alt+G`). To make it work, enable it once on the PC:

1. Open *Windows Settings → Gaming → Captures*.
2. Turn on **Record what happened** (background recording) and pick the length.
3. Make sure the Xbox Game Bar is enabled.

If it isn't enabled, the app tells you and offers to **open Settings → Gaming → Captures** on the PC. When it is, the phone says **"Asked the Game Bar…"**: the app presses the shortcut, but the Game Bar decides whether it records. It can't record the desktop or File Explorer (only apps and games), and it may not record on battery if background recording is limited there. The real confirmation is the **"Clip saved"** notification and the entry in the PC window's activity, which only appear once the clip exists. Clips are saved to Windows' captures folder (`Videos\Captures`).

### Latest captures

In **Files**, **Latest captures** lists the PC's most recent screenshots and clips (with size) so you can download them to the phone with one tap. It needs **Allow controlling the PC**.

### Pair another PC

Other PCs running AirPlayWin show up in **Send to** automatically. The first time you tap a new one, enter the **6-digit code** shown in its *Pairing code* box (it changes every 2 minutes).

### Stable address

The PC announces itself as **`<name>-airplaywin.local`** (shown in the *File sharing* card), so the icon keeps working when the router changes the PC's IP.

> The iPhone app is loaded from the PC you installed it from: **that PC must be on** to open it.

### Playing on the PC

The **Sonando en el PC** card shows what Windows is playing (Spotify, Apple Music, YouTube in the browser, VLC…) with artwork and time, plus **previous**, **play/pause** and **next** buttons. It appears automatically when something is playing or paused on the PC.

### PC audio

The **Audio del PC** card controls the PC's sound from the iPhone:
- **Solo AirPlayWin** (AirPlayWin only): choose where AirPlay audio plays (speakers, headphones, TV…). The rest of the PC is unchanged. *Igual que Windows* follows the default output.
- **Todo Windows** (all of Windows): changes the Windows default output, so it affects the whole PC (Spotify, YouTube, games…).
- **Volume** and **mute**: the PC's master volume.
- **Per-app volume**: a slider and mute button for each program that has sound (Spotify, Discord, the browser, games…), like the Windows volume mixer.

Changes apply instantly, even while music is playing. If you plug in new headphones, tap ↻ to refresh the list.

### PC status

The **Estado del PC** card shows live **CPU** and **memory** usage, **network** speed (down and up), **battery** on laptops, **uptime**, free space on each **disk** and the apps using the **most CPU** right now. It only refreshes while the card is on screen.

### Actions (button pad)

The **Acciones** card is a *Stream Deck*-style pad: each button does something on the PC with one tap. A few examples come built in (Explorer, Downloads, Task Manager, Snip, Desktop, Settings, Calculator, YouTube). Tap **Editar** to change them: tap a button to edit, move or delete it, or **＋ Añadir** to create one. Each action can:
- **open an app** (pick it from the Start menu list),
- **open a website** (or `ms-settings:` for Windows Settings),
- **open a folder**,
- **press a keyboard shortcut** (`ctrl+shift+s`, `win+d`, `alt+f4`…),
- **type a text** at the cursor,
- **run a command** (`cmd /c`, for advanced users).

Buttons that open an app, a folder or a website show the **real Windows icon** of that program or folder (websites, your default browser's), like a *Stream Deck*. In the editor, **Icono del programa (automático)** is the first icon option; if you prefer another one, pick it from the list and it stays. Shortcuts, texts and commands use the app's own icons. If the PC runs an older AirPlayWin, or the app or folder no longer exists, the button shows a generic icon. When you update, the emoji of saved actions are replaced by these icons once.

### Control the PC: mouse and keyboard

**Controlar el PC → Ratón y teclado** turns the iPhone into a touchpad:
- **One finger**: move the pointer · **tap**: click · **two-finger tap**: right click.
- **Two-finger drag**: scroll.
- **Double-tap and hold**: drag (select text, move windows).
- **Keyboard**: opens the iPhone keyboard and types on the PC (accents, ñ and emoji included). Quick keys below: Esc, Tab, arrows, Win, Copy, Paste, Undo, Alt+Tab, Desktop and Close window.

### Windows

**Controlar el PC → Ventanas** lists the PC's open windows (like Alt+Tab). Tap one to **bring it to the front**, or use its buttons to **minimize**, **maximize** or **close** it (if there are unsaved changes, the app asks on the PC).

### PC files

**Controlar el PC → Archivos** browses the whole PC: it starts with Desktop, Documents, Downloads, Pictures, Videos, Music and the drives. Tap a folder to enter it (← to go back), a file to **open** it on the iPhone or ⬇ to **download** it. **Subir aquí** (upload here) sends files from the iPhone into the current folder. Hidden and system files are not shown.

### Brightness and warm light

**Controlar el PC → Brillo** changes the **brightness of each monitor** that supports DDC/CI (most external monitors; some have it disabled in their menu; laptop panels don't). The **warm light filter** tints all screens warmer at the strength you choose, and is removed when AirPlayWin closes. **Luz nocturna de Windows** opens that setting on the PC.

### Tasks

**Controlar el PC → Tareas** is a task manager: every open app with its **CPU** and **memory** (processes grouped), with search and sorting by CPU or memory. The **✕** ends a frozen app (asks for confirmation). Windows system processes are protected.

### Presentations

**Controlar el PC → Presentación** is a remote for PowerPoint, Google Slides or a full-screen PDF: big **Previous** and **Next** buttons, plus **Start** (F5), **From here** (Shift+F5), **Black** (black screen, B) and **Exit** (Esc). A timer at the top starts with *Start* (tap it to reset). The presentation must be the active window on the PC.

### See the PC screen

**Controlar el PC → Ver pantalla** shows the PC screen on the iPhone. With several monitors, pick one at the top.
- **En directo** (live): mirrors the PC screen to the iPhone (up to ~15 frames per second; fps shown top right).
- **Controlar** (control): while live, **tap** the picture to click there, **drag** to drag and **long-press** to right-click. To type, use *Ratón y teclado*.
- **Completa** (full): opens a full-resolution screenshot to zoom or save (long-press the image → *Save to Photos*).

Turn the iPhone sideways to see it bigger.

### Images on the clipboard

In **Portapapeles**, **Imagen del PC** shows the image copied on the PC (e.g. a Win+Shift+S snip): long-press it to save or copy it on the iPhone. **Imagen al PC** picks a photo on the iPhone and puts it on the PC clipboard, ready to paste with **Ctrl+V**. (HEIC photos need the Windows *HEIF* extension; JPG and PNG always work.)

### Open links on the PC

Type or paste a link in **Portapapeles** (clipboard) and an **Open in the PC's browser** button appears: the link opens in the PC's default browser. Only web links (http/https) are accepted.

### Power

**Controlar el PC → Energía** can **Lock**, **Turn off screen**, **Sleep**, **Restart** and **Shut down**. At the top choose when: **Now** or in **15 min, 30 min, 1 h or 2 h** (great for falling asleep watching something). The timer can be **cancelled** from the same sheet. Closing AirPlayWin cancels it. Sleep, restart and shut down "now" ask for confirmation.

All PC control can be turned off in **Settings → Security → Allow controlling the PC from the iPhone**. Only paired devices can use it.

> Windows blocks input into windows running as administrator (e.g. Task Manager) unless AirPlayWin runs as administrator too.

<a id="shortcut"></a>
## iOS Shortcut: send from the Share sheet

With a Shortcut you can tap **Share → Send to PC** in Photos or Files without opening AirPlayWin.

### 1. Copy the values

In the iPhone file app, pick the PC in **Send to** and tap **More → Set up Shortcut** (*Configurar Atajo*). You'll get:
- **URL**, e.g. `http://airplaywin-pc.local:8090/api/upload`
- **X-Token**, your credential for that PC

### 2. Create the Shortcut

In the **Shortcuts** app tap **+** and name it **"Send to PC"**.

1. Tap **ⓘ** and enable **Show in Share Sheet**. Types: **Images**, **Media** and **Files**.
2. Add a **URL** action and paste the copied URL (so the Shortcut always treats it as an address).
3. Add **Repeat with Each** over the **Shortcut Input**.
4. Inside the *Repeat* block:
   1. **Get Details of Files** → **Name** of *Repeat Item*.
   2. **Get Details of Files** → **File Extension** of *Repeat Item*.
   3. **Text**: *Name*, a dot, *File Extension* (`Name.Extension`).
   4. **URL Encode** that *Text*.
   5. **Get Contents of URL**:
      - **URL:** tap the field, clear it if iOS pre-filled it, and pick the *URL* variable (from step 2)
      - **Method:** `POST`
      - **Headers:** `X-Token` → the copied credential · `X-File-Name` → *URL Encoded Text*
      - **Request Body:** **File** → *Repeat Item*
5. After the block, add **Show Notification** "Sent to PC ✓".

### 3. Use it

Select photos/files → **Share** → **Send to PC**. The first time, iOS asks permission to connect: choose **Always Allow**.

**Tips:** add **Convert Image → JPEG** first if you prefer JPG over HEIC · duplicate the Shortcut for another PC · **"couldn't convert from Rich Text to URL"**: the URL field of *Get Contents of URL* holds formatted text or the wrong variable — clear it and pick the *URL* variable from step 2 (or type the address) · if you revoke devices on the PC, pair again and copy the new credential.

## Use the app away from home (Tailscale)

With **Tailscale** (free) the iPhone app works from anywhere: it is a private network between your own devices, so **the PC is not exposed to the internet**. AirPlay itself (mirroring and music) stays local-network only.

1. On the PC: **Settings → Remote access → Install Tailscale**. AirPlayWin downloads the official installer, checks its signature, installs it (accept the Windows prompt) and opens the sign-in. Sign in with your account (Google, Microsoft, Apple…).
2. Install **Tailscale** on the iPhone from the App Store and sign in with **the same account**.
3. With the iPhone already paired at home: in the app, **More → Remote access → Open remote address**, then in Safari **Share → Add to Home Screen**. You can also scan the **QR for iPhone** from **Settings → Remote access** on the PC.
4. That new icon works at home and away (with Tailscale on in the iPhone).

**HTTPS (optional):** **Settings → Remote access → Enable HTTPS** publishes AirPlayWin at `https://<your-pc>.<your-tailnet>.ts.net`, only inside your Tailscale network. It is required for notifications on the iPhone. The first time, Tailscale asks you to enable HTTPS on its website (one click).

### Notifications on the iPhone

With **Más → Notificaciones** the PC notifies the iPhone when:
- a browser **download finishes** in the Downloads folder,
- a power timer (shut down, sleep…) is **1 minute** away,
- the PC **starts** (AirPlayWin launched with Windows),
- a laptop's **battery** drops below 15 %.

iOS requirements: **HTTPS** (on the PC, *Settings → Remote access → Enable HTTPS*), the app **added to the home screen** from the `https://…ts.net` address, and **iOS 16.4** or later. Then tap **Activar** and **Enviar una prueba**. Notifications are end-to-end encrypted and travel through Apple's push service. **Revoking** devices on the PC turns them off too.

## Settings

Click the **Settings** gear in the top bar. Settings opens in a side panel inside the main window.

| Setting | What it does |
|---|---|
| Start with Windows | The receiver is available in the tray when the PC starts |
| Start minimized | Starts hidden in the tray |
| Check for updates | Checks GitHub at startup and every 6 hours; shows a notice in the title bar when a new version is out |
| Install updates automatically | (Installed copy only) downloads the new version in the background, verifies its SHA-256 checksum and installs it when you click “Update to X” or the next time the app starts. Windows asks for permission (UAC) once. The portable version only notifies and opens the download page. “Check now” checks immediately |
| Show when mirroring | Brings the window to the front when mirroring starts |
| Fit window to the iPhone | Adapts the window shape to the device |
| Audio output | Speakers, headphones or sound card *(applies instantly)* |
| Ask new devices for a PIN | See [Security](#security--privacy) *(restart required)* |
| Paired devices / File access | Forget AirPlay devices or revoke iPhones paired with the file app |

## Security & privacy

- **Everything stays on your local network.** AirPlayWin sends nothing to the internet (it only contacts GitHub to check for and download updates, if enabled; every download is verified against its SHA-256 checksum before installing).
- **AirPlay PIN:** with **Ask new devices for a PIN**, the first connection of an iPhone shows a 4-digit code on the PC to type on the iPhone. It's remembered afterwards.
- **File app:** every paired iPhone has its own credential; the PC only stores a hash. Revoke them all in **Settings → File access from the iPhone → Revoke**.
- **Pairing code:** changes every 2 minutes, works once and locks after repeated failures.

## Troubleshooting

**The PC doesn't show up on the iPhone** — same network (not a guest network), no VPN, restart AirPlayWin.

**The PC shows up but never connects** — Windows Firewall is blocking it (common with the portable version if the network prompt was dismissed). Open *Windows Defender Firewall with Advanced Security → Inbound Rules*, find **AirPlayWin** and set it to **Allow the connection**, or reinstall with the setup.

**Black video window** — update the GPU driver. Multi-GPU / virtual display setups are already handled via a Direct3D 11 path; if it persists, open an issue with your `core.log`.

**The iPhone file app won't open** — the PC you installed it from must be on with AirPlayWin running. If your network blocks `.local` names, open the page by IP (hover the address on the PC) and add `&stay=1`.

**The Shortcut fails** — 401 means the credential was revoked: copy it again from **More → Set up Shortcut**. Check the method is **POST** and the body is **File**.

**Recording** — only available while **mirroring**; files are in `Videos\AirPlayWin`.

## FAQ

**Netflix, Disney+, Crunchyroll…?** Their video is DRM-protected and only sent to Apple-certified receivers; through mirroring these apps usually black out the video on purpose.

**YouTube?** Yes, via screen mirroring.

**Seeking a song from the PC?** Not possible: iOS rejects it. Play/pause, next/previous and volume work.

**Android?** No — AirPlay is an Apple protocol (iPhone, iPad, Mac).

**Free?** Yes, and open source (GPL-3.0). No time limits or subscriptions.

## Logs & bug reports

Logs live in `%LOCALAPPDATA%\AirPlayWin\logs\`: `core.log` (AirPlay receiver) and `app.log` (app). To report a bug, open an [issue](https://github.com/Nicolas723/AirPlayWin/issues) with your Windows and iOS versions, what you were doing, and both files.
