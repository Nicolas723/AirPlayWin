# Rediseño — Plan A: instalador, funciones nuevas del PC y app web

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Elegir la carpeta de instalación, añadir las funciones de un toque (micro, sonido, clip 30 s con Game Bar, mantener despierto, últimas capturas) y rehacer la app web móvil sobre un catálogo central con buscador, fijados y 3 pestañas + «Más».

**Architecture:** El servidor Kestrel existente (`FileShareServer`) gana servicios nuevos en `Services/` y endpoints `/api/quick` y `/api/captures`. La app web deja de ser un único `index.html` incrustado: pasa a `FileShare/web/` (HTML + CSS + scripts clásicos servidos en `/app/*`, sin compilación), con un catálogo de funciones del que salen buscador, fijados, «Más» y pantallas. Lógica pura (buscador, fijados, migración de iconos) en scripts que también cargan en Node para probarlos.

**Tech Stack:** .NET 10 WPF/Kestrel, Win32/Core Audio P/Invoke, xUnit, HTML/CSS/JS sin compilación, Node 26 (`node --test`), Edge headless por CDP para pruebas de interfaz, Inno Setup 6.

**Spec:** `docs/superpowers/specs/2026-12-12-redesign-design.md`

**Planes hermanos (no incluidos aquí):** Plan B — ventana del PC (WPF); Plan C — pantallas de Android (Compose). Ambos reutilizan el catálogo y los tokens de este plan.

## Global Constraints

- App web sin paso de compilación ni CDN: todo se sirve desde el PC; funciona por HTTP en LAN, HTTPS en Tailscale, Safari iOS 16.4+ como app de inicio y Android WebView.
- Sin emojis como iconos: iconos SVG de Phosphor (MIT) incrustados, con su aviso de licencia en `THIRD_PARTY_NOTICES.md` (raíz del repositorio).
- Cada acceso rápido muestra icono + nombre + estado; el estado nunca solo por color.
- Objetivo táctil mínimo 48×48 px, separación mínima 8 px.
- Colores: fondo `#0A0A0A`; superficies `#141414`/`#1C1C1C`; texto `#FAFAFA`/`#A3A3A3`; acento `#E5484D` solo para activo/atención (silenciado, grabando, destructivo); **verde para «conectado»**; ámbar para avisos; variante clara del rojo para texto pequeño con contraste ≥ 4.5:1.
- Tipografía: fuente del sistema (`-apple-system, "SF Pro Text", Roboto, "Segoe UI Variable", system-ui, sans-serif`); pesos 700/600/400.
- Navegación: pestañas Inicio · Control · Archivos · Más; cada pestaña conserva su estado; atrás (Android/navegador) vuelve a la pantalla anterior (rutas `#`).
- Sin deslizamientos horizontales en el contenido principal ni «tirar para recargar»; respeta «reducir movimiento».
- Todo lo que controla el PC sigue sujeto a «Permitir controlar el PC» (`RemoteControlAllowed`).
- Fijados por dispositivo y por PC; por defecto: `sound`, `mic`, `clip`, `screenshot`, `lock`, `screen-live`.
- Atajo de clip: `win+alt+g` (Xbox Game Bar «Grabar lo que ha pasado»).
- Instalador: `DisableDirPage=no`; las actualizaciones silenciosas reutilizan la carpeta.
- Commits sin `Co-Authored-By`; autor Nicolas Baron Ortiz.

## Review Focus

1. **Control desactivado en el PC:** las funciones `requiresControl` desaparecen del buscador y de «Más», y los fijados de ese tipo se muestran deshabilitados con «Desactivado en el PC», sin errores. → prueba en Task 10.
2. **PC con una versión anterior (sin `/api/quick`)** como PC seleccionado: los accesos con estado se muestran deshabilitados («Actualiza AirPlayWin en ese PC»), el resto funciona. → prueba en Task 10.
3. **Game Bar con la grabación en segundo plano desactivada o sin Game Bar:** el clip no hace nada en silencio; devuelve `needs-setup` y la app ofrece abrir *Configuración → Juegos → Capturas*. → pruebas en Task 4 y Task 10.
4. **Fijados con ids desconocidos** (función retirada, otro PC, datos corruptos en `localStorage`): se descartan sin romper Inicio; si quedan 0, se usan los de por defecto. → pruebas en Task 8.
5. **Arranque sin conexión por HTTPS (Tailscale):** el service worker sirve también `/app/*` desde su copia, para que la página cargue y pueda saltar a la dirección de casa. → prueba en Task 7.

