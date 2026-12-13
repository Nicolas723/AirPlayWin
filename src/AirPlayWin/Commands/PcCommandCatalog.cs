namespace AirPlayWin.Commands;

/// <summary>Comando del PC para la paleta Ctrl+K y la barra rápida. La ejecución se resuelve por id en MainWindow.</summary>
public sealed record PcCommand(string Id, string Title, string Subtitle, string Glyph, string[] Keywords, bool HasState);

public static class PcCommandCatalog
{
    public static IReadOnlyList<PcCommand> All { get; } = new PcCommand[]
    {
        new("sound", "Sonido", "Silenciar o activar el sonido del PC", "\uE767",
            new[] { "mute", "silenciar", "volumen", "volume", "audio", "sonido" }, true),
        new("mic", "Micrófono", "Silenciar o activar el micrófono", "\uE720",
            new[] { "mute", "silenciar", "microfono", "microphone", "mic", "voz" }, true),
        new("awake", "Mantener despierto", "Evita que el PC se suspenda", "\uE706",
            new[] { "awake", "despierto", "suspender", "sleep", "insomnio", "pantalla" }, true),
        new("clip", "Clip 30 s", "Guarda los últimos 30 segundos", "\uE714",
            new[] { "clip", "replay", "ultimos", "segundos", "guardar" }, false),
        new("clip-settings", "Ajustes de captura", "Duración y carpeta de los clips", "\uE713",
            new[] { "clip", "captura", "capture", "ajustes", "carpeta", "duracion" }, false),
        new("screenshot", "Captura", "Captura de pantalla del PC", "\uE722",
            new[] { "screenshot", "captura", "pantallazo", "foto", "imagen" }, false),
        new("record", "Grabar", "Empezar o parar la grabación", "\uE7C8",
            new[] { "record", "grabar", "grabacion", "video", "parar" }, true),
        new("lock", "Bloquear", "Bloquear el PC", "\uE72E",
            new[] { "lock", "bloquear", "bloqueo", "seguridad", "sesion" }, false),
        new("fullscreen", "Pantalla completa", "Entrar o salir de pantalla completa", "\uE740",
            new[] { "fullscreen", "completa", "maximizar", "video", "espejo" }, true),
        new("topmost", "Siempre encima", "Mantener la ventana por encima de las demás", "\uE718",
            new[] { "topmost", "encima", "anclar", "fijar", "always", "top" }, true),
        new("settings", "Ajustes", "Abrir los ajustes de la app", "\uE713",
            new[] { "settings", "ajustes", "configuracion", "opciones", "preferencias" }, false),
        new("share-folder", "Carpeta compartida", "Abrir la carpeta de archivos compartidos", "\uE8B7",
            new[] { "folder", "carpeta", "archivos", "files", "compartir", "share" }, false),
        new("help", "Ayuda", "Cómo usar AirPlayWin", "\uE897",
            new[] { "help", "ayuda", "soporte", "como", "guia" }, false),
        new("update", "Buscar actualizaciones", "Comprobar si hay una versión nueva", "\uE896",
            new[] { "update", "actualizar", "actualizacion", "version", "nueva", "upgrade" }, false),
    };
}
