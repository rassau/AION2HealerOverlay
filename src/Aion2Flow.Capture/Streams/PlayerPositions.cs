using System.Buffers.Binary;
using System.Numerics;
using Cloris.Aion2Flow.Protocol.Combat;
using Cloris.Aion2Flow.Protocol.Readers;

namespace Cloris.Aion2Flow.Capture.Streams;

// Where players are, for the group frame; group members' also go into the journal, once a second at most (see
// PacketParseContext.JournalPosition), for buff ranges and the history. In a group, the other members of your party come
// every ~2 s from 0x1C92 wherever they are (dungeons, battlefields, the Abyss and town alike; never you: 0 of 90,201
// frames in 66 recordings), under their character id. The party list (0x0092) and the members' details (0x2292) say
// whose that is, but both come when the group changes, not at a map change, so a member's spawn (0x4536) does too: it
// holds their character id (GroupLeaves makes them a member by it). In sight is what we see ourselves: a player's
// spawn says where they came into sight, their moves (walking, running, gliding, blinking: see ParseMovePacket) come
// about once a second on a steady run and every 100-150 ms in fast flight, with their speed in between (Moving), and
// none while they stand still, until they leave sight (0x4736). Anyone who opens an aura (0x2A38) tells where they
// stand, and its renewals (0x2B38) where they stood a moment to some seconds before. Where we are ourselves comes from
// our auras and, now and then, from skills aimed at us, the square of Ludra's Trial that strikes us, where the server
// stops or moves us and where a map change puts us (PacketParseContext.FixOwnPosition); our own moves never put us in
// sight.
// Stealth doesn't take a player out of what the server sends: their moves and their auras' positions keep coming (19 of
// 22 enemy stealths in the Abyss recordings had moves), only the game hides them. So the overlay never shows a player in
// stealth: what shows other players (the list, the map, their damage, whom they aim at) reads them only through
// CopyInSight, which leaves out everyone whose stealth runs; TryGet is for the user's and the group's own positions.
// Units are cm; x points east, y south, z up.
internal static class PlayerPositions
{
    // InSight: they're in sight, so they still stand there, however old the position. Loose: a looser fix of your own
    // position (PacketParseContext.FixOwnPosition), a few metres off at times. Halt: where the server stopped you or a
    // square of Ludra's Trial strikes you, so your position never runs on past it (OwnHeading).
    public readonly record struct Fix(Vector3 Position, long AtMilliseconds, bool InSight = false, bool Loose = false, bool Halt = false);

    // A player in sight as CopyInSight gives them: where they are, whom their last aimed skill went at (0: no one), and for
    // the map and Players in sight whether they left your party or force (GroupLeaves.Mark sets it; CopyInSight leaves it
    // false).
    public readonly record struct Seen(int EntityId, Vector3 Position, int AimedAt, bool LeftGroup = false);

