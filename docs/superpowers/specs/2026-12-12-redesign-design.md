# Rediseño de AirPlayWin: catálogo de funciones, buscador y accesos fijados

Fecha: 2026-12-12 · Estado: pendiente de aprobación

## Intención

AirPlayWin ya es, sobre todo, un **mando del PC desde el móvil** (además de receptor AirPlay). Ha crecido función a función y hoy:

- el espacio está mal aprovechado (tarjetas largas, huecos, funciones ocasionales al mismo nivel que las diarias);
- faltan acciones de **un toque** que se usan a diario (silenciar el micro, silenciar el sonido, guardar los últimos 30 s);
- cada persona usa un subconjunto distinto, y no hay forma de encontrar ni de priorizar.

El objetivo es que **lo de uso diario esté a un toque** y lo ocasional quede accesible pero apartado, en las tres interfaces: la ventana del PC, la app web del móvil (iPhone como app de inicio, Android dentro de la app nativa) y las pantallas propias de la app de Android.

## Objetivos

1. Un **catálogo central** donde cada función se declara una vez y del que salen el buscador, los fijados, el menú «Más» y las pantallas.
2. **Buscador** de funciones por nombre y sinónimos (móvil: arriba en «Más»; PC: paleta con Ctrl+K).
3. **Fijar** funciones en la pantalla principal y reordenarlas, por dispositivo.
4. Navegación móvil de **3 pestañas + «Más»**: Inicio, Control, Archivos, Más.
5. **Funciones nuevas**: silenciar micro, silenciar sonido (como acceso rápido), clip de los últimos 30 s (Xbox Game Bar), mantener el PC despierto, abrir/descargar la última captura o clip.
6. Lenguaje visual común (colores, tipografía, iconos, espaciado) en WPF, web y Compose.
7. **Instalador**: elegir la carpeta de instalación.

## No objetivos

- Reescribir con un framework web con compilación (React/Svelte): descartado.
- Un búfer de repetición propio (codificador siempre activo): el clip usa la Game Bar de Windows.
- Cambiar los protocolos AirPlay, la seguridad (vinculación, credenciales, Tailscale) o las APIs existentes salvo lo que añade este documento.
- Sincronizar los fijados entre dispositivos.

## Antiobjetivos (sería un fracaso aunque funcione)

- Que algo que hoy está a 1 toque quede a más de 2.
- Que el buscador o los fijados no incluyan alguna función (listas duplicadas desincronizadas).
- Emojis como iconos, botones de solo icono sin nombre, o estados indicados solo con color.
- Que la app web deje de funcionar en el WebView de Android o como app de inicio en iPhone (sin compilación, sin dependencias de CDN: todo se sirve desde el PC).
- Romper la actualización automática o la redirección casa ⇄ Tailscale.

## Restricciones

- La app web se sirve desde el PC (Kestrel, recursos incrustados) y debe funcionar por HTTP en la LAN, por HTTPS en Tailscale, en Safari/iOS 16.4+ como app de inicio y en Android WebView. Sin paso de compilación.
- iOS: sin service worker en HTTP; las funciones que dependen de HTTPS (notificaciones) siguen marcándose como tales.
- PC: WPF .NET 10, tema oscuro existente (`Themes/Theme.xaml`), iconos Segoe Fluent.
- Android: Jetpack Compose (`ui/theme/Theme.kt`, `ui/MainScreen.kt`, `ui/SettingsScreen.kt`); el control del PC ya usa la app web en un WebView.
- El control del PC sigue sujeto al ajuste «Permitir controlar el PC desde el iPhone».

## Enfoques considerados