---

## Mapa de archivos

| Archivo | Responsabilidad |
|---|---|
| `installer/AirPlayWin.iss` | Página de carpeta siempre visible |
| `tests/AirPlayWin.Tests/AirPlayWin.Tests.csproj` | Pruebas xUnit (referencia a `src/AirPlayWin`) |
| `src/AirPlayWin/Services/PcAudio.cs` | + micro (endpoint de captura predeterminado) |
| `src/AirPlayWin/Services/PcClip.cs` | Game Bar: disponibilidad, guardar clip, carpeta de capturas, últimas capturas, aviso de clip guardado |
| `src/AirPlayWin/Services/KeepAwake.cs` | Mantener despierto en un hilo propio |
| `src/AirPlayWin/Services/QuickState.cs` | Estado y ejecución de los accesos rápidos (`sound`, `mic`, `awake`, `clip`, `screenshot`, `lock`) |
| `src/AirPlayWin/FileShare/FileShareServer.cs` | `/api/quick`, `/api/captures`, servir `/app/*`, `/` desde `web/index.html` |
| `src/AirPlayWin/FileShare/web/index.html` | Estructura de las 4 pestañas y hojas |
| `src/AirPlayWin/FileShare/web/app.css` | Tokens y componentes |
| `src/AirPlayWin/FileShare/web/js/core.js` | Utilidades, conexión, PCs, arranque y redirección casa ⇄ Tailscale (código actual movido) |
| `src/AirPlayWin/FileShare/web/js/features/*.js` | Una función por archivo (código actual movido): `media`, `audio`, `input`, `presentation`, `power`, `screen`, `files`, `clipboard`, `tasks`, `windows`, `display`, `push`, `remote`, `actions`, `status`, `quick` |
| `src/AirPlayWin/FileShare/web/js/icons.js` | Subconjunto de Phosphor + `icon(name, size)` |
| `src/AirPlayWin/FileShare/web/js/search.js` | Búsqueda pura (Node + navegador) |
| `src/AirPlayWin/FileShare/web/js/pins.js` | Fijados puros (Node + navegador) |
| `src/AirPlayWin/FileShare/web/js/catalog.js` | Catálogo de funciones |
| `src/AirPlayWin/FileShare/web/js/shell.js` | Pestañas, rutas `#`, Inicio, «Más», buscador, editar fijados |
| `src/AirPlayWin/FileShare/sw.js` | Copia offline de `/` y `/app/*` |
| `tests/web/*.test.mjs` | Pruebas Node de `search`, `pins`, `catalog`, migración de iconos |
| `tests/web/cdp/*.mjs` | Pruebas de interfaz con Edge (arnés CDP + servidor simulado) |
| `docs/AYUDA.md`, `docs/HELP.md`, `README*.md` | Documentación |

---

### Task 1: Maquetas visuales para aprobar el aspecto

**Files:**
- Create: `docs/superpowers/mockups/redesign.html` (estático, no se sirve en la app)

- [ ] **Step 1:** Maquetar en un solo HTML, con los tokens de Global Constraints y los iconos de Phosphor: móvil **Inicio** (fijados con un toggle activo y uno silenciado, «Sonando en el PC», volumen), **Más** (buscador con resultados para «mute», secciones, estrellas), **Control**, **Archivos**; y la **ventana del PC** (barra superior con accesos rápidos y Ctrl+K, zona principal, columna Actividad). Ancho móvil 390 px; PC 1200×760.
- [ ] **Step 2:** Publicarlo como artifact privado y pedir aprobación a la persona. **No seguir con las Tasks 9–11 hasta que lo apruebe**; sus cambios se aplican a los tokens de Global Constraints y al mapa de pantallas.
- [ ] **Step 3:** Commit `docs/superpowers/mockups/redesign.html`.

### Task 2: Elegir la carpeta de instalación

**Files:**
- Modify: `installer/AirPlayWin.iss`

- [ ] **Step 1:** Añadir `DisableDirPage=no` en `[Setup]`.
- [ ] **Step 2:** Verificar: `python tools/package.py --installer` termina con `Successful compile`.
- [ ] **Step 3:** Verificar a mano: ejecutar `dist/AirPlayWin-<v>-setup.exe` sin parámetros sobre una instalación existente → aparece «Seleccione la carpeta de destino» con la carpeta actual; cancelar. Con `/VERYSILENT` no aparece ninguna página.
- [ ] **Step 4:** Commit.