    private const int MaxEntities = 512;
    private const int MaxOutOfSight = 1_024;
    private const long PruneAgeMilliseconds = 60_000;
    private const int MaxStealth = 256;
    private const int MaxStealthStarts = 32;
    // A stealth whose end (0x2C38) doesn't come shows its player again this long after its duration: one end came 1.25 s
    // after it.
    private const long StealthMarginMilliseconds = 2_000;
    // The aimed skill that ends a stealth comes before its end (0x2C38): 0-36 ms before it in 28 of 28 attacks out of
    // stealth in the recordings. One cast while hidden counts once a stealth's end follows within this long.
    private const long PendingAimMilliseconds = 100;
    // A looser fix of your own position counts once your last exact one is this old: OwnHeading's "where you are" (the
    // capture can't see its constant), so it never comes between the points of an exact track (your auras: 93 % of the
    // fight time).
    private const long ExactHoldsMilliseconds = 2_000;
    // A speed frame's unit, and how long a mark moves on past one (Moving), about the time to the next: fitted, adjust as
    // measured (0.15 s left a mark 0.7 m off at the end of a gap of 0.75 s or more in big Abyss fights, 0.3 s 1.1 m).
    private const float SpeedCentimetresPerSecondPerUnit = 10;
    private const long RunOnMilliseconds = 150;
    // Your dash (Dashed) lands this long after its cast, as fitted on 2,523 dashes; your exact positions up to
    // DashStartMilliseconds after the cast are where it started (its own auras come in the cast's ms or a little later).
    private const long DashLandingMilliseconds = 450;
    private const long DashStartMilliseconds = 50;
    private static readonly Lock Gate = new();
    private static readonly Dictionary<long, Fix> ByCharacter = [];
    private static readonly Dictionary<int, long> CharacterOfEntity = [];
    private static readonly Dictionary<int, Fix> ByEntity = [];
    // Players in sight, where we last saw them; they leave it with 0x4736 or our next map.
    private static readonly Dictionary<int, Fix> InSight = [];
    // Players in sight whose spawn had no position the overlay could read (a layout not seen yet): their first move tells.
    private static readonly HashSet<int> InSightWithoutPosition = [];
    // Players who left our sight since, so farther than ~45 m.
    private static readonly HashSet<int> OutOfSight = [];
    // Stealth auras running, by (entity, instance): until when that player stays hidden (capture clock, Unix ms).
    private static readonly Dictionary<(int Entity, int Instance), long> Stealth = [];
    // Players in sight: whom their last aimed skill went at, until their target changes, they leave sight or die.
    private static readonly Dictionary<int, int> Aims = [];
    // Players in sight in stealth: the last aimed skill they cast while hidden, its target and when, shown nowhere until
    // their stealth's end makes it their aim (AuraEnded).
    private static readonly Dictionary<int, (int Target, long At)> PendingAims = [];
    // Players we could see in sight going into stealth, the newest last, for the stealth note.
    private static readonly List<(long Sequence, int EntityId)> StealthStarts = [];
    private static readonly HashSet<int> Hidden = [];
    private static long _stealthSequence;
    // Players in sight moving on between their positions (Moving): where their mark was at their last speed frame, then,
    // and that speed (cm/s on the map plane). Their next position ends it.
    private static readonly Dictionary<int, (Vector2 From, long At, Vector2 Velocity)> Running = [];
    // The open windows that show players in sight (ShowsSight): speeds are kept only while there is one.
    private static readonly HashSet<object> SightShownBy = [];
    // Your last dash (Dashed): whose, where it takes you (cm), its cast, where it started (null until an exact position of
    // yours says) and whether your first exact position at or after its landing came.
    private static (int EntityId, Vector3 Offset, long At, Vector3? Start, bool Landed) _dash;
    private static bool _momentum;
    private static bool _smoothPlayerMovement = true;

    // Use momentum (Settings → Map and → General; the settings window sets it, also at load; off at first, as the setting),
    // only about your own position: only while it's on does TryGet predict your dash's landing, and OwnHeading runs your
    // position on and glides it. Off, every position of yours shown is one the game sent. Other players have their own
    // switch (SmoothPlayerMovement).
    public static bool Momentum
    {
        get => Volatile.Read(ref _momentum);
        set => Volatile.Write(ref _momentum, value);
    }

    // Smooth player movement (Settings → Map and → General; the settings window sets it, also at load; on at first, as the
    // setting), whatever Use momentum is: only while it's on does Moving keep the speeds of players in sight (turned off,
    // those kept go), so off, they show only where the game sent them.
    public static bool SmoothPlayerMovement
    {
        get => Volatile.Read(ref _smoothPlayerMovement);
        set
        {
            lock (Gate)
            {
                _smoothPlayerMovement = value;
                if (!value)
                    Running.Clear();
            }
        }
    }

    public static void UpdateCharacter(long characterId, Vector3 position, long atMilliseconds)
    {
        lock (Gate)
            ByCharacter[characterId] = new Fix(position, atMilliseconds);
    }

    // The entities tied to a character: its current one, and older ones from before a map change.
    public static int[] EntitiesOf(long characterId)
    {
        lock (Gate)
            return [.. CharacterOfEntity.Where(link => link.Value == characterId).Select(static link => link.Key)];
    }

    public static void LinkCharacter(long characterId, int entityId)
    {
        if (characterId == 0 || entityId <= 0)
            return;

        lock (Gate)
            CharacterOfEntity[entityId] = characterId;
    }

