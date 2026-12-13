using System;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using AirPlayWin.Controls;
using Xunit;

namespace AirPlayWin.Tests;

public class MirrorToolbarWindowTests
{
    /// <summary>Runs the body on an STA thread with the app's theme loaded (the bar's XAML uses its resources).</summary>
    private static void OnUiThread(Action body)
    {
        Exception? error = null;
        var t = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary
                        { Source = new Uri("pack://application:,,,/AirPlayWin;component/Themes/Theme.xaml") });
                body();
            }
            catch (Exception ex) { error = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error is not null) throw new Exception("test body failed", error);
    }

    private static void Flush() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    [Fact]
    public void Closing_the_bar_on_its_own_only_hides_it_so_it_can_be_shown_again()
    {
        OnUiThread(() =>
        {
            var bar = new MirrorToolbar { Left = -2000, Top = -2000 };
            bool? left = null;
            bar.LeaveRequested += hide => { left = hide; bar.Hide(); };
            bar.Show();

            bar.Close();   // Alt+F4 / WM_CLOSE with the keyboard in the bar
            Flush();

            Assert.True(left);   // handed back to the owner like Esc
            Assert.False(bar.IsVisible);
            Assert.NotEqual(IntPtr.Zero, new WindowInteropHelper(bar).Handle);
            bar.Show();          // would throw InvalidOperationException on a closed window
            Assert.True(bar.IsVisible);

            bool closed = false;
            bar.Closed += (_, _) => closed = true;
            bar.AllowClose = true;   // the owner closes for real
            bar.Close();
            Assert.True(closed);
        });
    }
}