### Task 3: Proyecto de pruebas + silenciar micro

**Files:**
- Create: `tests/AirPlayWin.Tests/AirPlayWin.Tests.csproj` (xUnit, `net10.0-windows10.0.19041.0`, `UseWPF=true`, `ProjectReference` a `src/AirPlayWin/AirPlayWin.csproj`)
- Create: `tests/AirPlayWin.Tests/PcAudioMicTests.cs`
- Modify: `src/AirPlayWin/Services/PcAudio.cs`

**Interfaces:**
- Produces: `PcAudio.GetMic() : (bool Available, bool Muted)`; `PcAudio.SetMicMuted(bool muted) : bool` (false si no hay micrófono). Usa el endpoint de captura predeterminado (`EDataFlow.Capture`, `ERole.Communications`, con `ERole.Console` como respaldo) y `IAudioEndpointVolume`.

- [ ] **Step 1: Prueba que falla**

```csharp
[Fact] public void Mic_RoundTrip_KeepsState()
{
    var (available, muted) = PcAudio.GetMic();
    if (!available) return;                       // equipo sin micrófono
    Assert.True(PcAudio.SetMicMuted(muted));      // reaplica el mismo valor: no cambia nada audible
    Assert.Equal(muted, PcAudio.GetMic().Muted);
}
```

- [ ] **Step 2:** `D:\dotnet\dotnet.exe test tests/AirPlayWin.Tests` → falla por `GetMic` inexistente.
- [ ] **Step 3:** Implementar `GetMic` y `SetMicMuted` en `PcAudio.cs` reutilizando `NewEnumerator`/`IAudioEndpointVolume`.
- [ ] **Step 4:** `dotnet test` → PASS.
- [ ] **Step 5:** Commit.

### Task 4: Clip de 30 s con la Game Bar y últimas capturas

**Files:**
- Create: `src/AirPlayWin/Services/PcClip.cs`
- Create: `tests/AirPlayWin.Tests/PcClipTests.cs`

**Interfaces:**
- Consumes: `PcInput.PressCombo(string) : bool` (existente).
- Produces:
  - `enum ClipAvailability { Ready, NeedsSetup }`
  - `PcClip.Evaluate(int? appCaptureEnabled, int? historicalCaptureEnabled) : ClipAvailability` (pura)
  - `PcClip.GetAvailability() : ClipAvailability` (lee `HKCU\Software\Microsoft\Windows\CurrentVersion\GameDVR`, valores `AppCaptureEnabled` y `HistoricalCaptureEnabled`)
  - `PcClip.SaveClip() : ClipAvailability` (si `Ready`, pulsa `win+alt+g`)
  - `PcClip.SettingsUri = "ms-settings:gaming-gamedvr"`
  - `PcClip.CapturesFolder : string` (`%USERPROFILE%\Videos\Captures`; si no existe, la carpeta de vídeos)
  - `PcClip.Latest(int count) : IReadOnlyList<CaptureFile>`, `record CaptureFile(string Path, string Name, long Size, DateTime Modified, bool IsVideo)`: los más recientes de `CapturesFolder` y de `AppSettings.ScreenshotsFolder`
  - `event Action<CaptureFile>? PcClip.ClipSaved` (FileSystemWatcher sobre `CapturesFolder`, `.mp4` creado y cerrado)

- [ ] **Step 1: Pruebas que fallan**

```csharp
[Theory]
[InlineData(1, 1, ClipAvailability.Ready)]
[InlineData(1, 0, ClipAvailability.NeedsSetup)]
[InlineData(0, 1, ClipAvailability.NeedsSetup)]
[InlineData(null, null, ClipAvailability.NeedsSetup)]
public void Evaluate_Flags(int? app, int? hist, ClipAvailability expected) =>
    Assert.Equal(expected, PcClip.Evaluate(app, hist));

[Fact] public void Latest_NewestFirst_AndLimited()   // usa una carpeta temporal inyectada
{
    var dir = Directory.CreateTempSubdirectory().FullName;
    File.WriteAllText(Path.Combine(dir, "a.mp4"), "x"); File.SetLastWriteTime(Path.Combine(dir, "a.mp4"), DateTime.Now.AddMinutes(-5));
    File.WriteAllText(Path.Combine(dir, "b.png"), "x");
    var list = PcClip.Latest(1, [dir]);
    Assert.Single(list); Assert.Equal("b.png", list[0].Name); Assert.False(list[0].IsVideo);
}
```
(`Latest(int count, IEnumerable<string> folders)` es la sobrecarga probada; `Latest(int)` la llama con las dos carpetas reales.)

