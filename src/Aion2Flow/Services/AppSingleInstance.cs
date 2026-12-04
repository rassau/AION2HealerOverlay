namespace Cloris.Aion2Flow.Services;

internal sealed class AppSingleInstance : IDisposable
{
    private const string DefaultMutexName = @"Global\Cloris.Aion2Flow.SingleInstance";
    private readonly Mutex? _mutex;
    // A later start's knock on the running overlay (OnSecondStart): an event of this Windows session only (the mutex is
    // global), so a start in another session knocks on nothing. Made by whichever start comes first, so a knock while the
    // first is still starting waits for it; gone with its last handle, so an overlay that crashed leaves none behind.
    private readonly EventWaitHandle? _secondStart;
    private RegisteredWaitHandle? _listening;

    private AppSingleInstance(Mutex? mutex, bool isPrimary, EventWaitHandle? secondStart = null)
    {
        _mutex = mutex;
        IsPrimary = isPrimary;
        _secondStart = secondStart;
    }

    public bool IsPrimary { get; }

    public static AppSingleInstance TryAcquire() => TryAcquire(DefaultMutexName);

    internal static AppSingleInstance TryAcquire(string mutexName)
    {
        var secondStart = OpenSecondStart(mutexName);
        try
        {
            var mutex = new Mutex(false, mutexName, out var createdNew);
            if (createdNew)
                return new AppSingleInstance(mutex, true, secondStart);

            mutex.Dispose();
        }
        catch (UnauthorizedAccessException)
        {
        }

        // Not the first: it knocks, and the running overlay shows its meter (Program.ShowMeterOnSecondStart).
        secondStart?.Set();
        secondStart?.Dispose();
        return new AppSingleInstance(null, false);
    }

    // The running overlay: the callback on a pool thread at every later start, until Dispose; a knock from before this call
    // comes at once. Auto-reset: one callback per knock, or one for knocks close together.
    public void OnSecondStart(Action callback)
    {
        if (_secondStart is not null)
            _listening = ThreadPool.RegisterWaitForSingleObject(_secondStart, (_, _) => callback(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    public void Dispose()
    {
        _listening?.Unregister(null);
        _secondStart?.Dispose();
        _mutex?.Dispose();
    }

    // ponytail: the knock is a convenience; a name taken by another kind of object, or one this start may not open, leaves
    // it out and the overlay runs as before.
    private static EventWaitHandle? OpenSecondStart(string mutexName)
    {
        try
        {
            return new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\{mutexName[(mutexName.LastIndexOf('\\') + 1)..]}.SecondStart");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or WaitHandleCannotBeOpenedException)
        {
            return null;
        }
    }
}
