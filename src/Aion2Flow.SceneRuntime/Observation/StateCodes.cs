using System.Numerics;

namespace Cloris.Aion2Flow.SceneRuntime.Observation;

public static class StateCodes
{
    // Where a group member stands (cm; x east, y south, z up), at most once a second: for buff ranges, and for replays.
    // Value0 holds x and y as float bits, Value1 z.
    public const int Position = -109;

    public static (long Value0, long Value1) PackPosition(Vector3 position) =>
        (((long)BitConverter.SingleToInt32Bits(position.X) << 32) | (uint)BitConverter.SingleToInt32Bits(position.Y), BitConverter.SingleToInt32Bits(position.Z));

    public static Vector3 UnpackPosition(long value0, long value1) =>
        new(BitConverter.Int32BitsToSingle((int)(value0 >> 32)), BitConverter.Int32BitsToSingle((int)value0), BitConverter.Int32BitsToSingle((int)value1));

    // A player's name, faction, class, server and legion; from their spawn (0x4536) also Value0 the side in PvP areas (1|2,
    // 0 elsewhere), Value1 the Abyss rank grade (1-19, 0 unknown) and DetailRaw the combat power in its low 32 bits and the
    // gear score (b133) in its high 32 bits (0 unknown; journals before b133 hold the combat power alone). Your own combat
    // power and gear score come from your own packets (0x5636, 0x3336).
    public const int PlayerIdentity = 0;

    // Your combat power by your id alone, as 0x5636 journals it (b133): you, no name, no server, a number. No other packet
    // journals this shape (0x4a36 and 0x0138 claim you with no number, 0x3336 names you), nor did any before b133. It claims
    // nothing: a late one on the map before's connection names that map's id, here someone else's or no one's. So it makes
    // no entity known (IsKnownEntity, which lets a combat slice of an unread frame in) and goes only to the player the scene
    // has (DomainEventApplier).
    public static bool IsOwnPowerOnly(bool isLocalPlayer, string? nickname, int? originServerId, long detailRaw) =>
        isLocalPlayer && string.IsNullOrWhiteSpace(nickname) && originServerId is null && detailRaw != 0;

    public const int LocalizedNpcName = -99;
    public const int NpcKind = -100;
    // An NPC enters (Value0 1) or leaves battle (0x218d). Value1: how long the boss's time limit is (ms; 0 without one, and in
    // journals before b151), DetailRaw how much of it was over already (a scene's seed; else 0).
    public const int NpcBattle = -101;
    public const int NpcBattleToggle = -102;
    public const int PlayerGroupMembership = -103;
    public const int Cooldown4738 = -104;
    public const int CooldownStart0238 = -105;
    public const int CooldownCharge2238 = -106;
    // A boss's stagger gauge: Value0 current, Value1 max (0 when it broke and the boss is staggered).
    public const int StaggerGauge = -107;
    // Whom the boss is after (0x2092), as the game's boss frame shows it: EntityId, 0 for no one. No boss id.
    public const int BossTarget = -108;
    // The player's own ping (0x0336 round trip), Value0 in microseconds; no entity. For the fight graphs.
    public const int Ping = -110;
    // A level the game sent for a player's skill, with the passives of their spawn (0x4536): EntityId the player, Value0
    // the effect id as sent, Value1 the level. Read with the aura opens' levels (SeenSkillLevels).
    public const int SkillLevel = -111;
    // The game's kill message (0x048D): EntityId the NPC that died, Value0 who landed the killing blow (a summon's owner).
    public const int Kill = -112;
    // The game's count of the kills it credits the player with (0x8456, x11100100), Value0 as sent; no entity.
    public const int KillCredit = -113;
    // One who left your party or force (GroupLeaves): EntityId their entity on this map (0: not on it), Text the name their
    // spawn gave (empty: not known). The scene keeps counting them on this map and carries them to no later one
    // (RuntimeMetadataRegistry.MarkPlayerGroupLeft); the group frame drops them.
    public const int PlayerGroupLeft = -114;
    // Where you are, as your own-character packet's record says (0x3336, at log-in and every map change; only from a frame
    // as the stream brings it): EntityId you, Value0 the map, Value1 which copy of it (instance: a dungeon's, a channel's).
    // With MemberPlace, for whose missing HP counts (UHS, recovery time: you, and your party and force while on your map,
    // build 122; build 123 counted only your own party of a force, build 124 every party of it again).
    public const int OwnPlace = -115;
    // Where a member of your party or force is, from their heartbeats (0x1C92, 0x2C96; GroupLeaves), when it changed:
    // EntityId their entity on this map, Value0 the map (0: between maps, or gone: their character's tie moved to another
    // entity), Value1 which copy of it, DetailRaw 1 while they're in your sight (so in your copy), else 0. Read as OwnPlace.
    public const int MemberPlace = -116;
    // The game's "dungeon cleared" (0x0044, or 0x0244 with the body 00 00; DungeonCleared), at a dungeon's last boss; no
    // entity. Once one came, the time of an "All fights" scene ends at its last hit (SceneProjectionState.RunningEnd, b139).
    public const int DungeonCleared = -117;
}
