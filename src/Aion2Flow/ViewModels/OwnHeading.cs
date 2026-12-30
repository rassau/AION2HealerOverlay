using System.Numerics;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Cloris.Aion2Flow.Capture.Streams;

namespace Cloris.Aion2Flow.ViewModels;

// Where you are and which way you're heading, for the arrows to party members (group frame) and Hidden Cubes. The game
// doesn't say where you or your camera face, so the heading is the way you went from the last place 3 m or more behind
// you (your positions come about once a second while you move, see PlayerPositions), kept while you stand. A jump faster
// than anyone moves (a teleport, the next map) leaves it unknown until you move again. With Use momentum on (off at first:
// PlayerPositions.Momentum), while you move your position runs on between fixes: at full speed for half a second, then
// slowing to a stop a second later (RunOn); with Smooth position updates as well (on at first), each new fix slides in
// instead of hopping (Locate).
internal sealed class OwnHeading
{
    private const double HeadingMinMeters = 3;
    private const double JumpMetersPerSecond = 60;
    // Also the map frame's rule for a cube's arrow up or down (MapViewModel).
    internal const double SameLevelMeters = 3;
    // Ours comes from the auras we cast and, now and then, from what the game says as it aims a skill at us, stops or moves
    // us, puts us on a map or strikes us at Ludra's Trial (PacketParseContext.FixOwnPosition). Up to 2 s old it's where we
    // are; on the move (7-25 m/s) an older one is soon 15 m and more off, so up to 10 s it's a guess (arrow and distance
    // faded), then nothing: no arrow, no range.
    private const long OwnPositionFreshMilliseconds = 2_000;
    private const long OwnPositionGuessMilliseconds = 10_000;
    // While you move the server sends your position about once a second, so the map and every distance jumped by your
    // whole step at each one (2.4 m at the median, 8.5 m in one step in ten). It runs on from the newest at the speed from
    // the one before: at full speed for OwnRunOnMilliseconds, then slowing evenly to a stop OwnRunOnSlowingMilliseconds
    // later, a second of the speed in all, so it still moves (at about half speed) when the next fix comes. Held after
    // half a second, it stood still for half of every second while you ran (the user, 4 Dec 2026). Running on longer
    // runs further past where you stopped or turned (more than 2 m at one stop in five on your auras' track, against one
    // in nine when held after half a second).
    private const long OwnRunOnMilliseconds = 500;
    private const long OwnRunOnSlowingMilliseconds = 1_000;
    // The fix before is the one we had when one at least this much newer came: an aura burst's copies of one spot (a third
    // of your fixes come under 0.1 s after the one before) never make a speed.
    private const long OwnRunOnBaseMilliseconds = 300;
    // Slower is as often a stop as a step; faster than JumpMetersPerSecond is a teleport.
    private const double OwnRunOnMinMetersPerSecond = 3;
    // Smooth position updates: a new fix's hop is spread over this long (the user, 4 Dec 2026). Adjust as measured: on
    // your auras' track your position stood still 26.7 % of the moving time instead of 42.0 %, but ran more than 2 m past
    // 28.1 % of your stops instead of 19.5 %.
    private const long GlideMilliseconds = 300;
    internal static readonly IBrush AboveBrush = new ImmutableSolidColorBrush(Color.Parse("#2E8B3A"));
    internal static readonly IBrush BelowBrush = new ImmutableSolidColorBrush(Color.Parse("#B3261E"));
    private static readonly IBrush LevelBrush = new ImmutableSolidColorBrush(Color.Parse("#1F5FBF"));
    // Degrees clockwise from north (null until you've moved), where you were when it was taken, and your last position and
    // the one before it, at least 0.3 s older.
    private double? _heading;
    private Vector3 _from;
    private PlayerPositions.Fix? _last;
    private PlayerPositions.Fix? _before;
    // What Locate showed last (null: nothing) and when, and the slide: how far off the run-on it started, and when.
    private (Vector3 Position, long At)? _shown;
    private (Vector3 Offset, long From) _glide;

    // Your position as of now (a guess when older than 2 s, none past 10 s), run on between fixes (RunOn); takes the
    // heading from it as it goes. smooth (Smooth position updates): a new fix (your dash's predicted landing too) slides
    // in from where the last read showed you onto its run-on, there GlideMilliseconds after that read, so a frame
    // reading every 0.1 s doesn't stand still at the fix; not across a jump (Track), nor after more than 2 s without a
    // fix (a loading screen: what showed was a guess), nor when nothing showed in that time (a folded map reads nothing).
    // Only for showing, as the run-on: the fixes, the heading and the freshness never see it. Use momentum off: the fix
    // as the game sent it, neither run on nor slid in.
    public (Vector3? Me, bool Guessed) Locate(int self, long now, bool smooth = false)
    {
        var shown = _shown;
        _shown = null;
        if (self <= 0 || !PlayerPositions.TryGet(self, out var fix))
            return (null, true);

        var last = _last;
        var moved = fix != last;
        var stepped = Track(fix);
        var age = now - fix.AtMilliseconds;
        if (age > OwnPositionGuessMilliseconds)
            return (null, true);
        if (!PlayerPositions.Momentum)
            return (fix.Position, age > OwnPositionFreshMilliseconds);

        var me = fix.Position + RunOn(self, now);
        if (moved)
            _glide = smooth && stepped && last is { } previous && fix.AtMilliseconds - previous.AtMilliseconds <= OwnPositionFreshMilliseconds
                && shown is { } was && now - was.At is >= 0 and <= GlideMilliseconds ? (was.Position - me, was.At) : (Vector3.Zero, now);
        me += _glide.Offset * Math.Clamp(1 - (now - _glide.From) / (float)GlideMilliseconds, 0f, 1f);
        _shown = (me, now);
        return (me, age > OwnPositionFreshMilliseconds);
    }

