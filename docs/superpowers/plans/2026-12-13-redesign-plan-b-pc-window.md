# Rediseño — Plan B: ventana del PC

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Rehacer la ventana WPF del PC según el diseño aprobado: barra superior con buscador Ctrl+K y barra de accesos rápidos configurable, zona principal con lo que pasa ahora, columna única «Actividad», ajustes en panel lateral, barra flotante accesible sobre el vídeo, atajo global del micro y DPI por monitor.

**Architecture:** Un catálogo C# de comandos del PC (`Commands/PcCommandCatalog.cs`) alimenta la paleta Ctrl+K y la barra rápida (mismo patrón que el catálogo web del Plan A). Los accesos con estado usan `QuickState` (Plan A, Task 6). El XAML de `MainWindow` se reorganiza sin tocar el receptor ni el vídeo nativo; los ajustes pasan de ventana a `UserControl` alojado en un panel lateral.

**Tech Stack:** WPF .NET 10, xUnit (`tests/AirPlayWin.Tests`), Win32 `RegisterHotKey`, manifiesto de aplicación.

**Spec:** `docs/superpowers/specs/2026-12-12-redesign-design.md` (secciones 4, 6, 6b) · Maqueta aprobada: `docs/superpowers/mockups/redesign.html` (ventana del PC).

## Global Constraints

- Colores: fondo `#0A0A0A`; superficies `#141414`/`#1C1C1C`; texto `#FAFAFA`/`#A3A3A3`; acento `#E5484D` solo para activo/atención (silenciado, grabando, destructivo); **verde para «conectado»**; ámbar para avisos. Definidos como recursos en `Themes/Theme.xaml`, nunca colores sueltos en el XAML nuevo.
- Tipografía: Segoe UI Variable (sistema); pesos 700/600/400.
- Cada acceso rápido: icono (Segoe Fluent) + nombre + estado; el estado nunca solo por color; mínimo 40×40 px en escritorio y navegación completa con teclado (Tab, Enter, Esc).
- Atajos con `InputBindings`: **Ctrl+K** abre el buscador; **Ctrl+Alt+M** (global, `RegisterHotKey`) silencia/activa el micro.
- Barra rápida por defecto: `sound`, `mic`, `clip`, `screenshot`, `record`; configurable (fijar/quitar desde el buscador), guardada en `AppSettings`.
- Declarar DPI **PerMonitorV2** en `app.manifest`.
- No cambiar el receptor AirPlay, el vídeo nativo (`VideoHost`), el servidor web ni la app web.
- Commits sin `Co-Authored-By`; autor Nicolas Baron Ortiz.

## Review Focus

1. **Vídeo nativo (airspace):** la barra flotante no puede dibujarse con WPF encima del HWND del vídeo; debe ser una ventana propia (Popup/Window sin borde, propiedad de MainWindow) que sigue al área de vídeo al mover/redimensionar y en pantalla completa. → Task 5.
2. **Atajo global ocupado** (otra app ya registró Ctrl+Alt+M): la app sigue funcionando, lo anota en el registro y no lanza excepción. → Task 3.
3. **Barra rápida con un id desconocido o vacía** en `settings.json` antiguo: se descarta / se usan los de por defecto. → Task 2.
4. **Escalas distintas por monitor** tras PerMonitorV2: la ventana, la captura de pantalla y el ajuste de ventana al iPhone siguen funcionando al mover la ventana entre monitores. → Task 6.
5. **Abrir ajustes mientras se duplica**: el panel lateral no tapa el vídeo nativo de forma rota (se cierra la duplicación a pantalla completa o el panel empuja el contenido). → Task 4.

---

## Mapa de archivos