    // A player came into sight (0x4536), standing where it says. When their spawn holds the id of a character 0x1C92
    // reported within the last minute (the party now), those positions are theirs too.
    // ponytail: a spawn before that character's first 0x1C92 ties nothing; their next spawn (map change, back in sight) does.
    public static void LinkSpawn(int entityId, ReadOnlySpan<byte> spawn, Vector3? position, long atMilliseconds)
    {
        if (entityId <= 0)
            return;

        var stealth = StealthIn(spawn, entityId);
        Span<byte> characterBytes = stackalloc byte[sizeof(long)];
        lock (Gate)
        {
            OutOfSight.Remove(entityId);
            Running.Remove(entityId);
            if (position is { } standing)
                InSight[entityId] = new Fix(standing, atMilliseconds, true);
            else
                InSightWithoutPosition.Add(entityId);

            // The spawn's aura list decides anew whether they're in stealth; no stealth start, as the user never saw them.
            // Its whole duration counts from now, though some of it ran already (up to 12 s of 20 in the recordings): that
            // errs on hiding. Whom they aimed at before is forgotten, a held aim too, as at a stealth start: their next aimed
            // skill tells, the one that ends their stealth included (see Aimed).
            ForgetStealth(entityId);
            Aims.Remove(entityId);
            PendingAims.Remove(entityId);
            if (stealth is { } running)
                Hide(entityId, running.Instance, atMilliseconds, running.DurationMilliseconds);

            foreach (var (characterId, fix) in ByCharacter)
            {
                if (atMilliseconds - fix.AtMilliseconds > PruneAgeMilliseconds)
                    continue;

                BinaryPrimitives.WriteInt64LittleEndian(characterBytes, characterId);
                if (spawn.IndexOf(characterBytes) >= 0)
                {
                    CharacterOfEntity[entityId] = characterId;
                    return;
                }
            }
        }
    }

    // Someone in sight moving: kept for the players who came into sight and for party members (whose spawn may have come
    // before the overlay started); NPCs' moves are left out. Your own moves don't come here (ParseMovePacket: they're fixes
    // of your position). A position ends the run of their last speed (Moving).
    public static void UpdateMember(int entityId, Vector3 position, long atMilliseconds)
    {
        lock (Gate)
        {
            if (!InSight.ContainsKey(entityId) && !CharacterOfEntity.ContainsKey(entityId) && !InSightWithoutPosition.Remove(entityId))
                return;

            InSight[entityId] = new Fix(position, atMilliseconds, true);
            Running.Remove(entityId);
            OutOfSight.Remove(entityId);
        }
    }

    // 0x4736: a player left our sight, too far away, teleported, released after dying or out of the dungeon.
    // ponytail: a crowd passing by fills the set; full, it starts over, and members lose their dimming until next time.
    public static void LeftSight(int entityId)
    {
        lock (Gate)
        {
            InSight.Remove(entityId);
            InSightWithoutPosition.Remove(entityId);
            Running.Remove(entityId);
            if (OutOfSight.Count >= MaxOutOfSight)
                OutOfSight.Clear();
            OutOfSight.Add(entityId);
            // Back in sight, their spawn tells their stealth again (the 6 who came back with it running carried it, and no
            // spawn carried one that had ended) and their aim comes with their next aimed skill, the one that ends their
            // stealth included (see Aimed); one held from before goes.
            ForgetStealth(entityId);
            Aims.Remove(entityId);
            PendingAims.Remove(entityId);
        }
    }

    // Arriving on a map (0x2336), everyone in sight comes into it anew, under new ids, and your dash is over. Stealths stay
    // until they end: in battlefields players stay in the server's sight over an arrival (10-19 per arrival, without a new
    // spawn).
    public static void ClearSight()
    {
        lock (Gate)
        {
            InSight.Clear();
            InSightWithoutPosition.Clear();
            OutOfSight.Clear();
            Aims.Clear();
            PendingAims.Clear();
            Running.Clear();
            _dash = default;
        }
    }

    public static bool IsOutOfSight(int entityId)
    {
        lock (Gate)
            return OutOfSight.Contains(entityId);
    }

