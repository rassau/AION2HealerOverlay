using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Model;

namespace Cloris.Aion2Flow.SceneRuntime.Stores;

// One death of the local player: what hit them between the window's start (DeathRecapTracker) and the 0 HP update. Times in
// Unix ms.
public sealed record DeathRecap(
    long Sequence,                   // +1 per death the tracker resolves
    long DiedAtMilliseconds,         // the 0 HP update
    long WindowStartMilliseconds,    // the window read: the last full HP, or the seconds asked for before the death
    long? RespawnedAtMilliseconds,   // the first HP > 0 after it, null until then
    long MaxHp,
    long TotalDamage,                // every counted hit in the window, players and NPCs
    IReadOnlyList<DeathRecapPlayer> Players);  // by Damage, highest first (tie: earlier first hit)

// A player and their summons; the name, class (from their spawn, else their skills) and server as known when first read.
public sealed record DeathRecapPlayer(
    int EntityId, string Nickname, CharacterClass? Class, int OriginServerId,
    long Damage,
    IReadOnlyList<DeathRecapSkill> Skills,     // by Damage, highest first; all of them
    IReadOnlyList<DeathRecapDebuff> Debuffs);  // by FirstAtMilliseconds

// A skill as the meter's rows group a player's skills (by base skill); SkillCode: the code to name it by.
public readonly record struct DeathRecapSkill(int SkillCode, long Damage, int Hits, long FirstAtMilliseconds);

// The auras one skill of the player's opened on the local player: SkillCode the caster's skill (name and tip go by it),
// EffectCode the first open's effect (generic ones such as 100000201 have no name), the highest Level (1: none) and the
// longest duration.
public readonly record struct DeathRecapDebuff(int SkillCode, int EffectCode, int Level, long DurationMilliseconds, long FirstAtMilliseconds, int Count);

// The local player's latest death, for the PvP death recap: who took their HP off since it was last full (at most the minute
// before the death) or in the last seconds before it, never from before they last came back, with which skills, and the
// debuffs those players opened on them. DomainEventApplier feeds it the canonical damage on the player from anyone else
// (before shields, as the meter counts it; DoT ticks by their caster), the player's own HP updates (0x008D; party status
// runs stale) and the auras others open on them. Walked in journal order once a flush is complete, as KillTracker does: a
// hit counts up to the HP left, an HP update sets that, so the killing blow's overkill doesn't count, nor anything after the
// 0 HP update. In two PvP recordings (1 Dec 2026) the killing batch's hits came before its 0 HP update (Snare Shot 1,440
// counted 1,103, Hunter's Soul 1,226 nothing) and 5 hits worth 6,104 after it. Back from a death is the next HP update above
// 0: a teleport sends the same arrival packets, but no 0 HP. The death keeps the hits and debuff opens of its last minute
// since the player came back, and when the HP was last full; the recap is built for the window asked for when read (the
// setting can change while it shows). A debuff counts when it was on them at some time in the window, so one put on just
// before a heal to full HP still does; when it ended comes from its result (run out, cleansed, the death), else from its
// duration.
// ponytail: the latest death only, no history; the recap is built (players, names) when first read for a window and kept
// until the next death or another window. A player who only put debuffs on them isn't listed; list such players too if one
// turns out to matter. A renewal that kept a debuff on past its duration without a result is missed for a window that
// starts after that duration. The window goes by time: a hit walked just before the full HP update, in the same millisecond,
// counts too (a shield took it whole, or a heal came with it); compare ordinals should that ever matter.
internal sealed class DeathRecapTracker
{
    // Hits no HP update followed within this long are walked without one.
    private const long SettleMilliseconds = 1_000;
    // How far back from the death the window reaches at most.
    private const long WindowMilliseconds = 60_000;

