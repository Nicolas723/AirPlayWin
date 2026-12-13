# Rediseño — Plan C: pantallas de Android

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Aplicar el lenguaje visual del rediseño a la app de Android (receptor AirPlay en Jetpack Compose): tema propio con los tokens, jerarquía «estado arriba, acciones frecuentes a un toque, lo ocasional en ajustes», y acceso directo a «Controlar PC».

**Architecture:** El tema (`ui/theme/Theme.kt`) deja los colores dinámicos de Material y usa un `darkColorScheme` con los tokens del rediseño, más colores de estado por `CompositionLocal`. `MainScreen.kt` y `SettingsScreen.kt` se reorganizan sin tocar el receptor nativo, el vídeo ni los servicios. El control del PC sigue siendo la app web (WebView), que ya recibe el rediseño del Plan A.

**Tech Stack:** Kotlin, Jetpack Compose (Material 3), Gradle. Compilación local: JDK en `E:/Android/AirPlayWin-Android-Tools/jdk` (Java 17), SDK en `android/local.properties`.

**Spec:** `docs/superpowers/specs/2026-12-12-redesign-design.md` (secciones 5, 6, 6b) · Maqueta aprobada: `docs/superpowers/mockups/redesign.html`.

## Global Constraints

- Colores: fondo `#0A0A0A`; superficies `#141414`/`#1C1C1C`; texto `#FAFAFA`/`#A3A3A3`; primario/acento `#E5484D` solo para activo/atención; **verde `#22C55E` para «conectado»/receptor activo**; ámbar `#F59E0B` para avisos. Sin colores dinámicos del fondo de pantalla.
- Tipografía del sistema (Roboto); pesos 700/600/400.
- Objetivos táctiles mínimo **48 dp**; separación 8 dp; iconos con `contentDescription` cuando no son decorativos; estado nunca solo por color.
- `colorScheme` del tema en todos los componentes nuevos (no `Color(...)` sueltos fuera de `Theme.kt`); estado elevado al ViewModel; `rememberSaveable` para estado de pantalla.
- No cambiar el código nativo (`cpp/`), el receptor, la decodificación ni `RemoteControlActivity`.
- **Nunca imprimir ni copiar** el contenido de `android/local.properties` (contiene datos de firma).
- Commits sin `Co-Authored-By`; autor Nicolas Baron Ortiz.

## Review Focus

1. **Pantalla de TV / Android TV** (`ui/Tv.kt`, `TvFocus.kt`): el foco con mando a distancia sigue visible y navegable con el nuevo tema. → Task 2.
2. **Modo claro del sistema**: la app sigue siendo oscura y legible (no se mezclan colores claros). → Task 1.
3. **Pantalla completa del vídeo**: el nuevo tema no añade fondos ni márgenes sobre `FullscreenVideo`. → Task 2.

---

### Task 1: Tema con los tokens

**Files:** Modify `android/app/src/main/kotlin/io/github/jqssun/airplay/ui/theme/Theme.kt`

**Interfaces:**
- Produces: `AirPlayTheme(content)` siempre oscuro con `darkColorScheme(primary=#E5484D, onPrimary=#FFFFFF, background=#0A0A0A, surface=#141414, surfaceVariant=#1C1C1C, onBackground/onSurface=#FAFAFA, onSurfaceVariant=#A3A3A3, outline=#2A2A2A, error=#E5484D)`; `data class StatusColors(val ok: Color, val warn: Color, val alert: Color)` y `val LocalStatusColors` (ok `#22C55E`, warn `#F59E0B`, alert `#E5484D`).

- [ ] **Step 1:** Implementar el tema y quitar `dynamicDarkColorScheme`/`dynamicLightColorScheme`.
- [ ] **Step 2:** Compilar: `cd android && JAVA_HOME=E:/Android/AirPlayWin-Android-Tools/jdk ./gradlew assembleDebug --no-daemon` → BUILD SUCCESSFUL.
- [ ] **Step 3:** Commit.

### Task 2: Pantalla principal y ajustes

**Files:** Modify `ui/MainScreen.kt`, `ui/SettingsScreen.kt` (y `ui/Tv.kt`/`TvFocus.kt` solo si el foco deja de verse)

- Principal (`OverviewContent`): arriba una tarjeta de estado (nombre del receptor, punto verde «Esperando conexión»/«Duplicando», dirección), debajo una fila de acciones frecuentes de 48 dp (Controlar PC, pantalla completa, ajustes) y «Sonando ahora» (`NowPlayingContent`) con controles de 48 dp; el resto (registro de depuración, opciones avanzadas) en Ajustes.
- Ajustes: secciones con `SectionHeader` en mayúsculas y espaciado coherente; interruptores y campos con los colores del tema.
- [ ] **Step 1:** Implementar.
- [ ] **Step 2:** Compilar como en Task 1 → BUILD SUCCESSFUL; `./gradlew lintDebug` sin errores nuevos de accesibilidad (contentDescription, objetivos táctiles).
- [ ] **Step 3:** Si existe un emulador en el SDK local, arrancarlo y capturar la principal y ajustes; si no, dejar constancia y revisar con `@Preview` + renderizado de Paparazzi si ya está configurado (no añadir dependencias nuevas solo para esto).
- [ ] **Step 4:** Commit.
