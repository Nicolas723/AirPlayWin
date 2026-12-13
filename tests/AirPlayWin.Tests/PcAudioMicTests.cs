using AirPlayWin.Services;
using Xunit;

namespace AirPlayWin.Tests;

public class PcAudioMicTests
{
    [Fact] public void Mic_RoundTrip_KeepsState()
    {
        var (available, muted) = PcAudio.GetMic();
        if (!available) return;                       // equipo sin micrófono
        Assert.True(PcAudio.SetMicMuted(muted));      // reaplica el mismo valor: no cambia nada audible
        Assert.Equal(muted, PcAudio.GetMic().Muted);
    }
}
