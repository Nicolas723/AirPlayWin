# Ayuda de AirPlayWin

<p><a href="HELP.md">English</a> · <b>Español</b> · <a href="../README.es.md">Volver al README</a></p>

Guía completa para instalar, configurar y sacar partido a AirPlayWin. Si algo no funciona, salta a [Solución de problemas](#solución-de-problemas).

**Contenido**
1. [Instalación](#instalación)
2. [Primeros pasos](#primeros-pasos)
3. [Ventana del PC y atajos](#ventana-del-pc-y-atajos-de-teclado)
4. [Duplicar la pantalla](#duplicar-la-pantalla)
5. [Música y audio](#música-y-audio)
6. [App de archivos en el iPhone](#app-de-archivos-en-el-iphone)
7. [Atajo de iOS: enviar desde «Compartir»](#atajo)
8. [Ajustes](#ajustes)
9. [Seguridad y privacidad](#seguridad-y-privacidad)
10. [Solución de problemas](#solución-de-problemas)
11. [Preguntas frecuentes](#preguntas-frecuentes)
12. [Registros y reportar un error](#registros-y-reportar-un-error)
---

## Instalación

**Requisitos:** Windows 10 versión 2004 (compilación 19041) o posterior, 64 bits. Recomendado: tarjeta gráfica con decodificación H.264 por hardware (cualquier NVIDIA, AMD o Intel de los últimos años).

| Opción | Cuándo usarla |
|---|---|
| **Instalador** `AirPlayWin-x.y.z-setup.exe` | Recomendado. Crea los accesos directos, la regla del Firewall de Windows y (opcional) el inicio con Windows. |
| **Portable** `AirPlayWin-x.y.z-portable.zip` | Sin instalar: descomprime y abre `AirPlayWin.exe`. Windows te pedirá permiso de red la primera vez: pulsa **Permitir**. |

Descárgalos desde [Releases](https://github.com/Nicolas723/AirPlayWin/releases/latest). Todo va incluido: no hace falta instalar .NET ni GStreamer.

> **Aviso de SmartScreen:** como el instalador todavía no está firmado digitalmente, Windows puede mostrar «Windows protegió su PC». Pulsa **Más información → Ejecutar de todas formas**.

**Carpeta de instalación:** el instalador te deja elegir la carpeta (por defecto `C:\Program Files\AirPlayWin`). Las actualizaciones silenciosas reutilizan la carpeta que elegiste.

**Desinstalar:** *Configuración de Windows → Aplicaciones → AirPlayWin → Desinstalar*. La regla del firewall se elimina sola. Tus ajustes quedan en `%APPDATA%\AirPlayWin` por si reinstalas; bórralos a mano si quieres empezar de cero.

## Primeros pasos

1. Abre AirPlayWin. Verás el nombre del receptor (por defecto **AirPlay-PC**) y «En línea · listo para recibir».
2. Conecta el iPhone/iPad y el PC a **la misma red Wi-Fi** (el PC puede ir por cable al mismo router).
3. Al cerrar la ventana, AirPlayWin **sigue funcionando en la bandeja del sistema** (junto al reloj). Para salir del todo: clic derecho en el icono → **Salir**.

Puedes cambiar el nombre en **Nombre del receptor → Guardar y reiniciar**.

## Ventana del PC y atajos de teclado

La barra superior de la ventana reúne el estado del receptor, el buscador y una barra rápida configurable. Cuando está en reposo, la zona principal muestra el nombre del receptor, el QR para el móvil y el código de vinculación. **Actividad** reúne conexiones, acciones y archivos recientes; usa su botón para plegar o volver a abrir la columna. El botón del engranaje abre **Ajustes** en un panel lateral de la ventana, no en otra ventana.

| Atajo | Acción |
|---|---|
| `Ctrl+K` | Abrir el buscador de funciones. Escribe para filtrar; usa ↑/↓ y Enter para elegir, o Esc para cerrar. El control de cada resultado permite fijarlo o quitarlo de la barra rápida. |
| `Ctrl+Alt+M` | Silenciar o activar el micrófono predeterminado de Windows desde cualquier app. |
| `F6` | Mostrar la barra flotante mientras duplicas. Incluye captura, grabación, pantalla completa, siempre encima y salir de pantalla completa; también puede aparecer al mover el cursor sobre el vídeo y se oculta tras tres segundos sin uso. |
| `F11` | Activar o salir de pantalla completa al duplicar; Esc también sale. |
| `Ctrl+R` | Iniciar o detener la grabación de la pantalla duplicada. |
| `Ctrl+S` | Guardar una captura de la pantalla duplicada. |

La barra rápida incluye inicialmente **Sonido, Micrófono, Clip 30 s, Captura y Grabar**. Abre el buscador con Ctrl+K y fija o quita comandos para personalizarla. El atajo global del micrófono puede no estar disponible si otra app ya registró esa combinación.

## Duplicar la pantalla

**En el iPhone:** abre el **Centro de control** → **Duplicar pantalla** → elige tu PC. Para dejar de duplicar, repite y toca **Detener duplicación**.

| Acción | Cómo |
|---|---|
| Pantalla completa | **F11** o el botón de la barra de título · **Esc** para salir |
| Siempre encima | Botón de la chincheta en la barra de título (aparece al duplicar) |
| Grabar | Botón de grabar o **Ctrl+R** · se guarda en `Vídeos\AirPlayWin` (MP4) |
| Captura | Botón de cámara o **Ctrl+S** · se guarda en `Imágenes\AirPlayWin` (PNG) |

- La ventana se adapta a la forma del iPhone (vertical u horizontal). Puedes desactivarlo en **Ajustes → Ajustar la ventana al iPhone**.
- Las **fotos y vídeos de la galería** también se ven así: ábrelos en la app Fotos mientras duplicas.
- Puedes grabar en cualquier momento de la sesión; la grabación siempre empieza limpia.

## Música y audio

**En el iPhone:** en cualquier app de música (Música, Spotify, YouTube Music…) toca el icono **AirPlay** y elige tu PC.

- La app muestra la carátula, el título, el artista y el progreso.
- Botones **⏮ ⏯ ⏭** para controlar la música del iPhone desde el PC.
- **Teclas multimedia** del teclado y el panel multimedia de Windows (el que aparece al subir el volumen) también la controlan.
- La barra de volumen ajusta el volumen **en el PC**. El volumen del iPhone también se aplica.
- Para elegir altavoces/auriculares concretos: **Ajustes → Salida de audio**, o desde el iPhone en la app de archivos (**Audio del PC**).

> Al pausar o cambiar de canción hay **~1–2 s de retraso**: lo impone iOS, que envía el audio por adelantado (pasa igual con un HomePod o Apple TV).

## App de archivos en el iPhone

Envía fotos, vídeos y archivos entre el iPhone y el PC, y comparte el portapapeles, sin cables ni apps de terceros.

### Instalarla (una sola vez)

1. En el PC, mira la tarjeta **Compartir archivos** y escanea el **código QR** con la cámara del iPhone.
2. Se abre Safari y aparece **«Dispositivo vinculado»**.
3. Toca **Compartir** (el cuadrado con la flecha) → **Añadir a pantalla de inicio** → **Añadir**.

Desde entonces abre **AirPlayWin** desde su icono, como una app: no hace falta volver a escanear.

### Android

Instala `AirPlayWin-1.5.0-android.apk` desde [Releases](https://github.com/Nicolas723/AirPlayWin/releases/latest). La app convierte el móvil o televisor Android en un receptor AirPlay para duplicación, música y vídeo. Con el iPhone y Android en la misma Wi-Fi, elige **AirPlayWin** en *Centro de control → Duplicar pantalla*.

La sección **Controlar PC** abre la interfaz web de AirPlayWin para enviar archivos, controlar el PC y ver su pantalla. Toca **Escanear QR de AirPlayWin** y apunta al QR que muestra la ventana de Windows. Al abrir **Ver pantalla**, el APK fija la orientación horizontal; al cerrar esa vista, restaura la orientación anterior. Permite los permisos de cámara y dispositivos cercanos cuando Android los solicite.

El APK también puede controlar el PC desde una dirección de Tailscale HTTPS. El receptor AirPlay requiere que ambos dispositivos estén en la misma red local. El contenido protegido por DRM no se puede recibir.

### Usarla

- **Enviar a:** arriba aparecen los PCs con AirPlayWin de tu red. Toca el que quieras.
- **Enviar al PC:** fotos, vídeos o cualquier archivo. Se guardan en `Descargas\AirPlayWin` del PC elegido. Puedes cancelar cada envío.
- **Portapapeles:** escribe o pega un texto y toca **Enviar al PC** (se copia en el PC), o **Traer del PC** para recibir lo que hayas copiado en el PC.
- **En el PC:** lista de archivos de esa carpeta para descargarlos. Para pasar archivos del PC al iPhone, arrástralos a la tarjeta *Compartir archivos* del PC o usa **Añadir**.

### Las pestañas: Inicio · Control · Archivos · Más

La app tiene cuatro pestañas abajo; cada una recuerda dónde te quedaste y el botón *atrás* del móvil o del navegador vuelve a la pantalla anterior.

- **Inicio:** tus accesos rápidos fijados (por defecto **Sonido, Micrófono, Clip 30 s, Captura, Bloquear y Ver pantalla**) y lo que suena en el PC. Cada acceso muestra icono, nombre y su estado en texto («Activado», «Silenciado»…), no solo por color.
- **Control:** tarjetas grandes para **Ratón y teclado**, **Ver pantalla** y **Presentación**, y debajo la botonera de **Acciones**.
- **Archivos:** **Enviar al PC**, **En el PC**, **Últimas capturas**, el portapapeles y **Explorar el PC** para recorrer sus carpetas.
- **Más:** todas las funciones (audio, ventanas, tareas, brillo, energía, estado…) agrupadas por secciones, con un **buscador** arriba.

### Buscar, fijar y editar los fijados

- **Buscar:** en **Más**, escribe en el buscador («volumen», «apagar», «mute»…). Ignora tildes y mayúsculas, y encuentra por el nombre y por palabras relacionadas. Toca un resultado para abrirlo.
- **Fijar:** en la lista de **Más**, toca la estrella de una función para fijarla en **Inicio** (o **Añadir** en Inicio para ir a Más).
- **Editar los fijados:** en **Inicio** toca **Editar**. Con las flechas cambias el orden y con la **✕** la quitas de Inicio; toca **Listo** al terminar. Si te quedas sin ninguno, vuelven los seis por defecto. Los fijados se guardan por dispositivo y por PC.
- Si en el PC está desactivado **Permitir controlar el PC**, las funciones que lo necesitan desaparecen del buscador y de Más, y sus fijados se ven deshabilitados con «Desactivado en el PC».

### Accesos rápidos

Se tocan desde **Inicio** (o desde **Más**) y actúan al instante en el PC. Los interruptores (Sonido, Micrófono, Mantener despierto) confirman el nuevo estado con un aviso («Mantener despierto: activado») y en **Más** su fila muestra el estado actual. Al principio en Inicio solo están los seis por defecto: cualquier otro (por ejemplo **Mantener despierto**) se fija con su estrella en **Más**.

- **Sonido:** silencia o activa el sonido general del PC.
- **Micrófono:** silencia o activa el micrófono predeterminado de Windows.
- **Mantener despierto:** evita que el PC se suspenda o apague la pantalla mientras esté activado. Se quita al cerrar AirPlayWin.
- **Captura:** hace una captura de la pantalla del PC.
- **Bloquear:** bloquea la sesión de Windows.
- **Clip 30 s:** guarda los últimos 30 segundos de lo que pasa en el PC (ver más abajo).

Si el PC tiene una versión anterior de AirPlayWin, los accesos con estado se muestran deshabilitados con «Actualiza AirPlayWin en ese PC»; el resto funciona.

### Clip de los últimos 30 segundos

**Clip 30 s** usa la grabación en segundo plano de la **Xbox Game Bar** de Windows (pulsa `Win+Alt+G`). Para que funcione hay que activarla una vez en el PC:

1. Abre *Configuración de Windows → Juegos → Capturas*.
2. Activa **Grabar lo que ha pasado** (grabación en segundo plano) y elige la duración.
3. Asegúrate de que la Xbox Game Bar esté habilitada.

Si no está activada, la app te avisa y ofrece **abrir Configuración → Juegos → Capturas** en el PC. Si lo está, el móvil dice **«Pedido a la Game Bar…»**: la app pulsa el atajo, pero es la Game Bar la que decide si graba. No puede grabar el escritorio ni el Explorador de archivos (solo apps y juegos), y con batería puede no grabar si la grabación en segundo plano está limitada. La confirmación real es la notificación **«Clip guardado»** y la entrada en la actividad de la ventana del PC, que solo aparecen cuando el clip existe. Los clips quedan en la carpeta de capturas de Windows (`Vídeos\Capturas`).

### Últimas capturas

En **Archivos**, la sección **Últimas capturas** lista las capturas y clips más recientes del PC (con su tamaño) para descargarlos al móvil con un toque. Requiere **Permitir controlar el PC**.

### Vincular otro PC

Si tienes AirPlayWin en varios PCs, aparecen solos en **Enviar a**. La primera vez que toques uno nuevo, la app te pedirá el **código de 6 dígitos** que ese PC muestra en *Código de vinculación* (cambia cada 2 minutos).

### Dirección fija

El PC se anuncia en la red como **`<nombre>-airplaywin.local`** (lo ves en la tarjeta *Compartir archivos*). Así el icono sigue funcionando aunque el router cambie la IP del PC.

> La app del iPhone se carga desde el PC con el que la instalaste: **ese PC tiene que estar encendido** para abrirla.

### Sonando en el PC

La tarjeta **Sonando en el PC** muestra lo que reproduce Windows (Spotify, Apple Music, YouTube en el navegador, VLC…) con su carátula y tiempo, y tiene botones de **anterior**, **reproducir/pausar** y **siguiente**. Aparece sola cuando algo suena o está en pausa en el PC.

### Audio del PC

La tarjeta **Audio del PC** cambia el sonido del PC desde el iPhone:
- **Solo AirPlayWin**: elige por dónde suena lo que envías por AirPlay (altavoces, auriculares, TV…). El resto del PC no cambia. *Igual que Windows* sigue la salida predeterminada.
- **Todo Windows**: cambia la salida predeterminada de Windows, así que afecta a todo el PC (Spotify, YouTube, juegos…).
- **Volumen** y **silencio**: el volumen general del PC.
- **Volumen por app**: un deslizador y un botón de silencio para cada programa que tiene sonido (Spotify, Discord, el navegador, juegos…), como el mezclador de volumen de Windows.

El cambio es inmediato, también con la música sonando. Si conectas unos auriculares nuevos, toca ↻ para actualizar la lista.

### Estado del PC

La tarjeta **Estado del PC** muestra en vivo el uso de **CPU** y **memoria**, la velocidad de **red** (bajada y subida), la **batería** en portátiles, cuánto tiempo lleva **encendido**, el espacio libre de cada **disco** y las apps que **más CPU** usan ahora. Solo se actualiza mientras la tarjeta está a la vista.

### Acciones (botonera)

La tarjeta **Acciones** es una botonera estilo *Stream Deck*: cada botón hace algo en el PC con un toque. Vienen algunas de ejemplo (Explorador, Descargas, Tareas, Recorte, Escritorio, Configuración, Calculadora, YouTube). Toca **Editar** para cambiarlas: toca un botón para editarlo, moverlo o borrarlo, o **＋ Añadir** para crear uno nuevo. Cada acción puede:
- **Abrir una app** (elígela de la lista del menú Inicio),
- **abrir una web** (o `ms-settings:` para la Configuración de Windows),
- **abrir una carpeta**,
- **pulsar un atajo de teclado** (`ctrl+shift+s`, `win+d`, `alt+f4`…),
- **escribir un texto** donde esté el cursor,
- **ejecutar un comando** (`cmd /c`, para usuarios avanzados).

Los botones que abren una app, una carpeta o una web muestran el **icono real** de ese programa o carpeta en Windows (las webs, el de tu navegador predeterminado), como un *Stream Deck*. En el editor, **Icono del programa (automático)** es la primera opción del icono; si prefieres otro, elige uno de la lista y se queda. Los atajos, textos y comandos usan los iconos de la app. Si el PC tiene una versión anterior de AirPlayWin, o la app o carpeta ya no existe, el botón muestra un icono genérico. Al actualizar, los emojis de las acciones guardadas se cambian una sola vez por estos iconos.

### Controlar el PC: ratón y teclado

En **Controlar el PC → Ratón y teclado** el iPhone se convierte en touchpad:
- **Un dedo**: mover el ratón · **toque**: clic · **toque con dos dedos**: clic derecho.
- **Dos dedos arrastrando**: desplazarse (scroll).
- **Toca dos veces y mantén**: arrastrar (seleccionar texto, mover ventanas).
- **Teclado**: abre el teclado del iPhone y escribe en el PC (tildes, ñ y emoji incluidos). Debajo hay teclas rápidas: Esc, Tab, flechas, Win, Copiar, Pegar, Deshacer, Alt+Tab, Escritorio y Cerrar ventana.

### Ventanas

**Controlar el PC → Ventanas** lista las ventanas abiertas del PC (como Alt+Tab). Toca una para **traerla al frente**, o usa sus botones para **minimizar**, **maximizar** o **cerrar** (si hay cambios sin guardar, la app lo pregunta en el PC).

### Archivos del PC

**Controlar el PC → Archivos** recorre todo el PC: empieza en Escritorio, Documentos, Descargas, Imágenes, Vídeos, Música y los discos. Toca una carpeta para entrar (← para volver), un archivo para **abrirlo** en el iPhone o ⬇ para **descargarlo**. **Subir aquí** envía archivos del iPhone a la carpeta en la que estés. Los archivos ocultos y del sistema no se muestran.

### Brillo y luz cálida

**Controlar el PC → Brillo** cambia el **brillo de cada monitor** que lo permita por DDC/CI (la mayoría de monitores externos; algunos lo traen desactivado en su menú; las pantallas de portátil no). El **filtro de luz cálida** tiñe todas las pantallas de un tono cálido con la intensidad que elijas, y se quita al cerrar AirPlayWin. **Luz nocturna de Windows** abre esa opción en el PC.

### Tareas

**Controlar el PC → Tareas** es un administrador de tareas: todas las apps abiertas con su **CPU** y **memoria** (agrupando sus procesos), con buscador y orden por CPU o memoria. La **✕** cierra una app que se colgó (pide confirmación). Los procesos del sistema de Windows están protegidos.

### Presentaciones

**Controlar el PC → Presentación** es un mando para PowerPoint, Google Slides o un PDF a pantalla completa: botones grandes de **Anterior** y **Siguiente**, y abajo **Empezar** (F5), **Desde aquí** (Mayús+F5), **Negro** (pantalla negra, B) y **Salir** (Esc). Arriba hay un cronómetro que empieza al pulsar *Empezar* (tócalo para reiniciarlo). La presentación tiene que estar en primer plano en el PC.

### Ver la pantalla del PC

**Controlar el PC → Ver pantalla** muestra la pantalla del PC en el móvil. Si tienes varios monitores, elige cuál arriba.
- **En directo**: elige **Fluida** para priorizar los fps, **Equilibrada** para el uso general, **Nítida** para priorizar resolución o **Máximo** para enviar a resolución nativa del monitor sin un tope artificial de fps. En Máximo, el rendimiento dependerá del PC, el móvil y la red; arriba a la derecha ves los fps reales. En el APK de Android, esta vista bloquea la orientación en horizontal y la restaura al salir.
- **Controlar**: con el directo activo, **toca** la imagen para hacer clic en ese punto, **arrastra** para arrastrar y **mantén pulsado** para el clic derecho. Para escribir, usa *Ratón y teclado*.
- **Completa**: abre una captura a máxima resolución para hacer zoom o guardarla (mantén pulsada la imagen → *Guardar en Fotos*).

Gira el iPhone en horizontal para verla más grande.

### Imágenes en el portapapeles

En **Portapapeles**, **Imagen del PC** muestra la imagen copiada en el PC (por ejemplo una captura con Win+Mayús+S): mantenla pulsada para guardarla o copiarla en el iPhone. **Imagen al PC** elige una foto del iPhone y la deja copiada en el PC, lista para pegar con **Ctrl+V**. (Las fotos HEIC necesitan la extensión *HEIF* de Windows; JPG y PNG funcionan siempre).

### Abrir enlaces en el PC

Escribe o pega un enlace en **Portapapeles** y aparecerá el botón **Abrir en el navegador del PC**: el enlace se abre en el navegador predeterminado del PC. Solo se aceptan enlaces web (http/https).

### Energía

**Controlar el PC → Energía** permite **Bloquear**, **Apagar pantalla**, **Suspender**, **Reiniciar** y **Apagar**. Arriba eliges cuándo: **Ahora** o dentro de **15 min, 30 min, 1 h o 2 h** (ideal para dormirse viendo algo). El temporizador se puede **cancelar** desde la misma hoja. Si cierras AirPlayWin, el temporizador se cancela. Suspender, reiniciar y apagar «ahora» piden confirmación.

Todo el control del PC se puede desactivar en **Ajustes → Seguridad → Permitir controlar el PC desde el iPhone**. Solo funciona en dispositivos vinculados.

> Windows no deja controlar ventanas abiertas como administrador (por ejemplo, el Administrador de tareas) a menos que AirPlayWin también se ejecute como administrador.

<a id="atajo"></a>
## Atajo de iOS: enviar desde «Compartir»

Con un Atajo, en Fotos o Archivos tocas **Compartir → Enviar al PC** y el archivo llega sin abrir AirPlayWin.

### 1. Copia los datos

En la app de archivos del iPhone, elige el PC en **Enviar a** y toca **Más → Configurar Atajo**. Verás:
- **URL**, por ejemplo `http://airplaywin-pc.local:8090/api/upload`
- **X-Token**, tu credencial para ese PC

Cada uno tiene su botón **Copiar**. Tenlos a mano para el paso 2.

### 2. Crea el Atajo

En la app **Atajos**, toca **+** y llámalo **«Enviar al PC»**.

1. Toca **ⓘ** y activa **Mostrar en hoja de compartir**. Tipos: **Imágenes**, **Contenido multimedia** y **Archivos**.
2. Añade la acción **URL** y pega la URL copiada (así el Atajo la trata siempre como dirección).
3. Añade **Repetir con cada elemento** sobre la **Entrada del atajo** (permite enviar varias fotos a la vez).
4. Dentro del bloque *Repetir*:
   1. **Obtener detalles de archivos** → **Nombre** del *Elemento de repetición*.
   2. **Obtener detalles de archivos** → **Extensión de archivo** del *Elemento de repetición*.
   3. **Texto**: inserta *Nombre*, un punto y *Extensión* (queda `Nombre.Extensión`).
   4. **Codificar URL** sobre ese *Texto* (para tildes y espacios).
   5. **Obtener contenido de URL**:
      - **URL:** toca el campo, bórralo si iOS lo rellenó solo, y elige la variable *URL* (de la acción del paso 2)
      - **Método:** `POST`
      - **Encabezados:** `X-Token` → la credencial copiada · `X-File-Name` → *Texto codificado como URL*
      - **Cuerpo de la solicitud:** **Archivo** → *Elemento de repetición*
5. Después del bloque, añade **Mostrar notificación** con «Enviado al PC ✓».

### 3. Úsalo

Selecciona fotos o archivos → **Compartir** → **Enviar al PC**. La primera vez iOS pedirá permiso para conectarse al PC: elige **Permitir siempre**.

**Consejos**
- Si prefieres JPG en vez de HEIC, añade **Convertir imagen → JPEG** al principio del bloque *Repetir*.
- Para otro PC, duplica el Atajo y cambia la URL y la credencial.
- **«No se pudo convertir de texto enriquecido (RTF) a URL»**: el campo URL de *Obtener contenido de URL* tiene texto con formato o una variable equivocada. Bórralo y pon la variable *URL* del paso 2 (o escribe la dirección a mano).
- Si revocas los dispositivos en el PC, vuelve a vincular y copia la credencial nueva.

## Usar la app fuera de casa (Tailscale)

Con **Tailscale** (gratis) la app del iPhone funciona desde cualquier sitio: es una red privada entre tus propios dispositivos, así que **el PC no queda expuesto a internet**. Lo de AirPlay (duplicar pantalla y música) sigue siendo solo en la red local.

1. En el PC: pulsa el engranaje de **Ajustes → Acceso desde fuera → Instalar Tailscale**. AirPlayWin descarga el instalador oficial, comprueba su firma, lo instala (acepta el permiso de Windows) y abre el inicio de sesión. Inicia sesión con tu cuenta (Google, Microsoft, Apple…).
2. Instala **Tailscale** en el iPhone desde la App Store e inicia sesión con **la misma cuenta**.
3. Con el iPhone ya vinculado en casa: en la app, **Más → Fuera de casa → Abrir la dirección remota**, y en Safari **Compartir → «Añadir a pantalla de inicio»**. También puedes escanear el **QR para el iPhone** de **Ajustes → Acceso desde fuera** en el PC.
4. Ese nuevo icono funciona en casa y fuera (con Tailscale activo en el iPhone).

**HTTPS (opcional):** en **Ajustes → Acceso desde fuera → Activar HTTPS** AirPlayWin se publica en `https://<tu-pc>.<tu-red>.ts.net`, solo dentro de tu red de Tailscale. Hace falta para las notificaciones en el iPhone. La primera vez Tailscale te pedirá activar HTTPS en su web (un clic).

### Notificaciones en el iPhone

Con **Más → Notificaciones** el PC te avisa en el iPhone cuando:
- **termina una descarga** del navegador en la carpeta Descargas,
- falta **1 minuto** para un temporizador de energía (apagar, suspender…),
- el PC **se enciende** (AirPlayWin arrancó con Windows),
- la **batería** de un portátil baja del 15 %.

Requisitos de iOS: **HTTPS** (en el PC, *Ajustes → Acceso desde fuera → Activar HTTPS*), la app **añadida a la pantalla de inicio** desde la dirección `https://…ts.net` y **iOS 16.4** o posterior. Luego toca **Activar** y **Enviar una prueba**. Las notificaciones viajan cifradas de extremo a extremo a través del servicio de notificaciones de Apple. **Revocar** dispositivos en el PC también las desactiva.

## Ajustes

Pulsa el engranaje de **Ajustes** en la barra superior. Se abre un panel lateral dentro de la ventana principal.

| Ajuste | Qué hace |
|---|---|
| Iniciar con Windows | El receptor queda disponible en la bandeja al encender el PC |
| Iniciar minimizado | Arranca oculto en la bandeja |
| Buscar actualizaciones | Comprueba GitHub al abrir la app y cada 6 horas; avisa en la barra de título cuando hay una versión nueva |
| Instalar actualizaciones automáticamente | (Solo versión instalada) descarga la versión nueva en segundo plano, verifica su suma SHA-256 y la instala al pulsar «Actualizar a X» o al volver a abrir la app. Windows pedirá permiso (UAC) una vez. La versión portable solo avisa y abre la página de descarga. «Buscar ahora» comprueba en el momento |
| Mostrar al duplicar | Trae la ventana al frente al empezar a duplicar |
| Ajustar la ventana al iPhone | Adapta la forma de la ventana al dispositivo |
| Salida de audio | Altavoces, auriculares o tarjeta de sonido *(se aplica al instante)* |
| Pedir PIN a dispositivos nuevos | Ver [Seguridad](#seguridad-y-privacidad) *(requiere reiniciar)* |
| Dispositivos emparejados / Acceso a archivos | Olvidar dispositivos de AirPlay o revocar los iPhone vinculados a la app de archivos |

## Seguridad y privacidad

- **Todo ocurre en tu red local.** AirPlayWin no envía nada a internet (solo consulta GitHub para buscar y descargar actualizaciones, si lo dejas activado; cada descarga se verifica con su suma SHA-256 antes de instalarse).
- **PIN de AirPlay:** con **Pedir PIN a dispositivos nuevos**, la primera vez que un iPhone se conecta, el PC muestra un código de 4 dígitos que hay que escribir en el iPhone. Después se recuerda.
- **App de archivos:** cada iPhone vinculado tiene su propia credencial; en el PC solo se guarda una huella cifrada (hash). Para quitar el acceso a todos: **Ajustes → Acceso a archivos desde el iPhone → Revocar**.
- **Código de vinculación:** cambia cada 2 minutos, sirve una sola vez y se bloquea temporalmente tras varios intentos fallidos.
- Usa redes de confianza (casa, trabajo). En redes públicas, activa el PIN.

## Solución de problemas

**El PC no aparece en el iPhone**
- Comprueba que ambos estén en la **misma red** (no la de invitados: suelen aislar a los dispositivos).
- Desactiva la VPN del iPhone o del PC.
- Reinicia AirPlayWin (bandeja → Salir y vuelve a abrirlo).

**El PC aparece pero se queda «Conectando…» y falla**
- Es el **Firewall de Windows**. Si usaste la versión portable y cerraste el aviso de red, Windows creó una regla que *bloquea* la app.
- Solución: *Inicio → Firewall de Windows Defender con seguridad avanzada → Reglas de entrada*, busca **AirPlayWin**, ábrela y elige **Permitir la conexión**. O reinstala con el instalador.

**La ventana de vídeo se ve negra**
- Actualiza el driver de la tarjeta gráfica.
- En PCs con varias GPU o pantallas virtuales (Parsec, Virtual Desktop…) AirPlayWin ya usa una ruta Direct3D 11 compatible; si persiste, abre un *issue* con tu `core.log`.

**La app de archivos del iPhone no abre / «No se puede conectar»**
- El PC con el que la instalaste debe estar **encendido** y con AirPlayWin abierto.
- Si tu red no permite nombres `.local`, abre la página con la IP que aparece al pasar el ratón sobre la dirección en el PC y añade `&stay=1` al final para quedarte en la IP.
- Si dice «Vincula este dispositivo», escanea de nuevo el QR o escribe el código de 6 dígitos.

**El Atajo falla**
- Error 401: la credencial ya no es válida (¿revocaste los dispositivos?). Vuelve a copiarla desde **Más → Configurar Atajo**.
- Revisa que el método sea **POST** y que el cuerpo sea **Archivo**, no *JSON* ni *Formulario*.

**La grabación no aparece o sale corrupta**
- Solo se puede grabar mientras se **duplica la pantalla** (no en modo música).
- Busca los vídeos en `Vídeos\AirPlayWin`.

**El audio va con retraso en modo música** — es normal (lo impone iOS). Al duplicar la pantalla, audio y vídeo van sincronizados.

## Preguntas frecuentes

**¿Puedo ver Netflix, Disney+, Crunchyroll…?** Su vídeo está protegido con DRM y solo se envía a receptores certificados por Apple. Por duplicación de pantalla, esas apps suelen mostrar el vídeo en negro a propósito.

**¿Y YouTube?** Sí, por duplicación de pantalla.

**¿Puedo adelantar la canción desde el PC?** No: iOS rechaza esa orden desde receptores AirPlay. Sí puedes pausar, saltar y cambiar el volumen.

**¿Funciona con Android?** La app web de AirPlayWin sí funciona en Android para compartir archivos y controlar el PC. La duplicación AirPlay de Android al PC no está disponible: Android no usa AirPlay.

**¿Es gratis?** Sí, y de código abierto (GPL-3.0). Sin límites de tiempo ni suscripciones.

## Registros y reportar un error

Los registros están en `%LOCALAPPDATA%\AirPlayWin\logs\`:
- `core.log` — el receptor AirPlay (conexión, vídeo, audio)
- `app.log` — la app (archivos, control remoto, ajustes)

Para reportar un error, abre un [issue](https://github.com/Nicolas723/AirPlayWin/issues) indicando tu versión de Windows y de iOS, qué estabas haciendo y adjunta esos dos archivos.