| Enfoque | Qué es | A favor | En contra |
|---|---|---|---|
| A. Encima de lo que hay | Restyle y mover tarjetas en el `index.html` único y en el XAML | Rápido | Buscador y fijados con listas a mano que se desincronizan; el archivo único sigue creciendo |
| **B. Catálogo central (elegido)** | Cada función se declara una vez; buscador, fijados, «Más» y pantallas salen de ahí; app web en módulos sin compilación | Buscador y fijados siempre completos; añadir una función = una entrada; código ordenado | Más trabajo inicial |
| C. Framework web | React/Svelte con compilación | Componentes modernos | Cadena de compilación en C# y Android; reescribe lo que ya funciona sin ventaja sobre B |

Se eligió **B** porque el buscador y los fijados necesitan un catálogo único.

## Diseño

### 1. Catálogo de funciones (app web)

Archivo propio (`FileShare/web/catalog.js`). Cada entrada:

| Campo | Significado |
|---|---|
| `id` | Identificador estable (se guarda en los fijados) |
| `title`, `subtitle` | Nombre visible y una línea de ayuda |
| `icon` | Nombre de un icono del set SVG propio |
| `keywords` | Sinónimos para el buscador (español e inglés: «mute», «volumen», «apagar»…) |
| `section` | Agrupación en «Más»: Audio, Pantalla, Sistema, Archivos, Conexión, Ayuda |
| `kind` | `toggle` (estado on/off), `action` (un toque), `screen` (abre una pantalla), `sheet` (abre una hoja) |
| `pinnable` | Si se puede fijar en Inicio |
| `requiresControl` | Necesita «Permitir controlar el PC» (se oculta si el PC lo tiene desactivado) |
| `run` / `open` / `state` | Qué hace al tocarla y, para `toggle`, cómo lee su estado |

El buscador filtra por `title` + `subtitle` + `keywords`, sin tildes ni mayúsculas, y muestra resultados agrupados por sección; tocar un resultado ejecuta o abre la función.

### 2. Navegación móvil

```
┌──────────────────────────────┐
│ AirPlayWin  ● Nykz      ⌄    │  ← PC actual (cambiar de PC)
├──────────────────────────────┤
│  INICIO                      │
│ ┌────────┐┌────────┐┌──────┐ │
│ │🔇Sonido││🎙 Micro ││⏺ Clip│ │  ← fijados (iconos SVG, nombre y estado)
│ │activado││silenc. ││ 30 s │ │
│ └────────┘└────────┘└──────┘ │
│ ┌────────┐┌────────┐┌──────┐ │
│ │🖥Pantal.││🔒Bloq. ││ ＋   │ │  ← «＋» abre el buscador para fijar más
│ └────────┘└────────┘└──────┘ │
│  Sonando en el PC  ⏮ ⏯ ⏭     │
│  Volumen ──────●──── 64 %    │
├──────────────────────────────┤
│  Inicio  Control  Archivos Más│
└──────────────────────────────┘
```
(Los símbolos del boceto representan iconos SVG, no emojis.)

- **Inicio**: cuadrícula de **fijados** (por defecto: Sonido, Micro, Clip 30 s, Captura, Bloquear, Ver pantalla), «Sonando en el PC» y volumen general. Mantener pulsado o «Editar» para reordenar y quitar.
- **Control**: touchpad + teclado, pantalla en directo (con «Controlar»), presentación, botonera de acciones.
- **Archivos**: una sola pantalla con enviar, recibir/descargar (lo que hay en la carpeta compartida), portapapeles (texto e imágenes) y el explorador del PC como «Explorar el PC».
- **Más**: buscador arriba y todas las funciones por secciones; cada fila con ⭐ para fijar. Aquí quedan las ocasionales: Tareas, Ventanas, Brillo, Energía, Estado del PC, Audio del PC (salidas y volumen por app), Notificaciones, Fuera de casa, Atajo de iOS, Ayuda.
- Los fijados y su orden se guardan en el dispositivo (`localStorage`), por PC.

### 3. Funciones nuevas

