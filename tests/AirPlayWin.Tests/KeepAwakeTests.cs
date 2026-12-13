using System.Runtime.InteropServices;
using AirPlayWin.Services;
using Xunit;

namespace AirPlayWin.Tests;

public class KeepAwakeTests
{
    [DllImport("powrprof.dll")]
    private static extern uint CallNtPowerInformation(int level, IntPtr input, uint inputLen, out uint output, uint outputLen);

    private const int SystemExecutionState = 16;
    private const uint EsSystemRequired = 0x1, EsDisplayRequired = 0x2;

    private static uint State()
    {
        Assert.Equal(0u, CallNtPowerInformation(SystemExecutionState, IntPtr.Zero, 0, out var s, sizeof(uint)));
        return s;
    }

    [Fact] public void Set_On_HoldsSystemAndDisplay_ThenOff()
    {
        try
        {
            KeepAwake.Set(true);
            KeepAwake.Set(true);                      // idempotente: no segundo hilo
            Assert.True(KeepAwake.IsOn);
            var s = State();
            Assert.Equal(EsSystemRequired, s & EsSystemRequired);
            Assert.Equal(EsDisplayRequired, s & EsDisplayRequired);
        }
        finally { KeepAwake.Set(false); }
        Assert.False(KeepAwake.IsOn);
    }

    [Fact] public void Toggle_TwoAtOnce_EndWhereTheyStarted()
    {
        try
        {
            KeepAwake.Set(false);
            for (int i = 0; i < 10; i++)
            {
                using var go = new ManualResetEventSlim();
                var a = Task.Run(() => { go.Wait(); KeepAwake.Toggle(); });
                var b = Task.Run(() => { go.Wait(); KeepAwake.Toggle(); });
                go.Set();
                Task.WaitAll(a, b);
                Assert.False(KeepAwake.IsOn);   // on then off: both taps counted
            }
            Assert.True(KeepAwake.Toggle());
            Assert.True(KeepAwake.IsOn);
            Assert.False(KeepAwake.Toggle());
        }
        finally { KeepAwake.Set(false); }
    }

    [Fact] public void Set_Off_WhenOff_IsHarmless()
    {
        KeepAwake.Set(false);
        Assert.False(KeepAwake.IsOn);
    }
}
