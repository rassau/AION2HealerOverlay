using System.Numerics;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Tests.Support;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Tests.Services;

// Your own position as the map, the distances and the arrows read it (OwnHeading.Locate): run on between the fixes the game
// sends at the speed from the fix before (0.3-2 s older), at full speed for half a second, then slowing to a stop
// a second later, on the map plane; held between looser fixes, under 3 or over 60 m/s, across a dash of yours and past
// where the server stopped you; with Smooth position updates each new fix slides in. All of it with Use momentum on, which
// each test here turns on (PlayerPositions.Momentum; off at first, and off again after each test); off, each fix shows as
// sent. Made-up entities 7901-7914, one per test (never PlayerPositions.Clear(): classes outside the collection use it);
// each fix read at its own ms (Fix), as a frame does.
[Collection(CaptureStoresCollection.Name)]
public sealed class OwnHeadingTests : IDisposable
{
    private const long T = 1_000_000;
    private static readonly Vector3 P = new(61_250, -107_008, 4_120);

    public OwnHeadingTests() => PlayerPositions.Momentum = true;

    public void Dispose() => PlayerPositions.Momentum = false;

    // Use momentum off: A at t, B 5 m east a second later, then C 4 m south of B a second after that, each read with Smooth
    // position updates on. Each shows as sent, at once and later (on, B would run on 2.5 m by T + 1,500 and C slide in from
    // there), fresh and faded by its age as before, and the heading still comes from the fixes: south, the way C went.
    // Turned on again, the same fixes run on: C 2 m on south half a second later.
    [Fact]
    public void Without_Momentum_Each_Fix_Shows_As_The_Game_Sent_It()
    {
        PlayerPositions.Momentum = false;
        var heading = new OwnHeading();
        var b = P + new Vector3(500, 0, 0);
        var c = b + new Vector3(0, 400, 0);
        Fix(heading, 7914, P, T, smooth: true);
        Assert.Equal<(Vector3?, bool)>((b, false), Fix(heading, 7914, b, T + 1_000, smooth: true));
        Assert.Equal<(Vector3?, bool)>((b, false), heading.Locate(7914, T + 1_500, smooth: true));
        Assert.Equal<(Vector3?, bool)>((b, false), heading.Locate(7914, T + 1_950, smooth: true));
        Assert.Equal<(Vector3?, bool)>((c, false), Fix(heading, 7914, c, T + 2_000, smooth: true));
        Assert.Equal<(Vector3?, bool)>((c, false), heading.Locate(7914, T + 2_150, smooth: true));
        Assert.Equal<(Vector3?, bool)>((c, true), heading.Locate(7914, T + 4_001, smooth: true));
        var row = new GroupFrameMemberRow(1);
        heading.Point(row, 10, 0, 0);
        Assert.Equal(180d, Math.Round(row.ArrowYaw, 6));

        PlayerPositions.Momentum = true;
        Assert.Equal(c + new Vector3(0, 200, 0), heading.Locate(7914, T + 2_500, smooth: true).Me);
    }

    // A at t, B 5 m east and 1 m up a second later: from B on it runs on east at 5 m/s, the height held, at full speed
    // for half a second, then slowing to a stop a second later (still moving when the next fix would come, 5 m in all);
    // faded past 2 s by B's age, gone past 10 s. A member's position (Fresh) never runs on.
    [Fact]
    public void Runs_On_At_The_Speed_Of_The_Last_Two_Fixes_Then_Slows_To_A_Stop()
    {
        var heading = new OwnHeading();
        var b = P + new Vector3(500, 0, 100);
        Fix(heading, 7901, P, T);
        Assert.Equal<(Vector3?, bool)>((b, false), Fix(heading, 7901, b, T + 1_000));
        Assert.Equal<(Vector3?, bool)>((b + new Vector3(125, 0, 0), false), heading.Locate(7901, T + 1_250));
        Assert.Equal<(Vector3?, bool)>((b + new Vector3(250, 0, 0), false), heading.Locate(7901, T + 1_500));
        Assert.Equal<(Vector3?, bool)>((b + new Vector3(359.375f, 0, 0), false), heading.Locate(7901, T + 1_750));
        Assert.Equal<(Vector3?, bool)>((b + new Vector3(437.5f, 0, 0), false), heading.Locate(7901, T + 2_000));
        Assert.Equal<(Vector3?, bool)>((b + new Vector3(500, 0, 0), false), heading.Locate(7901, T + 2_500));
        Assert.Equal<(Vector3?, bool)>((b + new Vector3(500, 0, 0), true), heading.Locate(7901, T + 3_001));
        Assert.Equal<(Vector3?, bool)>((null, true), heading.Locate(7901, T + 11_001));
        Assert.Equal(b, OwnHeading.Fresh(7901, T + 1_500, 2_000, holdInSight: false));
    }