| Función | Cómo | Notas |
|---|---|---|
| Silenciar sonido | Ya existe (`PcAudio.SetMaster(muted)`); pasa a acceso rápido con estado | Icono + «Sonido silenciado» |
| Silenciar micro | Nuevo en `PcAudio`: silenciar el micrófono predeterminado de Windows (Core Audio, endpoint de captura) | Estado visible en móvil y PC; atajo global en el PC (propuesta: Ctrl+Alt+M) |
| Clip 30 s | Pulsar Win+Alt+G (Xbox Game Bar «Grabar lo que ha pasado») | Requiere tener activada la grabación en segundo plano; la app detecta si está desactivada y ofrece abrir *Configuración → Juegos → Capturas* |
| Mantener despierto | `SetThreadExecutionState` mientras esté activo | Se apaga al cerrar AirPlayWin |
| Última captura / clip | Lista los archivos más recientes de la carpeta de capturas de Windows (Vídeos\Capturas) y de las capturas de AirPlayWin, para abrir o descargar | Reutiliza el explorador de archivos |

Endpoints nuevos: `GET /api/quick` (estado de los accesos con estado: sonido, micro, despierto, clip disponible) y `POST /api/quick {id}`; ambos sujetos a «Permitir controlar el PC».

### 4. Ventana del PC

```
┌ AirPlayWin ● Esperando │ 🔍 Ctrl+K │ [Sonido][Micro][Clip][Captura][Grabar] │ ⚙ ─ □ ✕ ┐
│                                                        │ ACTIVIDAD               │
│   Estado principal                                     │ ● iPhone se conectó     │
│   (esperando / duplicando / música)                    │ ⬇ IMG_6741.png          │
│   + QR y código para el móvil cuando no hay nada       │ ⏺ Clip guardado         │
│                                                        │ …                       │
└────────────────────────────────────────────────────────┴─────────────────────────┘
```