    // True for a new fix within reach of the last one: not the first, nor a jump faster than anyone moves.
    public bool Track(PlayerPositions.Fix fix)
    {
        if (fix == _last)
            return false;

        var last = _last;
        _last = fix;
        if (last is { } seen && fix.AtMilliseconds - seen.AtMilliseconds >= OwnRunOnBaseMilliseconds)
            _before = seen;
        if (last is not { } previous
            || Vector3.Distance(previous.Position, fix.Position) / 100 > JumpMetersPerSecond * Math.Max(1, (fix.AtMilliseconds - previous.AtMilliseconds) / 1_000d))
        {
            (_heading, _from) = (null, fix.Position);
            return false;
        }

        var (meters, bearing, rise) = PlayerPositions.Between(_from, fix.Position);
        if (meters * meters - rise * rise >= HeadingMinMeters * HeadingMinMeters)
            (_heading, _from) = (bearing, fix.Position);
        return true;
    }

    // How far you went on since your newest fix: at the speed from the fix before it (0.3-2 s older), at full speed,
    // then slowing to a stop (RunOnSeconds), on the map plane (the height held). None between looser fixes, past a halt
    // (PlayerPositions.Fix; the next fix runs on from it), under 3 or over 60 m/s, or from a fix taken before your last
    // dash landed (its predicted landing shows as it is). Only for showing: the capture never sees it, and the freshness
    // stays the fix's.
    // ponytail: no guard of its own for a map change, where your id mostly stays (129 of 135): of the 52 arrivals with a
    // fix of yours in the 2 s before, 48 came after a respawn aura on the new spot (0 m apart) and 4 faster than 60 m/s,
    // so none ran on. Hold a pair whose older fix came before the arrival if one ever does.
    private Vector3 RunOn(int self, long now)
    {
        if (_last is not { } newest || _before is not { } before || newest.Loose || newest.Halt || before.Loose ||
            newest.AtMilliseconds - before.AtMilliseconds is < OwnRunOnBaseMilliseconds or > OwnPositionFreshMilliseconds ||
            PlayerPositions.DashLandsAt(self) is { } landed && before.AtMilliseconds <= landed)
            return Vector3.Zero;

        var seconds = (newest.AtMilliseconds - before.AtMilliseconds) / 1_000f;
        var velocity = new Vector3(newest.Position.X - before.Position.X, newest.Position.Y - before.Position.Y, 0) / seconds;
        var metersPerSecond = velocity.Length() / 100;
        return metersPerSecond < OwnRunOnMinMetersPerSecond || metersPerSecond > JumpMetersPerSecond
            ? Vector3.Zero
            : velocity * RunOnSeconds(now - newest.AtMilliseconds);
    }

    // How many seconds of the pair's speed show `after` ms past the newest fix: all of them up to OwnRunOnMilliseconds,
    // then slowing evenly to a stop OwnRunOnSlowingMilliseconds later (0.5 at 0.5 s, 0.875 at 1 s, 1 from 1.5 s on).
    private static float RunOnSeconds(long after)
    {
        var ms = Math.Clamp(after, 0, OwnRunOnMilliseconds + OwnRunOnSlowingMilliseconds);
        var slowing = Math.Max(0, ms - OwnRunOnMilliseconds);
        return (ms - slowing * slowing / (2f * OwnRunOnSlowingMilliseconds)) / 1_000f;
    }

    // The 3D arrow (Arrow3D) to someone or something: as seen facing the way you're heading (none until you've moved), tipped
    // up or down as steeply as it lies above or below you, green above, red below, blue about level.
    public void Point(GroupFrameMemberRow row, double meters, double bearing, double rise)
    {
        row.ArrowYaw = _heading is { } heading ? (bearing - heading + 360) % 360 : double.NaN;
        row.ArrowPitch = Math.Atan2(rise, Math.Sqrt(Math.Max(0, meters * meters - rise * rise))) * 180 / Math.PI;
        row.ArrowBrush = rise > SameLevelMeters ? AboveBrush : rise < -SameLevelMeters ? BelowBrush : LevelBrush;
    }

    // Ours never holds just for being "in sight": the server only now and then sends our own moves, never all of them.
    public static Vector3? Fresh(int entityId, long now, long staleAfter, bool holdInSight) =>
        entityId > 0 && PlayerPositions.TryGet(entityId, out var fix) && (holdInSight && fix.InSight || now - fix.AtMilliseconds <= staleAfter) ? fix.Position : null;
}