    // No clear movement, no run-on: 2.9 m/s (as often a stop), 61 m/s (a teleport), 5 m/s but more than 2 s apart, and an
    // aura burst's copies of one spot on their own.
    [Theory]
    [InlineData(7902, 290, 1_000L, 500L)]
    [InlineData(7903, 6_100, 1_000L, 500L)]
    [InlineData(7904, 1_000, 2_001L, 500L)]
    [InlineData(7905, 0, 100L, 300L)]
    public void Holds_Without_Clear_Movement(int id, int east, long apart, long after)
    {
        var heading = new OwnHeading();
        var b = P + new Vector3(east, 0, 0);
        Fix(heading, id, P, T);
        Fix(heading, id, b, T + apart);
        Assert.Equal(b, heading.Locate(id, T + apart + after).Me);
    }

    // The fix before is the last one at least 300 ms older: a copy of B 50 ms after it keeps A as the one before, so it runs
    // on at 500 cm over 1,050 ms, not at 0 over 50 ms.
    [Fact]
    public void The_Fix_Before_Is_At_Least_300_ms_Older()
    {
        var heading = new OwnHeading();
        var b = P + new Vector3(500, 0, 0);
        Fix(heading, 7906, P, T);
        Fix(heading, 7906, b, T + 1_000);
        Fix(heading, 7906, b, T + 1_050);
        var me = heading.Locate(7906, T + 1_550).Me!.Value;
        Assert.Equal(b.X + 238.1, me.X, 0.1);
        Assert.Equal((b.Y, b.Z), (me.Y, me.Z));
    }

    // Never from a looser fix: B (loose, kept as A is 2 s old) before C holds C; D a second after C runs on.
    [Fact]
    public void Never_From_A_Looser_Fix()
    {
        var heading = new OwnHeading();
        var b = P + new Vector3(0, 800, 0);
        Fix(heading, 7907, P, T);
        Fix(heading, 7907, b, T + 2_000, loose: true);
        Assert.True(PlayerPositions.TryGet(7907, out var kept) && kept.Loose);
        var c = b + new Vector3(500, 0, 0);
        Fix(heading, 7907, c, T + 3_000);
        Assert.Equal(c, heading.Locate(7907, T + 3_500).Me);
        var d = c + new Vector3(500, 0, 0);
        Fix(heading, 7907, d, T + 4_000);
        Assert.Equal(d + new Vector3(250, 0, 0), heading.Locate(7907, T + 4_500).Me);
    }

    // Never across a dash of yours: its predicted landing (PlayerPositions.Dashed) shows as it is, half a second on too
    // (without the guard it would run on 1.9 m), and the landing fix C runs on from neither; the pair after it does.
    [Fact]
    public void Never_Across_A_Dash()
    {
        var heading = new OwnHeading();
        var b = P + new Vector3(500, 0, 0);
        Fix(heading, 7908, P, T);
        Fix(heading, 7908, b, T + 1_000);
        PlayerPositions.Dashed(7908, new Vector2(1, 0), 7.0, T + 1_100);
        Assert.Equal(b + new Vector3(700, 0, 0), heading.Locate(7908, T + 1_100).Me);
        Assert.Equal(b + new Vector3(700, 0, 0), heading.Locate(7908, T + 1_700).Me);
        var c = b + new Vector3(690, 0, 0);
        Fix(heading, 7908, c, T + 1_900);
        Assert.Equal(c, heading.Locate(7908, T + 2_300).Me);
        var d = c + new Vector3(500, 0, 0);
        Fix(heading, 7908, d, T + 2_900);
        Assert.Equal(d + new Vector3(150, 0, 0), heading.Locate(7908, T + 3_200).Me);
    }

    // Never past where the server stopped you (a halt, 7909): after A and B 5 m on, the stop C 2 m further 0.4 s later
    // holds C (it would run on 2.5 m); the next fix D runs on from C.
    [Fact]
    public void Never_Past_Where_The_Server_Stopped_You()
    {
        var heading = new OwnHeading();
        var b = P + new Vector3(500, 0, 0);
        var c = b + new Vector3(200, 0, 0);
        Fix(heading, 7909, P, T);
        Fix(heading, 7909, b, T + 1_000);
        PlayerPositions.UpdateEntity(7909, c, T + 1_400, halt: true);
        Assert.Equal(c, heading.Locate(7909, T + 1_900).Me);
        var d = c + new Vector3(500, 0, 0);
        Fix(heading, 7909, d, T + 2_400);
        Assert.Equal(d + new Vector3(125, 0, 0), heading.Locate(7909, T + 2_650).Me);
    }