    private readonly List<Entry> _entries = [];
    // The walked hits (as counted) of the last minute since the player last came back.
    private readonly Queue<Entry> _hits = [];
    // The aura opens on the player in the last minute, each with when it ended if its result came.
    private readonly List<(Entry Open, long? EndedAt)> _debuffs = [];
    private long _latestObservedAtMilliseconds;
    private long? _left;
    private long? _maxHp;
    private long _peakHp;
    private bool _dead;
    // When the HP was last full, or the player came back from a death: where a recap since full HP starts.
    private long _fullAtMilliseconds;
    // When the player last came back from a death: the death ended every aura from before.
    private long _backAtMilliseconds;
    private long _deaths;
    private Death? _death;
    // The recap read last, and the window it was built for.
    private DeathRecap? _recap;
    private int _recapWindowSeconds;

    // The player's latest HP update as it came in (null: none yet), so a frame can tell a respawn a new scene saw.
    public long? LatestHp { get; private set; }

    public void ObserveHit(int sourceId, int skillCode, long amount, long ordinal, long observedAtMilliseconds) =>
        Observe(new Entry(EntryKind.Hit, ordinal, observedAtMilliseconds, sourceId, skillCode, amount));

    // maxHp: the latest known (0x008D sends it only when it changes), null if none.
    public void ObserveHp(long hp, long? maxHp, long ordinal, long observedAtMilliseconds)
    {
        LatestHp = hp;
        Observe(new Entry(EntryKind.Hp, ordinal, observedAtMilliseconds, 0, 0, hp, MaxHp: maxHp ?? 0));
    }

    // level: the caster's level of the skill (1: none); instance: the aura's on the player (0: not known), for its end.
    public void ObserveDebuff(int casterId, int skillCode, int effectCode, int level, long durationMilliseconds, long ordinal, long observedAtMilliseconds,
        int instance = 0) =>
        Observe(new Entry(EntryKind.Debuff, ordinal, observedAtMilliseconds, casterId, skillCode, durationMilliseconds, effectCode, level, Instance: instance));

    // An aura on the player ended (its 0x2C38 result); any aura, the ones no debuff opened are passed over.
    public void ObserveDebuffEnd(int instance, long ordinal, long observedAtMilliseconds) =>
        Observe(new Entry(EntryKind.DebuffEnd, ordinal, observedAtMilliseconds, 0, 0, 0, Instance: instance));

    public void Resolve()
    {
        _entries.Sort(static (left, right) => left.Ordinal.CompareTo(right.Ordinal));
        var walked = _entries.FindLastIndex(static entry => entry.Kind == EntryKind.Hp) + 1;
        var settleBefore = _latestObservedAtMilliseconds - SettleMilliseconds;
        while (walked < _entries.Count && _entries[walked].ObservedAtMilliseconds < settleBefore)
            walked++;

        for (var i = 0; i < walked; i++)
            Walk(_entries[i]);
        _entries.RemoveRange(0, walked);
    }

    // The latest death's recap (null: none), its times counted from sceneStartedMilliseconds (Unix ms). windowSeconds: the
    // damage of the last that many seconds before the death, 0 since the HP was last full; playerOf: whose a source's hits and
    // auras are (0: an NPC's, which count in the total only); describe: a player's name, class and server, read then (the
    // attackers stay in sight until about a second after the respawn).
    public DeathRecap? Read(long sceneStartedMilliseconds, int windowSeconds, Func<int, int> playerOf,
        Func<int, (string Nickname, CharacterClass? Class, int OriginServerId)> describe)
    {
        if (_death is not { } death)
            return null;

        if (_recap?.Sequence != death.Sequence || _recapWindowSeconds != windowSeconds)
            (_recap, _recapWindowSeconds) = (Build(death, windowSeconds, sceneStartedMilliseconds, playerOf, describe), windowSeconds);
        else if (_recap.RespawnedAtMilliseconds is null && death.RespawnedAtMilliseconds is long respawnedAt)
            _recap = _recap with { RespawnedAtMilliseconds = sceneStartedMilliseconds + respawnedAt };
        return _recap;
    }

