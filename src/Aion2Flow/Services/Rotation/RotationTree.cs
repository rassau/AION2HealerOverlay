using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.Services.Logging;

namespace Cloris.Aion2Flow.Services.Rotation;

// The explorer's file: per character the plane, the levels and specializations set by hand, the stats as edited, the
// game's last stat table and a kept one, and the last known class; the loop length for all. Its own source-generated context with the default (PascalCase) names, for good: Version tells
// formats apart (the asset's camelCase context never holds it).
public sealed class RotationExplorerFile
{
    // The files this session saved: the first save of each kept the file it found as .bak.
    private static readonly HashSet<string> s_saved = new(StringComparer.OrdinalIgnoreCase);
    // The files the last load had to leave where they were: no save writes over them until a load reads them.
    private static readonly HashSet<string> s_held = new(StringComparer.OrdinalIgnoreCase);

    public int Version { get; set; } = 1;
    public int LoopMinutes { get; set; } = 2;                          // 1, 2, 3, 4, 5 or 10
    public List<RotationCharacter> Characters { get; set; } = [];

    // Unreadable: renamed to explorer.json.unreadable (never overwritten: a later one gets the time in its name) and
    // started empty. One that can't be opened (another program holds it) or moved aside is left alone and started empty, and
    // no save writes over it until a load reads it. A damaged tree is repaired (RotationTree.Repair), a loop length other
    // than 1, 2, 3, 4, 5 or 10 minutes is 2, and picks keep only an active skill's numbers 1-5.
    public static RotationExplorerFile Load(string path)
    {
        lock (s_saved)
            s_held.Remove(path);
        try
        {
            if (!File.Exists(path))
                return new();

            RotationExplorerFile file;
            using (var stream = File.OpenRead(path))
                file = JsonSerializer.Deserialize(stream, RotationExplorerJsonContext.Default.RotationExplorerFile) ?? new();
            file.LoopMinutes = Offered(file.LoopMinutes);
            foreach (var character in file.Characters)
            {
                character.Tree.Repair();
                character.Picks = RotationCharacter.Repaired(character.Picks);
            }

            return file;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Hold(path, ex);
            return new();
        }
        catch (Exception ex)
        {
            var aside = File.Exists(path + ".unreadable")
                ? string.Create(CultureInfo.InvariantCulture, $"{path}.unreadable-{DateTime.UtcNow:yyyyMMdd-HHmmss}")
                : path + ".unreadable";
            try
            {
                File.Move(path, aside);
            }
            catch (Exception moveEx) when (moveEx is IOException or UnauthorizedAccessException)
            {
                Hold(path, moveEx);
                return new();
            }

            AppLog.Write(AppLogLevel.Warning, $"Reading the rotation explorer from '{path}' failed, it is kept as '{aside}': {ex}");
            return new();
        }
    }

    // The session's first save copies the old file to explorer.json.bak (the last session's); every save writes a temp file
    // and moves it over (as BestRunStore does), so a crash halfway leaves the last good file. False when that one stayed,
    // and for a file the last load left alone.
    public static bool Save(string path, RotationExplorerFile file)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            lock (s_saved)
            {
                if (s_held.Contains(path))
                    return false;
                if (!s_saved.Contains(path) && File.Exists(path))
                    File.Copy(path, path + ".bak", overwrite: true);
                s_saved.Add(path);
            }

            var temp = path + ".tmp";
            using (var stream = File.Create(temp))
                JsonSerializer.Serialize(stream, file, RotationExplorerJsonContext.Default.RotationExplorerFile);
            File.Move(temp, path, overwrite: true);
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Write(AppLogLevel.Warning, $"Saving the rotation explorer to '{path}' failed: {ex}");
            return false;
        }
    }

    // A loop length the drop-down offers, else 2 minutes (a file's, an import's).
    internal static int Offered(int minutes) => minutes is 1 or 2 or 3 or 4 or 5 or 10 ? minutes : 2;

    private static void Hold(string path, Exception ex)
    {
        AppLog.Write(AppLogLevel.Warning, $"The rotation explorer leaves '{path}' alone and saves nothing over it until it can read it: {ex.Message}");
        lock (s_saved)
            s_held.Add(path);
    }
}