- [ ] **Step 2:** `dotnet test` → FAIL.
- [ ] **Step 3:** Implementar `PcClip`.
- [ ] **Step 4:** `dotnet test` → PASS.
- [ ] **Step 5:** Commit.

### Task 5: Mantener despierto

**Files:**
- Create: `src/AirPlayWin/Services/KeepAwake.cs`
- Create: `tests/AirPlayWin.Tests/KeepAwakeTests.cs`
- Modify: `src/AirPlayWin/App.xaml.cs` (`OnExit`: `KeepAwake.Set(false)`)

**Interfaces:**
- Produces: `KeepAwake.IsOn : bool`; `KeepAwake.Set(bool on) : void`. `SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED)` en **un hilo dedicado** que vive mientras está activo (el estado es por hilo; los hilos de Kestrel no sirven).

- [ ] **Step 1: Prueba que falla:** `Set(true)` → `IsOn` es true y `powercfg /requests` (salida) contiene el nombre del proceso de pruebas; `Set(false)` → `IsOn` false.
- [ ] **Step 2:** `dotnet test` → FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** `dotnet test` → PASS.
- [ ] **Step 5:** Commit.

### Task 6: Accesos rápidos en el servidor

**Files:**
- Create: `src/AirPlayWin/Services/QuickState.cs`
- Create: `tests/AirPlayWin.Tests/QuickStateTests.cs`
- Modify: `src/AirPlayWin/FileShare/FileShareServer.cs`, `src/AirPlayWin/MainWindow.xaml.cs` (actividad + push al guardarse un clip)

**Interfaces:**
- Consumes: `PcAudio.GetMaster/SetMaster`, `PcAudio.GetMic/SetMicMuted`, `KeepAwake`, `PcClip`, `PcPower.Run("lock", 0)`, `PcScreen.CaptureJpegAsync` (captura).
- Produces:
  - `QuickState.Snapshot() : QuickSnapshot` → `record QuickSnapshot(bool SoundMuted, bool MicAvailable, bool MicMuted, bool Awake, ClipAvailability Clip)`
  - `QuickState.RunAsync(string id) : Task<QuickResult>` → `record QuickResult(bool Ok, string? Message, QuickSnapshot State)`; ids: `sound`, `mic`, `awake` (alternan), `clip` (`Message = "needs-setup"` si no está listo), `screenshot` (guarda PNG del monitor principal en `AppSettings.ScreenshotsFolder`), `lock`.
  - `GET /api/quick` → JSON de `QuickSnapshot` en camelCase (`soundMuted`, `micAvailable`, `micMuted`, `awake`, `clip`: `"ready"|"needs-setup"`).
  - `POST /api/quick {"id": "..."}` → `QuickResult` (`ok`, `message`, `state`); 400 id desconocido; ambos 403 si el control está desactivado.
  - `GET /api/captures` → `[{name, path, size, modified, video}]` (10 más recientes); se descargan con el `/api/fs/file` existente.
  - `POST /api/quick {"id":"clip-settings"}` abre `PcClip.SettingsUri` en el PC.

- [ ] **Step 1: Pruebas que fallan:** `RunAsync("nope")` → `Ok == false`; `RunAsync("awake")` dos veces deja `Awake` como estaba; `RunAsync("sound")` dos veces deja `SoundMuted` como estaba (no destructivo); el JSON serializado de `Snapshot()` contiene las 5 claves camelCase.
- [ ] **Step 2:** `dotnet test` → FAIL.
- [ ] **Step 3:** Implementar `QuickState` y los endpoints; `PcClip.ClipSaved` → `LogActivity("Clip guardado", nombre)` y `WebPush.NotifyAsync("Clip guardado", nombre, tag: "clip")`.
- [ ] **Step 4:** `dotnet test` → PASS; compilar la app (`dotnet build src/AirPlayWin -c Debug`) → 0 errores.
- [ ] **Step 5:** Commit.

### Task 7: Separar la app web en archivos (sin cambiar su comportamiento)

