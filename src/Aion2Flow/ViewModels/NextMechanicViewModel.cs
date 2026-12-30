using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Services;

namespace Cloris.Aion2Flow.ViewModels;

// What the frame "Next mechanic" shows of a boss fight. Next: what the boss casts now or casts next, and when it lands;
// Left: how much of the time to that is left, 1 to 0. Then: the one after it; or Or: what else Next may be, while it's only
// likely. Last: what landed last, and what it did to you.
internal readonly record struct NextMechanic(NextMechanic.Line? Next, double Left, NextMechanic.Line? Then, string? Or, string? Last, long LastDamage)
{
    // Tenths of a second until it lands.
    public readonly record struct Line(string Name, int Tenths, BossScript.Certainty Certainty);
}

// The frame "Next mechanic" (build 154, the user's wish, 28 Dec 2026; NextMechanicWindow), read at each step of its window's
// clock: which mechanic the boss casts or casts next, and which one just landed. It takes the bosses' casts since the last
// step (BossCasts), keeps a BossScript per boss fought and remembers each fight once it's over, so a boss the overlay
// doesn't know is known by his second pull; his attacks go into the settings' list as they come up. It shows only the
// attacks ticked there, by their names there (build 156). With "Show what comes next" off in the settings (none: it's on)
// it tells only what the server does; with "Show only what to do" on, only that part of each name but the last one's (build
// 157).
internal sealed class NextMechanicViewModel(WinDivertCaptureService captureService, BossMechanics mechanics, SettingsFlyoutViewModel? settings = null)
{
    // A boss who casts nothing for this long isn't fought any more, as where the file's fights were cut (also where his HP was
    // back at full, as in Take). Some pause for up to 28 s in the middle of a fight (Bargott).
    private const long OverAfterMilliseconds = 30_000;
    // A fight shorter than this many mechanics says nothing.
    private const int RememberedFrom = 6;
    private readonly List<BossCasts.Cast> _casts = [];
    private readonly Dictionary<int, BossScript> _fights = [];
    private readonly List<(int Key, long At, int Damage)> _hits = [];
    // What stands in the first row, since when and when it lands. The same one landing a second later or more is the next of
    // its kind (Ludra's waves).
    private (int Key, long Since, long At) _next;

    // Null: no boss fight, or nothing to say about it yet.
    public NextMechanic? Shown { get; private set; }

    public void ProcessUiFrame()
    {
        if (captureService.IsDriverActive)
            ProcessUiFrame(captureService.CaptureNow.ToUnixTimeMilliseconds());
        else
            Clear();
    }

    // now: the capture clock's, which stamps the casts.
    internal void ProcessUiFrame(long now)
    {
        BossCasts.Take(_casts);
        foreach (var cast in _casts)
            Take(cast);
        End(fight => now - fight.Value.LastAt >= OverAfterMilliseconds);
        // All of a fight's stay: with few attacks ticked, the last one to land may stand there for minutes.
        if (_fights.Count == 0)
            _hits.RemoveAll(hit => now - hit.At > OverAfterMilliseconds);
        // Of several bosses the one whose mechanic lands first, else the one whose last landed last.
        var forecast = settings?.NextMechanicForecast != false;
        var rows = _fights.Values.Select(fight => fight.Read(now, forecast)).Where(static rows => rows is not { Next: null, Last: null })
            .OrderBy(static rows => rows.Next?.At ?? long.MaxValue).ThenByDescending(static rows => rows.Last?.At).Cast<BossScript.Rows?>().FirstOrDefault();
        Shown = rows is { } read ? Tell(read, now) : null;
    }

    private void Clear()
    {
        BossCasts.Take(_casts);
        _fights.Clear();
        _hits.Clear();
        Shown = null;
    }

    private void End(Func<KeyValuePair<int, BossScript>, bool> over)
    {
        foreach (var (entityId, fight) in _fights.Where(over).ToArray())
        {
            _fights.Remove(entityId);
            if (fight.Steps is { Length: >= RememberedFrom } steps)
                mechanics.Remember(fight.Boss, steps);
        }
    }

