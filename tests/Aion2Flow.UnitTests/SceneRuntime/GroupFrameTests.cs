using Cloris.Aion2Flow.Protocol.Combat;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.SceneRuntime.Stores;

namespace Cloris.Aion2Flow.Tests.SceneRuntime;

public sealed class GroupFrameTests
{
    private static readonly DateTimeOffset Started = new(2026, 11, 5, 0, 0, 0, TimeSpan.Zero);
    private const int Me = 100;
    private const int Tank = 200;
    private const int Dps = 300;
    private const int Unlisted = 400;
    private const int Boss = 500;
    private const int MySummon = 600;

    [Fact]
    public void Group_Frame_Follows_The_Party_List_Prefers_Direct_HP_And_Sorts_Auras_By_Who_Opened_Them()
    {
        CombatResourceRegistry.EnsureCombatResources();
        var clock = new SettableTimeProvider { Now = Started.AddSeconds(10) };
        var scene = new SceneLiveReadModel(Started, clock);
        var sink = SceneSinkFactory.CreateForLive(scene)();
        var members = new List<GroupFrameMember>();
        var auras = new List<GroupFrameAura>();

        sink.AppendNickname(Source(0, 0x048D), Me, "Healer", isLocalPlayer: true);
        sink.AppendNickname(Source(0, 0x048D), Tank, "Tank");
        sink.AppendNickname(Source(0, 0x048D), Dps, "Dps");
        sink.AppendSummon(Source(0, 0x2836), Me, MySummon);
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Me, PlayerGroupMembership.Party(0));
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Tank, PlayerGroupMembership.Party(2));
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Dps, PlayerGroupMembership.Party(1));
        // Party status for someone the list missed.
        sink.AppendNpcHp(Source(2, 0x1B92), Unlisted, 7_000, 8_000);

        // Party status that still shows the HP from before the heal doesn't undo it; a later one counts again.
        sink.AppendNpcHp(Source(3, 0x008D), Tank, 5_000, 10_000);
        sink.AppendNpcHp(Source(3.5, 0x1B92), Tank, 4_000, 10_000);
        sink.AppendNpcHp(Source(4, 0x008D), Me, 9_000, 9_500);

        OpenAura(sink, 4, target: Tank, origin: Me, sequence: 1, effect: 999_000_001, durationMilliseconds: 30_000);
        OpenAura(sink, 4, target: Dps, origin: Boss, sequence: 2, effect: 999_000_002, durationMilliseconds: 8_000);
        OpenAura(sink, 4, target: Dps, origin: Tank, sequence: 3, effect: 999_000_003, durationMilliseconds: 8_000);
        OpenAura(sink, 4, target: Tank, origin: MySummon, sequence: 4, effect: 999_000_004, durationMilliseconds: 8_000);
        // Nobody known put this one there.
        OpenAura(sink, 4, target: Tank, origin: 0, sequence: 5, effect: 999_000_005, durationMilliseconds: 8_000);
        // An NPC's debuff (Vakron's Gaze) names its target as the origin; on you it's still a debuff.
        OpenAura(sink, 4, target: Me, origin: Me, sequence: 6, effect: 1_900_700, durationMilliseconds: 20_500);
        // A refresh overwrites the store's origin with an id that is no entity.
        Renew(sink, 5, target: Tank, sequence: 1);
        Renew(sink, 5, target: Dps, sequence: 2);

        var now = scene.CopyGroupFrameTo(members, auras);

        Assert.Equal(Started.AddSeconds(10).ToUnixTimeMilliseconds(), now);
        Assert.Equal([Me, Dps, Tank, Unlisted], members.Select(member => member.EntityId));
        Assert.Equal(["Healer", "Dps", "Tank", ""], members.Select(member => member.Nickname));
        Assert.True(members[0].IsLocalPlayer);
        Assert.Equal(9_000, members[0].CurrentHp);
        Assert.Equal(9_500, members[0].MaxHp);
        Assert.Equal(5_000, members[2].CurrentHp);
        Assert.Equal(10_000, members[2].MaxHp);
        Assert.Null(members[1].CurrentHp);
        // Your summon's buff is yours; the tank's buff on the DPS is someone else's.
        Assert.Equal(
            [
                (Tank, 999_000_001, GroupFrameAuraKind.Mine),
                (Tank, 999_000_004, GroupFrameAuraKind.Mine),
                (Dps, 999_000_002, GroupFrameAuraKind.Debuff),
                (Dps, 999_000_003, GroupFrameAuraKind.Other)
            ],
            auras.Where(aura => aura.TargetEntityId != Me).Select(aura => (aura.TargetEntityId, aura.SkillId, aura.Kind)).OrderBy(aura => aura.TargetEntityId == Tank ? 0 : 1).ThenBy(aura => aura.SkillId));
        Assert.Equal(Started.AddSeconds(5 + 30).ToUnixTimeMilliseconds(), auras.Single(aura => aura.SkillId == 999_000_001).ExpiresAtMilliseconds);
        Assert.Equal(GroupFrameAuraKind.Debuff, Assert.Single(auras, aura => aura.TargetEntityId == Me).Kind);

        // A meter reset leaves the frame alone.
        scene.Reset(Started.AddSeconds(20));
        sink.AppendNpcHp(Source(22, 0x1B92), Tank, 9_500, 10_000);
        clock.Now = Started.AddSeconds(25);
        scene.CopyGroupFrameTo(members, auras);
        Assert.Equal([Me, Dps, Tank, Unlisted], members.Select(member => member.EntityId));
        Assert.Equal(9_500L, members[2].CurrentHp);
        Assert.Contains(auras, aura => aura is { TargetEntityId: Tank, Kind: GroupFrameAuraKind.Mine });

        // A new list without the tank: the tank and the member it missed, silent since, are out.
        sink.AppendPlayerGroupMember(Source(40, 0x0092, sequence: 2), Me, PlayerGroupMembership.Party(0));
        sink.AppendPlayerGroupMember(Source(40, 0x0092, sequence: 2), Dps, PlayerGroupMembership.Party(1));
        clock.Now = Started.AddSeconds(41);
        scene.CopyGroupFrameTo(members, auras);
        Assert.Equal([Me, Dps], members.Select(member => member.EntityId));
    }

    // In PvP an enemy player's debuff on a member is a debuff (the violet frame): by the game data's label (Chain of Torment,
    // and Fire Mark from someone the overlay doesn't know as a player), and where it labels a skill both or neither
    // (Grapple), from a player who hit a member themselves. The same from a player who never fought your group stays another
    // player's, as does a party member's, and a buff (Light of Regeneration). A new map forgets who fought.
    [Fact]
    public void An_Enemy_Players_Debuff_On_A_Member_Is_A_Debuff()
    {
        CombatResourceRegistry.EnsureCombatResources();
        const int Enemy = 700;
        const int Unnamed = 800;
        const int Bystander = 900;
        const int ChainOfTorment = 17_071_350, FireMark = 15_710_007, Grapple = 12_220_040, LightOfRegeneration = 17_090_350;
        var clock = new SettableTimeProvider { Now = Started.AddSeconds(5) };
        var scene = new SceneLiveReadModel(Started, clock);
        var sink = SceneSinkFactory.CreateForLive(scene)();
        var members = new List<GroupFrameMember>();
        var auras = new List<GroupFrameAura>();
        sink.SetCurrentMap(Source(0, 0x5196), 200_003);
        sink.AppendNickname(Source(0, 0x048D), Me, "Healer", isLocalPlayer: true);
        sink.AppendNickname(Source(0, 0x048D), Tank, "Tank");
        sink.AppendNickname(Source(0, 0x048D), Enemy, "Abcd");
        sink.AppendNickname(Source(0, 0x048D), Bystander, "Efgh");
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Me, PlayerGroupMembership.Party(0));
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Tank, PlayerGroupMembership.Party(1));
        sink.AppendCombatWireObservation(Source(2, 0x0438), Enemy, Tank, HitWith(Grapple));
        OpenAura(sink, 2, target: Tank, origin: Enemy, sequence: 1, effect: ChainOfTorment, durationMilliseconds: 10_000);
        OpenAura(sink, 2, target: Tank, origin: Enemy, sequence: 2, effect: Grapple, durationMilliseconds: 10_000);
        OpenAura(sink, 2, target: Me, origin: Bystander, sequence: 3, effect: Grapple, durationMilliseconds: 10_000);
        OpenAura(sink, 2, target: Me, origin: Tank, sequence: 4, effect: Grapple, durationMilliseconds: 10_000);
        OpenAura(sink, 2, target: Me, origin: Unnamed, sequence: 5, effect: FireMark, durationMilliseconds: 10_000);
        OpenAura(sink, 2, target: Me, origin: Tank, sequence: 6, effect: LightOfRegeneration, durationMilliseconds: 10_000);

        scene.CopyGroupFrameTo(members, auras);

        Assert.Equal(
            [
                (Me, Grapple, GroupFrameAuraKind.Other, Tank),
                (Me, Grapple, GroupFrameAuraKind.Other, Bystander),
                (Me, FireMark, GroupFrameAuraKind.Debuff, 0),
                (Me, LightOfRegeneration, GroupFrameAuraKind.Other, Tank),
                (Tank, Grapple, GroupFrameAuraKind.Debuff, Enemy),
                (Tank, ChainOfTorment, GroupFrameAuraKind.Debuff, Enemy)
            ],
            Kinds());

        // What a heal leaves on a player teaches which debuffs no heal takes off, but not on that enemy, where the same is their own.
        scene.DebuffRemoval.Learns = true;
        OpenAura(sink, 5, target: Enemy, origin: Enemy, sequence: 8, effect: Grapple, durationMilliseconds: 10_000, opensWith: 999_000_001);
        OpenAura(sink, 5, target: Tank, origin: Enemy, sequence: 9, effect: Grapple, durationMilliseconds: 10_000, opensWith: 999_000_002);
        sink.AppendCombatWireObservation(Source(6, 0x0438), Enemy, Enemy, HitWith(17_120_050));
        sink.AppendCombatWireObservation(Source(6, 0x0438), Me, Tank, HitWith(17_120_050));
        sink.AppendNpcHp(Source(7, 0x008D), Tank, 5_000, 10_000);
        clock.Now = Started.AddSeconds(7);
        scene.CopyGroupFrameTo(members, auras);
        Assert.Equal(((bool?)null, (bool?)false), (scene.DebuffRemoval.IsRemovable(999_000_001), scene.DebuffRemoval.IsRemovable(999_000_002)));

        // Another map: the same ids, no fight yet.
        sink.SetCurrentMap(Source(20, 0x5196), 200_004);
        sink.AppendNickname(Source(20, 0x048D), Tank, "Tank");
        sink.AppendNickname(Source(20, 0x048D), Enemy, "Abcd");
        sink.AppendPlayerGroupMember(Source(21, 0x0092, sequence: 2), Me, PlayerGroupMembership.Party(0));
        sink.AppendPlayerGroupMember(Source(21, 0x0092, sequence: 2), Tank, PlayerGroupMembership.Party(1));
        OpenAura(sink, 22, target: Tank, origin: Enemy, sequence: 7, effect: Grapple, durationMilliseconds: 10_000);
        clock.Now = Started.AddSeconds(25);
        scene.CopyGroupFrameTo(members, auras);

        Assert.Equal([(Tank, Grapple, GroupFrameAuraKind.Other, Enemy)], Kinds());

        (int, int, GroupFrameAuraKind, int)[] Kinds() =>
            [.. auras.Select(static aura => (aura.TargetEntityId, aura.SkillId, aura.Kind, aura.CasterEntityId)).OrderBy(static aura => aura.TargetEntityId).ThenBy(static aura => aura.SkillId).ThenBy(static aura => aura.CasterEntityId)];
    }

    // The game reuses ids: your spirit spawning on an id another creature had is a new creature (ObserveSpawn), and the
    // auras it puts on are its own, so yours, not the old creature's.
    [Fact]
    public void An_Aura_From_Your_Summon_On_A_Reused_Id_Is_Yours()
    {
        CombatResourceRegistry.EnsureCombatResources();
        const int Reused = 700;
        var clock = new SettableTimeProvider { Now = Started.AddSeconds(5) };
        var scene = new SceneLiveReadModel(Started, clock);
        var sink = SceneSinkFactory.CreateForLive(scene)();
        var members = new List<GroupFrameMember>();
        var auras = new List<GroupFrameAura>();
        sink.AppendNickname(Source(0, 0x048D), Me, "Healer", isLocalPlayer: true);
        sink.ObserveSpawn(Reused, 2_920_723, ownerId: null);
        sink.ObserveSpawn(Reused, 2_920_155, Me);
        sink.AppendSummon(Source(1, 0x4136), Me, Reused);
        OpenAura(sink, 2, target: Me, origin: Reused, sequence: 1, effect: 999_000_004, durationMilliseconds: 10_000);

        scene.CopyGroupFrameTo(members, auras);

        var aura = Assert.Single(auras);
        Assert.Equal((GroupFrameAuraKind.Mine, Me), (aura.Kind, aura.CasterEntityId));
    }

    // Which debuffs a heal can take off, for the violet frame (build 162, the user's wish, 31 Dec 2026), learned from the healers'
    // skills (DebuffRemoval). While nobody has seen one tried, it counts as one that can be taken off, with an end or without (the
    // user's rule, build 163). One taken off can be, from then on, whatever was learned before. What's still there after a Radiant Recovery that took
    // nothing off, or after an Absolution from level 10 on, can't; after a Radiant Recovery that did take one off (also one never seen
    // put on), or an Absolution below that level, nothing is known of the rest. A skill by which a player frees only themselves (Defiance) teaches nothing, nor
    // does a death, nor a heal with something unseen between the debuff and what became of it (Boss battles only, a player out of
    // sight, or messages the capture lost; a reset of the meter alone hides nothing); and with learning off nothing more is learned.
    // What it learned goes on to the next start whole.
    [Fact]
    public void Learns_Which_Debuffs_A_Heal_Can_Take_Off()
    {
        CombatResourceRegistry.EnsureCombatResources();
        const int RadiantRecovery = 17_120_050, Absolution = 17_290_030, FirstAbsolution = 17_290_000, Defiance = 17_240_050;
        const uint Stack = 999_000_001, Curse = 999_000_002, Dungeon = 999_000_003, Burn = 999_000_004, Later = 999_000_005;
        var clock = new SettableTimeProvider { Now = Started };
        var scene = new SceneLiveReadModel(Started, clock);
        var sink = SceneSinkFactory.CreateForLive(scene)();
        var removal = scene.DebuffRemoval;
        removal.Learns = true;
        var members = new List<GroupFrameMember>();
        var auras = new List<GroupFrameAura>();
        var on = new Dictionary<uint, int>();
        var (at, sequence) = (1d, 0);
        sink.AppendNickname(Source(0, 0x048D), Me, "Healer", isLocalPlayer: true);
        sink.AppendNickname(Source(0, 0x048D), Tank, "Tank");
        sink.AppendPlayerGroupMember(Source(0, 0x0092, sequence: 1), Me, PlayerGroupMembership.Party(0));
        sink.AppendPlayerGroupMember(Source(0, 0x0092, sequence: 1), Tank, PlayerGroupMembership.Party(1));

        Put(Stack, Curse, Dungeon);
        Assert.Equal([(Stack, true), (Curse, true), (Dungeon, true)], Shown());
        Heal(RadiantRecovery, [Stack]);
        Assert.Equal([true, null, null], Known(Stack, Curse, Dungeon));
        Put(Stack);
        Heal(RadiantRecovery, []);
        Assert.Equal([true, false, false], Known(Stack, Curse, Dungeon));
        Assert.Equal([(Stack, true), (Curse, false), (Dungeon, false)], Shown());

        Put(Burn);
        Heal(FirstAbsolution, [Stack]);
        Assert.Equal([null], Known(Burn));
        Put(Stack);
        Heal(Absolution, [Stack]);
        Assert.Equal([false], Known(Burn));
        Heal(RadiantRecovery, [Burn]);
        Assert.Equal([true], Known(Burn));

        Put(Later);
        End(Later, 11, Defiance);
        Assert.Equal([null], Known(Later));
        Put(Stack, Later);
        Heal(RadiantRecovery, [Stack], result: 19);
        Assert.Equal([null], Known(Later));
        on[Stack] = 900;
        Heal(RadiantRecovery, [Stack]);
        Assert.Equal([null], Known(Later));
        removal.Learns = false;
        Heal(RadiantRecovery, []);
        Assert.Equal([null, true], Known(Later, Stack));
        removal.Learns = true;
        // With Boss battles only the scene leaves effects out while no pull records, here what a heal took off just before.
        Hit(RadiantRecovery);
        scene.ChangeKind(SceneKind.Boss, Started.AddSeconds(at), archiveCurrent: false);
        End(Later, 11, RadiantRecovery);
        scene.ChangeKind(SceneKind.Standard, Started.AddSeconds(at), archiveCurrent: false);
        Judge();
        Heal(RadiantRecovery, []);
        Assert.Equal([null], Known(Later));
        // Back in sight: it may have ended out of it, which the game doesn't tell.
        Put(Later);
        sink.AppendNickname(Source(at += 1, 0x4536), Tank, "Tank");
        Heal(RadiantRecovery, []);
        Assert.Equal([null], Known(Later));
        // After messages the capture lost: that it ended may have been among them.
        Put(Later);
        sink.MarkTransportStreamActivated(Source(at += 1, 0));
        Heal(RadiantRecovery, []);
        Assert.Equal([null], Known(Later));
        Put(Later);
        scene.Reset(Started.AddSeconds(at));
        Heal(RadiantRecovery, []);
        Assert.Equal([false], Known(Later));

        var learned = removal.TakeLearned()!;
        Assert.Equal([(Stack, true), (Curse, false), (Dungeon, false), (Burn, true), (Later, false)], learned.Select(static one => (one.Key, one.Value)).OrderBy(static one => one.Key));
        Assert.Null(removal.TakeLearned());
        var next = new DebuffRemoval().Load(learned);
        Assert.Equal((true, false, (Dictionary<uint, bool>?)null), (next.IsRemovable(Stack), next.IsRemovable(Curse), next.TakeLearned()));
        next.Learn(Curse, removable: true);
        Assert.Equal(new Dictionary<uint, bool>(learned) { [Curse] = true }, next.TakeLearned());
        // Known from the recordings: what a dungeon put on everyone at its start, and a Heal Block.
        Assert.Equal((false, true), (next.IsRemovable(19_105_322), next.IsRemovable(177_600_011)));

        void Put(params uint[] effects)
        {
            at += 1;
            foreach (var effect in effects)
            {
                OpenAura(sink, at, Tank, Boss, ++sequence, effect, effect == Dungeon ? ushort.MaxValue : (ushort)60_000, opensWith: effect);
                on[effect] = sequence;
            }
        }

        // It lands, and in the same step comes what it took off; judged at the first message a while later.
        void Heal(int skill, uint[] takesOff, int result = 11)
        {
            Hit(skill);
            foreach (var effect in takesOff)
                End(effect, result, skill);
            Judge();
        }

        void Hit(int skill) => sink.AppendCombatWireObservation(Source(at += 1, 0x0438), Me, Tank, HitWith(skill));

        void End(uint effect, int result, int skill)
        {
            sink.RegisterObservation2C38(Source(at, 0x2C38), Tank, [new AuraResultRecord(7, on[effect], result, Me, (uint)skill, 0)]);
            Read();
        }

        void Judge()
        {
            sink.AppendNpcHp(Source(at += 0.4, 0x008D), Tank, 5_000, 10_000);
            Read();
        }

        void Read()
        {
            clock.Now = Started.AddSeconds(at);
            scene.CopyGroupFrameTo(members, auras);
        }

        bool?[] Known(params uint[] effects) => [.. effects.Select(removal.IsRemovable)];

        (uint, bool)[] Shown()
        {
            Read();
            return [.. auras.Select(static aura => ((uint)aura.SkillId, aura.Removable)).OrderBy(static aura => aura.Item1)];
        }
    }

    // Entering a dungeon, the world server's party list (everyone's old ids, the player's too) came 3 s before the
    // dungeon's (the new ids): only the newest list counts, or everyone showed twice (11 Nov 2026). Party status for a
    // member the new list missed still counts.
    [Fact]
    public void Only_The_Newest_Party_List_Counts()
    {
        var clock = new SettableTimeProvider { Now = Started.AddSeconds(6) };
        var scene = new SceneLiveReadModel(Started, clock);
        var sink = SceneSinkFactory.CreateForLive(scene)();
        var members = new List<GroupFrameMember>();
        var auras = new List<GroupFrameAura>();
        sink.AppendNickname(Source(0, 0x048D), Me, "Healer", isLocalPlayer: true);
        foreach (var (oldId, slot) in new[] { (1_100, 3), (1_200, 1), (1_300, 2) })
            sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 857), oldId, PlayerGroupMembership.Party((byte)slot));
        sink.AppendPlayerGroupMember(Source(4, 0x0092, sequence: 16), Me, PlayerGroupMembership.Party(3));
        sink.AppendPlayerGroupMember(Source(4, 0x0092, sequence: 16), Tank, PlayerGroupMembership.Party(1));
        sink.AppendNpcHp(Source(5, 0x1B92), Dps, 7_000, 8_000);

        scene.CopyGroupFrameTo(members, auras);

        Assert.Equal([Me, Tank, Dps], members.Select(member => member.EntityId));
    }

    // A member tied here (GroupLeaves, b126) is in the frame at once, as party status would make them, without waiting for
    // their HP to change: by their spawn (0x4536), a heartbeat's claim (0x1C92) or the rows before this map's teleport (at
    // its arrival, 0x2336, whose slot orders them). A party row of the scene's own readers (0x2292, 0x0D92: rows can name the
    // next map's ids before its arrival) or a force row makes no one a member of the frame. Made-up names: Abcd is you.
    [Fact]
    public void A_Member_Tied_Here_Shows_At_Once_But_Not_By_Rows_Of_The_Next_Map()
    {
        const int Spawned = 201, Claimed = 202, EnteredSecond = 203, EnteredFirst = 204, Detailed = 205, Joined = 206, OfTheForce = 207;
        var clock = new SettableTimeProvider { Now = Started.AddSeconds(5) };
        var scene = new SceneLiveReadModel(Started, clock);
        var sink = SceneSinkFactory.CreateForLive(scene)();
        var members = new List<GroupFrameMember>();
        var auras = new List<GroupFrameAura>();
        sink.AppendNickname(Source(0, 0x048D), Me, "Abcd", isLocalPlayer: true);
        sink.AppendPlayerGroupMember(Source(1, 0x4536), Spawned, PlayerGroupMembership.Party(0));
        sink.AppendPlayerGroupMember(Source(1.5, 0x1C92), Claimed, PlayerGroupMembership.Party(0));
        sink.AppendPlayerGroupMember(Source(2, 0x2336), EnteredSecond, PlayerGroupMembership.Party(2));
        sink.AppendPlayerGroupMember(Source(2, 0x2336), EnteredFirst, PlayerGroupMembership.Party(1));
        sink.AppendPlayerGroupMember(Source(2, 0x2292), Detailed, PlayerGroupMembership.Party(3));
        sink.AppendPlayerGroupMember(Source(2, 0x0D92), Joined, PlayerGroupMembership.Party(4));
        sink.AppendPlayerGroupMember(Source(2, 0x4536), OfTheForce, PlayerGroupMembership.Force(0, 1, 0));

        scene.CopyGroupFrameTo(members, auras);

        Assert.Equal([Me, EnteredFirst, EnteredSecond, Spawned, Claimed], members.Select(static member => member.EntityId));
    }

    // A member whose heartbeats place them on your map, in your copy of it (GroupPresence, as UHS has it), stays in the frame
    // however long their HP doesn't change (b126; party status comes only on a change, and 2 minutes without dropped members
    // for 3.9 % of their time on your map): one placed in your copy, one in sight in another copy (so in yours, the copy you
    // were told of being out of date). One placed on another map or gone (map 0) goes 2 minutes after their last status as
    // before; one the newest list misses goes after its 5 s grace despite their place, a leaver at their leave. You're on
    // 1110, in its copy 4188; then on 1010, whose start swaps the scene's owner and with it the places. Made-up names: Abcd
    // is you.
    [Fact]
    public void A_Member_Placed_On_Your_Map_Stays_Without_Status()
    {
        const int Here = 201, InSight = 202, Elsewhere = 203, Gone = 204, Missed = 205, Leaver = 206, OnTheNextMap = 207;
        var clock = new SettableTimeProvider { Now = Started.AddSeconds(5) };
        var scene = new SceneLiveReadModel(Started, clock);
        var sink = SceneSinkFactory.CreateForLive(scene)();
        var members = new List<GroupFrameMember>();
        var auras = new List<GroupFrameAura>();
        sink.SetCurrentMap(Source(0, 0x5196), 1_110);
        sink.AppendNickname(Source(0, 0x048D), Me, "Abcd", isLocalPlayer: true);
        sink.AppendOwnPlace(Source(0, 0x3336), Me, 1_110, 4_188);
        foreach (var member in (int[])[Here, InSight, Elsewhere, Gone, Missed, Leaver])
            sink.AppendNpcHp(Source(1, 0x1B92), member, 9_000, 10_000);
        sink.AppendMemberPlace(Source(1, 0x1C92), Here, 1_110, 4_188, false);
        sink.AppendMemberPlace(Source(1, 0x1C92), InSight, 1_110, 4_190, true);
        sink.AppendMemberPlace(Source(1, 0x1C92), Elsewhere, 1_010, 77, false);
        sink.AppendMemberPlace(Source(1, 0x1C92), Gone, 1_110, 4_188, false);
        sink.AppendMemberPlace(Source(1, 0x1C92), Missed, 1_110, 4_188, false);
        sink.AppendMemberPlace(Source(1, 0x1C92), Leaver, 1_110, 4_188, false);
        byte slot = 0;
        foreach (var member in (int[])[Me, Here, InSight, Elsewhere, Gone, Leaver])
            sink.AppendPlayerGroupMember(Source(2, 0x0092, sequence: 1), member, PlayerGroupMembership.Party(slot++));
        sink.AppendMemberPlace(Source(2.5, 0x4536), Gone, 0, 0, false);
        sink.AppendPlayerGroupLeft(Source(3, 0x2296), Leaver, "Qrst");

        Assert.Equal([Me, Here, InSight, Elsewhere, Gone, Missed], Shown(5));
        Assert.Equal([Me, Here, InSight, Elsewhere, Gone], Shown(8));
        Assert.Equal([Me, Here, InSight, Elsewhere, Gone], Shown(121));
        Assert.Equal([Me, Here, InSight], Shown(200));

        sink.SetCurrentMap(Source(201, 0x5196), 1_010);
        sink.AppendNickname(Source(201, 0x048D), Me, "Abcd", isLocalPlayer: true);
        sink.AppendOwnPlace(Source(201, 0x3336), Me, 1_010, 77);
        sink.AppendNpcHp(Source(202, 0x1B92), OnTheNextMap, 9_000, 10_000);
        sink.AppendMemberPlace(Source(202, 0x1C92), OnTheNextMap, 1_010, 77, false);
        Assert.Equal([Me, OnTheNextMap], Shown(400));

        int[] Shown(double atSeconds)
        {
            clock.Now = Started.AddSeconds(atSeconds);
            scene.CopyGroupFrameTo(members, auras);
            return [.. members.Select(static member => member.EntityId)];
        }
    }

    // One who left the party goes from the frame at their leave (StateCodes.PlayerGroupLeft, build 113), not at the next
    // list or two minutes later: here their status came 1 s before a list without them, inside the grace that keeps a
    // member the list missed. A leave of no one on the map (entity 0) or of someone not shown changes nothing. Made-up
    // names: Abcd is you.
    [Fact]
    public void A_Member_Who_Leaves_Goes_From_The_Frame_At_Once()
    {
        var clock = new SettableTimeProvider { Now = Started.AddSeconds(11) };
        var scene = new SceneLiveReadModel(Started, clock);
        var sink = SceneSinkFactory.CreateForLive(scene)();
        var members = new List<GroupFrameMember>();
        var auras = new List<GroupFrameAura>();
        sink.AppendNickname(Source(0, 0x048D), Me, "Abcd", isLocalPlayer: true);
        sink.AppendNickname(Source(0, 0x048D), Tank, "Efgh");
        sink.AppendNickname(Source(0, 0x048D), Dps, "Ijkl");
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Me, PlayerGroupMembership.Party(0));
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Tank, PlayerGroupMembership.Party(2));
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Dps, PlayerGroupMembership.Party(1));
        sink.AppendNpcHp(Source(9, 0x1B92), Tank, 9_000, 10_000);
        sink.AppendPlayerGroupMember(Source(10, 0x0092, sequence: 2), Me, PlayerGroupMembership.Party(0));
        sink.AppendPlayerGroupMember(Source(10, 0x0092, sequence: 2), Dps, PlayerGroupMembership.Party(1));
        Assert.Equal([Me, Dps, Tank], Shown());

        sink.AppendPlayerGroupLeft(Source(11, 0x2296), Tank, "Efgh");
        Assert.Equal([Me, Dps], Shown());
        sink.AppendPlayerGroupLeft(Source(11, 0x2296), 0, "Qrst");
        sink.AppendPlayerGroupLeft(Source(11, 0x2296), Unlisted, "Mnop");
        Assert.Equal([Me, Dps], Shown());

        int[] Shown()
        {
            scene.CopyGroupFrameTo(members, auras);
            return [.. members.Select(static member => member.EntityId)];
        }
    }

    // With Boss battles only a pull starts with every player's last HP (build 120), and the group frame goes on as before:
    // the party status of Efgh, who left while the scene waited, doesn't make them a member again, and Ijkl's HP from then,
    // which the scene never journaled, doesn't show until the next comes. Made-up names: Abcd is you.
    [Fact]
    public void A_Boss_Pulls_Seeded_Hp_Leaves_The_Group_Frame_As_It_Was()
    {
        var clock = new SettableTimeProvider { Now = Started.AddSeconds(5) };
        var scene = new SceneLiveReadModel(Started, clock);
        scene.ChangeKind(SceneKind.Boss, Started, archiveCurrent: false);
        var sink = SceneSinkFactory.CreateForLive(scene)();
        var members = new List<GroupFrameMember>();
        var auras = new List<GroupFrameAura>();
        sink.AppendNickname(Source(0, 0x048D), Me, "Abcd", isLocalPlayer: true);
        sink.AppendNickname(Source(0, 0x048D), Tank, "Efgh");
        sink.AppendNickname(Source(0, 0x048D), Dps, "Ijkl");
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Me, PlayerGroupMembership.Party(0));
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Tank, PlayerGroupMembership.Party(1));
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Dps, PlayerGroupMembership.Party(2));
        sink.AppendNpcKind(Source(1, 0x0140), Boss, NpcKind.Boss);
        sink.AppendNpcHp(Source(2, 0x1B92), Tank, 9_000, 10_000);
        sink.AppendNpcHp(Source(2, 0x008D), Dps, 7_000, 10_000);
        sink.AppendPlayerGroupLeft(Source(3, 0x2296), Tank, "Efgh");
        Assert.Equal([Me, Dps], Shown());

        clock.Now = Started.AddSeconds(10);
        sink.AppendCombatWireObservation(Source(10, 0x0438), Me, Boss, new CombatWireObservation { SkillCode = 11_000_010, Damage = 1_000, HitCount = 1, AttemptCount = 1 });

        Assert.Equal(BossSceneState.Recording, scene.BossState);
        Assert.Equal([Me, Dps], Shown());
        Assert.Null(members.Single(static member => member.EntityId == Dps).CurrentHp);

        sink.AppendNpcHp(Source(11, 0x008D), Dps, 6_000, 10_000);
        Assert.Equal([Me, Dps], Shown());
        Assert.Equal(6_000, members.Single(static member => member.EntityId == Dps).CurrentHp);

        int[] Shown()
        {
            scene.CopyGroupFrameTo(members, auras);
            return [.. members.Select(static member => member.EntityId)];
        }
    }

    // One the newest list misses, whose status came just before it, stays only 5 s after it unless their status comes since:
    // a leaver whose leave named no entity on this map (an overlay started mid-run) is gone then, not two minutes later. One
    // whose status keeps coming after the list (someone it missed) stays. Made-up names: Abcd is you.
    [Fact]
    public void One_The_Newest_List_Misses_Stays_Only_While_Their_Status_Comes()
    {
        var clock = new SettableTimeProvider { Now = Started.AddSeconds(15) };
        var scene = new SceneLiveReadModel(Started, clock);
        var sink = SceneSinkFactory.CreateForLive(scene)();
        var members = new List<GroupFrameMember>();
        var auras = new List<GroupFrameAura>();
        sink.AppendNickname(Source(0, 0x048D), Me, "Abcd", isLocalPlayer: true);
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Me, PlayerGroupMembership.Party(0));
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Tank, PlayerGroupMembership.Party(2));
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Dps, PlayerGroupMembership.Party(1));
        sink.AppendNpcHp(Source(9, 0x1B92), Tank, 9_000, 10_000);
        sink.AppendPlayerGroupMember(Source(10, 0x0092, sequence: 2), Me, PlayerGroupMembership.Party(0));
        sink.AppendPlayerGroupMember(Source(10, 0x0092, sequence: 2), Dps, PlayerGroupMembership.Party(1));
        sink.AppendNpcHp(Source(12, 0x1B92), Unlisted, 7_000, 8_000);
        Assert.Equal([Me, Dps, Tank, Unlisted], Shown());

        clock.Now = Started.AddSeconds(15.5);
        Assert.Equal([Me, Dps, Unlisted], Shown());

        int[] Shown()
        {
            scene.CopyGroupFrameTo(members, auras);
            return [.. members.Select(static member => member.EntityId)];
        }
    }

    // Each member's class, for their icon (build 113), as the meter has it: from their spawn, or, once they use a skill, from
    // their skills (which reach the entity store only; a spawn's class is in the registry too); yours from your skills only,
    // as your own character's packet names no class. Made-up names: Abcd is you.
    [Fact]
    public void Each_Member_Has_Their_Class_Once_Known()
    {
        CombatResourceRegistry.LoadSkillMap("en-US");
        var clock = new SettableTimeProvider { Now = Started.AddSeconds(5) };
        var scene = new SceneLiveReadModel(Started, clock);
        var sink = SceneSinkFactory.CreateForLive(scene)();
        var members = new List<GroupFrameMember>();
        var auras = new List<GroupFrameAura>();
        sink.AppendNickname(Source(0, 0x048D), Me, "Abcd", isLocalPlayer: true);
        sink.AppendNickname(Source(0, 0x4536), Tank, "Efgh", characterClass: CharacterClass.Templar);
        sink.AppendNickname(Source(0, 0x4536), Dps, "Ijkl");
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Me, PlayerGroupMembership.Party(0));
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Tank, PlayerGroupMembership.Party(1));
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Dps, PlayerGroupMembership.Party(2));
        Assert.Equal(new CharacterClass?[] { null, CharacterClass.Templar, null }, Classes());

        // A Ranger's skill (as in CharacterClassInferenceSceneTests) of yours.
        sink.AppendCombatWireObservation(Source(2, 0x0438), Me, Boss, new CombatWireObservation { SkillCode = 14_342_350, Damage = 2_450, HitCount = 1, AttemptCount = 1 });
        Assert.Equal(new CharacterClass?[] { CharacterClass.Ranger, CharacterClass.Templar, null }, Classes());

        CharacterClass?[] Classes()
        {
            scene.CopyGroupFrameTo(members, auras);
            Assert.Equal([Me, Tank, Dps], members.Select(static member => member.EntityId));
            return [.. members.Select(static member => member.Class)];
        }
    }

    // Started in the middle of a session the game hadn't said who the player is (its own-character packet comes only on a
    // map change), but it names everyone in sight, the player too: the remembered character is the player, and alone the
    // frame shows just them (11 Nov 2026, the frame stayed empty and the meter had no "you").
    [Fact]
    public void A_Remembered_Character_Is_The_Player_And_Shows_Alone()
    {
        var clock = new SettableTimeProvider { Now = Started.AddSeconds(5) };
        var scene = new SceneLiveReadModel(Started, clock);
        var sink = SceneSinkFactory.CreateForLive(scene)();
        var members = new List<GroupFrameMember>();
        var auras = new List<GroupFrameAura>();
        scene.RememberLocalPlayer(2304, "Healer");
        sink.AppendNickname(Source(1, 0x048D), Tank, "Other", originServerId: 2304);
        sink.AppendNickname(Source(2, 0x048D), Me, "Healer", originServerId: 2304);

        scene.CopyGroupFrameTo(members, auras);

        var me = Assert.Single(members);
        Assert.Equal((Me, "Healer", true), (me.EntityId, me.Nickname, me.IsLocalPlayer));
    }

    [Fact]
    public void Shields_Count_While_The_Aura_Of_Their_Skill_Is_On_And_Follow_What_Is_Left()
    {
        CombatResourceRegistry.EnsureCombatResources();
        var clock = new SettableTimeProvider { Now = Started.AddSeconds(4) };
        var scene = new SceneLiveReadModel(Started, clock);
        var sink = SceneSinkFactory.CreateForLive(scene)();
        var members = new List<GroupFrameMember>();
        var auras = new List<GroupFrameAura>();
        sink.AppendNickname(Source(0, 0x048D), Me, "Healer", isLocalPlayer: true);
        sink.AppendNickname(Source(0, 0x048D), Tank, "Tank");
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Me, PlayerGroupMembership.Party(0));
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Tank, PlayerGroupMembership.Party(1));
        sink.AppendNpcHp(Source(1, 0x008D), Tank, 5_000, 10_000);

        // Yustiel's Power: a shield pool the game data knows.
        var grant = new CombatWireObservation
        {
            SkillCode = 17_420_010,
            Damage = 3_119,
            ChainId = 79,
            BodyResourceEffectRef = ResourceEffectRef.FromRaw(1_742_001_011),
            PeriodicRelation = PeriodicEffectRelation.Target,
            PeriodicMode = 9,
            PeriodicTailSkillCodeRaw = 17_420_010,
            PeriodicTailLength = 4
        };
        var shieldSkillId = CombatSemanticEvidenceResolver.Evaluate(in grant).Resource.Slot!.Value.SkillId;

        // Counts right away, but goes when no aura of its skill follows.
        sink.AppendCombatWireObservation(Source(3, 0x0438), Me, Tank, in grant);
        Assert.Equal(3_119, ShieldOf(Tank));
        clock.Now = Started.AddSeconds(10);
        Assert.Equal(0, ShieldOf(Tank));

        sink.AppendCombatWireObservation(Source(11, 0x0438), Me, Tank, in grant);
        OpenAura(sink, 11, target: Tank, origin: Me, sequence: 7, effect: (uint)shieldSkillId, durationMilliseconds: 14_500);
        clock.Now = Started.AddSeconds(15);
        Assert.Equal(3_119, ShieldOf(Tank));
        Assert.Equal(0, ShieldOf(Me));

        // A hit takes part of it, then it breaks.
        sink.AppendCombatWireObservation(Source(16, 0x0438), Boss, Tank, grant with { PeriodicMode = 11, Damage = 1_000, PeriodicTailPrefixValue = 2_119 });
        clock.Now = Started.AddSeconds(17);
        Assert.Equal(1_000, ShieldOf(Tank));
        sink.AppendCombatWireObservation(Source(18, 0x0438), Boss, Tank, grant with { PeriodicMode = 10, Damage = 0 });
        clock.Now = Started.AddSeconds(19);
        Assert.Equal(0, ShieldOf(Tank));

        long ShieldOf(int entityId)
        {
            scene.CopyGroupFrameTo(members, auras);
            return members.Single(member => member.EntityId == entityId).Shield;
        }
    }

    [Fact]
    public void A_Shield_Lasts_As_Long_As_Its_Own_Aura_And_Direct_Hits_Wear_It_Down()
    {
        CombatResourceRegistry.EnsureCombatResources();
        var clock = new SettableTimeProvider { Now = Started.AddSeconds(4) };
        var scene = new SceneLiveReadModel(Started, clock);
        var sink = SceneSinkFactory.CreateForLive(scene)();
        var members = new List<GroupFrameMember>();
        var auras = new List<GroupFrameAura>();
        sink.AppendNickname(Source(0, 0x048D), Me, "Healer", isLocalPlayer: true);
        sink.AppendNickname(Source(0, 0x048D), Tank, "Tank");
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Me, PlayerGroupMembership.Party(0));
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Tank, PlayerGroupMembership.Party(1));
        var grant = new CombatWireObservation
        {
            SkillCode = 17_420_010,
            Damage = 3_119,
            ChainId = 79,
            BodyResourceEffectRef = ResourceEffectRef.FromRaw(1_742_001_011),
            PeriodicRelation = PeriodicEffectRelation.Target,
            PeriodicMode = 9,
            PeriodicTailSkillCodeRaw = 17_420_010,
            PeriodicTailLength = 4
        };
        var shieldSkillId = (uint)CombatSemanticEvidenceResolver.Evaluate(in grant).Resource.Slot!.Value.SkillId;

        // Like Yustiel's Power: the shield's own aura (sequence = the pool's chain), and a longer one of the same skill.
        OpenAura(sink, 3, target: Tank, origin: Me, sequence: 79, effect: shieldSkillId, durationMilliseconds: 10_000);
        OpenAura(sink, 3, target: Tank, origin: Me, sequence: 80, effect: shieldSkillId, durationMilliseconds: 14_500);
        sink.AppendCombatWireObservation(Source(3, 0x0438), Me, Tank, in grant);

        // A direct hit wears it down; damage over time goes past it.
        sink.AppendCombatWireObservation(Source(3.5, 0x0438), Boss, Tank, new CombatWireObservation { SkillCode = 1_802_435, Damage = 1_000 });
        sink.AppendCombatWireObservation(Source(3.6, 0x0538), Boss, Tank, new CombatWireObservation { SkillCode = 1_802_435, Damage = 500, ChainId = 5, PeriodicRelation = PeriodicEffectRelation.Target, PeriodicMode = 10, PeriodicTailSkillCodeRaw = 1_802_435 });
        Assert.Equal(2_119, ShieldOf(Tank));
        var shields = new List<GroupFrameShield>();
        scene.CopyGroupFrameTo(members, auras, shields);
        Assert.Equal([new GroupFrameShield(Tank, 2_119, Started.AddSeconds(13).ToUnixTimeMilliseconds())], shields);

        // It runs out with its own aura, though the longer one is still on.
        clock.Now = Started.AddSeconds(13.5);
        Assert.Equal(0, ShieldOf(Tank));

        // The next one breaks: its own aura ends at once (2C38 result 7).
        OpenAura(sink, 14, target: Tank, origin: Me, sequence: 81, effect: shieldSkillId, durationMilliseconds: 10_000);
        sink.AppendCombatWireObservation(Source(14, 0x0438), Me, Tank, grant with { ChainId = 81 });
        clock.Now = Started.AddSeconds(14.5);
        Assert.Equal(3_119, ShieldOf(Tank));
        sink.RegisterObservation2C38(Source(15, 0x2C38), Tank, [new AuraResultRecord(0, 81, 7, 0, 0, 0)]);
        clock.Now = Started.AddSeconds(15.5);
        Assert.Equal(0, ShieldOf(Tank));

        long ShieldOf(int entityId)
        {
            scene.CopyGroupFrameTo(members, auras);
            return members.Single(member => member.EntityId == entityId).Shield;
        }
    }

    [Fact]
    public void A_Boss_Is_After_Whom_It_Last_Aimed_At_Until_It_Is_Down()
    {
        const int Mob = 600;
        var clock = new SettableTimeProvider { Now = Started.AddSeconds(1) };
        var scene = new SceneLiveReadModel(Started, clock);
        var sink = SceneSinkFactory.CreateForLive(scene)();
        var members = new List<GroupFrameMember>();
        var auras = new List<GroupFrameAura>();
        sink.AppendNickname(Source(0, 0x048D), Me, "Healer", isLocalPlayer: true);
        sink.AppendNickname(Source(0, 0x048D), Tank, "Tank");
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Me, PlayerGroupMembership.Party(0));
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Tank, PlayerGroupMembership.Party(1));
        sink.AppendNpcKind(Source(1, 0x0140), Boss, NpcKind.Boss);

        // Aimed casts (0x0238 flag 2) name their target in ChainId; not a plain mob's, nor the boss's follow-ups (flag 0).
        Aim(2, Boss, Tank);
        Aim(2.5, Mob, Me);
        Aim(2.7, Boss, Me, flag: 0);
        Assert.Equal([Tank], Targets());
        Aim(5, Boss, Me);
        Assert.Equal([Me], Targets());

        // It holds while the boss is quiet for a while, and goes once the boss is down.
        clock.Now = Started.AddSeconds(24);
        Assert.Equal([Me], Targets());
        clock.Now = Started.AddSeconds(26);
        Assert.Empty(Targets());
        Aim(27, Boss, Tank);
        sink.AppendNpcHp(Source(28, 0x008D), Boss, 0, 1_000_000);
        clock.Now = Started.AddSeconds(29);
        Assert.Empty(Targets());

        void Aim(double atSeconds, int caster, int target, int flag = 2)
        {
            sink.AppendCombatWireObservation(Source(atSeconds, 0x0238), caster, target, new CombatWireObservation { SkillCode = 1_802_435, ChainId = target, Flag = flag });
            clock.Now = Started.AddSeconds(atSeconds + 0.5);
        }

        int[] Targets()
        {
            scene.CopyGroupFrameTo(members, auras);
            return [.. members.Where(member => member.IsBossTarget).Select(member => member.EntityId)];
        }
    }

    [Fact]
    public void The_Boss_Frame_Names_The_Target_First_And_Aims_Fill_In_When_It_Is_Empty()
    {
        const int OtherBoss = 601;
        var clock = new SettableTimeProvider { Now = Started.AddSeconds(1) };
        var scene = new SceneLiveReadModel(Started, clock);
        var sink = SceneSinkFactory.CreateForLive(scene)();
        var members = new List<GroupFrameMember>();
        var auras = new List<GroupFrameAura>();
        sink.AppendNickname(Source(0, 0x048D), Me, "Healer", isLocalPlayer: true);
        sink.AppendNickname(Source(0, 0x048D), Tank, "Tank");
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Me, PlayerGroupMembership.Party(0));
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Tank, PlayerGroupMembership.Party(1));
        sink.AppendNpcKind(Source(1, 0x0140), Boss, NpcKind.Boss);
        sink.AppendNpcKind(Source(1, 0x0140), OtherBoss, NpcKind.Boss);

        // The boss frame (0x2092) names whom the boss turned to before it attacks them, and stands over the older aim
        // and a random-target cast at someone else.
        Aim(2, Boss, Tank);
        Turn(3, Me);
        Assert.Equal([Me], Targets());
        Aim(4, Boss, Tank);
        Assert.Equal([Me], Targets());

        // No one: the boss left the fight and its aims go with it; another boss still at it shows by its next aim.
        Turn(5, 0);
        Assert.Empty(Targets());
        Aim(6, OtherBoss, Tank);
        Assert.Equal([Tank], Targets());

        void Turn(double atSeconds, int target)
        {
            sink.AppendBossTarget(Source(atSeconds, 0x2092), target);
            clock.Now = Started.AddSeconds(atSeconds + 0.5);
        }

        void Aim(double atSeconds, int caster, int target)
        {
            sink.AppendCombatWireObservation(Source(atSeconds, 0x0238), caster, target, new CombatWireObservation { SkillCode = 1_802_435, ChainId = target, Flag = 2 });
            clock.Now = Started.AddSeconds(atSeconds + 0.5);
        }

        int[] Targets()
        {
            scene.CopyGroupFrameTo(members, auras);
            return [.. members.Where(member => member.IsBossTarget).Select(member => member.EntityId)];
        }
    }

    private static void OpenAura(IRuntimeObservationSink sink, double atSeconds, int target, int origin, int sequence, uint effect, ushort durationMilliseconds, uint opensWith = 0)
        => sink.RegisterObservation2A38(Source(atSeconds, 0x2A38), target, 1, 19, sequence, opensWith, durationMilliseconds, 0, 0, 0, origin, 1, ResourceEffectRef.FromRaw(effect), 0, 0, 0);

    // A direct hit the game data calls damage (the skill's first effect).
    private static CombatWireObservation HitWith(int skill) =>
        new() { SkillCode = skill, Damage = 1_000, HitCount = 1, AttemptCount = 1, DetailResourceEffectRef = ResourceEffectRef.FromRaw((uint)skill * 100 + 11) };

    private static void Renew(IRuntimeObservationSink sink, double atSeconds, int target, int sequence)
        => sink.RegisterObservation2B38(Source(atSeconds, 0x2B38), target, 161, 19, sequence, ResourceEffectRef.FromRaw(888_000_001), 0, 0, 0, 0);

    // A death is HP falling to 0 while a boss fight is on. The count starts over at the next pull once every fight is
    // over or has been quiet for a minute, so a boss-kind add pulled mid-fight doesn't wipe it; it shows until then.
    [Fact]
    public void Deaths_Count_Per_Boss_Fight()
    {
        const int Add = 601;
        const int NextBoss = 602;
        var clock = new SettableTimeProvider { Now = Started.AddSeconds(1) };
        var scene = new SceneLiveReadModel(Started, clock);
        var sink = SceneSinkFactory.CreateForLive(scene)();
        var members = new List<GroupFrameMember>();
        var auras = new List<GroupFrameAura>();
        sink.AppendNickname(Source(0, 0x048D), Me, "Healer", isLocalPlayer: true);
        sink.AppendNickname(Source(0, 0x048D), Tank, "Tank");
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Me, PlayerGroupMembership.Party(0));
        sink.AppendPlayerGroupMember(Source(1, 0x0092, sequence: 1), Tank, PlayerGroupMembership.Party(1));
        foreach (var boss in (int[])[Boss, Add, NextBoss])
        {
            sink.AppendNpcKind(Source(1, 0x0140), boss, NpcKind.Boss);
            sink.AppendNpcHp(Source(1, 0x008D), boss, 10_000_000, 10_000_000);
        }

        Hp(2, Tank, 10_000);
        Hp(2, Me, 8_000);
        Hp(3, Tank, 0); // on the way there: no fight on
        Hp(5, Tank, 10_000);
        Hit(10, Tank, Boss);
        Hp(20, Tank, 0);
        Hp(30, Tank, 10_000);
        Hp(40, Tank, 0);
        Hp(50, Tank, 10_000);
        Hit(60, Me, Add);
        Hp(70, Me, 0);
        Hp(75, Me, 8_000);
        Assert.Equal([(Me, 1), (Tank, 2)], Deaths(76));

        sink.AppendNpcHp(Source(80, 0x008D), Boss, 0, 10_000_000);
        Hp(130, Tank, 10_000); // party status keeps the tank listed
        Hp(140, Me, 0); // after the kill, with the add quiet for over a minute
        Assert.Equal([(Me, 1), (Tank, 2)], Deaths(141));

        Hit(200, Tank, NextBoss);
        Hp(210, Tank, 0);
        Assert.Equal([(Tank, 1)], Deaths(211));

        // Party status, as the game sends HP for members.
        void Hp(double atSeconds, int entityId, long hp) => sink.AppendNpcHp(Source(atSeconds, 0x1B92), entityId, hp, 10_000);

        void Hit(double atSeconds, int sourceId, int targetId) =>
            sink.AppendCombatWireObservation(Source(atSeconds, 0x0438), sourceId, targetId, new CombatWireObservation { SkillCode = 11_000_010, Damage = 1_000, HitCount = 1, AttemptCount = 1 });

        (int, int)[] Deaths(double atSeconds)
        {
            clock.Now = Started.AddSeconds(atSeconds);
            scene.CopyGroupFrameTo(members, auras);
            return [.. members.Where(member => member.Deaths > 0).Select(member => (member.EntityId, member.Deaths)).OrderBy(death => death.EntityId)];
        }
    }

    private static PacketObservationSource Source(double atSeconds, ushort opcode, long sequence = 0)
        => new(Started.AddSeconds(atSeconds).ToUnixTimeMilliseconds(), 0, opcode, 0, sequence, default);

    private sealed class SettableTimeProvider : TestTimeProvider
    {
        public DateTimeOffset Now { get; set; }

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