**Files:**
- Create: `src/AirPlayWin/FileShare/web/index.html`, `web/app.css`, `web/js/core.js`, `web/js/features/*.js` (lista en el mapa)
- Delete: `src/AirPlayWin/FileShare/index.html`
- Modify: `src/AirPlayWin/AirPlayWin.csproj` (`<EmbeddedResource Include="FileShare\web\**\*" LogicalName="AirPlayWin.FileShare.web.%(RecursiveDir)%(Filename)%(Extension)" />` con `\` → `.`), `FileShareServer.cs`, `FileShare/sw.js`
- Create: `tests/web/cdp/harness.mjs` (arnés CDP genérico, a partir del de la redirección), `tests/web/cdp/split.test.mjs`

**Interfaces:**
- Produces: `GET /` sirve `web/index.html`; `GET /app/{**path}` sirve `web/{path}` con el tipo MIME por extensión (público, como `/`). Los scripts son **clásicos** (`<script src="/app/js/...">`) y comparten el ámbito global como hoy. Orden de carga final: `icons`, `core`, `search`, `pins`, `catalog`, features, `shell`; en esta task solo existen `core` y las features, y las Tasks 8–10 añaden las suyas en su sitio.
- `sw.js`: además de `/`, guarda `/app/*` (red primero con 4 s, copia como respaldo), versión de caché `apw-shell-v2`.

- [ ] **Step 1: Prueba de interfaz que falla:** `split.test.mjs` levanta el servidor simulado, carga `/`, comprueba que `/app/app.css` y `/app/js/core.js` responden 200 y que la página llega a «Conectado a» en ≤ 6 s; y que, por `localhost` (contexto seguro), tras cargar una vez y apagar el servidor, la recarga muestra la página desde la copia y salta a la otra dirección (Review Focus 5).
- [ ] **Step 2:** `node tests/web/cdp/split.test.mjs` → FAIL (no existe `/app/*`).
- [ ] **Step 3:** Mover el CSS y el JS actuales a sus archivos sin cambiar el código (cada feature con su bloque actual); servir `/app/*`; ampliar `sw.js`.
- [ ] **Step 4:** `node tests/web/cdp/split.test.mjs` → PASS; reejecutar las 5 pruebas de redirección casa ⇄ Tailscale (movidas a `tests/web/cdp/fallback.test.mjs`) → PASS.
- [ ] **Step 5:** Commit.

### Task 8: Buscador y fijados (lógica pura)

**Files:**
- Create: `src/AirPlayWin/FileShare/web/js/search.js`, `web/js/pins.js`
- Create: `tests/web/search.test.mjs`, `tests/web/pins.test.mjs`

**Interfaces:**
- Ambos archivos terminan con `if (typeof module !== 'undefined') module.exports = {...}; else Object.assign(globalThis, {...})` para cargar en Node y en el navegador.
- Produces:
  - `normalize(text: string) : string` (minúsculas, sin tildes ni signos)
  - `searchCatalog(entries: Entry[], query: string) : Entry[]` — coincidencia por palabras en `title` (peso 3), `keywords` (2), `subtitle` (1); orden por puntuación y luego por `title`; consulta vacía → `[]`.
  - `loadPins(storage, pcId: string, knownIds: Set<string>, defaults: string[]) : string[]` — clave `apw.pins.<pcId>`; descarta ids desconocidos y duplicados; JSON inválido o resultado vacío → `defaults`.
  - `savePins(storage, pcId, ids: string[]) : void`; `togglePin(ids, id) : string[]`; `movePin(ids, id, delta: -1|1) : string[]`.

- [ ] **Step 1: Pruebas que fallan**

```js
test('ignora tildes y mayúsculas', () => assert.equal(normalize('Micrófono SILENCIADO'), 'microfono silenciado'));
test('"mute" encuentra Sonido y Micro, título primero', () => {
  const r = searchCatalog(sample, 'mute').map(e => e.id);
  assert.deepEqual(r.slice(0, 2).sort(), ['mic', 'sound']);
});
test('consulta vacía no devuelve nada', () => assert.deepEqual(searchCatalog(sample, '  '), []));
test('descarta ids desconocidos y usa defaults si queda vacío', () => {
  const st = memStorage({ 'apw.pins.pc1': '["gone","alsogone"]' });
  assert.deepEqual(loadPins(st, 'pc1', new Set(['sound', 'mic']), ['sound']), ['sound']);
});
test('JSON corrupto → defaults', () => {
  const st = memStorage({ 'apw.pins.pc1': '{nope' });
  assert.deepEqual(loadPins(st, 'pc1', new Set(['sound']), ['sound']), ['sound']);
});
test('fijados por PC', () => { /* savePins pc1 y pc2 distintos → loadPins devuelve cada uno */ });
test('movePin en los extremos no cambia nada', () => assert.deepEqual(movePin(['a','b'], 'a', -1), ['a','b']));
```

- [ ] **Step 2:** `node --test tests/web` → FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** `node --test tests/web` → PASS.
- [ ] **Step 5:** Commit.

### Task 9: Iconos, tokens visuales y migración de la botonera

*(Requiere la aprobación de la Task 1.)*

**Files:**
- Create: `src/AirPlayWin/FileShare/web/js/icons.js`, `tests/web/icons.test.mjs`
- Modify: `web/app.css`, `web/js/features/actions.js`, `THIRD_PARTY_NOTICES.md` (Phosphor, MIT)

**Interfaces:**
- Produces: `ICONS: Record<string, string>` (contenido SVG de Phosphor «regular», viewBox 256), `icon(name: string, size = 22): string` (`aria-hidden="true"`; nombre desconocido → icono `square`); `emojiToIcon(emoji: string): string` (📁→`folder`, ⬇️→`download-simple`, 📊→`chart-bar`, ✂️→`scissors`, 🖥️→`monitor`, ⚙️→`gear`, 🧮→`calculator`, ▶️→`play`, 🚀→`rocket-launch`, 🌐→`globe`, ⌨️→`keyboard`, 💬→`chat-text`, ⚡→`lightning`; otro → `star`).
- Iconos mínimos: los de todas las entradas del catálogo (Task 10) más `house`, `game-controller`, `folder-simple`, `dots-three`, `magnifying-glass`, `star`, `push-pin`, `x`, `check`.
- Tokens CSS en `:root` con los valores de Global Constraints (`--bg`, `--surface-1`, `--surface-2`, `--text`, `--text-muted`, `--accent`, `--accent-text`, `--ok`, `--warn`, `--tap: 48px`, `--gap: 8px`); el punto «Conectado» usa `--ok`.
- La botonera guarda `icon` como nombre de icono; al cargar acciones antiguas con emoji, `emojiToIcon` las convierte y se guardan convertidas.

- [ ] **Step 1: Pruebas que fallan:** todos los `icon` del catálogo existen en `ICONS`; `emojiToIcon('📁') === 'folder'`; `emojiToIcon('🦄') === 'star'`; `icon('nope')` contiene el SVG de `square`.
- [ ] **Step 2:** `node --test tests/web` → FAIL.
- [ ] **Step 3:** Implementar; aplicar tokens a los componentes existentes (botones ≥ 48 px, punto verde).
- [ ] **Step 4:** `node --test tests/web` → PASS; captura con el arnés de Inicio y de la botonera sin emojis.
- [ ] **Step 5:** Commit.

### Task 10: Catálogo, pestañas, Inicio y «Más» con buscador

**Files:**
- Create: `src/AirPlayWin/FileShare/web/js/catalog.js`, `web/js/shell.js`, `web/js/features/quick.js`, `tests/web/catalog.test.mjs`, `tests/web/cdp/shell.test.mjs`
- Modify: `web/index.html`, feature files (exponer `open*()` para el catálogo)

**Interfaces:**
- Produces: `CATALOG: Entry[]`, `Entry = { id, title, subtitle, icon, keywords: string[], section: 'audio'|'screen'|'system'|'files'|'connection'|'help', kind: 'toggle'|'action'|'screen'|'sheet', pinnable: boolean, requiresControl: boolean, tab?: 'home'|'control'|'files', run(ctx), state?(quick) }`.
  - Entradas (id → título): `sound` Sonido, `mic` Micrófono, `clip` Clip 30 s, `screenshot` Captura, `lock` Bloquear, `awake` Mantener despierto, `screen-live` Ver pantalla, `touchpad` Ratón y teclado, `presentation` Presentación, `actions` Acciones, `media` Sonando en el PC, `pc-audio` Audio del PC, `files` Enviar y recibir, `explore` Explorar el PC, `clipboard` Portapapeles, `captures` Últimas capturas, `windows` Ventanas, `tasks` Tareas, `display` Brillo, `power` Energía, `status` Estado del PC, `push` Notificaciones, `remote` Fuera de casa, `shortcut` Atajo de iOS, `help` Ayuda.
  - `quick.js`: `loadQuick(pc) : Promise<QuickSnapshot|null>` (null si 404 → PC antiguo), `runQuick(id)`; `clip` con `needs-setup` muestra una hoja con «Abrir ajustes de captura» (`POST /api/quick {"id":"clip-settings"}`).
  - `shell.js`: rutas `#inicio`, `#control`, `#archivos`, `#mas`, `#mas/<id>`; `history.pushState` al abrir pantallas/hojas para que atrás funcione; pestañas montadas una vez (sin recargar al volver).
  - Inicio: cuadrícula de fijados (`loadPins(..., defaults = Global Constraints)`), luego «Sonando en el PC» y volumen; «Editar» → mover (←/→) y quitar; «＋» → «Más» con el buscador enfocado.
  - «Más»: buscador arriba (`searchCatalog`), secciones con todas las entradas visibles; ⭐ alterna `togglePin`.
  - Disponibilidad: si `/api/info.control` es false → entradas `requiresControl` fuera del buscador y de «Más»; fijadas → deshabilitadas con «Desactivado en el PC». Si `loadQuick` → null → toggles deshabilitados con «Actualiza AirPlayWin en ese PC».