    // Whether a player is in our sight now, stealthed or not, also one whose spawn had no position we could read: then
    // they're in our copy of the map, whatever number their heartbeat gives it (GroupLeaves, StateCodes.MemberPlace).
    public static bool IsInSight(int entityId)
    {
        lock (Gate)
            return InSight.ContainsKey(entityId) || InSightWithoutPosition.Contains(entityId);
    }

    // Where an entity stands: from its own auras (anyone's, PacketStateHandler; exact) or one of your own fixes
    // (PacketParseContext.FixOwnPosition, loose or exact; halt: see Fix). A loose fix is kept unless the last one is exact
    // and under ExactHoldsMilliseconds old (or newer: the clock went back), so your auras' track never gets worse. An exact
    // one places your dash's start or ends its prediction (Dashed). True: kept.
    public static bool UpdateEntity(int entityId, Vector3 position, long atMilliseconds, bool loose = false, bool halt = false)
    {
        if (entityId <= 0)
            return false;

        lock (Gate)
        {
            if (loose && ByEntity.TryGetValue(entityId, out var last) && !last.Loose &&
                atMilliseconds - last.AtMilliseconds < ExactHoldsMilliseconds)
                return false;

            if (ByEntity.Count >= MaxEntities)
            {
                foreach (var (id, fix) in ByEntity)
                {
                    if (atMilliseconds - fix.AtMilliseconds > PruneAgeMilliseconds)
                        ByEntity.Remove(id);
                }
            }

            if (!loose && _dash.EntityId == entityId)
            {
                if (atMilliseconds <= _dash.At + DashStartMilliseconds)
                    _dash.Start = position;
                else if (atMilliseconds >= _dash.At + DashLandingMilliseconds)
                    _dash.Landed = true;
            }

            ByEntity[entityId] = new Fix(position, atMilliseconds, Loose: loose, Halt: halt);
            return true;
        }
    }

    // The newest position known for an entity: where we see it, from its own auras or its character's party update; for
    // you while a dash of yours lands (with Use momentum on), where it lands (Dashed), unless a looser position of yours
    // stamped after the landing came (newer than the guess). While it is in sight, the newest still holds however old: it
    // stands there until it moves or leaves.
    public static bool TryGet(int entityId, out Fix fix)
    {
        lock (Gate)
        {
            var found = ByEntity.TryGetValue(entityId, out fix);
            if (_momentum && _dash.EntityId == entityId && !_dash.Landed && _dash.Start is { } start &&
                !(found && fix.AtMilliseconds > _dash.At + DashLandingMilliseconds))
                (fix, found) = (new Fix(start + _dash.Offset, _dash.At + DashLandingMilliseconds), true);
            if (CharacterOfEntity.TryGetValue(entityId, out var characterId) && ByCharacter.TryGetValue(characterId, out var party) && (!found || party.AtMilliseconds >= fix.AtMilliseconds))
                (fix, found) = (party, true);
            if (!InSight.TryGetValue(entityId, out var seen))
                return found;

            fix = (found && fix.AtMilliseconds > seen.AtMilliseconds ? fix : seen) with { InSight = true };
            return true;
        }
    }

    // The players in sight for what shows other players: where they are at `now` (capture clock, Unix ms; moved on by their
    // speed, see Moving) and whom they aimed at, without anyone whose stealth runs then, nor those whose spawn had no
    // position the overlay could read, until their first move.
    public static void CopyInSight(long now, List<Seen> into)
    {
        into.Clear();
        lock (Gate)
        {
            Hidden.Clear();
            foreach (var ((entityId, _), until) in Stealth)
            {
                if (until > now)
                    Hidden.Add(entityId);
            }

            foreach (var (entityId, fix) in InSight)
            {
                if (!Hidden.Contains(entityId))
                    into.Add(new Seen(entityId, new Vector3(Shown(entityId, fix, now), fix.Position.Z), Aims.GetValueOrDefault(entityId)));
            }
        }
    }