    // While the player is alive (false and nothing while dead): the damage on them in the recap's window ending now (ms from
    // the scene's start), the last windowSeconds or since the HP was last full (0), never from before they came back nor
    // more than a minute; per player (playerOf, as Read) into `into`, and in all, NPCs' too. The walked hits only, about a
    // second late at most (Resolve). By time here: the hits are trimmed to the minute only when another one comes.
    public bool ReadLive(long now, int windowSeconds, Func<int, int> playerOf, Dictionary<int, long> into, out long total)
    {
        into.Clear();
        total = 0;
        if (_dead)
            return false;

        var start = Math.Max(Math.Max(_backAtMilliseconds, now - WindowMilliseconds), windowSeconds > 0 ? now - windowSeconds * 1_000L : _fullAtMilliseconds);
        foreach (var hit in _hits)
        {
            if (hit.ObservedAtMilliseconds < start)
                continue;

            total += hit.Amount;
            if (playerOf(hit.SourceId) is > 0 and var playerId)
                into[playerId] = into.GetValueOrDefault(playerId) + hit.Amount;
        }

        return true;
    }

    private void Observe(Entry entry)
    {
        _entries.Add(entry);
        _latestObservedAtMilliseconds = Math.Max(_latestObservedAtMilliseconds, entry.ObservedAtMilliseconds);
    }

    private void Walk(Entry entry)
    {
        var at = entry.ObservedAtMilliseconds;
        switch (entry.Kind)
        {
            case EntryKind.Debuff:
                _debuffs.RemoveAll(debuff => debuff.Open.ObservedAtMilliseconds < at - WindowMilliseconds);
                _debuffs.Add((entry, null));
                return;
            case EntryKind.DebuffEnd:
                var ended = entry.Instance > 0 ? _debuffs.FindLastIndex(debuff => debuff.Open.Instance == entry.Instance && debuff.EndedAt is null) : -1;
                if (ended >= 0)
                    _debuffs[ended] = (_debuffs[ended].Open, at);
                return;
            case EntryKind.Hit:
                if (_dead)
                    return;

                entry = entry with { Amount = _left is long left ? Math.Min(entry.Amount, left) : entry.Amount };
                _left -= entry.Amount;
                if (entry.Amount <= 0)
                    return;

                _hits.Enqueue(entry);
                while (_hits.Peek().ObservedAtMilliseconds < at - WindowMilliseconds)
                    _hits.Dequeue();
                return;
        }

        var hp = entry.Amount;
        // A 0 with nothing walked before it, no HP update and no hit, is no death: a boss pull started while the player lay
        // dead begins with their 0 (SceneLiveReadModel.SeedPlayersHp). A burst's one HP update, the 0 after its hits, is.
        if (hp == 0 && !_dead && (_left is not null || _hits.Count > 0))
        {
            // What any window can take: the last minute since the player came back. The max from before: the death's own
            // updates take the buffs' share off it (27,122 to 25,276).
            var since = Math.Max(_backAtMilliseconds, at - WindowMilliseconds);
            _death = new Death(++_deaths, at, Math.Max(_fullAtMilliseconds, since), _backAtMilliseconds, _maxHp ?? (entry.MaxHp > 0 ? entry.MaxHp : _peakHp),
                [.. _hits.Where(hit => hit.ObservedAtMilliseconds >= since)], [.. _debuffs.Where(debuff => debuff.Open.ObservedAtMilliseconds >= since)],
                RespawnedAtMilliseconds: null);
            _hits.Clear();
            _debuffs.Clear();
        }

        var back = hp > 0 && _dead;
        if (back)
            _backAtMilliseconds = at;
        if (back && _death is { RespawnedAtMilliseconds: null } died)
            _death = died with { RespawnedAtMilliseconds = at };

        _dead = hp == 0;
        _left = hp;
        if (entry.MaxHp > 0)
            _maxHp = entry.MaxHp;
        _peakHp = Math.Max(_peakHp, hp);
        // Full HP (by the max known, else the most HP seen), and back from a death: a recap since full HP starts there.
        if (back || hp > 0 && hp >= (_maxHp ?? _peakHp))
            _fullAtMilliseconds = at;
    }