- [ ] **Step 1: Pruebas que fallan**
  - `catalog.test.mjs`: ids únicos; cada entrada tiene `title`, `icon` ∈ `ICONS`, `section`, `kind`, ≥ 1 keyword; los defaults de fijados existen en el catálogo; `searchCatalog(CATALOG,'apagar')` incluye `power`; `'volumen'` incluye `pc-audio`.
  - `shell.test.mjs` (arnés CDP + servidor simulado con `/api/quick`):
    1. Inicio muestra los 6 fijados por defecto con nombre y estado; tocar «Micrófono» hace `POST /api/quick {"id":"mic"}` y el botón pasa a «Micrófono silenciado».
    2. En «Más», buscar «mute» muestra Sonido y Micrófono; ⭐ sobre «Tareas» y recargar → «Tareas» aparece en Inicio.
    3. Abrir «Tareas» desde «Más» y `history.back()` → vuelve a «Más» con el buscador intacto.
    4. Servidor con `control:false` → «Tareas» no aparece al buscar y el fijado «Bloquear» se ve deshabilitado con «Desactivado en el PC» (Review Focus 1).
    5. Servidor sin `/api/quick` (404) → toggles deshabilitados con «Actualiza AirPlayWin en ese PC», la pestaña Archivos sigue funcionando (Review Focus 2).
    6. `clip` responde `needs-setup` → aparece la hoja «Abrir ajustes de captura» (Review Focus 3).