    // A player in sight's speed in the game's units (0x1D37, in flight 0x2A37; Packet1D37Parser). While they move steadily
    // the server sends their position about once a second and their speed 6-9 times a second between (recordings, 3 Dec
    // 2026): their mark moves on from where it shows now at that speed, for RunOnMilliseconds at most, until their next
    // position (big Abyss fights: 3.8 m off at the end of a gap of 0.75 s or more, 0.7 m with it). Kept only with Smooth
    // player movement on (SmoothPlayerMovement) while a window shows players in sight (ShowsSight), and never while their
    // stealth runs (Hide drops the one they had): they show again where they last stood or moved to.
    public static void Moving(int entityId, Vector2 speed, long atMilliseconds)
    {
        lock (Gate)
        {
            if (_smoothPlayerMovement && SightShownBy.Count > 0 && InSight.TryGetValue(entityId, out var fix) && (Stealth.Count == 0 || !IsHidden(entityId, atMilliseconds)))
                Running[entityId] = (Shown(entityId, fix, atMilliseconds), atMilliseconds, speed * SpeedCentimetresPerSecondPerUnit);
        }
    }

    // A window that shows players in sight opening or closing (the map's and Players in sight's controllers, each passing
    // itself): with none open their speeds aren't kept (Moving), and those kept go. A speed counts for RunOnMilliseconds
    // only, so one opening again has nothing to catch up.
    public static void ShowsSight(object window, bool open)
    {
        lock (Gate)
        {
            if (open)
                SightShownBy.Add(window);
            else if (SightShownBy.Remove(window) && SightShownBy.Count == 0)
                Running.Clear();
        }
    }

    // Under Gate: where a player in sight shows at `now` on the map plane.
    private static Vector2 Shown(int entityId, Fix fix, long now) =>
        Running.TryGetValue(entityId, out var run)
            ? run.From + run.Velocity * (Math.Clamp(now - run.At, 0, RunOnMilliseconds) / 1_000f)
            : new Vector2(fix.Position.X, fix.Position.Y);

    // You dashed (PacketCombatHandler), `meters` along `direction` (a unit vector; x east, y south), landing
    // DashLandingMilliseconds after the cast. No frame says where it lands (your next position came a median 0.35 s after,
    // 6.5 m behind), so until your first exact position stamped at or after the landing TryGet gives the landing (with Use
    // momentum on), exact, stamped then: from your newest exact position stamped at most DashStartMilliseconds after the
    // cast, and at most ExactHoldsMilliseconds before it (an older one would show an old place as where you land, fresh:
    // 2 of 2,523 dashes; the cast's own auras then place its start). Exact positions between neither end it nor move its
    // start; looser ones never end it. Only for showing: never journaled, no cube check (a guess ahead). Kept, with Use
    // momentum off too, after it lands until the next dash, an arrival or Clear (DashLandsAt).
    public static void Dashed(int entityId, Vector2 direction, double meters, long atMilliseconds)
    {
        if (entityId <= 0)
            return;

        lock (Gate)
        {
            Vector3? start = ByEntity.TryGetValue(entityId, out var fix) && !fix.Loose && fix.AtMilliseconds <= atMilliseconds + DashStartMilliseconds &&
                atMilliseconds - fix.AtMilliseconds <= ExactHoldsMilliseconds
                ? fix.Position
                : null;
            _dash = (entityId, new Vector3(direction * (float)(meters * 100), 0), atMilliseconds, start, false);
        }
    }

    // When your last dash lands (its cast + DashLandingMilliseconds), also once its prediction is over, until the next
    // dash, an arrival or Clear: OwnHeading never runs your position on from a fix taken before it.
    public static long? DashLandsAt(int entityId)
    {
        lock (Gate)
            return entityId > 0 && _dash.EntityId == entityId ? _dash.At + DashLandingMilliseconds : null;
    }

    // The stealth auras' records (their head, not their skill): Shadow Walk's 1318xxxx1, Shadowstep's 3 s stealth
    // (131800001) among them, and a Ranger's Stealth, 1419xxxx1. 98 of 98 stealth opens in 8 recordings (Nov-Dec 2026)
    // matched, and nothing else. Never by the buff ref: Shadowstep's also marks its Evasion (131400301) and the insignias it
    // puts on its targets (130000011). 49002031 is a hide-and-seek event's Stealth, never seen yet.
    public static bool IsStealthHead(uint head) =>
        (head % 10 == 1 && head / 1_000 is 131_800 or 141_900) || head == 49_002_031;