- Barra superior: estado, paleta de comandos (Ctrl+K, usa un catálogo C# equivalente con las funciones del PC), **barra de accesos rápidos configurable** (se fijan desde la paleta), ajustes.
- Zona principal: lo que pasa ahora; vacía de relleno.
- Columna derecha **Actividad**: une la actividad reciente y los archivos recientes; plegable.
- Ajustes: panel lateral en vez de ventana aparte (mismas secciones que hoy).
- Mientras se duplica: barra flotante sobre el vídeo (accesible también con teclado y atajos, no solo al pasar el ratón).

### 5. Android

- Tema Compose con los mismos tokens (colores, tipografía, formas) que la web y el PC.
- `MainScreen`/`SettingsScreen` reorganizadas con la misma jerarquía: estado arriba, acciones frecuentes a un toque, lo ocasional en ajustes.
- El control del PC ya usa la app web: recibe el rediseño automáticamente.

### 6. Lenguaje visual (tokens comunes)

- Fondo `#0A0A0A`, superficies `#141414`/`#1C1C1C`, texto `#FAFAFA`/`#A3A3A3`, acento `#E5484D` (para texto pequeño, una variante más clara que cumpla 4.5:1).
- Iconos: set SVG propio (trazo, estilo Lucide) en la web; Segoe Fluent en WPF; Material Symbols en Compose, con los mismos conceptos.
- Accesos: mínimo 48×48 px (ver 6b), icono + nombre + estado; el estado nunca solo por color.
- Respeta «reducir movimiento»; respuesta visual inmediata al tocar; estado «procesando» en acciones lentas.
- La botonera de acciones cambia los emojis por iconos del set (migración automática de las acciones guardadas a un icono equivalente o genérico).

### 6b. Guía de la base de datos de ui-ux-pro-max

Consultada en el repositorio original de la habilidad (nextlevelbuilder/ui-ux-pro-max-skill, MIT), tablas `products`, `styles`, `colors`, `typography`, `ux-guidelines`, `app-interface`, `icons`, `stacks/wpf`, `stacks/jetpack-compose`.

- **Tipo de producto más cercano:** «Smart Home/IoT Dashboard». Estilo: **modo oscuro OLED** con **minimalismo suizo** como secundario (y un toque de vidrio esmerilado solo en superficies flotantes: barra de pestañas y barra sobre el vídeo). Claves: estado de los dispositivos, controles en tiempo real, **acciones rápidas**.
- **Color: rojo para acción, verde para estado.** La base recomienda «oscuro + colores de estado». Cambio respecto a hoy: el punto «Conectado» pasa a **verde**; el **rojo** queda para lo que está activo o requiere atención (micro/sonido silenciado, grabando, apagar). Ámbar para avisos.
- **Tipografía:** familia única tipo Inter/Swiss. Decisión: **fuente del sistema** (SF en iPhone, Roboto en Android, Segoe UI Variable en Windows), que es la variante «system-first» de la base y no necesita descargar nada; jerarquía por peso (700 títulos, 600 secciones, 400 cuerpo) y etiquetas en mayúsculas con espaciado.
- **Iconos:** la base usa **Phosphor** (MIT). Se usan sus SVG incrustados en la app web (incluye microphone-slash, speaker-x, record, monitor, lock, star…). WPF mantiene Segoe Fluent y Compose Material Symbols, con los mismos conceptos.
- **Toque:** 44 pt en iOS y 48 dp en Android; la app web sirve a ambos, así que **48 px** de mínimo y **8 px** de separación.
- **Pestañas:** 3–5 y lo demás en «Más» ✔; **conservar el estado** de cada pestaña al cambiar (no recargar listas ni el desplazamiento); el botón atrás de Android/navegador debe volver a la pestaña o pantalla anterior (rutas con `#`).
- **Respuesta:** estado pulsado visible, confirmación de éxito, error junto a lo que falló, estados vacíos con una acción, esqueletos al cargar; vibración solo en confirmaciones (Android; iOS no la permite en web).
- **Gestos:** sin deslizamientos horizontales en el contenido principal ni «tirar para recargar».
- **WPF:** atajos con `InputBindings` (Ctrl+K, Ctrl+Alt+M), navegación completa con teclado, recursos de tema en vez de colores fijos, y declarar **DPI PerMonitorV2** en el manifiesto (hoy la app es «system aware»).
- **Compose:** colores por `colorScheme`, estado elevado al ViewModel, `rememberSaveable` para estado de pantalla.

### 7. Instalador

`installer/AirPlayWin.iss`: `DisableDirPage=no` para mostrar siempre la elección de carpeta en instalaciones manuales. Las actualizaciones automáticas (silenciosas) reutilizan la carpeta ya elegida.

## Decisiones tomadas por la persona

- Enfoque **B** (catálogo central, sin framework).
- Clip **(a)**: pantalla del PC con su sonido, mediante la Xbox Game Bar.
- Buscador y fijados en Inicio (idea suya).
- Diseño general aprobado: 3 pestañas + Más, barra rápida y columna de actividad en el PC, ocultar lo ocasional.

## Propuestas mías (corregibles)

- Atajo global del micro: Ctrl+Alt+M.
- Fijados por defecto: Sonido, Micro, Clip 30 s, Captura, Bloquear, Ver pantalla.
- Ajustes del PC como panel lateral dentro de la ventana.
- Fijados guardados por dispositivo y por PC.

## Fases (para el plan)

1. Maquetas visuales (móvil y PC) para validar el aspecto antes de programar.
2. Instalador (carpeta).
3. Backend: micro, accesos rápidos, clip (Game Bar + detección), mantener despierto, últimas capturas.
4. App web: módulos + catálogo + buscador + fijados + nuevas pestañas + iconos SVG.
5. Ventana del PC: nuevo layout, paleta Ctrl+K, barra rápida, actividad, ajustes laterales.
6. Android: tema y pantallas.
7. Pruebas (arnés de navegador + servidor real, app de PC, compilación Android), documentación y versión.

## Lo que queda a criterio de quien lo construya

Espaciados exactos, animaciones, el dibujo concreto de cada icono, textos de ayuda y el orden fino dentro de cada sección de «Más».