| Archivo | Responsabilidad |
|---|---|
| `src/AirPlayWin/Commands/PcCommandCatalog.cs` | Comandos del PC: id, título, palabras clave, glifo, si tiene estado, ejecutar |
| `src/AirPlayWin/Commands/CommandSearch.cs` | Búsqueda (normalizar sin tildes; pesos título 3, palabras 2, subtítulo 1) |
| `src/AirPlayWin/Controls/CommandPalette.xaml(.cs)` | Paleta Ctrl+K |
| `src/AirPlayWin/Controls/QuickBar.xaml(.cs)` | Barra rápida configurable con estado |
| `src/AirPlayWin/Controls/SettingsPanel.xaml(.cs)` | Ajustes como panel (contenido de `SettingsWindow`) |
| `src/AirPlayWin/Controls/MirrorToolbar.xaml(.cs)` | Barra flotante sobre el vídeo (ventana propia) |
| `src/AirPlayWin/Services/GlobalHotkeys.cs` | `RegisterHotKey` para Ctrl+Alt+M |
| `src/AirPlayWin/MainWindow.xaml(.cs)` | Nuevo layout |
| `src/AirPlayWin/AppSettings.cs` | `PcQuickBar` |
| `src/AirPlayWin/app.manifest` | PerMonitorV2 |
| `tests/AirPlayWin.Tests/*` | Pruebas |

---

### Task 1: Catálogo de comandos y búsqueda

**Files:** Create `Commands/PcCommandCatalog.cs`, `Commands/CommandSearch.cs`, `tests/AirPlayWin.Tests/PcCommandTests.cs`

**Interfaces:**
- Produces: `record PcCommand(string Id, string Title, string Subtitle, string Glyph, string[] Keywords, bool HasState)`; `static IReadOnlyList<PcCommand> PcCommandCatalog.All`; `static string CommandSearch.Normalize(string)`; `static IReadOnlyList<PcCommand> CommandSearch.Find(IEnumerable<PcCommand>, string query)`.
- Ids mínimos: `sound`, `mic`, `awake`, `clip`, `clip-settings`, `screenshot`, `record`, `lock`, `fullscreen`, `topmost`, `settings`, `share-folder`, `help`, `update`. La ejecución se resuelve en MainWindow (Task 2) con un `switch` por id.

- [ ] **Step 1: Pruebas que fallan:** ids únicos; cada comando con título, glifo y ≥1 palabra clave; `Normalize("Micrófono SILENCIADO") == "microfono silenciado"`; `Find(All, "mute")` contiene `sound` y `mic`; `Find(All, "  ")` vacío; `Find(All, "apagar pantalla")` no lanza.
- [ ] **Step 2:** `D:\dotnet\dotnet.exe test tests/AirPlayWin.Tests` → FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** PASS.
- [ ] **Step 5:** Commit.

### Task 2: Paleta Ctrl+K y barra rápida configurable

**Files:** Create `Controls/CommandPalette.xaml(.cs)`, `Controls/QuickBar.xaml(.cs)`, `tests/AirPlayWin.Tests/QuickBarSettingsTests.cs`; Modify `AppSettings.cs`, `MainWindow.xaml(.cs)`, `Themes/Theme.xaml`

**Interfaces:**
- Consumes: Task 1; `QuickState.Snapshot()` / `QuickState.RunAsync(id)` (Plan A); grabación y captura existentes de MainWindow.
- Produces: `AppSettings.PcQuickBar : List<string>` (por defecto `sound, mic, clip, screenshot, record`); `static List<string> QuickBarIds.Sanitize(IEnumerable<string>? ids, IReadOnlySet<string> known)` (descarta desconocidos y duplicados; vacío → por defecto).
- La paleta: overlay en MainWindow con caja de búsqueda y lista; ↑/↓/Enter ejecuta, Esc cierra; cada fila con un botón «Fijar en la barra» / «Quitar de la barra». La barra rápida refresca su estado cada 2 s y tras cada acción; cada botón muestra glifo + nombre + estado («Silenciado» en rojo con glifo tachado).

- [ ] **Step 1: Pruebas que fallan:** `Sanitize(["sound","nope","sound"], known)` → `["sound"]`; `Sanitize(null, known)` y `Sanitize([], known)` → por defecto; un `settings.json` sin `PcQuickBar` carga los por defecto.
- [ ] **Step 2:** `dotnet test` → FAIL.
- [ ] **Step 3:** Implementar paleta, barra y `KeyBinding` Ctrl+K.
- [ ] **Step 4:** `dotnet test` PASS; `dotnet build src/AirPlayWin -c Debug` 0 errores.
- [ ] **Step 5:** Commit.

### Task 3: Atajo global del micro

**Files:** Create `Services/GlobalHotkeys.cs`, `tests/AirPlayWin.Tests/GlobalHotkeysTests.cs`; Modify `MainWindow.xaml.cs`