    // A stealth in a spawn's aura list, as its open had it: [instance varint][head u32][duration, 8 bytes][expiry u32][u32]
    // [caster varint][level]..., a stealth head whose caster, 20 bytes on, is the player (38 of 38 stealthed spawns, all
    // self-cast, 20 s). The instance is the varint ending right before the head, read back as far as it goes (5 bytes at
    // most): that reading matched an open or end of the same player in 30 of 38, the other 8 had none to check; a wrong one
    // keeps them hidden until the duration has passed, they leave sight or spawn again. No duration: a lasting aura.
    internal static (int Instance, long? DurationMilliseconds)? StealthIn(ReadOnlySpan<byte> spawn, int entityId)
    {
        for (var at = 1; at + 24 <= spawn.Length; at++)
        {
            if (!IsStealthHead(BinaryPrimitives.ReadUInt32LittleEndian(spawn[at..])) || (spawn[at - 1] & 0x80) != 0 ||
                !PacketSpanReader.TryReadVarInt(spawn, at + 20, out var caster) || caster != entityId)
            {
                continue;
            }

            var start = at - 1;
            while (start > 0 && at - start < 5 && (spawn[start - 1] & 0x80) != 0)
                start--;

            if (!PacketSpanReader.TryReadVarInt(spawn, start, out var instance))
                continue;

            var duration = BinaryPrimitives.ReadUInt64LittleEndian(spawn[(at + 4)..]);
            return (instance, PacketDurationDecoder.TryDecodeMilliseconds((ushort)duration, duration >> 16, out var milliseconds) ? milliseconds : null);
        }

        return null;
    }

    // A stealth aura opened on a player (0x2A38, any caster): hidden from then until it ends (AuraEnded), they leave sight
    // or a spawn says otherwise, or else its duration and StealthMarginMilliseconds have passed; a lasting one (no
    // duration) only by those. A player we could see going into stealth is a stealth start. Whom they aimed at before is
    // forgotten, a held aim too: a target from before can outlast the stealth start (5 of 8 clears came 1.2-2.5 s into it).
    public static void StealthStarted(int entityId, int instance, long at, long? durationMilliseconds)
    {
        lock (Gate)
        {
            if (InSight.ContainsKey(entityId) && !IsHidden(entityId, at))
            {
                if (StealthStarts.Count >= MaxStealthStarts)
                    StealthStarts.RemoveAt(0);
                StealthStarts.Add((++_stealthSequence, entityId));
            }

            Aims.Remove(entityId);
            PendingAims.Remove(entityId);
            Hide(entityId, instance, at, durationMilliseconds);
        }
    }

    // An aura ended (0x2C38, any code, at `at` on the capture clock): a stealth among them shows its player again, at their
    // newest position. Once none of their stealths runs, their held aim goes: it becomes their aim if a stealth's end
    // follows it within PendingAimMilliseconds (the attack that ended it), else it never shows.
    // ponytail: a stealth that runs out without its end applies no held aim; all 28 attacks out of stealth in the
    // recordings had their end.
    public static void AuraEnded(int entityId, int instance, long at)
    {
        lock (Gate)
        {
            var stealthEnded = Stealth.Remove((entityId, instance));
            if (!PendingAims.TryGetValue(entityId, out var pending) || IsHidden(entityId, at))
                return;

            PendingAims.Remove(entityId);
            if (stealthEnded && at - pending.At is >= 0 and <= PendingAimMilliseconds)
                Aims[entityId] = pending.Target;
        }
    }

    // The stealth starts after `sequence`, oldest first; `sequence` moves on to the newest.
    public static void CopyStealthStarts(ref long sequence, List<int> into)
    {
        into.Clear();
        lock (Gate)
        {
            foreach (var (number, entityId) in StealthStarts)
            {
                if (number > sequence)
                    into.Add(entityId);
            }

            sequence = _stealthSequence;
        }
    }