    // The window: since the HP was last full (windowSeconds 0), else the seconds before the death, never from before the
    // player came back; its hits, and the debuffs that were on the player at some time in it.
    private static DeathRecap Build(Death death, int windowSeconds, long started, Func<int, int> playerOf,
        Func<int, (string Nickname, CharacterClass? Class, int OriginServerId)> describe)
    {
        var start = windowSeconds > 0 ? Math.Max(death.BackAtMilliseconds, death.DiedAtMilliseconds - windowSeconds * 1_000L) : death.FullAtMilliseconds;
        Entry[] window =
        [
            .. death.Hits.Where(hit => hit.ObservedAtMilliseconds >= start),
            .. death.Debuffs.Where(debuff => (debuff.EndedAt ?? debuff.Open.ObservedAtMilliseconds + debuff.Open.Amount) >= start).Select(static debuff => debuff.Open),
        ];
        // Stable sorts: a tie keeps the order of the first hit (entries are in journal order).
        var players = window
            .Select(entry => (Entry: entry, PlayerId: playerOf(entry.SourceId)))
            .Where(static part => part.PlayerId > 0)
            .GroupBy(static part => part.PlayerId, static part => part.Entry)
            .Select(entries =>
            {
                DeathRecapSkill[] skills = [.. entries.Where(static entry => entry.Kind == EntryKind.Hit)
                    .GroupBy(static hit => CombatResourceRegistry.ResolveBaseSkillIdForCode(hit.SkillCode))
                    .Select(hits => new DeathRecapSkill(NameCodeOf(hits.Key, hits.First().SkillCode), hits.Sum(static hit => hit.Amount), hits.Count(),
                        started + hits.First().ObservedAtMilliseconds))
                    .OrderByDescending(static skill => skill.Damage)];
                DeathRecapDebuff[] debuffs = [.. entries.Where(static entry => entry.Kind == EntryKind.Debuff)
                    .GroupBy(static open => open.SkillCode)
                    .Select(opens => new DeathRecapDebuff(opens.Key, opens.First().EffectCode, opens.Max(static open => open.Level),
                        opens.Max(static open => open.Amount), started + opens.First().ObservedAtMilliseconds, opens.Count()))
                    .OrderBy(static debuff => debuff.FirstAtMilliseconds)];
                var (nickname, characterClass, originServerId) = describe(entries.Key);
                return new DeathRecapPlayer(entries.Key, nickname, characterClass, originServerId, skills.Sum(static skill => skill.Damage), skills, debuffs);
            })
            .Where(static player => player.Damage > 0)
            .OrderByDescending(static player => player.Damage)
            .ThenBy(static player => player.Skills.Min(static skill => skill.FirstAtMilliseconds));
        return new DeathRecap(death.Sequence, started + death.DiedAtMilliseconds, started + start,
            started + death.RespawnedAtMilliseconds, death.MaxHp, window.Where(static entry => entry.Kind == EntryKind.Hit).Sum(static hit => hit.Amount),
            [.. players]);
    }

    // As the meter names a row (SkillDetailRowBuilder.ResolveSkillBaseProjection): by its base skill if the game data names
    // that, else by the hit's own code.
    private static int NameCodeOf(int baseSkillId, int skillCode) =>
        baseSkillId == skillCode || CombatResourceRegistry.SkillDisplayMap.Contains(baseSkillId) ? baseSkillId : skillCode;

    private enum EntryKind : byte
    {
        Hit,
        Hp,
        Debuff,
        DebuffEnd
    }

    // Amount: a hit's damage, the HP an update reads, an aura's duration (ms). Instance: an aura's on the player.
    private readonly record struct Entry(EntryKind Kind, long Ordinal, long ObservedAtMilliseconds, int SourceId, int SkillCode, long Amount, int EffectCode = 0,
        int Level = 0, long MaxHp = 0, int Instance = 0);

    // Its times from the scene's start: the hits and debuff opens (with their ends) of its last minute since the player came
    // back (BackAt), and when the HP was last full in it (FullAt; that minute's start if never).
    private sealed record Death(long Sequence, long DiedAtMilliseconds, long FullAtMilliseconds, long BackAtMilliseconds, long MaxHp, Entry[] Hits,
        (Entry Open, long? EndedAt)[] Debuffs, long? RespawnedAtMilliseconds);
}