// A rotation from the top bar's Export, to keep or pass on: the tree with its back loops, the level the palette showed for
// every skill of the class and for every giver the tree's Add nodes use, every active skill's picks, the loop length and
// the target, and when asked the stats as the panel showed them. Indented, camelCase, its own context. Format and Version
// have no default, so a file without them isn't read.
public sealed class RotationExport
{
    public const string Name = "aion2heal-rotation";

    // A hand-made file past what a plane holds isn't read: more nodes stall the explorer (each hover walks its node's path
    // through list scans, RotationTree.Find), and ids past a million come from no plane (one per node ever placed) and could
    // leave the next node's id no room before int.MaxValue.
    private const int MaxNodes = 500, MaxId = 1_000_000;

    public string? Format { get; set; }
    public int Version { get; set; }
    public CharacterClass Class { get; set; }
    public int LoopMinutes { get; set; } = 2;
    public string Target { get; set; } = "dummy";
    public RotationTree Tree { get; set; } = new();
    public Dictionary<int, int> Levels { get; set; } = [];             // base skill id (own or a giver's) → level
    public Dictionary<int, int[]> Picks { get; set; } = [];            // active skill id → its specializations, ascending
    public RotationExportStats? Stats { get; set; }

    public static void Write(Stream stream, RotationExport rotation) =>
        JsonSerializer.Serialize(stream, rotation, RotationExportJsonContext.Default.RotationExport);

    // A file for the Import, checked and made whole as explorer.json is (the tree, the loop length, the picks). Null when
    // it isn't one the explorer can read: not this format's version 1, no class, a skill that isn't its class's (a level's
    // may be a giver's; a buff an Add or Remove node names unknown), more nodes or higher ids than a plane has, or damaged
    // past repair. The file's next id isn't taken: the one after its highest id is. Reading errors aren't caught.
    public static RotationExport? Read(Stream stream)
    {
        try
        {
            if (JsonSerializer.Deserialize(stream, RotationExportJsonContext.Default.RotationExport) is not { Format: Name, Version: 1, Class: not CharacterClass.None } rotation
                || rotation.Tree.Nodes.Count > MaxNodes)
                return null;

            bool Known(int skillId) => RotationData.Skill(skillId)?.Class == rotation.Class;
            if (!rotation.Tree.Nodes.TrueForAll(node => node.Kind == RotationNodeKind.Skill ? Known(node.SkillId) : node.BuffKey is null || RotationData.Buffs.ContainsKey(node.BuffKey))
                || !rotation.Levels.Keys.All(id => Known(id) || RotationData.Buffs.Values.Any(buff => buff.Giver == id))
                || !rotation.Picks.Keys.All(Known))
                return null;

            rotation.Tree.NextId = 1;
            rotation.Tree.Repair();
            if (rotation.Tree.NextId > MaxId)
                return null;

            rotation.LoopMinutes = RotationExplorerFile.Offered(rotation.LoopMinutes);
            rotation.Picks = RotationCharacter.Repaired(rotation.Picks);
            return rotation;
        }
        catch (Exception ex) when (ex is not IOException)
        {
            return null;
        }
    }
}

// An export's stats: every row of the panel's You part and of its target's, keyed as RotationStats keys them; with stats
// from the game also the table they came from and the levels the table holds the passives at (both null for the
// example's, so for every file of v1.0.93-94).
public sealed class RotationExportStats
{
    public Dictionary<string, double> Player { get; set; } = [];
    public string Target { get; set; } = "dummy";
    public Dictionary<string, double> TargetStats { get; set; } = [];
    public Dictionary<int, int>? Table { get; set; }                   // stat id → value as the game sent it
    public Dictionary<int, int>? TableLevels { get; set; }             // base skill id → level (not the user's own)
}