    private void Take(BossCasts.Cast cast)
    {
        if (cast.Step == BossCasts.Step.HitsYou)
        {
            _hits.Add((mechanics.KeyOf(cast.Skill), cast.AtMilliseconds, cast.Value));
            return;
        }

        if (cast.Step == BossCasts.Step.Gone)
        {
            End(fight => cast.EntityId == 0 || cast.EntityId == fight.Key);
            foreach (var going in _fights.Values)
                going.Gone(cast.EntityId);
            return;
        }

        // He opens a mechanic with his HP back at full: he was reset, and this is the next pull. Not without his code: his max HP
        // is lost with it when the scene starts anew in the middle of a fight, and what he has left counts as full.
        if (cast is { IsBoss: true, NpcCode: not 0, HpPercent: >= 99, Step: not BossCasts.Step.Stops } && mechanics.OpenedBy(cast.Skill) is not null)
            End(fight => fight.Key == cast.EntityId && fight.Value.HpPercent < 95);

        // A helper's cast is his who's being fought.
        if (!_fights.TryGetValue(cast.EntityId, out var fight))
        {
            if (cast.IsBoss)
                _fights[cast.EntityId] = fight = new BossScript(mechanics, cast.NpcCode);
            else
                fight = _fights.Values.MaxBy(static fight => fight.LastAt);
        }

        if (fight is null)
            return;

        // The boss whose code was lost with the scene (above) is still the one the fight began with.
        if (mechanics.OpenedBy(cast.Skill) is { } key)
            mechanics.Meet(cast is { IsBoss: true, NpcCode: not 0 } ? cast.NpcCode : fight.Boss, captureService.Scene.Owner.Boundary.CurrentMapId, key, cast.Step == BossCasts.Step.Begins ? cast.Value : 0);
        // A helper's cast comes with the helper's own HP.
        var hpPercent = cast.IsBoss ? cast.HpPercent : fight.HpPercent;
        switch (cast.Step)
        {
            case BossCasts.Step.Begins:
                fight.Cast(cast.Skill, cast.EntityId, cast.AtMilliseconds + cast.Value, hpPercent, wentOff: false);
                break;
            case BossCasts.Step.GoesOff:
                fight.Cast(cast.Skill, cast.EntityId, cast.AtMilliseconds, hpPercent, wentOff: true);
                break;
            case BossCasts.Step.Stops:
                fight.Stop(cast.Skill);
                break;
        }
    }

    private NextMechanic Tell(BossScript.Rows rows, long now)
    {
        _next = rows.Next is { } next ? (next.Key, next.Key == _next.Key && next.At < _next.At + 1_000 ? _next.Since : now, next.At) : default;

        // What else it may be isn't worth a word if it reads the same.
        var first = Line(rows.Next);
        return new NextMechanic(first, rows.Next is { } coming && coming.At > now ? Math.Clamp((coming.At - now) / (double)(coming.At - _next.Since), 0, 1) : 0,
            Line(rows.Then), rows.Or is { } or && Name(or) is var other && other != first?.Name ? other : null,
            // Always the whole name: there's nothing left to do about it, and "last: jump twice" would read like a next step.
            rows.Last is { } last ? mechanics.Name(last.Key) : null, rows.Last is { } landed ? Damage(landed) : 0);

        string Name(int key) => settings?.NextMechanicToDoOnly == true ? mechanics.ToDo(key) : mechanics.Name(key);

        NextMechanic.Line? Line(BossScript.Coming? mechanic) =>
            mechanic is { } it ? new NextMechanic.Line(Name(it.Key), (int)Math.Ceiling((it.At - now) / 100d), it.Certainty) : null;

        // What it did to you since it went off (a hit comes at once at the earliest, give or take a moment).
        long Damage(BossScript.Coming mechanic) =>
            _hits.Where(hit => mechanics.AreAlike(hit.Key, mechanic.Key) && hit.At >= mechanic.At - mechanics.LandsAfter(mechanic.Key) - 300).Sum(static hit => (long)hit.Damage);
    }
}