    // An aimed skill (0x0238 flag 2) of a player in sight, at its target: whom they're on until their target changes. While
    // their stealth runs it's only held, the last one, and shows nowhere: the attack that ends a stealth comes just before
    // its end, so AuraEnded makes it their aim as they show again, whatever ended the stealth (the end's code isn't
    // read); an aim no end follows within 0.1 s never shows.
    public static void Aimed(int sourceId, int targetId, long at)
    {
        lock (Gate)
        {
            if (!InSight.ContainsKey(sourceId) && !InSightWithoutPosition.Contains(sourceId))
                return;

            // A newer aim replaces a held one, also one left from a stealth that ran out without its end.
            PendingAims.Remove(sourceId);
            if (IsHidden(sourceId, at))
                PendingAims[sourceId] = (targetId, at);
            else
                Aims[sourceId] = targetId;
        }
    }

    // 0x3238, a player's target changed (0: none): it comes right before their aimed skill at the new one (36,358 of 36,358
    // such pairs in the same ms), so an aim at that one stays, any other ends, a held one too.
    public static void Targeted(int sourceId, int targetId)
    {
        lock (Gate)
        {
            if (Aims.TryGetValue(sourceId, out var aim) && aim != targetId)
                Aims.Remove(sourceId);
            if (PendingAims.TryGetValue(sourceId, out var pending) && pending.Target != targetId)
                PendingAims.Remove(sourceId);
        }
    }

    // Their HP at 0: on no one any more (their 0x3238 clear followed within 3 s in only 879 of 940 deaths).
    public static void Died(int entityId)
    {
        lock (Gate)
        {
            Aims.Remove(entityId);
            PendingAims.Remove(entityId);
        }
    }

    // Under Gate. Their speed goes too (Moving).
    private static void Hide(int entityId, int instance, long at, long? durationMilliseconds)
    {
        Running.Remove(entityId);
        if (Stealth.Count >= MaxStealth)
        {
            foreach (var (key, until) in Stealth)
            {
                if (until <= at)
                    Stealth.Remove(key);
            }
        }

        // An end past long.MaxValue (the decoder saturates a duration whose top byte is 0x80 or more; never seen) hides as a
        // lasting one: wrapped round, it would show them at once.
        Stealth[(entityId, instance)] = durationMilliseconds is { } duration && duration <= long.MaxValue - StealthMarginMilliseconds - at
            ? at + duration + StealthMarginMilliseconds
            : long.MaxValue;
    }

    // Under Gate.
    private static void ForgetStealth(int entityId)
    {
        foreach (var (entity, instance) in Stealth.Keys)
        {
            if (entity == entityId)
                Stealth.Remove((entity, instance));
        }
    }

    // Under Gate.
    // ponytail: a pass over every stealth running, for each aimed skill of a player in sight and, while any runs, each of
    // their speed frames (Moving); a handful run at a time (92 in 22 minutes of Abyss recordings). Key them by entity if a
    // big fight shows it.
    private static bool IsHidden(int entityId, long at)
    {
        foreach (var ((entity, _), until) in Stealth)
        {
            if (entity == entityId && until > at)
                return true;
        }

        return false;
    }

    // From one position to another: distance in metres, bearing in degrees clockwise from north, and how much higher.
    public static (double Meters, double Bearing, double RiseMeters) Between(Vector3 from, Vector3 to)
    {
        var east = (double)to.X - from.X;
        var north = (double)from.Y - to.Y;
        var rise = (double)to.Z - from.Z;
        var bearing = Math.Atan2(east, north) * 180 / Math.PI;
        return (Math.Sqrt(east * east + north * north + rise * rise) / 100, bearing < 0 ? bearing + 360 : bearing, rise / 100);
    }

    // Not which windows show players in sight (ShowsSight): they stay open over a replay.
    internal static void Clear()
    {
        lock (Gate)
        {
            ByCharacter.Clear();
            CharacterOfEntity.Clear();
            ByEntity.Clear();
            InSight.Clear();
            InSightWithoutPosition.Clear();
            OutOfSight.Clear();
            Stealth.Clear();
            Aims.Clear();
            PendingAims.Clear();
            StealthStarts.Clear();
            Running.Clear();
            _dash = default;
        }
    }
}