public sealed class RotationCharacter
{
    public int ServerId { get; set; }
    public string Character { get; set; } = "";                        // lower case (DigitalTwinLibrary.PlayerKey)
    public CharacterClass? Class { get; set; }                         // the last class the live meter knew (D12)
    public string Target { get; set; } = "dummy";                      // phase 3: "npc:<code>", "pc:<server>:<lower-case name>"
    public RotationTree Tree { get; set; } = new();
    public Dictionary<int, int> Levels { get; set; } = [];             // base skill id → the level set by hand (own and givers')
    public Dictionary<int, int[]> Picks { get; set; } = [];            // active skill id → your specializations, ascending (none: the example's)
    public Dictionary<string, double> Edits { get; set; } = [];        // player stat key (RotationStats.Fields) → value
    public Dictionary<string, Dictionary<string, double>> TargetEdits { get; set; } = [];   // target key → stat key → value
    public RotationStatsSnapshot? ReadStats { get; set; }              // the game's last stat table for them (each map arrival)
    public RotationStatsSnapshot? SavedStats { get; set; }             // the one the user kept: used instead, gear changes or not

    // An active skill whose specializations can be picked (not a chain skill, a stigma or a passive), by its base id.
    public static bool CanPick(int skillId) =>
        RotationData.Skills.TryGetValue(skillId, out var skill) && skill.Kind == RotationSkillKind.Active && SkillSpecializations.Has(skillId);

    // Picks as kept (a file's, an import's): only an active skill's (by its base id), each 1-5, once, ascending.
    internal static Dictionary<int, int[]> Repaired(Dictionary<int, int[]> picks) =>
        picks.Where(static pair => CanPick(pair.Key) && pair.Value is not null)
            .ToDictionary(static pair => pair.Key, static pair => pair.Value.Where(static spec => spec is >= 1 and <= 5).Distinct().Order().ToArray());
}

// A character's stats as the game sent them: the own stat table of a map arrival (OwnStats.Arrival: no own buffs yet) and
// since when (read: the arrival that first sent these; saved: when the user saved them); a saved one also keeps the skill
// levels the palette showed then, so neither follows the gear any more.
public sealed class RotationStatsSnapshot
{
    public DateTimeOffset At { get; set; }
    public Dictionary<int, int> Table { get; set; } = [];             // stat id → value as sent
    public Dictionary<int, int> Levels { get; set; } = [];            // saved: base skill id → the level shown (yours not counted)
}

// One node of a character's plane, saved as is. Skill: a cast of a skill (own or chain). Add: another player's buff on
// you or debuff on the target (the asset's key says which); Remove: the end of one (BuffKey null: not chosen yet). Add and
// Remove take no time. A parentless node stands where X, Y say; its children are laid out from there. Siblings keep
// creation order (their ids). A skill node's back loop: when the walk comes to it, it goes back to LoopToId (the node itself
// or one of its ancestors) LoopCount times (1-99) before its children, waiting LoopDelayMs (0-60,000) each time back.
public sealed class RotationNode
{
    public int Id { get; set; }
    public RotationNodeKind Kind { get; set; }
    public int SkillId { get; set; }
    public string? BuffKey { get; set; }
    public int? ParentId { get; set; }
    public int DelayMs { get; set; }                                   // from the parent's cast; 0 for Add and Remove
    public int? CloseDelayMs { get; set; }                             // back to the root when its loop ends here; null: the default
    public int? LoopToId { get; set; }                                 // null: no back loop
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int LoopCount { get; set; }
    public int? LoopDelayMs { get; set; }                              // null: the default (LoopDelay)
    public int? DurationMs { get; set; }                               // Add: null = the giver's at its level
    public bool UntilRemoved { get; set; }                             // Add: open until a Remove node
    public bool Collapsed { get; set; }
    public double X { get; set; }                                      // parentless nodes: world px of the centre
    public double Y { get; set; }

    // Its back loop's delay into target: its own, else the measured pair delay from its skill into the target's, else the
    // gap after its skill (as a closing delay's default).
    public int LoopDelay(RotationNode target) => LoopDelayMs ?? RotationData.DefaultDelay(SkillId, target.SkillId).Ms;
}

