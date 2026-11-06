using Windows.Media;
using Windows.Media.Playback;
using Windows.Storage.Streams;

namespace AirPlayWin.Services;

/// <summary>
/// Windows System Media Transport Controls integration: shows the iPhone's track (title, artist,
/// cover, progress) in the Windows media flyout / lock screen and maps the keyboard media keys
/// (play/pause, next, previous) to DACP commands.
/// Uses a MediaPlayer purely as the SMTC host (its own command manager is disabled).
/// </summary>
public sealed class MediaControls : IDisposable
{
    public enum Button { PlayPause, Next, Previous }

    private readonly MediaPlayer _player = new();
    private readonly SystemMediaTransportControls _smtc;
    private string _title = "", _artist = "", _album = "";
    private byte[]? _cover;

    /// <summary>Raised on a thread-pool thread when a media key / flyout button is pressed.</summary>
    public event Action<Button>? ButtonPressed;

    public MediaControls()
    {
        _player.CommandManager.IsEnabled = false;
        _smtc = _player.SystemMediaTransportControls;
        _smtc.IsEnabled = false;
        _smtc.IsPlayEnabled = _smtc.IsPauseEnabled = true;
        _smtc.IsNextEnabled = _smtc.IsPreviousEnabled = true;
        _smtc.ButtonPressed += (_, e) =>
        {
            switch (e.Button)
            {
                case SystemMediaTransportControlsButton.Play:
                case SystemMediaTransportControlsButton.Pause:
                    ButtonPressed?.Invoke(Button.PlayPause); break;
                case SystemMediaTransportControlsButton.Next:
                    ButtonPressed?.Invoke(Button.Next); break;
                case SystemMediaTransportControlsButton.Previous:
                    ButtonPressed?.Invoke(Button.Previous); break;
            }
        };
    }

    public void SetTrack(string title, string artist, string album)
    {
        _title = title; _artist = artist; _album = album;
        Publish();
    }

    public void SetCover(byte[]? image)
    {
        _cover = image;
        Publish();
    }

    public void SetPlaying(bool playing)
    {
        _smtc.IsEnabled = true;
        _smtc.PlaybackStatus = playing ? MediaPlaybackStatus.Playing : MediaPlaybackStatus.Paused;
    }

    public void SetTimeline(double position, double duration)
    {
        if (duration <= 0) return;
        _smtc.UpdateTimelineProperties(new SystemMediaTransportControlsTimelineProperties
        {
            StartTime = TimeSpan.Zero,
            MinSeekTime = TimeSpan.Zero,
            Position = TimeSpan.FromSeconds(Math.Clamp(position, 0, duration)),
            MaxSeekTime = TimeSpan.FromSeconds(duration),
            EndTime = TimeSpan.FromSeconds(duration),
        });
    }

    /// <summary>Hide from the Windows flyout (iPhone disconnected).</summary>
    public void Clear()
    {
        _title = _artist = _album = "";
        _cover = null;
        _smtc.DisplayUpdater.ClearAll();
        _smtc.DisplayUpdater.Update();
        _smtc.PlaybackStatus = MediaPlaybackStatus.Closed;
        _smtc.IsEnabled = false;
    }

    private void Publish()
    {
        try
        {
            var u = _smtc.DisplayUpdater;
            u.Type = MediaPlaybackType.Music;
            u.MusicProperties.Title = string.IsNullOrWhiteSpace(_title) ? "AirPlay" : _title;
            u.MusicProperties.Artist = _artist;
            u.MusicProperties.AlbumTitle = _album;
            if (_cover is { Length: > 0 })
            {
                var stream = new InMemoryRandomAccessStream();
                using (var w = new DataWriter(stream.GetOutputStreamAt(0)))
                {
                    w.WriteBytes(_cover);
                    w.StoreAsync().AsTask().Wait(1000);
                    w.FlushAsync().AsTask().Wait(1000);
                    w.DetachStream();
                }
                u.Thumbnail = RandomAccessStreamReference.CreateFromStream(stream);
            }
            else
            {
                u.Thumbnail = null;
            }
            _smtc.IsEnabled = true;
            u.Update();
        }
        catch (Exception ex)
        {
            AppLog.Write("SMTC update failed: " + ex.Message);
        }
    }

    public void Dispose()
    {
        try { Clear(); } catch { }
        _player.Dispose();
    }
}