**Interfaces:**
- Produces: `sealed class GlobalHotkeys : IDisposable` con `bool Register(IntPtr hwnd, int id, uint modifiers, uint vk)`, evento `Pressed(int id)` vía `HwndSource.AddHook` (`WM_HOTKEY`). MainWindow registra Ctrl+Alt+M → `QuickState.RunAsync("mic")` + actividad «Micrófono silenciado/activado».

- [ ] **Step 1: Prueba que falla:** registrar dos veces el mismo atajo en una ventana oculta de prueba → el segundo `Register` devuelve false sin lanzar (Review Focus 2).
- [ ] **Step 2:** FAIL. **Step 3:** Implementar. **Step 4:** PASS. **Step 5:** Commit.

### Task 4: Nuevo layout: zona principal, Actividad y ajustes laterales

**Files:** Create `Controls/SettingsPanel.xaml(.cs)` (contenido y lógica de `SettingsWindow`); Modify `MainWindow.xaml(.cs)`, `Themes/Theme.xaml`; Delete `SettingsWindow.xaml(.cs)` cuando todo su contenido viva en el panel.

- Barra superior: logo+estado (punto verde al conectar), buscador (botón «Buscar… Ctrl+K»), barra rápida, actualización, ajustes, controles de ventana.
- Zona principal: el estado (esperando / duplicando / música); en reposo, nombre del receptor + QR y código para el móvil; sin tarjetas de relleno.
- Columna derecha «Actividad» (plegable): une actividad reciente y archivos recientes en una sola lista ordenada por tiempo, con botones «Abrir carpeta» y «Añadir archivos».
- Ajustes: panel lateral derecho que se desliza sobre la columna Actividad (no sobre el vídeo); Esc o ✕ lo cierran; mismas secciones y comportamiento que la ventana actual (incluido «Acceso desde fuera» con Tailscale y reinicio cuando haga falta).
- [ ] **Step 1:** Verificación manual que falla: con la app de Debug, `PrintWindow` de la ventana → aún el layout antiguo.
- [ ] **Step 2:** Implementar.
- [ ] **Step 3:** `dotnet build` 0 errores, `dotnet test` PASS; ejecutar la app Debug (con permiso de la persona para cerrar la suya) y capturar con `PrintWindow`: reposo, ajustes abiertos, columna plegada; comprobar con el teclado que Tab recorre barra rápida → buscador → ajustes.
- [ ] **Step 4:** Commit.

### Task 5: Barra flotante sobre el vídeo

**Files:** Create `Controls/MirrorToolbar.xaml(.cs)`; Modify `MainWindow.xaml.cs`

- Ventana sin borde, propietaria = MainWindow, `ShowInTaskbar=false`, colocada sobre la parte inferior del área de vídeo; aparece al mover el ratón sobre el vídeo o al pulsar **F6**, se oculta tras 3 s sin uso; contiene: captura, grabar, pantalla completa, siempre encima, salir de pantalla completa; enfocable con Tab y operable con Enter/Esc. Sigue a la ventana al moverla/redimensionarla y en pantalla completa; se oculta al minimizar.
- [ ] **Step 1:** Verificación que falla: no existe la barra.
- [ ] **Step 2:** Implementar.
- [ ] **Step 3:** Ejecutar la app Debug, simular duplicación si no hay iPhone (mostrar el panel de vídeo con `Video.Visibility = Visible` en un modo de prueba `--test-mirror-ui`) y capturar la barra visible; moverla de monitor.
- [ ] **Step 4:** Commit.

### Task 6: DPI por monitor y verificación final

**Files:** Create `src/AirPlayWin/app.manifest`; Modify `AirPlayWin.csproj` (`ApplicationManifest`), `docs/AYUDA.md`, `docs/HELP.md`

- [x] **Step 1:** Manifiesto con `<dpiAwareness>PerMonitorV2</dpiAwareness>`.
- [x] **Step 2:** Comprobar: captura de pantalla del PC (`/api/screen`) sigue igual de nítida, `BringToFront` dentro de monitores, ajuste de ventana al iPhone; `dotnet test` PASS (incluidas las pruebas de instancia única del arnés si existen).
- [x] **Step 3:** Documentar Ctrl+K, barra rápida, Ctrl+Alt+M, F6 y el panel de ajustes. (Ya documentado y revisado en la ronda de docs; no se repite.)
- [x] **Step 4:** Commit.
