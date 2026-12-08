using System.Globalization;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Services.Logging;

namespace Cloris.Aion2Flow.Services;

// The players' character pictures from the game's official website, for the MVP frame (the user's wish, 7 Dec 2026), by
// their character number (the server's in its top 16 bits): asked once per session each, one at a time with a pause before
// each (the twin library's, read at each request), and kept as sent for the session. Only global servers' characters, as
// the twin library looks up. While paused (not wanted: the frame's switch off, or the frame not in use) nothing more goes
// out: what's still waiting is dropped unasked, to be asked once wanted again. A picture that doesn't come stays missing
// (the frame shows the class icon); the log says why with the status or the error's kind alone, never the number, the
// address or a name.
public sealed class ProfilePictures
{
    private readonly HttpClient _http;
    private readonly Func<TimeSpan> _pause;
    private readonly Lock _gate = new();
    // Null: asked, none (yet).
    // ponytail: one picture per character asked this session (you and your party and force: tens, a few hundred at most;
    // each at most 2 MB, usually tens of KB); drop those of players on no card if that grows.
    private readonly Dictionary<long, byte[]?> _pictures = [];
    private Task _queue = Task.CompletedTask;
    private volatile bool _paused;

    public ProfilePictures(Func<TimeSpan> pause)
        : this(new HttpClient { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 2_000_000 }, pause)
    {
    }

    internal ProfilePictures(HttpClient http, Func<TimeSpan> pause)
    {
        _http = http;
        _pause = pause;
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("Aion2Heal");
    }

    // A picture came; raised off the UI thread.
    public event Action? Loaded;

    // Not wanted now (MvpViewModel): requests still waiting are dropped unasked.
    public bool Paused
    {
        get => _paused;
        set => _paused = value;
    }

    // The requests asked so far, done (for the tests).
    internal Task Pending
    {
        get
        {
            lock (_gate)
                return _queue;
        }
    }

    public byte[]? Get(long number)
    {
        lock (_gate)
            return _pictures.GetValueOrDefault(number);
    }

    public void Request(long number)
    {
        if (!PetProgress.IsCharacter(number) || DigitalTwinService.RegionOf((int)((ulong)number >> 48)) is null)
            return;

        lock (_gate)
        {
            if (_pictures.TryAdd(number, null))
                _queue = _queue.ContinueWith(_ => FetchAsync(number), TaskScheduler.Default).Unwrap();
        }
    }

    internal static string UrlOf(long number) => string.Create(CultureInfo.InvariantCulture,
        $"https://profileimg.plaync.com/game_profile_images/aion2global/images?gameServerKey={(ulong)number >> 48}&charKey={number}");

    // Never throws, so the queue goes on. Asked only while still wanted, also after the pause.
    private async Task FetchAsync(long number)
    {
        try
        {
            if (!_paused)
                await Task.Delay(_pause()).ConfigureAwait(false);
            if (_paused)
            {
                lock (_gate)
                    _pictures.Remove(number);
                return;
            }

            using var response = await _http.GetAsync(UrlOf(number)).ConfigureAwait(false);
            var picture = response.IsSuccessStatusCode ? await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false) : [];
            if (picture.Length == 0)
            {
                AppLog.Write(AppLogLevel.Info, $"A character picture didn't come: {(int)response.StatusCode}.");
                return;
            }

            lock (_gate)
                _pictures[number] = picture;
            Loaded?.Invoke();
        }
        catch (Exception ex)
        {
            AppLog.Write(AppLogLevel.Info, $"A character picture didn't come: {ex.GetType().Name}.");
        }
    }
}