    // Smooth position updates: a new fix's hop becomes a slide from where you showed, there 300 ms later. A at t, B 5 m east
    // a second later; a frame right before C shows B + 4.375 m (run on from B at 5 m/s); C, where you stopped (at B again),
    // comes in that ms: off, you hop back to C at once; on, you show where you were, half way back 150 ms later and at C
    // 300 ms later. The heading comes from the fixes alone: east either way, though the slide goes 4.375 m west.
    [Fact]
    public void Smooth_Position_Updates_Slide_Into_A_New_Fix_Over_300_ms()
    {
        var (gliding, hopping) = (new OwnHeading(), new OwnHeading());
        var b = P + new Vector3(500, 0, 0);
        var c = b;
        Read(T, P);
        Read(T + 1_000, b);
        var ranOn = b + new Vector3(437.5f, 0, 0);
        Assert.Equal<(Vector3?, Vector3?)>((ranOn, ranOn), Read(T + 2_000));
        Assert.Equal<(Vector3?, Vector3?)>((ranOn, c), Read(T + 2_000, c));
        Assert.Equal<(Vector3?, Vector3?)>((c + new Vector3(218.75f, 0, 0), c), Read(T + 2_150));
        Assert.Equal<(Vector3?, Vector3?)>((c, c), Read(T + 2_300));
        var (glided, hopped) = (new GroupFrameMemberRow(1), new GroupFrameMemberRow(2));
        gliding.Point(glided, 10, 0, 0);
        hopping.Point(hopped, 10, 0, 0);
        Assert.Equal((270d, 270d), (Math.Round(glided.ArrowYaw, 6), Math.Round(hopped.ArrowYaw, 6)));

        // Both read the same fixes in the same ms, as two frames do.
        (Vector3? Gliding, Vector3? Hopping) Read(long at, Vector3? fix = null)
        {
            if (fix is { } position)
                PlayerPositions.UpdateEntity(7910, position, at);
            return (gliding.Locate(7910, at, smooth: true).Me, hopping.Locate(7910, at).Me);
        }
    }

    // No slide across a jump faster than 60 m/s (a teleport, the next map): with a frame at T + 1,900 showing you run on
    // past B, D, 61 m on from B a second after it, shows at once; nor from what showed more than 300 ms before (a folded
    // map reads nothing): E, 2 m on from D and read only a second after it, shows at once.
    [Fact]
    public void Smooth_Position_Updates_Never_Slide_Across_A_Jump_Or_From_Long_Ago()
    {
        var heading = new OwnHeading();
        var b = P + new Vector3(500, 0, 0);
        var d = b + new Vector3(6_100, 0, 0);
        var e = d + new Vector3(0, 200, 0);
        Assert.Equal(P, Fix(heading, 7911, P, T, smooth: true).Me);
        Fix(heading, 7911, b, T + 1_000, smooth: true);
        Assert.NotEqual(b, heading.Locate(7911, T + 1_900, smooth: true).Me);
        Assert.Equal(d, Fix(heading, 7911, d, T + 2_000, smooth: true).Me);
        Assert.Equal(e, Fix(heading, 7911, e, T + 3_000, smooth: true).Me);
    }

    // The slide counts from the read that showed where it starts, as a frame reading every 0.1 s (Players in sight,
    // the map's tenths) sees it: a read at T + 2,000 shows B + 4.375 m, C (you stopped at B) comes at T + 2,050, and
    // the next read, 150 ms after that one, is half way back already instead of standing still; at C at T + 2,300.
    [Fact]
    public void Smooth_Position_Updates_Slide_From_The_Last_Read_Without_Standing_Still()
    {
        var heading = new OwnHeading();
        var b = P + new Vector3(500, 0, 0);
        Fix(heading, 7912, P, T, smooth: true);
        Fix(heading, 7912, b, T + 1_000, smooth: true);
        Assert.Equal(b + new Vector3(437.5f, 0, 0), heading.Locate(7912, T + 2_000, smooth: true).Me);
        PlayerPositions.UpdateEntity(7912, b, T + 2_050);
        Assert.Equal(b + new Vector3(218.75f, 0, 0), heading.Locate(7912, T + 2_150, smooth: true).Me);
        Assert.Equal(b, heading.Locate(7912, T + 2_300, smooth: true).Me);
    }

    // Nor after more than 2 s without a fix (a loading screen, where the spot shown was a guess): F, 25 m on from B and 3 s
    // after it (slower than 60 m/s, so no jump for Track), shows at once though a frame showed you 100 ms before it.
    [Fact]
    public void Smooth_Position_Updates_Never_Slide_After_A_Loading_Screen()
    {
        var heading = new OwnHeading();
        var b = P + new Vector3(500, 0, 0);
        var f = b + new Vector3(2_500, 0, 0);
        Fix(heading, 7913, P, T, smooth: true);
        Fix(heading, 7913, b, T + 1_000, smooth: true);
        Assert.NotNull(heading.Locate(7913, T + 3_900, smooth: true).Me);
        Assert.Equal(f, Fix(heading, 7913, f, T + 4_000, smooth: true).Me);
    }

    // A fix as the capture keeps it, read as a frame does right then: without the read, OwnHeading never sees it.
    private static (Vector3? Me, bool Guessed) Fix(OwnHeading heading, int id, Vector3 position, long at, bool loose = false, bool smooth = false)
    {
        PlayerPositions.UpdateEntity(id, position, at, loose);
        return heading.Locate(id, at, smooth);
    }
}