- [ ] **Step 2:** `node --test tests/web` y `node tests/web/cdp/shell.test.mjs` → FAIL.
- [ ] **Step 3:** Implementar catálogo, `quick.js` y `shell.js`; reorganizar `index.html` en las 4 pestañas.
- [ ] **Step 4:** Ambas → PASS.
- [ ] **Step 5:** Commit.

### Task 11: Pestañas Control y Archivos reorganizadas

**Files:**
- Modify: `web/index.html`, `web/js/features/files.js`, `clipboard.js`, `screen.js`, `input.js`, `presentation.js`, `actions.js`
- Create: `tests/web/cdp/tabs.test.mjs`

**Interfaces:**
- Control: tarjetas grandes «Ratón y teclado», «Ver pantalla», «Presentación» y la botonera de Acciones debajo.
- Archivos: una pantalla con «Enviar al PC» (zona de soltar), lista «En el PC», portapapeles (texto + imágenes) y botones «Explorar el PC» y «Últimas capturas» (`GET /api/captures`, descarga con `/api/fs/file`).

- [ ] **Step 1: Prueba que falla:** `tabs.test.mjs`: Archivos muestra las 4 secciones; «Últimas capturas» lista los 2 elementos que devuelve el servidor simulado con su tamaño; Control muestra 3 tarjetas + botonera; no hay desplazamiento horizontal a 360 px de ancho (`document.documentElement.scrollWidth <= 360`).
- [ ] **Step 2:** `node tests/web/cdp/tabs.test.mjs` → FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** PASS; capturas de las 4 pestañas a 390 px para la persona.
- [ ] **Step 5:** Commit.

### Task 12: Verificación con el PC real y documentación