// A character's plane (4.10), a strict tree: one parent per node. The root (RootId) is the first node placed on an empty
// plane; every loop starts there and only its tree is worked out. Every other parentless node with its branch is a
// fragment. After any edit the root is the top of its tree; with the root's tree gone the lowest-id parentless node is the
// root, or none on an empty plane.
public sealed class RotationTree
{
    public int? RootId { get; set; }
    public int NextId { get; set; } = 1;
    public List<RotationNode> Nodes { get; set; } = [];

    // ponytail: every lookup scans the list, so an edit is O(n²) at worst; fine for the few hundred nodes a plane has, a
    // dictionary by id if planes ever hold thousands.
    public RotationNode? Find(int id) => Nodes.Find(node => node.Id == id);

    // A new node with the next id: under its ParentId (see Attach), or free where its X, Y say.
    public RotationNode Add(RotationNode node)
    {
        node.Id = NextId++;
        Nodes.Add(node);
        if (node.ParentId is { } parentId)
            Attach(node, parentId);
        Settle();
        return node;
    }

    // Refused onto the node itself or into its own branch: that would make a cycle.
    public bool CanReparent(int id, int parentId) =>
        Find(id) is not null && Find(parentId) is not null && !Branch(id).Exists(node => node.Id == parentId);

    // The node moves under parentId with its branch, keeping its delay (see Attach). False when refused.
    public bool Reparent(int id, int parentId)
    {
        if (!CanReparent(id, parentId))
            return false;

        Attach(Find(id)!, parentId);
        Settle();
        return true;
    }

    // The node becomes parentless at (x, y), world px of its centre, with its branch: a fragment, or the root's tree moved
    // there. Its delay stays for when it gains a parent again.
    public void Detach(int id, double x, double y)
    {
        var node = Find(id)!;
        (node.ParentId, node.X, node.Y) = (null, x, y);
        Settle();
    }

    // One node out, nothing else lost. With a parent its children go to that parent with their own delays. Parentless,
    // its children become parentless where they stand (laid out as the plane draws them: at scale, px per ms, with its
    // grown sizes and its marks, and the node unfolded so that a folded branch has places too), and the root's first child
    // becomes the root.
    public void Delete(int id, double scale, IReadOnlyDictionary<int, NodeSize>? sizes = null, IReadOnlyList<EdgeMark>? marks = null)
    {
        var node = Find(id)!;
        node.Collapsed = false;
        var placed = node.ParentId is null ? RotationLayout.Place(Nodes, scale, sizes, marks).Nodes : null;
        var children = Nodes.FindAll(child => child.ParentId == id);
        foreach (var child in children)
        {
            child.ParentId = node.ParentId;
            if (placed is not null)
                (child.X, child.Y) = (placed[child.Id].X, placed[child.Id].Y);
        }

        if (RootId == id)
            RootId = children.MinBy(child => child.Id)?.Id;
        Nodes.Remove(node);
        Settle();
    }

    // The node with its whole branch (Shift+Delete).
    public void DeleteBranch(int id)
    {
        var branch = Branch(id).ToHashSet();
        Nodes.RemoveAll(branch.Contains);
        Settle();
    }

    // "Make it the root": its tree is worked out from now on; the old root's tree stays where it is, a fragment.
    public void MakeRoot(int id)
    {
        RootId = id;
        Settle();
    }

    // The top of the node's tree down to the node.
    public List<RotationNode> Path(int id)
    {
        List<RotationNode> path = [];
        for (var node = Find(id); node is not null; node = node.ParentId is { } parentId ? Find(parentId) : null)
            path.Insert(0, node);
        return path;
    }

    public int TopOf(int id) => Path(id)[0].Id;

    // The node and every node below it, the node first: what a branch delete takes, where a drop is refused, and a folded
    // node's "+N" badge (Count − 1).
    public List<RotationNode> Branch(int id)
    {
        List<RotationNode> branch = Find(id) is { } top ? [top] : [];
        for (var i = 0; i < branch.Count; i++)
        {
            var parentId = branch[i].Id;
            branch.AddRange(Nodes.Where(node => node.ParentId == parentId));
        }

        return branch;
    }

