namespace Cloris.Aion2Flow.Tests.Services;

// An exception on the UI thread (Program; the crash of 10 Dec 2026) no longer ends the overlay, up to 3 within a minute.
// The guard itself needs the app's dispatcher and windows, so only its count runs here.
public sealed class UiThreadExceptionTests
{
    // 3 within a minute of the first go on, a 4th in it ends the overlay; one a moment past that minute is the first of
    // the next.
    [Fact]
    public void The_Overlay_Goes_On_After_3_Exceptions_Within_A_Minute()
    {
        var (since, count) = (0L, 0);
        bool At(long now) => Program.UiThreadGoesOn(ref since, ref count, now);

        Assert.Equal((true, true, true, false), (At(100_000), At(100_500), At(160_000), At(160_000)));
        (since, count) = (0L, 0);
        Assert.Equal((true, true, true, true), (At(100_000), At(100_500), At(160_000), At(160_001)));
    }
}