**Files:**
- Modify: `docs/AYUDA.md`, `docs/HELP.md`, `README.md`, `README.es.md`

- [ ] **Step 1:** Con permiso de la persona para cerrar su AirPlayWin: arrancar la compilación Debug, vincular un dispositivo de prueba con la clave `?k=` de `app.log`, y comprobar con `curl`: `GET /api/quick` (5 claves), `POST /api/quick {"id":"mic"}` dos veces (estado vuelve al original), `{"id":"awake"}` dos veces, `GET /api/captures`; `{"id":"clip"}` devuelve `ready` o `needs-setup` según el PC. Retirar el dispositivo de prueba de `file-devices.json` **con Python**, y volver a abrir la app instalada.
- [ ] **Step 2:** Ejecutar todas las pruebas: `dotnet test tests/AirPlayWin.Tests`, `node --test tests/web`, `node tests/web/cdp/*.test.mjs` → todo PASS.
- [ ] **Step 3:** Documentar: pestañas, buscador, fijar/editar, accesos rápidos, clip con Game Bar (cómo activar la grabación en segundo plano), mantener despierto, carpeta de instalación.
- [ ] **Step 4:** Commit.

### Task 13: Botonera con los iconos reales de los programas (añadida a petición de la persona, 2026-12-13)

La persona eligió que los botones de la botonera muestren el **icono real del programa o carpeta en Windows** (como un Stream Deck) en lugar de emojis; los atajos de teclado, textos y comandos usan iconos Phosphor.

**Files:**
- Create: `src/AirPlayWin/Services/ShellIcons.cs`, `tests/AirPlayWin.Tests/ShellIconsTests.cs`, `tests/web/cdp/actionicons.test.mjs`
- Modify: `src/AirPlayWin/Services/QuickActions.cs`, `src/AirPlayWin/FileShare/FileShareServer.cs`, `src/AirPlayWin/FileShare/web/js/features/actions.js`, `tests/web/cdp/harness.mjs`, `docs/AYUDA.md`, `docs/HELP.md`

**Interfaces:**
- Produces:
  - `ShellIcons.ResolveTarget(QuickAction a) : string?` — ruta cuyo icono se muestra: `app` → la ruta (resolviendo nombres sueltos como `calc.exe` con la búsqueda de Windows en PATH/System32); `folder` → la carpeta (variables de entorno expandidas); `url` → el ejecutable del navegador predeterminado (`AssocQueryString` para `http`); `ms-settings:` → `SystemSettings.exe` si existe, si no null; `keys`/`text`/`command` → null.
  - `ShellIcons.GetPng(string path, int size = 64) : byte[]?` — icono de Windows del archivo/carpeta/acceso directo (`.lnk` → icono del destino, sin la flecha si es posible) con `IShellItemImageFactory.GetImage` (`SIIGBF_ICONONLY`), convertido a PNG con transparencia; null si falla. Caché en memoria por ruta + fecha de modificación.
  - `GET /api/actions/{id}/icon` → `image/png` (cabecera `Cache-Control: max-age=86400`), 404 si la acción no tiene icono de Windows; sujeto a «Permitir controlar el PC».
  - `QuickActions.Load()` convierte una sola vez los emojis guardados a nombres de Phosphor (misma tabla que `emojiToIcon`) y guarda, ahora que el límite es de 32 caracteres.
  - La app web: en botones `app`/`folder`/`url` muestra `<img>` con `/api/actions/<id>/icon?t=…&v=<hash de target>`; si la imagen falla (404, PC antiguo) usa el icono Phosphor. El editor ofrece «Icono del programa (automático)» como primera opción para esos tipos.

- [ ] **Step 1: Pruebas que fallan:** `ResolveTarget` de `app` `calc.exe` → ruta existente que termina en `calc.exe`; `folder` `%USERPROFILE%` → carpeta existente; `keys` → null; `GetPng(notepad.exe)` → PNG válido (firma `89 50 4E 47`) de 64×64; ruta inexistente → null; `Load()` con un `actions.json` temporal con emojis → nombres Phosphor guardados (usar una ruta inyectable, nunca el archivo real de la persona). CDP: un botón `app` muestra `<img>`; con el endpoint en 404 muestra el SVG de Phosphor; sin emojis en la botonera.
- [ ] **Step 2:** `dotnet test` y la prueba CDP → FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** Todas las pruebas PASS; compilar la app.
- [ ] **Step 5:** Commit.
