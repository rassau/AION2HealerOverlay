using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cloris.Aion2Flow.Services;

// The bosses' attacks as a player named and ticked them for the frame "Next mechanic", to pass on (build 156, the user's
// wish of 28 Dec 2026; BossMechanics makes it and takes it in). Indented, camelCase, its own context. Format and Version
// have no default, so a file without them isn't read.
public sealed class BossAttacksFile
{
    public const string FormatName = "aion2heal-boss-attacks";

    // A file past anything the overlay writes isn't read: with everything changed it's 60 bosses with 642 attacks, 36 at most
    // for one (build 156). More of them, made up, would only fill the list. An NPC's attack has seven digits (BossCasts).
    private const int MaxBytes = 2_000_000, MaxBosses = 300, MaxAttacks = 3_000, MaxAttacksOfOne = 300, FirstId = 1_000_000, LastId = 9_999_999;

    public string? Format { get; set; }
    public int Version { get; set; }
    public List<Boss> Bosses { get; set; } = [];

    // Code: the NPC's. Map: where he was met, for a boss the overlay doesn't come with. Name: for whoever reads the file.
    public sealed class Boss
    {
        [JsonPropertyName("boss")]
        public int Code { get; set; }
        public string? Name { get; set; }
        public uint Map { get; set; }
        public List<Attack> Attacks { get; set; } = [];
    }

    // Name: only one of the player's own. Show: whether the frame shows it. Cast: how long it's cast, ms, for an attack the
    // overlay doesn't come with.
    public sealed class Attack
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public bool? Show { get; set; }
        public int Cast { get; set; }
    }

    public static void Write(Stream stream, BossAttacksFile file) => JsonSerializer.Serialize(stream, file, BossAttacksFileJsonContext.Default.BossAttacksFile);

    // A file for the Import, its names made safe to show. Null when it isn't one the overlay can read: another format or
    // version, too large, without a boss, or damaged. Reading errors aren't caught.
    public static BossAttacksFile? Read(Stream stream)
    {
        try
        {
            if (stream.Length > MaxBytes
                || JsonSerializer.Deserialize(stream, BossAttacksFileJsonContext.Default.BossAttacksFile) is not { Format: FormatName, Version: 1, Bosses.Count: > 0 } file
                || file.Bosses.Count > MaxBosses || file.Bosses.Sum(static boss => boss.Attacks.Count) > MaxAttacks
                || file.Bosses.Exists(static boss => boss.Code <= 0 || boss.Attacks.Count > MaxAttacksOfOne || boss.Attacks.Exists(static attack => attack.Id is < FirstId or > LastId)))
                return null;

            foreach (var attack in file.Bosses.SelectMany(static boss => boss.Attacks))
                (attack.Name, attack.Cast) = (BossMechanics.Clean(attack.Name), Math.Clamp(attack.Cast, 0, 60_000));
            return file;
        }
        catch (Exception ex) when (ex is not IOException)
        {
            return null;
        }
    }
}

// A null where the types allow none makes the file unreadable; what says nothing (no name, no cast time) is left out.
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(BossAttacksFile))]
internal sealed partial class BossAttacksFileJsonContext : JsonSerializerContext;