    // Where a selection of the node shows: on the node, or on the topmost folded node that hides it.
    public int Shown(int id) => Path(id).Find(node => node.Collapsed)?.Id ?? id;

    // A damaged file's tree made whole: NextId past every id (none past int.MaxValue: it throws, and Load keeps the file
    // aside), an id met twice gets a new one, a negative delay is 0 (it would run time backwards: a loop could repeat the
    // same moment forever), a place that isn't a number (NaN, ∞: nothing of the plane could be hit any more) is 0, a
    // ParentId naming no node is cut, and so is a cycle (no parentless node reaches it): walking up from each node, the
    // first node met twice loses its parent, once per cycle. Then the root and the back loops follow (Settle): a RootId
    // naming no node becomes the lowest-id parentless node, a back loop to a node that isn't there or isn't above is
    // dropped, its count and delay kept within their bounds.
    public void Repair()
    {
        NextId = Math.Max(NextId, Nodes.Count == 0 ? 1 : checked(Nodes.Max(node => node.Id) + 1));
        HashSet<int> ids = [];
        foreach (var node in Nodes)
        {
            if (!ids.Add(node.Id))
                ids.Add(node.Id = NextId++);
            node.DelayMs = Math.Max(0, node.DelayMs);
            node.CloseDelayMs = node.CloseDelayMs is { } close ? Math.Max(0, close) : null;
            (node.X, node.Y) = (double.IsFinite(node.X) ? node.X : 0, double.IsFinite(node.Y) ? node.Y : 0);
        }

        foreach (var node in Nodes)
        {
            if (node.ParentId is { } parentId && !ids.Contains(parentId))
                node.ParentId = null;
        }

        foreach (var node in Nodes)
        {
            HashSet<int> seen = [];
            for (var up = node; up.ParentId is { } parentId; up = Find(parentId)!)
            {
                if (!seen.Add(up.Id))
                {
                    up.ParentId = null;
                    break;
                }
            }
        }

        Settle();
    }

    // After every edit: the root is the top of its tree; with the root gone, the lowest-id parentless node, or none. A back
    // loop stays only on a skill node and only while its target is the node itself or one of its ancestors (a move, a delete
    // or a damaged file can take that away), its count 1-99 and its delay 0-60,000 ms.
    private void Settle()
    {
        RootId = RootId is { } id && Find(id) is not null ? TopOf(id) : Nodes.Where(node => node.ParentId is null).MinBy(node => node.Id)?.Id;
        foreach (var node in Nodes)
        {
            if (node.LoopToId is { } to && node.Kind == RotationNodeKind.Skill && Path(node.Id).Exists(up => up.Id == to))
                (node.LoopCount, node.LoopDelayMs) = (Math.Clamp(node.LoopCount, 1, 99), node.LoopDelayMs is { } ms ? Math.Clamp(ms, 0, 60_000) : null);
            else
                (node.LoopToId, node.LoopCount, node.LoopDelayMs) = (null, 0, null);
        }
    }

    // A node that gains a parent keeps its delay; a skill's 0 (a former root, a free node from the palette) becomes the
    // default after the nearest skill above. Add and Remove take no time.
    private void Attach(RotationNode node, int parentId)
    {
        node.ParentId = parentId;
        if (node.Kind != RotationNodeKind.Skill)
            node.DelayMs = 0;
        else if (node.DelayMs == 0)
            node.DelayMs = RotationData.DefaultDelay(Path(parentId).FindLast(above => above.Kind == RotationNodeKind.Skill)?.SkillId ?? 0, node.SkillId).Ms;
    }
}

// A number the explorer can't use (NaN, ∞) still saves, so one never blocks every later save; a null where the types allow
// none makes the file unreadable.
[JsonSourceGenerationOptions(UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals, RespectNullableAnnotations = true)]
[JsonSerializable(typeof(RotationExplorerFile))]
internal sealed partial class RotationExplorerJsonContext : JsonSerializerContext;

// An export's names in camelCase, indented; numbers and nulls as explorer.json takes them.
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true, UseStringEnumConverter = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(RotationExport))]
internal sealed partial class RotationExportJsonContext : JsonSerializerContext;
