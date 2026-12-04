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
    // 0 elsewhere), Value1 the Abyss rank grade (1-19, 0 unknown) and DetailRaw the combat power (0 unknown).
    public const int PlayerIdentity = 0;
    public const int LocalizedNpcName = -99;
    public const int NpcKind = -100;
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
}
