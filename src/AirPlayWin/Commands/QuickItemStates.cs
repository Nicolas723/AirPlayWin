using AirPlayWin.Services;

namespace AirPlayWin.Commands;

/// <summary>How a quick-bar button is drawn. Alert = red (muted, recording), Warning = amber (needs setup), On = a mode that is on.</summary>
public enum QuickTone { Normal, On, Alert, Warning }

/// <summary>State line and glyph of a quick-bar button. The text always says the state: colour is never the only cue.</summary>
public sealed record QuickItemState(string Text, string Glyph, QuickTone Tone);

/// <summary>What the main window knows that QuickState doesn't.</summary>
public sealed record PcWindowState(bool Mirroring, bool Recording, bool Fullscreen, bool Topmost, string RecordingTime = "");

public static class QuickItemStates
{
    // Segoe Fluent: the "off" glyphs are the struck versions of the normal ones
    private const string SoundOn = "", SoundMuted = "", MicOn = "", MicMuted = "", Stop = "";

    public static QuickItemState Describe(string id, QuickSnapshot s, PcWindowState w)
    {
        string glyph = PcCommandCatalog.All.FirstOrDefault(c => c.Id == id)?.Glyph ?? "";
        return id switch
        {
            "sound" => s.SoundMuted ? new("Silenciado", SoundMuted, QuickTone.Alert) : new("Activado", SoundOn, QuickTone.Normal),
            "mic" => !s.MicAvailable ? new("Sin micrófono", MicMuted, QuickTone.Warning)
                   : s.MicMuted ? new("Silenciado", MicMuted, QuickTone.Alert) : new("Activado", MicOn, QuickTone.Normal),
            "awake" => s.Awake ? new("Activado", glyph, QuickTone.On) : new("Desactivado", glyph, QuickTone.Normal),
            "clip" => s.Clip == ClipAvailability.Ready ? new("Win+Alt+G", glyph, QuickTone.Normal) : new("Configurar", glyph, QuickTone.Warning),
            "screenshot" => new(w.Mirroring ? "Del vídeo" : "Pantalla", glyph, QuickTone.Normal),
            "record" => w.Recording ? new(w.RecordingTime.Length > 0 ? "Grabando " + w.RecordingTime : "Grabando", Stop, QuickTone.Alert)
                      : new(w.Mirroring ? "Detenido" : "Al duplicar", glyph, QuickTone.Normal),
            "fullscreen" => w.Fullscreen ? new("Activada", glyph, QuickTone.On) : new(w.Mirroring ? "Desactivada" : "Al duplicar", glyph, QuickTone.Normal),
            "topmost" => w.Topmost ? new("Activado", "", QuickTone.On) : new("Desactivado", glyph, QuickTone.Normal),
            "lock" => new("El PC", glyph, QuickTone.Normal),
            "help" => new("Guías", glyph, QuickTone.Normal),
            "update" => new("Comprobar", glyph, QuickTone.Normal),
            _ => new("Abrir", glyph, QuickTone.Normal),
        };
    }
}
