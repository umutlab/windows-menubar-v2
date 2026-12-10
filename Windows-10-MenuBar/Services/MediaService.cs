using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;
using Windows_10_MenuBar.Helpers;
using Windows_10_MenuBar.Models;

namespace Windows_10_MenuBar.Services;

public class MediaService : IDisposable
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _session;
    private DispatcherTimer? _positionTimer;
    private Dispatcher? _ui;
    private string _title = "";
    private string _artist = "";
    private ImageSource? _thumbnail;
    private int _readVersion;
    private bool _disposed;

    public event Action<MediaInfo>? MediaChanged;

    // ── Init ─────────────────────────────────────────────────────────────────

    public async Task InitAsync()
    {
        // SMTC olayları arka plan thread'inden gelir; tüm durum UI thread'inde tutulur
        _ui = Dispatcher.CurrentDispatcher;
        _positionTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _positionTimer.Tick += (_, _) => Publish();

        try
        {
            _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            if (_manager == null || _disposed) return;

            _manager.CurrentSessionChanged += OnSessionChanged;
            SetSession(_manager.GetCurrentSession());
        }
        catch { }
    }

    public void Dispose()
    {
        _disposed = true;
        _positionTimer?.Stop();
        if (_manager != null) _manager.CurrentSessionChanged -= OnSessionChanged;
        Detach();
        _session = null;
    }

    // ── Commands ─────────────────────────────────────────────────────────────

    public async Task PreviousAsync()  { try { if (_session != null) await _session.TrySkipPreviousAsync();    } catch { } }
    public async Task PlayPauseAsync() { try { if (_session != null) await _session.TryTogglePlayPauseAsync(); } catch { } }
    public async Task NextAsync()      { try { if (_session != null) await _session.TrySkipNextAsync();         } catch { } }

    // ── Session management ────────────────────────────────────────────────────

    private void OnSessionChanged(
        GlobalSystemMediaTransportControlsSessionManager manager, CurrentSessionChangedEventArgs _)
        => _ui?.InvokeAsync(() => SetSession(manager.GetCurrentSession()));

    private void Detach()
    {
        if (_session == null) return;
        try
        {
            _session.MediaPropertiesChanged    -= OnPropertiesChanged;
            _session.PlaybackInfoChanged       -= OnPlaybackChanged;
            _session.TimelinePropertiesChanged -= OnTimelineChanged;
        }
        catch { }
    }

    private void SetSession(GlobalSystemMediaTransportControlsSession? session)
    {
        if (_disposed) return;
        Detach();
        _session = session;
        _title = _artist = "";
        _thumbnail = null;

        if (session == null)
        {
            // Oturum tamamen kapandıysa paneli temizle
            _positionTimer?.Stop();
            MediaChanged?.Invoke(new MediaInfo());
            return;
        }

        session.MediaPropertiesChanged    += OnPropertiesChanged;
        session.PlaybackInfoChanged       += OnPlaybackChanged;
        session.TimelinePropertiesChanged += OnTimelineChanged;
        _ = ReadPropertiesAsync(session);
        _positionTimer?.Start();
    }

    private void OnPropertiesChanged(GlobalSystemMediaTransportControlsSession s, MediaPropertiesChangedEventArgs _)
        => _ui?.InvokeAsync(() => ReadPropertiesAsync(s));

    private void OnPlaybackChanged(GlobalSystemMediaTransportControlsSession s, PlaybackInfoChangedEventArgs _)
        => _ui?.InvokeAsync(Publish);

    private void OnTimelineChanged(GlobalSystemMediaTransportControlsSession s, TimelinePropertiesChangedEventArgs _)
        => _ui?.InvokeAsync(Publish);

    // ── YouTube title parsing ────────────────────────────────────────────────

    private static (string Artist, string Title)? ParseYouTubeTitle(string fullTitle)
    {
        if (string.IsNullOrWhiteSpace(fullTitle))
            return null;

        // Temizle: başındaki/sonundaki boşluklar
        fullTitle = fullTitle.Trim();

        // Yaygın ayırıcılar: " - ", " | ", " – " (en dash)
        string[] separators = { " - ", " – ", " — ", " | " };
        
        foreach (var sep in separators)
        {
            int index = fullTitle.IndexOf(sep, StringComparison.Ordinal);
            if (index > 0 && index < fullTitle.Length - sep.Length)
            {
                string artist = fullTitle.Substring(0, index).Trim();
                string title = fullTitle.Substring(index + sep.Length).Trim();
                
                // Bazı YouTube başlıkları "(Official Video)", "[Official]" gibi içerir, temizle
                title = CleanYouTubeTitle(title);
                
                // Çok kısa artist/title'ları atla
                if (artist.Length > 1 && title.Length > 1)
                {
                    return (artist, title);
                }
            }
        }

        return null;
    }

    private static string CleanYouTubeTitle(string title)
    {
        // Yaygın YouTube eklentilerini temizle
        string[] patterns = 
        {
            "(Official Video)",
            "(Official Music Video)",
            "(Official Audio)",
            "(Lyric Video)",
            "(Lyrics)",
            "[Official Video]",
            "[Official Music Video]",
            "[Official Audio]",
            "[Lyric Video]",
            "[Lyrics]",
            "(Official)",
            "[Official]",
            "(Audio)",
            "[Audio]",
            "(Video)",
            "[Video]",
            "(HD)",
            "[HD]",
            "(4K)",
            "[4K]"
        };

        foreach (var pattern in patterns)
        {
            // Case-insensitive replace
            int index = title.IndexOf(pattern, StringComparison.OrdinalIgnoreCase);
            if (index >= 0)
            {
                title = title.Remove(index, pattern.Length).Trim();
            }
        }

        return title;
    }

    // ── Read ─────────────────────────────────────────────────────────────────

    private async Task ReadPropertiesAsync(GlobalSystemMediaTransportControlsSession session)
    {
        int version = ++_readVersion;
        try
        {
            var props = await session.TryGetMediaPropertiesAsync();
            ImageSource? thumbnail = null;
            if (!string.IsNullOrEmpty(props.Title) && props.Thumbnail != null)
                thumbnail = await LoadThumbnailAsync(props.Thumbnail);

            // bu arada oturum değiştiyse veya daha yeni bir okuma başladıysa sonucu at
            if (_disposed || session != _session || version != _readVersion) return;

            var artist = props.Artist;
            var title  = props.Title;

            // YouTube: Artist boş, başlık "Sanatçı - Şarkı" biçiminde
            if (string.IsNullOrWhiteSpace(artist) && ParseYouTubeTitle(title) is { } parsed)
                (artist, title) = parsed;

            _artist    = artist;
            _title     = title;
            _thumbnail = thumbnail;
            Publish();
        }
        catch { }
    }

    private void Publish()
    {
        if (_session == null) return;
        try
        {
            bool isPlaying = _session.GetPlaybackInfo().PlaybackStatus ==
                             GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var timeline = _session.GetTimelineProperties();
            var duration = timeline.EndTime - timeline.StartTime;

            MediaChanged?.Invoke(new MediaInfo
            {
                Title     = _title,
                Artist    = _artist,
                IsPlaying = isPlaying,
                Thumbnail = _thumbnail,
                Position  = PlaybackClock.Estimate(
                    timeline.Position - timeline.StartTime, timeline.LastUpdatedTime,
                    isPlaying, duration, DateTimeOffset.Now),
                Duration  = duration,
            });
        }
        catch { }
    }

    // ── Thumbnail loader ─────────────────────────────────────────────────────

    /// <summary>
    /// SMTC thumbnail stream'ini WPF ImageSource'a dönüştürür.
    /// Spotify, YouTube Music, tarayıcı video oynatıcıları dahil tüm SMTC
    /// kaynaklarından çalışır — ayrı Spotify API gerekmez.
    /// </summary>
    private static async Task<ImageSource?> LoadThumbnailAsync(
        Windows.Storage.Streams.IRandomAccessStreamReference streamRef)
    {
        try
        {
            using var stream = await streamRef.OpenReadAsync();
            using var dotnetStream = stream.AsStreamForRead();

            // UI thread'e geçmeden önce byte'a oku
            var bytes = new byte[stream.Size];
            await dotnetStream.ReadExactlyAsync(bytes, 0, bytes.Length);

            // BitmapImage UI thread'de oluşturulmalı
            BitmapImage? bmp = null;
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
            {
                bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.StreamSource  = new MemoryStream(bytes);
                bmp.CacheOption   = BitmapCacheOption.OnLoad;
                bmp.DecodePixelHeight = 24; // bar yüksekliğiyle orantılı küçük boyut
                bmp.EndInit();
                bmp.Freeze(); // cross-thread erişim için
            });

            return bmp;
        }
        catch { return null; }
    }
}
