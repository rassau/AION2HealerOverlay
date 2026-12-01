using System.ComponentModel;
using System.Globalization;
using Avalonia.Threading;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Twins;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Logging;
using Cloris.Aion2Flow.Services.Rotation;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cloris.Aion2Flow.ViewModels;

// The rotation explorer's window (RotationExplorerWindow): per character a plane of skill rotations, each node with its
// loop DPS and path damage from the engine (Services/Rotation), the stats they're worked out with on the left (the game's
// for the character, the ones they saved, else the example Cleric's; each one editable) and the own skills to place on the
// right with their levels. Its file,
// explorer.json next to the settings, and the levels fights sent are read at open off the UI thread; the file is saved a
// second after a change and at once on closing, the root's tree goes to the engine 150 ms after the last change.
public sealed partial class RotationExplorerViewModel : ObservableObject, IDisposable
{
    // Read only, never handed to the engine: the example's levels, picks and values.
    private static readonly PlayerStats Example = PlayerStats.Example;
    private static readonly TargetModel Dummy = TargetModel.Dummy;
    private static readonly IReadOnlyDictionary<int, IReadOnlySet<string>> NoneOpen = new Dictionary<int, IReadOnlySet<string>>();

    private readonly GameResourceService _resources;
    private readonly LocalizationService _localization;
    private readonly DigitalTwinLibrary _twinLibrary;
    private readonly DigitalTwinService _twins;
    private readonly SettingsFlyoutViewModel _settings;
    private readonly string _path;
    private readonly Func<(int ServerId, string Name)?>? _myself;
    private readonly Func<StatsArrival?>? _arrivalStats;
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer _submitTimer = new() { Interval = TimeSpan.FromMilliseconds(150) };
    // Asks for the game's last arrival table each second: the game may name whom it's for a little after it came.
    private readonly DispatcherTimer _arrivalTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly RotationWorker _worker;
    // Each node's last numbers with the loop length they're for: kept while newer ones are worked out.
    private readonly Dictionary<int, (PathResult Result, double LoopMinutes)> _values = [];
    // Each own skill's level and where it comes from (4.5), by base id; a chain skill takes its parent's.
    private readonly Dictionary<int, (int Level, string Source, bool Seen, bool Edited)> _levels = [];
    private Dictionary<int, PaletteRow> _rows = [];
    // The ids of the root's tree: the others are fragments.
    private HashSet<int> _inRoot = [];
    private IReadOnlyDictionary<int, IReadOnlySet<string>> _possiblyOpen = NoneOpen;
    // Null until it's read.
    private RotationExplorerFile? _file;
    private Dictionary<(int ServerId, string Name), SeenSkillLevels> _seen = [];
    private RotationCharacter? _character;
    // The shown character's class (the Cleric while it isn't known): an export's, and what an import must be for.
    private CharacterClass _class = CharacterClass.Cleric;
    private bool _found;
    // The character's newest twin (cached, never looked up here) and the levels the last fight sent for them.
    private DigitalTwin? _twin;
    private SeenSkillLevels? _fight;
    // The stats before your edits and where they come from (Refresh sets them).
    private StatsBase _base = StatsBase.Example;
    // The inputs as the palette and the hovers use them, on the UI thread only (each submission gets its own).
    private PlayerStats _stats = PlayerStats.Example;
    private TargetModel _target = TargetModel.Dummy;
    private ClericKit _kit = new(PlayerStats.Example, TargetModel.Dummy);
    private RotationSimulator _simulator = new(PlayerStats.Example, TargetModel.Dummy);
    private int _serial, _inputs;
    private bool _complete, _failed, _disposed;

    // file: explorer.json's path. myself: the player's character (as the game named it, or remembered). arrivalStats: the
    // game's stat table of the last map arrival with the character it came for (null: none for a character the game names).
    public RotationExplorerViewModel(GameResourceService resources, LocalizationService localization, DigitalTwinLibrary twinLibrary,
        DigitalTwinService twins, SettingsFlyoutViewModel settings, string file, Func<(int ServerId, string Name)?>? myself = null,
        Func<StatsArrival?>? arrivalStats = null)
    {
        (_resources, _localization, _twinLibrary, _twins, _settings, _path, _myself, _arrivalStats) =
            (resources, localization, twinLibrary, twins, settings, file, myself, arrivalStats);
        // ponytail: built once, so a language switch leaves the drop-downs' texts, the target's name and the hint as they
        // were; English only until step 1c, which brings the other languages and rebuilds them (target by key, loop by
        // minutes).
        Targets = [new TargetOption("dummy", localization["RotationExplorer_Dummy"])];
        SelectedTarget = Targets[0];
        LoopChoices = [.. new[] { 1, 2, 3, 4, 5, 10 }.Select(minutes =>
            new LoopChoice(minutes, string.Format(CultureInfo.CurrentCulture, localization["RotationExplorer_LoopMinutes"], minutes)))];
        SelectedLoop = LoopChoices[1];
        PathSummary = localization["RotationExplorer_ExampleShort"];
        PathSummaryTip = localization["RotationExplorer_Example"];
        HintText = localization["RotationExplorer_Hint"];
        _saveTimer.Tick += (_, _) => Save();
        _submitTimer.Tick += (_, _) => Submit();
        _arrivalTimer.Tick += (_, _) => StatsArrived();
        if (arrivalStats is not null)
            _arrivalTimer.Start();
        _worker = new RotationWorker(results => Dispatcher.UIThread.Post(() => Show(results)));
        settings.PropertyChanged += OnSettingsChanged;
        localization.LanguageChanged += OnLanguageChanged;
        resources.ResourcesChanged += OnResourcesChanged;
        twins.Changed += OnTwinChanged;
        _ = Task.Run(() =>
        {
            var read = RotationExplorerFile.Load(file);
            var seen = twinLibrary.LoadSeenLevels();
            Dispatcher.UIThread.Post(() => OnLoaded(read, seen));
        });
    }

    // The plane's top bar: what the skills hit (the training dummy in phase 1) and how long each node's loop runs, 1, 2, 3,
    // 4, 5 or 10 minutes, the file's for every character (null only while a drop-down lets go of it).
    public IReadOnlyList<TargetOption> Targets { get; }

    [ObservableProperty]
    public partial TargetOption? SelectedTarget { get; set; }

    public IReadOnlyList<LoopChoice> LoopChoices { get; }

    [ObservableProperty]
    public partial LoopChoice? SelectedLoop { get; set; }

    // Right of them: "example stats", then the selected path's numbers; on hover where the stats come from.
    [ObservableProperty]
    public partial string PathSummary { get; set; }

    [ObservableProperty]
    public partial string PathSummaryTip { get; set; }

    // Under the plane: what the mouse and the keys do there.
    [ObservableProperty]
    public partial string HintText { get; set; }

    // The class is the Cleric's, the only one the engine models: the stats and the palette show, and the root's tree is
    // worked out. Without a character there's no tree (Tree is null), so the plane takes no edits; Note says why.
    [ObservableProperty]
    public partial bool IsModelled { get; set; }

    // Above the palette: no character yet, a class not modelled, or the Cleric assumed (D12).
    [ObservableProperty]
    public partial string? Note { get; set; }

    // The left panel (4.4): where the stats come from, its button (Save while they're the game's, Use the game's while
    // they're saved, none for the example's), the player's stats, then the target's under its name.
    [ObservableProperty]
    public partial string StatsNote { get; set; } = "";

    [ObservableProperty]
    public partial string? StatsButtonText { get; set; }

    [ObservableProperty]
    public partial string? StatsButtonTip { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<StatRow> PlayerRows { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<StatRow> TargetRows { get; set; } = [];

    // The right panel (4.5): active skills (each chain skill after the skill whose level it takes), stigmas, passives.
    [ObservableProperty]
    public partial IReadOnlyList<PaletteGroup> Groups { get; set; } = [];

    // For the plane's own texts (its menu, the empty plane).
    public LocalizationService Localization => _localization;

    // The shown character's plane (null without a character): the plane lays it out and changes it only through the
    // methods below.
    public RotationTree? Tree => _character?.Tree;

    public int? SelectedId { get; private set; }

    // The plane's buff and debuff marks of the kinds switched on in the settings (RotationMarks), worked out at each
    // submission, whenever the inputs change (Refresh) and at each switch; none while all four are off. A change comes with
    // PlaneChanged.
    public IReadOnlyList<AuraMark> Marks { get; private set; } = [];

    // The skip badges as a share of the visits ("86.3%") instead of the counts (the settings' Rotation explorer tab).
    public bool LeftOutAsPercent => _settings.RotationExplorerLeftOutAsPercent;

    // The plane should draw anew: the tree, the selection, the numbers, the marks or the texts changed.
    public event Action? PlaneChanged;

    // explorer.json is in, and the shown character's record (for the tests).
    internal bool IsLoaded => _file is not null;

    internal RotationCharacter? Character => _character;

    // A node's last numbers (the plane's skip counts, the tests).
    internal PathResult? ResultOf(int id) => _values.TryGetValue(id, out var value) ? value.Result : null;

    // The player's character, at open and whenever the window is activated: another one brings their plane, levels and
    // stats (a character new to the file gets an empty plane, saved with their first change).
    public void FindCharacter()
    {
        if (_file is null || _disposed)
            return;

        var key = _myself?.Invoke() is { } me ? DigitalTwinLibrary.PlayerKey(me.ServerId, me.Name) : ((int ServerId, string Name)?)null;
        var shown = _character is { } current ? DigitalTwinLibrary.PlayerKey(current.ServerId, current.Character) : ((int ServerId, string Name)?)null;
        if (_found && key == shown)
        {
            StatsArrived();                                  // one that came before the game named them
            return;
        }

        _found = true;
        _character = key is { } found
            ? _file.Characters.Find(character => character.ServerId == found.ServerId && string.Equals(character.Character, found.Name, StringComparison.OrdinalIgnoreCase))
            : null;
        if (key is { } added && _character is null)
            _file.Characters.Add(_character = new RotationCharacter { ServerId = added.ServerId, Character = added.Name });
        if (TakeArrival())
            Changed();
        SelectedId = null;
        _values.Clear();
        (_possiblyOpen, _complete, _failed) = (NoneOpen, false, false);
        Refresh(rebuild: true);
    }

    // The plane's edits (4.7, 4.10), each saved a second later and worked out 150 ms later: ids name nodes of Tree, x and y
    // are world px of a node's centre, scale the plane's px per ms.

    // A skill from the palette: the last child of parentId (a click passes the selected node), else free at x, y (the
    // first node on an empty plane is the root); its delay the default after the nearest skill above. It's selected.
    public int AddSkill(int skillId, int? parentId, double x, double y)
    {
        if (Tree is not { } tree)
            return 0;

        var node = tree.Add(new RotationNode
        {
            Kind = RotationNodeKind.Skill,
            SkillId = skillId,
            ParentId = parentId is { } parent && tree.Find(parent) is not null ? parent : null,
            X = x,
            Y = y,
        });
        SelectedId = node.Id;
        TreeEdited();
        return node.Id;
    }

    // Refused onto the node itself or into its own branch (the drag's preview asks too).
    public bool CanReparent(int id, int parentId) => Tree?.CanReparent(id, parentId) == true;

    // The node with its branch under parentId, keeping its delay; false where refused.
    public bool Reparent(int id, int parentId)
    {
        if (Tree?.Reparent(id, parentId) != true)
            return false;

        TreeEdited();
        return true;
    }

    // The node with its branch to x, y without a parent: a fragment, or a parentless node's tree moved there.
    public void Detach(int id, double x, double y)
    {
        if (Tree is not { } tree || tree.Find(id) is null)
            return;

        tree.Detach(id, x, y);
        TreeEdited();
    }

    public void MakeRoot(int id)
    {
        if (Tree is not { } tree || tree.Find(id) is null)
            return;

        tree.MakeRoot(id);
        TreeEdited();
    }

    // One node out: its children go to its parent with their own delays; the root's first child becomes the root. A
    // parentless node's children stay where the plane drew them (its scale, sizes and marks).
    public void Delete(int id, double scale, IReadOnlyDictionary<int, NodeSize>? sizes = null, IReadOnlyList<EdgeMark>? marks = null)
    {
        if (Tree is not { } tree || tree.Find(id) is null)
            return;

        tree.Delete(id, scale, sizes, marks);
        TreeEdited();
    }

    public void DeleteBranch(int id)
    {
        if (Tree is not { } tree || tree.Find(id) is null)
            return;

        tree.DeleteBranch(id);
        TreeEdited();
    }

    // A skill node's delay from its parent's cast, 0-60,000 ms (marks take no time; a parentless node has none to set).
    public void SetDelay(int id, int ms)
    {
        ms = Math.Clamp(ms, 0, 60_000);
        if (Tree?.Find(id) is not { Kind: RotationNodeKind.Skill, ParentId: not null } node || node.DelayMs == ms)
            return;

        node.DelayMs = ms;
        TreeEdited();
    }

    // The way back to the root when the node's loop ends there, 0 ms or more (see ClosingDelayOf).
    public void SetClosingDelay(int id, int ms)
    {
        if (Tree?.Find(id) is not { } node || node.CloseDelayMs == Math.Max(0, ms))
            return;

        node.CloseDelayMs = Math.Max(0, ms);
        TreeEdited();
    }

    // The node's closing delay: its own, else the measured gap from the nearest skill at or above it into its tree's top.
    public int ClosingDelayOf(int id)
    {
        if (Tree?.Path(id) is not [var top, ..] path)
            return 0;

        return path[^1].CloseDelayMs
            ?? RotationData.DefaultDelay(path.FindLast(static node => node.Kind == RotationNodeKind.Skill)?.SkillId ?? 0, top.SkillId).Ms;
    }

    // A back loop goes from a skill node to the node itself or one of its ancestors.
    public bool CanLoopTo(int id, int targetId) =>
        Tree is { } tree && tree.Find(id) is { Kind: RotationNodeKind.Skill } && tree.Path(id).Exists(node => node.Id == targetId);

    // The node's back loop (one per node, a new one replaces it): to targetId, count times back (1-99), waiting delayMs each
    // time back (0-60,000 ms; null: the default, which follows the target, see DefaultLoopDelay).
    public void SetLoop(int id, int targetId, int count, int? delayMs)
    {
        if (!CanLoopTo(id, targetId))
            return;

        var node = Tree!.Find(id)!;
        var loop = (targetId, Math.Clamp(count, 1, 99), delayMs is { } ms ? Math.Clamp(ms, 0, 60_000) : (int?)null);
        if ((node.LoopToId, node.LoopCount, node.LoopDelayMs) == loop)
            return;

        (node.LoopToId, node.LoopCount, node.LoopDelayMs) = loop;
        TreeEdited();
    }

    public void RemoveLoop(int id)
    {
        if (Tree?.Find(id) is not { LoopToId: not null } node)
            return;

        (node.LoopToId, node.LoopCount, node.LoopDelayMs) = (null, 0, null);
        TreeEdited();
    }

    // A back loop's delay when none is set: the measured pair delay from the node's skill into the target's, else the gap
    // after the node's skill.
    public int DefaultLoopDelay(int id, int targetId) =>
        Tree is { } tree && tree.Find(id) is { } node && tree.Find(targetId) is { } target ? RotationData.DefaultDelay(node.SkillId, target.SkillId).Ms : 0;

    // A node's name as its hover has it (the plane's back loop editor).
    public string NameOf(int id) => Tree?.Find(id) is { } node ? NameOf(node) : "";

    // "Back loop: to Earth's Retribution, 2 times, +650 ms back": the node's hover's line for its own back loop; null without one.
    public string? LoopTipOf(int id) =>
        Tree is { } tree && tree.Find(id) is { LoopToId: { } to } node && tree.Find(to) is { } target
            ? Format("RotationExplorer_TipLoopBack", NameOf(target), node.LoopCount, N0(node.LoopDelay(target)))
            : null;

    // Not saved; while numbers are still being worked out, the selected path goes first.
    public void Select(int? id)
    {
        var chosen = id is { } wanted && Tree?.Find(wanted) is not null ? id : null;
        if (chosen == SelectedId)
            return;

        SelectedId = chosen;
        if (!_complete)
            Resubmit();
        UpdateSummary();
        PlaneChanged?.Invoke();
    }

    // What the plane draws for a node (see NodeLook).
    public NodeLook LookOf(int id)
    {
        if (Tree?.Find(id) is not { } node)
            return new NodeLook(null, "", "–", "–", null, true, false, false, false, false, false);

        var look = new NodeLook(_resources.ResolveSkillIconAssetName(SkillIdOf(node)),
            node.Kind == RotationNodeKind.Skill && node.ParentId is not null ? node.DelayMs.ToString("N0", CultureInfo.CurrentCulture) : "",
            "…", "…",
            node.Kind != RotationNodeKind.Add ? null
                : BuffOf(node)?.DurationMs is { } duration && double.IsFinite(duration) ? FightGraph.Seconds(duration / 1_000) : "∞",
            Free: !_inRoot.Contains(id), false, false, false, false, false);
        if (look.Free || !IsModelled)
            return look with { Dps = "–", Damage = "–" };
        if (!_values.TryGetValue(id, out var value) || value.Result.Steps.Length == 0)
            return look;

        var result = value.Result;
        return look with
        {
            Dps = FightGraph.Compact(result.LoopDps),
            Damage = FightGraph.Compact(result.PathDamage),
            Skipped = node.Kind == RotationNodeKind.Skill && result.Cast.CastShare == 0,
            Invalid = result.Flags.HasFlag(RotationFlags.NeverCast)
                || node.Kind == RotationNodeKind.Remove && _complete && !(BuffOf(node) is { } removed && _possiblyOpen.GetValueOrDefault(id)?.Contains(removed.AuraKey) == true),
            Luck = result.Steps[^1].Luck,
            Warning = result.Warnings != NodeWarnings.None,
            NotModelled = (result.Flags & (RotationFlags.NotModelled | RotationFlags.Untested)) != 0,
        };
    }

    // A node's hover (4.9): the skill at its palette level; for a skill node of the root's tree with numbers, this cast, when
    // it's cast, the path once, the loop and the luck mark; in orange what may make a number off (Warnings: the picks the
    // model can't price on the way here too), in red what the loop and this pass left out, or a Remove node's nothing to
    // remove (Problems); faded the level's source, the delay, its back loop, and whether it's the root or not connected to it.
    public SkillTip? TipOf(int id)
    {
        if (Tree is not { } tree || tree.Find(id) is not { } node)
            return null;

        var name = NameOf(node);
        var tip = node.Kind == RotationNodeKind.Skill && _rows.GetValueOrDefault(node.SkillId / 10_000 * 10_000)?.Tip is { } rowTip
            ? rowTip
            : SkillTip.For(SkillIdOf(node), name, name, _localization);
        var path = tree.Path(id);
        List<string> lines = [], warnings = [], problems = [];
        if (node.Kind == RotationNodeKind.Skill && _inRoot.Contains(id) && IsModelled && _values.TryGetValue(id, out var value) && value.Result.Steps.Length > 0)
        {
            var result = value.Result;
            // Back loops cut before the walk came to it: no time, no path and no reason of its own (the cut's line says why).
            var reached = !result.Flags.HasFlag(RotationFlags.LoopsCut) || result.Steps[^1].Visits > 0;
            // Never cast in the path's own pass: what one would bring. A cast without damage (a buff) has no line.
            var cast = result.Cast.CastShare > 0 ? result.Cast : _simulator.ExpectedCast(node.SkillId);
            if (cast.Mean > 0)
                lines.Add(Format("RotationExplorer_TipCast", N0(cast.Mean)) + Breakdown(cast));
            if (cast.Sd > 0)
                lines.Add(Format("RotationExplorer_TipLuck", N0(cast.Mean - cast.Sd), N0(cast.Mean + cast.Sd)));
            if (reached)
            {
                lines.Add(Format("RotationExplorer_TipTime", Seconds(result.NodeAtMs)));
                lines.Add(Format("RotationExplorer_TipPath", Number(result.PathDamage), Number(result.LandedByNode)));
            }

            var passes = Math.Max(1, result.Passes);
            lines.Add(Format("RotationExplorer_TipLoop", Seconds(value.LoopMinutes * 60_000 / passes), passes, FightGraph.Time((int)(value.LoopMinutes * 60)),
                Number(result.LoopDps), result.LoopBand * 100));
            if (result.Steps[^1].Luck)
                lines.Add(Format("RotationExplorer_TipLuckMark", DrawOf(node.SkillId), result.Worlds));
            if (result.Warnings.HasFlag(NodeWarnings.FasterThanMeasured))
                warnings.Add(Format("RotationExplorer_Rule_FasterThanMeasured", name, (_kit.Cast(node.SkillId).RepeatWarnMs / 1_000).ToString("0.#", CultureInfo.CurrentCulture)));
            if (result.Warnings.HasFlag(NodeWarnings.ChainUnusual))
                warnings.Add(Format("RotationExplorer_Rule_ChainUnusual", name, SkillName(RotationData.Skill(node.SkillId)?.Chain?.After ?? 0)));
            if (result.Flags.HasFlag(RotationFlags.NotModelled)
                && path.Select(step => step.Kind == RotationNodeKind.Skill ? _kit.Cast(step.SkillId).NotModelled : BuffOf(step)?.Effect.NotModelled)
                    .FirstOrDefault(static note => note is not null) is { } notModelled)
                warnings.Add(Format("RotationExplorer_TipNotModelled", notModelled));
            if (result.Flags.HasFlag(RotationFlags.LoopsCut))
                warnings.Add(_localization["RotationExplorer_TipLoopCut"]);
            var skips = Enumerable.Range(0, Math.Min(path.Count, result.Steps.Length))
                .Where(i => result.Steps[i].Visits - result.Steps[i].Cast >= 0.05)
                .Select(i => Format("RotationExplorer_TipSkipItem", NameOf(path[i]), result.Steps[i].Visits - result.Steps[i].Cast, result.Steps[i].Visits))
                .ToList();
            if (skips.Count > 0)
                problems.Add(Format("RotationExplorer_TipSkips", string.Join(", ", skips)));
            if (result.Cast.CastShare == 0 && reached)
                problems.Add(Format("RotationExplorer_TipSkippedHere", RuleOf(node, result.Steps[^1].Reason)));
        }
        else if (node.Kind == RotationNodeKind.Remove && LookOf(id).Invalid)
        {
            problems.Add(_localization["RotationExplorer_NothingToRemove"]);
        }

        // The picks the model can't price of every skill on the way here, as its "?" counts them.
        warnings.AddRange(path.Where(static step => step.Kind == RotationNodeKind.Skill).Select(static step => step.SkillId / 10_000 * 10_000).Distinct()
            .SelectMany(SpecWarnings));
        return tip with
        {
            Expected = Lines(lines),
            Warnings = Lines(warnings),
            Problems = Lines(problems),
            EffectNote = Lines(tip.EffectNote, DelayTipOf(id), LoopTipOf(id),
                tree.RootId == id ? _localization["RotationExplorer_Root"] : _inRoot.Contains(id) ? null : _localization["RotationExplorer_Unconnected"]),
        };
    }

    // A skill node's delay line, its hover's and its edge label's (the plane); null for a node without a parent and a mark.
    public string? DelayTipOf(int id) =>
        Tree is { } tree && tree.Find(id) is { Kind: RotationNodeKind.Skill, ParentId: not null } node ? DelayNote(tree, node) : null;

    // What the plane shows for a buff or debuff mark: the icon of the node whose cast or Add opened its window (an Add node's
    // giver's), the time it's still on after the path's last node ("+288 s"; null on any other mark), and its hover: what it
    // is and where it's on (one still on lasts past the path: it stands after the path's last node, not where it ends), how
    // long after its source it starts or ends (still on: how long it's on from its source) and when that was, a renewal, the
    // time still on, and inside a back loop its time in the pass and the turn. Earth Punishment's buff on you is named
    // Earth's Blessing.
    public (string? Icon, string? Left, string Tip) MarkLookOf(AuraMark mark)
    {
        var source = NameOf(mark.SourceId);
        var name = mark.Key == "EB" ? _localization["RotationExplorer_EarthsBlessing"] : source;
        var onYou = mark.Side == AuraSide.Owner;
        var added = Tree?.Find(mark.SourceId)?.Kind == RotationNodeKind.Add;
        var (at, left) = (Seconds(mark.SourceMs), mark.LeftMs is { } ms ? Span(ms) : null);
        var tip = Lines(
            Format(mark.Start ? onYou ? "RotationExplorer_MarkStartsOnYou" : "RotationExplorer_MarkStartsOnTarget"
                : left is not null ? onYou ? "RotationExplorer_MarkLastsOnYou" : "RotationExplorer_MarkLastsOnTarget"
                : onYou ? "RotationExplorer_MarkEndsOnYou" : "RotationExplorer_MarkEndsOnTarget", name),
            !mark.Start && left is null ? Format(added ? "RotationExplorer_MarkAfterAdded" : "RotationExplorer_MarkAfterCast", Span(mark.PassMs - mark.SourceMs), source, at)
                : double.IsPositiveInfinity(mark.DurationMs) ? Format("RotationExplorer_MarkUntilRemoved", source, at)
                : Format(added ? "RotationExplorer_MarkForAdded" : "RotationExplorer_MarkFor", Span(mark.DurationMs), source, at),
            mark.Renews ? _localization["RotationExplorer_MarkRenews"] : null,
            left is null ? null : Format("RotationExplorer_MarkStillOn", left),
            mark.Turn > 1 ? Format("RotationExplorer_MarkTurn", Seconds(mark.PassMs), mark.Turn) : null)!;
        return (LookOf(mark.SourceId).Icon, left is null ? null : "+" + left, tip);
    }

    // The root's tree as the engine takes it, root first (fragments stay out): a skill node's skill; an Add node's buff or
    // debuff at its giver's palette level, for its own duration or the giver's (+∞ until removed); a Remove node with the
    // key it ends; each node's closing delay (see ClosingDelayOf) and back loop with its delay (RotationNode.LoopDelay).
    internal RotationNodeSpec[] Specs()
    {
        if (!IsModelled || Tree is not { RootId: { } rootId } tree)
            return [];

        var branch = tree.Branch(rootId);
        Dictionary<int, int> skillAbove = [];
        var specs = new RotationNodeSpec[branch.Count];
        for (var i = 0; i < branch.Count; i++)          // parents before children
        {
            var node = branch[i];
            skillAbove[node.Id] = node.Kind == RotationNodeKind.Skill ? node.SkillId : node.ParentId is { } parent ? skillAbove[parent] : 0;
            var closing = node.CloseDelayMs ?? RotationData.DefaultDelay(skillAbove[node.Id], branch[0].SkillId).Ms;
            var loop = node.LoopToId is { } to && tree.Find(to) is { } target ? new BackLoop(to, node.LoopCount, node.LoopDelay(target)) : null;
            specs[i] = new RotationNodeSpec(node.Id, node.ParentId, node.Kind, node.SkillId, node.DelayMs, closing, BuffOf(node), loop);
        }

        return specs;
    }

    // A value typed for a stat: the current culture's number, a percent row's in percent (with its % or without). Text that
    // isn't a number, and what the engine can't use ("NaN", "∞", "1e999"), changes nothing.
    internal void SetStat(StatRow row, string? text)
    {
        if (_character is not { } me || !row.Field.Editable || text?.Trim() is not { Length: > 0 } typed)
            return;

        var percent = typed.EndsWith('%');
        if (percent && !row.Field.Percent
            || !double.TryParse(percent ? typed[..^1] : typed, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var value))
            return;

        value = row.Field.Percent ? value / 100 : value;
        if (!double.IsFinite(value))
            return;

        if (!row.Field.OfTarget)
            me.Edits[row.Field.Key] = value;
        else if (me.TargetEdits.TryGetValue(TargetKey, out var edits))
            edits[row.Field.Key] = value;
        else
            me.TargetEdits[TargetKey] = new Dictionary<string, double> { [row.Field.Key] = value };
        Changed();
        Refresh(rebuild: false);
    }

    // The arrow: back to the value the stats came with (the game's, the saved or the example's).
    internal void ResetStat(StatRow row)
    {
        if (EditsOf(row.Field)?.Remove(row.Field.Key) != true)
            return;

        Changed();
        Refresh(rebuild: false);
    }

    // The level the steppers or the typed value set, 1 to the skill's max: back at the observed level, it's no change of
    // yours any more.
    internal void SetLevel(PaletteRow row, int level)
    {
        level = Math.Clamp(level, 1, row.Max);
        if (_character is not { } me || !row.HasLevel || level == row.Level)
            return;

        if (level == Math.Clamp(Observed(row.SkillId).Level, 1, row.Max))
            me.Levels.Remove(row.SkillId);
        else
            me.Levels[row.SkillId] = level;
        Changed();
        Refresh(rebuild: false);
    }

    internal void TypeLevel(PaletteRow row, string? text)
    {
        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var level))
            SetLevel(row, level);
    }

    // An active skill's specializations as the engine takes them, yours or else the example's; the ones that count at its
    // palette level (PlayerStats.CountedPicks) and how many may (the palette's menu).
    internal (int[] Picked, int[] Counted, int Slots) PicksOf(int skillId) =>
        (_stats.Picks.GetValueOrDefault(skillId, []), _stats.CountedPicks(skillId), PlayerStats.Slots(_stats.Level(skillId)));

    // Your specializations for an active skill (null: the example's), ascending: the example's again are no change of yours
    // any more.
    internal void SetPicks(int skillId, IEnumerable<int>? picks)
    {
        if (_character is not { } me || !RotationCharacter.CanPick(skillId))
            return;

        var example = Example.Picks.GetValueOrDefault(skillId, []);
        int[] chosen = [.. (picks ?? example).Distinct().Order()];
        if (chosen.SequenceEqual(PicksOf(skillId).Picked))
            return;

        if (chosen.SequenceEqual(example))
            me.Picks.Remove(skillId);
        else
            me.Picks[skillId] = chosen;
        Changed();
        Refresh(rebuild: false);
    }

    // The shown character's rotation for the top bar's Export: the tree with its back loops, the level the palette shows for
    // every skill of the class and every giver's the tree's Add nodes use (BuffOf's), every active skill's picks, the loop
    // length; withStats also every stat as the panel shows it and, with stats from the game, their table and its levels.
    internal RotationExport Export(bool withStats)
    {
        var me = _character!;
        var levels = _levels.ToDictionary(static pair => pair.Key, static pair => pair.Value.Level);
        foreach (var node in me.Tree.Nodes)
        {
            if (node.Kind == RotationNodeKind.Add && node.BuffKey is { } key && RotationData.Buffs.TryGetValue(key, out var buff))
                levels.TryAdd(buff.Giver, me.Levels.GetValueOrDefault(buff.Giver, 20));
        }

        Dictionary<string, double> Values(bool ofTarget) =>
            RotationStats.Fields.Where(field => field.OfTarget == ofTarget && Shows(field)).ToDictionary(static field => field.Key, field => field.Get(_stats, _target));
        return new RotationExport
        {
            Format = RotationExport.Name,
            Version = 1,
            Class = _class,
            LoopMinutes = _file!.LoopMinutes,
            Target = TargetKey,
            Tree = me.Tree,
            Levels = levels,
            Picks = _levels.Keys.Where(RotationCharacter.CanPick).ToDictionary(static id => id, id => PicksOf(id).Picked),
            Stats = withStats
                ? new RotationExportStats
                {
                    Player = Values(false), Target = TargetKey, TargetStats = Values(true),
                    Table = _base.Table is { } table ? new(table) : null, TableLevels = _base.Table is null ? null : ObservedLevels(),
                }
                : null,
        };
    }

    // Whether a rotation's stats can come in: the example's only onto the example's (the two count Attack and the bracket
    // differently, so the same rows would give other numbers); stats from the game onto any.
    internal bool CanUseStats(RotationExport rotation) =>
        rotation.Stats is { } stats && (stats.Table is { Count: > 0 } || _base.Source == StatsSource.Example);

    // "This rotation is for a Templar; the explorer shows a Cleric.": why a rotation read for the Import can't come in (null:
    // it can).
    internal string? ClassNote(RotationExport rotation) =>
        rotation.Class == _class ? null
            : Format("RotationExplorer_ImportOtherClass", _localization[$"CharacterClass_{rotation.Class}"], _localization[$"CharacterClass_{_class}"]);

    // A rotation read for the Import (RotationExport.Read) in place of the shown character's tree, levels, picks and the
    // loop length; a level or picks the palette shows anyway aren't stored as yours (a skill's observed level, a giver's 20,
    // the example's picks). With useStats and stats it can use (CanUseStats): the file's table, if it has one, becomes your
    // saved stats with its levels, then every stat of the file that differs from the base's becomes your edit and the
    // others go, so the rotation counts as it did for the file. Saved a second later, nothing selected; the plane fits the
    // new tree.
    internal void Import(RotationExport rotation, bool useStats)
    {
        if (_character is not { } me || _disposed)
            return;

        var stats = useStats && CanUseStats(rotation) ? rotation.Stats : null;
        if (stats?.Table is { Count: > 0 } table)
        {
            me.SavedStats = new RotationStatsSnapshot { At = DateTimeOffset.Now, Table = new(table), Levels = new(stats.TableLevels ?? []) };
            _base = BaseOf(me);                              // the levels below and Differing compare with it
        }

        me.Tree = rotation.Tree;
        me.Levels = [];
        foreach (var (id, level) in rotation.Levels)
        {
            if (_levels.ContainsKey(id) && RotationData.Skills.TryGetValue(id, out var skill))
            {
                var set = Math.Clamp(level, 1, skill.Max);
                if (set != Math.Clamp(Observed(id).Level, 1, skill.Max))
                    me.Levels[id] = set;
            }
            else if (Math.Max(1, level) != 20 && RotationData.Buffs.Values.Any(buff => buff.Giver == id))
            {
                me.Levels[id] = Math.Max(1, level);         // below 1 every effect of the buff would be off (RotationBuffs.Resolve)
            }
        }

        me.Picks = rotation.Picks.Where(static pair => !pair.Value.SequenceEqual(Example.Picks.GetValueOrDefault(pair.Key, [])))
            .ToDictionary(static pair => pair.Key, static pair => pair.Value);
        if (stats is not null)
        {
            me.Edits = Differing(stats.Player, ofTarget: false);
            me.TargetEdits[stats.Target] = Differing(stats.TargetStats, ofTarget: true);
        }

        SelectedId = null;
        _values.Clear();
        (_possiblyOpen, _complete, _failed) = (NoneOpen, false, false);
        SelectedLoop = LoopChoices.First(choice => choice.Minutes == rotation.LoopMinutes);
        Changed();
        Refresh(rebuild: false);
    }

    // The game's last arrival table, asked for each second and on activation: the shown character's new stats while the
    // game names them.
    public void StatsArrived()
    {
        if (!TakeArrival())
            return;

        Changed();
        Refresh(rebuild: false);
    }

    // The panel's button: the game's stats as they are now kept with the palette's levels (neither follows the gear any more),
    // dated now, or the kept ones let go (the game's count again). Saved a second later.
    [RelayCommand]
    private void ToggleSavedStats()
    {
        if (_character is not { } me || _disposed)
            return;

        if (me.SavedStats is not null)
            me.SavedStats = null;
        else if (me.ReadStats is { } read)
            me.SavedStats = new RotationStatsSnapshot { At = DateTimeOffset.Now, Table = new(read.Table), Levels = ObservedLevels() };
        else
            return;

        Changed();
        Refresh(rebuild: false);
    }

    // The last arrival's table as the shown character's read stats, if it's theirs and not the one they have (the next map
    // without a gear change sends the same): true when taken. Their time is the arrival that first sent them.
    private bool TakeArrival()
    {
        if (_disposed || _character is not { } me || _arrivalStats?.Invoke() is not { } arrival
            || DigitalTwinLibrary.PlayerKey(arrival.ServerId, arrival.Name) != DigitalTwinLibrary.PlayerKey(me.ServerId, me.Character)
            || me.ReadStats is { } read && read.Table.Count == arrival.Table.Count
                && arrival.Table.All(pair => read.Table.TryGetValue(pair.Key, out var value) && value == pair.Value))
            return false;

        me.ReadStats = new RotationStatsSnapshot { At = arrival.At, Table = new(arrival.Table) };
        return true;
    }

    // Closing: a change not saved yet is saved now; nothing is taken in after this.
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _settings.PropertyChanged -= OnSettingsChanged;
        _localization.LanguageChanged -= OnLanguageChanged;
        _resources.ResourcesChanged -= OnResourcesChanged;
        _twins.Changed -= OnTwinChanged;
        _submitTimer.Stop();
        _arrivalTimer.Stop();
        _worker.Dispose();
        if (_saveTimer.IsEnabled)
            Save();
    }

    private void OnLoaded(RotationExplorerFile file, Dictionary<(int ServerId, string Name), SeenSkillLevels> seen)
    {
        if (_disposed)
            return;

        (_file, _seen) = (file, seen);
        SelectedLoop = LoopChoices.First(choice => choice.Minutes == file.LoopMinutes);
        FindCharacter();
    }

    partial void OnSelectedLoopChanged(LoopChoice? value)
    {
        if (_file is null || value is null || _file.LoopMinutes == value.Minutes)
            return;

        _file.LoopMinutes = value.Minutes;
        Changed();
        _inputs++;                                         // every number in the engine's cache is for the old length
        Resubmit();
    }

    // The live meter's class, or "Use last battle's skill levels"; the skip badges' form and the marks, drawn anew at once
    // (raised on any thread).
    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SettingsFlyoutViewModel.LocalPlayerClass) or nameof(SettingsFlyoutViewModel.UseSeenSkillLevels))
        {
            Dispatcher.UIThread.Post(() => Refresh(rebuild: true));
        }
        else if (e.PropertyName is nameof(SettingsFlyoutViewModel.RotationExplorerLeftOutAsPercent) or nameof(SettingsFlyoutViewModel.RotationExplorerBuffStarts)
            or nameof(SettingsFlyoutViewModel.RotationExplorerBuffEnds) or nameof(SettingsFlyoutViewModel.RotationExplorerDebuffStarts)
            or nameof(SettingsFlyoutViewModel.RotationExplorerDebuffEnds))
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (_disposed)
                    return;

                UpdateMarks(Specs());
                PlaneChanged?.Invoke();
            });
        }
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() => Refresh(rebuild: true));

    private void OnResourcesChanged(object? sender, string language) => Dispatcher.UIThread.Post(() => Refresh(rebuild: true));

    // A lookup of the character's own twin changed (raised off the UI thread): their class and levels may be new, and the
    // levels fights sent are read again. ponytail: a fight's new levels show at the next open or own lookup; raise an event
    // from DigitalTwinLibrary.RememberSeenLevels if that's missed.
    private void OnTwinChanged(int serverId, string name) => Dispatcher.UIThread.Post(() =>
    {
        if (_disposed || _character is not { } me || DigitalTwinLibrary.PlayerKey(serverId, name) != DigitalTwinLibrary.PlayerKey(me.ServerId, me.Character))
            return;

        _ = Task.Run(() =>
        {
            var seen = _twinLibrary.LoadSeenLevels();
            Dispatcher.UIThread.Post(() =>
            {
                _seen = seen;
                Refresh(rebuild: true);
            });
        });
    });

    // Everything shown anew. With rebuild the class (D12), the note and the rows (another character, class or language),
    // always the levels, the inputs, what the rows show, and the tree to the engine (its cache goes: the inputs may differ).
    private void Refresh(bool rebuild)
    {
        if (_file is null || _disposed)
            return;

        var me = _character;
        _twin = me is null ? null : _twins.Get(me.ServerId, me.Character).Twin;
        _fight = me is null || !_settings.UseSeenSkillLevels ? null : _seen.GetValueOrDefault(DigitalTwinLibrary.PlayerKey(me.ServerId, me.Character));
        var stats = BaseOf(me);
        rebuild |= (stats.Source == StatsSource.Example) != (_base.Source == StatsSource.Example);     // the shards' row comes or goes
        _base = stats;
        if (rebuild)
        {
            CharacterClass? characterClass = null;
            if (me is not null)
            {
                // The live meter's class is kept for the character while the game names them (not for one shown while
                // another is played); else the file's, else the newest twin's, else the Cleric's.
                if (_settings.LocalPlayerClass is { } live && me.Class != live && _myself?.Invoke() is { } now
                    && DigitalTwinLibrary.PlayerKey(now.ServerId, now.Name) == DigitalTwinLibrary.PlayerKey(me.ServerId, me.Character))
                {
                    me.Class = live;
                    Changed();
                }

                characterClass = me.Class ?? (_twin is { } twin ? DigitalTwinLibraryRow.ClassOf(twin.ClassName) : null);
            }

            _class = characterClass ?? CharacterClass.Cleric;
            IsModelled = me is not null && _class == CharacterClass.Cleric;
            Note = me is null ? _localization["RotationExplorer_NoCharacter"]
                : !IsModelled ? _localization["RotationExplorer_ClassNotModelled"]
                : characterClass is null ? _localization["RotationExplorer_ClassAssumed"]
                : null;
            Groups = IsModelled ? BuildPalette() : [];
            if (!IsModelled)
                _rows = [];
            PlayerRows = IsModelled ? [.. RotationStats.Fields.Where(field => !field.OfTarget && Shows(field)).Select(StatRowOf)] : [];
            TargetRows = IsModelled ? [.. RotationStats.Fields.Where(static field => field.OfTarget).Select(StatRowOf)] : [];
        }

        _levels.Clear();
        if (me is not null && IsModelled)
        {
            foreach (var (id, skill) in RotationData.Skills)
            {
                if (skill.Class == CharacterClass.Cleric && skill.Kind != RotationSkillKind.Chain)
                    _levels[id] = LevelOf(me, id, skill.Max);
            }
        }

        (_stats, _target) = (StatsOf(me), TargetOf(me));
        (_kit, _simulator) = (new ClericKit(_stats, _target), new RotationSimulator(_stats, _target));
        foreach (var row in _rows.Values)
            Update(row);
        foreach (var row in PlayerRows.Concat(TargetRows))
            Update(row);
        (StatsNote, StatsButtonText, StatsButtonTip) = _base.Source switch
        {
            StatsSource.Saved => (Format("RotationExplorer_StatsSaved", _base.At), _localization["RotationExplorer_UseGameStats"], _localization["RotationExplorer_UseGameStatsTip"]),
            StatsSource.Read => (Format("RotationExplorer_StatsRead", _base.At), _localization["RotationExplorer_SaveStats"], _localization["RotationExplorer_SaveStatsTip"]),
            // No button for the example's; the hidden one keeps a hover all the same (every button explains itself).
            _ => (_localization["RotationExplorer_Example"], (string?)null, _localization["RotationExplorer_SaveStatsTip"]),
        };
        _inRoot = RootTree();
        // The marks at once too: a tree that comes in (another character, an import) is laid out and fitted with its own.
        UpdateMarks(Specs());
        _inputs++;
        Resubmit();
        UpdateSummary();
        PlaneChanged?.Invoke();
    }

    // A skill's level (4.5): your setting (gold), else the observed one.
    private (int Level, string Source, bool Seen, bool Edited) LevelOf(RotationCharacter me, int skillId, int max)
    {
        var (level, source, seen, _) = Observed(skillId);
        level = Math.Clamp(level, 1, max);
        return me.Levels.TryGetValue(skillId, out var set)
            ? (Math.Clamp(set, 1, max), Format("RotationExplorer_LevelEdited", level), false, true)
            : (level, source, seen, false);
    }

    // With saved stats the level saved with them; else the newest of the level a fight sent (a stigma's range takes the
    // twin's level where it's inside, else its lowest) and the cached twin's, else the example's, else 1 (neither Known).
    private (int Level, string Source, bool Seen, bool Known) Observed(int skillId)
    {
        if (_character?.SavedStats is { } saved && saved.Levels.TryGetValue(skillId, out var kept))
            return (kept, Format("RotationExplorer_LevelSaved", saved.At.ToLocalTime()), false, true);

        (int Level, DateTimeOffset At, bool Seen)? newest = null;
        if (_fight is { } fight && DigitalTwinSheet.SeenLevel(fight, skillId) is { } sent)
            newest = (sent, fight.At, true);
        else if (_fight is { } ranged && DigitalTwinSheet.SeenRange(ranged, skillId) is { } range)
            newest = (_twin?.SkillLevel(skillId) is { } inside && range.Contains(inside) ? inside : range.Min, ranged.At, true);
        if (_twin is { } twin && twin.SkillLevel(skillId) is { } website && (newest is null || twin.FetchedAt > newest.Value.At))
            newest = (website, twin.FetchedAt, false);
        if (newest is { } found)
            return (found.Level, Format(found.Seen ? "RotationExplorer_LevelSeen" : "RotationExplorer_LevelWebsite", found.At.ToLocalTime()), found.Seen, true);

        return Example.MeasuredLevels.TryGetValue(skillId, out var example)
            ? (example, _localization["RotationExplorer_LevelExample"], false, false)
            : (1, _localization["RotationExplorer_LevelUnknown"], false, false);
    }

    // Fresh records for the engine (D9): the base stats with the palette's levels, your picks over the example's and your
    // edits, the base's dummy with yours for it. Stats from the table hold the passives at the levels observed (or saved).
    private PlayerStats StatsOf(RotationCharacter? me)
    {
        var stats = _base.Stats with
        {
            Levels = _levels.ToDictionary(static pair => pair.Key, static pair => pair.Value.Level),
            MeasuredLevels = _base.Source == StatsSource.Example ? new(_base.Stats.MeasuredLevels) : ObservedLevels(),
            Picks = new(Example.Picks),
        };
        foreach (var (skillId, picks) in me?.Picks ?? [])
            stats.Picks[skillId] = [.. picks];
        foreach (var field in RotationStats.Fields)
        {
            if (me is not null && !field.OfTarget && Shows(field) && field.With is { } change && me.Edits.TryGetValue(field.Key, out var value))
                stats = change(stats, Dummy, value).Stats;
        }

        return stats;
    }

    private TargetModel TargetOf(RotationCharacter? me)
    {
        var target = _base.Target;
        if (me is null || !me.TargetEdits.TryGetValue(TargetKey, out var edits))
            return target;

        foreach (var field in RotationStats.Fields)
        {
            if (field.OfTarget && field.With is { } change && edits.TryGetValue(field.Key, out var value))
                target = change(Example, target, value).Target;
        }

        return target;
    }

    private string TargetKey => (SelectedTarget ?? Targets[0]).Key;

    // The stats before your edits: the ones you saved, else the game's last for you, else the example's.
    private static StatsBase BaseOf(RotationCharacter? me) =>
        me?.SavedStats is { } saved ? new(PlayerStats.FromTable(saved.Table), TargetModel.DummyFor(saved.Table), StatsSource.Saved, saved.At.ToLocalTime(), saved.Table)
        : me?.ReadStats is { } read ? new(PlayerStats.FromTable(read.Table), TargetModel.DummyFor(read.Table), StatsSource.Read, read.At.ToLocalTime(), read.Table)
        : StatsBase.Example;

    // Power Shards' row only with stats from the table: the example's numbers have them in already.
    private bool Shows(StatField field) => field.Key != "powerShards" || _base.Source != StatsSource.Example;

    // Every own skill's level as observed or saved, not as you set it. One never observed takes the palette's: the table
    // holds the passives at their real level, so a guess (the example's) mustn't count a difference against it.
    private Dictionary<int, int> ObservedLevels() =>
        _levels.ToDictionary(static pair => pair.Key,
            pair => Observed(pair.Key) is { Known: true } seen ? Math.Clamp(seen.Level, 1, RotationData.Skills[pair.Key].Max) : pair.Value.Level);

    // A file's stats that differ from the base's (the editable ones shown): your edits after an import with them.
    // ponytail: a target's are compared with the base's dummy, phase 1's only target (the file's top-level target isn't
    // chosen either); phase 3's targets compare with their own model and pick the file's target.
    private Dictionary<string, double> Differing(Dictionary<string, double> values, bool ofTarget) =>
        RotationStats.Fields.Where(field => field.OfTarget == ofTarget && field.Editable && Shows(field) && values.TryGetValue(field.Key, out var value)
                && double.IsFinite(value) && value != field.Get(_base.Stats, _base.Target))
            .ToDictionary(static field => field.Key, field => values[field.Key]);

    private Dictionary<string, double>? EditsOf(StatField field) =>
        _character is not { } me ? null : field.OfTarget ? me.TargetEdits.GetValueOrDefault(TargetKey) : me.Edits;

    private StatRow StatRowOf(StatField field)
    {
        var key = "RotationExplorer_Stat_" + char.ToUpperInvariant(field.Key[0]) + field.Key[1..];
        var label = _localization[field.Key == "defense" ? "RotationExplorer_Stat_NoDefense" : key];
        return new StatRow(field, this) { Label = label, Tip = field.Key == "defense" ? label : _localization[key + "Tip"] };
    }

    // A stat's value as edited (the defense row: share and cut), gold once edited; its hover names the base's value (the
    // game's, the saved or the example's), a read-only row's what it is.
    private void Update(StatRow row)
    {
        var field = row.Field;
        row.Value = field.Key == "defense"
            ? string.Format(CultureInfo.CurrentCulture, "{0:0.###} / {1:N0}", _target.Share, _target.Cut)
            : Shown(field, field.Get(_stats, _target));
        row.IsEdited = EditsOf(field)?.ContainsKey(field.Key) == true;
        var tip = (_base.Source, row.IsEdited) switch
        {
            (StatsSource.Saved, true) => "RotationExplorer_StatSavedEdited",
            (StatsSource.Saved, false) => "RotationExplorer_StatSaved",
            (StatsSource.Read, true) => "RotationExplorer_StatReadEdited",
            (StatsSource.Read, false) => "RotationExplorer_StatRead",
            (_, true) => "RotationExplorer_StatEdited",
            _ => "RotationExplorer_StatExample",
        };
        row.ValueTip = !field.Editable ? row.Tip : Format(tip, Shown(field, field.Get(_base.Stats, _base.Target)));
    }

    // "3,099", "94.5%".
    private static string Shown(StatField field, double value) =>
        field.Percent ? (value * 100).ToString("0.#", CultureInfo.CurrentCulture) + "%" : value.ToString("N0", CultureInfo.CurrentCulture);

    // The Cleric's own skills by kind, each chain skill right after the skill whose level it takes.
    private List<PaletteGroup> BuildPalette()
    {
        var skills = RotationData.Skills.Where(static pair => pair.Value.Class == CharacterClass.Cleric).OrderBy(static pair => pair.Key).ToList();
        _rows = skills.ToDictionary(static pair => pair.Key, pair => new PaletteRow(pair.Key, this)
        {
            Name = SkillName(pair.Key),
            IconAssetName = _resources.ResolveSkillIconAssetName(pair.Key),
            Kind = pair.Value.Kind,
            Max = pair.Value.Max,
        });
        IEnumerable<PaletteRow> Of(RotationSkillKind kind) => skills.Where(pair => pair.Value.Kind == kind).Select(pair => _rows[pair.Key]);
        var actives = Of(RotationSkillKind.Active).SelectMany(row => Of(RotationSkillKind.Chain).Where(chain => LevelSkill(chain.SkillId) == row.SkillId).Prepend(row));
        return
        [
            new PaletteGroup(_localization["Twin_ActiveSkills"], [.. actives]),
            new PaletteGroup(_localization["Twin_Stigmas"], [.. Of(RotationSkillKind.Stigma)]),
            new PaletteGroup(_localization["Twin_PassiveSkills"], [.. Of(RotationSkillKind.Passive)]),
        ];
    }

    // A row's level and where it comes from, its tier pips or its picks (yours or the example's; struck through where they
    // don't count), and its hover: the skill at that level with what one cast does against the target without buffs (a
    // passive: the level its numbers were measured at), in orange the picks the model can't price.
    private void Update(PaletteRow row)
    {
        var (level, source, seen, edited) = _levels.TryGetValue(LevelSkill(row.SkillId), out var known)
            ? known
            : (1, _localization["RotationExplorer_LevelUnknown"], false, false);
        (row.Level, row.IsLevelSeen, row.IsLevelEdited) = (level, seen, edited);
        row.LevelTip = Format("RotationExplorer_LevelTip", level, source);
        var levelNote = Format("RotationExplorer_LevelNote", level, source);
        var specs = SkillSpecializations.Get(row.SkillId)?.Specializations ?? [];
        row.Tiers = row.Kind == RotationSkillKind.Stigma
            ? [.. specs.Where(static spec => spec.SkillLevel is not null)
                .Select(spec => new StigmaTier("", level >= spec.SkillLevel, Format("RotationExplorer_TierTip", spec.SkillLevel, spec.Effect)))]
            : [];
        var (picks, counted, _) = row.Kind == RotationSkillKind.Active ? PicksOf(row.SkillId) : ([], [], 0);
        row.Picks = [.. picks.Select((pick, i) => new StigmaTier((i > 0 ? "· " : "") + pick.ToString(CultureInfo.CurrentCulture), counted.Contains(pick), ""))];
        var whose = _character?.Picks.ContainsKey(row.SkillId) == true ? "RotationExplorer_SpecsYours" : "RotationExplorer_SpecsExample";
        row.SpecsTip = picks.Length == 0 ? null
            : Lines([$"{_localization["RotationExplorer_SpecsTip"]} {_localization[whose]}",
                .. SkillSpecializations.EffectsOf(row.SkillId, picks).Select(spec => Format("GroupFrame_Specialization", spec.Number, spec.Effect))]);
        row.HasDetail = row.Tiers.Count > 0 || row.Picks.Count > 0;

        // The code a hit would have, naming the picks that count (at most three digits) or a stigma's tiers, for the hover's
        // specializations.
        var code = row.SkillId + 10 * (counted.Length > 0 ? int.Parse(string.Concat(counted), CultureInfo.InvariantCulture) : row.Tiers.Count(static tier => tier.IsOn));
        var tip = SkillTip.For(code, row.Name, row.Name, _localization, level, null, levelNote);
        var expected = row.Kind == RotationSkillKind.Passive
            ? Example.MeasuredLevels.ContainsKey(row.SkillId) && (_base.Source == StatsSource.Example || Observed(row.SkillId).Known)
                && _stats.MeasuredLevels.TryGetValue(row.SkillId, out var measured)
                ? Format("RotationExplorer_PassiveNote", measured) : null
            : _simulator.ExpectedCast(row.SkillId) is { Mean: > 0 } cast
                ? Format("RotationExplorer_TipExpectedBase", (SelectedTarget ?? Targets[0]).Name, N0(cast.Mean)) + Breakdown(cast)
                : null;
        row.Tip = tip with
        {
            Expected = expected,
            Warnings = Lines(SpecWarnings(row.SkillId)),
            EffectNote = row.Kind == RotationSkillKind.Chain
                ? Lines(tip.EffectNote, Format("RotationExplorer_ChainOf", SkillName(RotationData.Skill(row.SkillId)?.Chain?.After ?? 0)))
                : tip.EffectNote,
        };
    }

    // "Specialization 3 of Earth's Retribution isn't in the model: counted without it": a skill's picks that count but that
    // the kit can't price (CastSpec.NotModelledPicks).
    private IEnumerable<string> SpecWarnings(int skillId) =>
        _kit.Cast(skillId).NotModelledPicks.Select(spec => Format("RotationExplorer_TipSpecNotModelled", spec, SkillName(skillId / 10_000 * 10_000)));

    // The skill whose level a skill takes: a chain skill's parent (Thunder and Lightning and Discharge Earth's Retribution's).
    private static int LevelSkill(int skillId) =>
        RotationData.Skill(skillId) is { Kind: RotationSkillKind.Chain } skill ? skill.Fit?.Parent ?? skill.Chain?.After ?? skillId : skillId;

    // An Add node's buff or debuff at its giver's level (set by hand, else 20 [A]); a Remove node's key; null for a skill or a
    // key the asset doesn't know.
    private BuffStep? BuffOf(RotationNode node)
    {
        if (node.Kind == RotationNodeKind.Skill || node.BuffKey is not { } key || !RotationData.Buffs.TryGetValue(key, out var buff))
            return null;
        if (node.Kind == RotationNodeKind.Remove)
            return new BuffStep(key, buff.Side, 0, 0, new AuraEffect(), []);

        var level = _character?.Levels.GetValueOrDefault(buff.Giver, 20) ?? 20;
        var duration = node.UntilRemoved || buff.ForS is null ? double.PositiveInfinity : node.DurationMs ?? RotationData.At(buff.ForS, level) * 1_000;
        return new BuffStep(key, buff.Side, duration, RotationData.At(buff.CooldownS, level) * 1_000, RotationBuffs.Resolve(key, level), buff.NotReceivedWhile);
    }

    // The skill a node shows: its own, or a mark's giver.
    private static int SkillIdOf(RotationNode node) =>
        node.Kind != RotationNodeKind.Skill && node.BuffKey is { } key && RotationData.Buffs.TryGetValue(key, out var buff) ? buff.Giver : node.SkillId;

    private string NameOf(RotationNode node) =>
        node is { Kind: RotationNodeKind.Remove, BuffKey: null } ? _localization["RotationExplorer_RemoveEntry"] : SkillName(SkillIdOf(node));

    // The game data's name in the interface's language, else the asset's.
    private string SkillName(int skillId)
    {
        var name = _resources.ResolveSkillName(skillId);
        return name == skillId.ToString(CultureInfo.InvariantCulture) ? RotationData.Skill(skillId)?.Name ?? name : name;
    }

    // Why a skill node was left out in its path's own pass, for the hover (the loop's most frequent reason).
    private string RuleOf(RotationNode node, SkipReason? reason)
    {
        var name = NameOf(node);
        var chain = RotationData.Skill(node.SkillId)?.Chain;
        var after = chain?.After is { } parent ? SkillName(parent) : "";
        return reason switch
        {
            SkipReason.NotOffered => Format("RotationExplorer_Rule_NotOffered", name, after),
            SkipReason.NotAfterParent => Format("RotationExplorer_Rule_AfterSkill", name, after),
            SkipReason.OutsideWindow when chain is not null => Format("RotationExplorer_Rule_Window", name, chain.FromMs / 1_000, chain.ToMs / 1_000, after),
            SkipReason.NeedsTargetAura => Format("RotationExplorer_Rule_NeedsDebuff", name, OpenerName(chain?.NeedsTargetAura)),
            SkipReason.NeedsStagger => Format("RotationExplorer_Rule_NeedsStagger", name),
            SkipReason.AlreadyOn => Format("RotationExplorer_Rule_AlreadyOn", name),
            _ => _localization["RotationExplorer_Rule_Cooldown"],
        };
    }

    // The own skill whose cast opens a window ("CoT": Chain of Torment).
    private string OpenerName(string? key)
    {
        foreach (var (id, skill) in RotationData.Skills)
        {
            if (skill.Class == CharacterClass.Cleric && _kit.Cast(id).Opens.Any(open => open.Key == key))
                return SkillName(id);
        }

        return key ?? "";
    }

    // What a luck mark's draw decides (4.9) and how likely: a chain skill's offer ("Discharge offered 57%"), else its
    // reset on a Critical ("Condemnation crits 50%" on the dummy). ponytail: the stats panel's names for phase 1's only
    // two draws, Discharge's offer and Condemnation's reset; a class with other draws names its own.
    private string DrawOf(int skillId)
    {
        var cast = _kit.Cast(skillId);
        var (stat, chance) = cast.OfferChance is > 0 and < 1
            ? ("RotationExplorer_Stat_DischargeOffer", cast.OfferChance)
            : ("RotationExplorer_Stat_CondemnationCrit", cast.Hits is [var hit, ..] ? _target.RatesOf(hit.Group).Crit : 0);
        return $"{_localization[stat]} {(chance * 100).ToString("0.#", CultureInfo.CurrentCulture)}%";
    }

    // "Delay from the previous cast: 402 ms, the measured median of this pair (41 times); …".
    private string DelayNote(RotationTree tree, RotationNode node)
    {
        var above = tree.Path(node.Id).SkipLast(1).LastOrDefault(static step => step.Kind == RotationNodeKind.Skill)?.SkillId ?? 0;
        var (ms, times) = RotationData.DefaultDelay(above, node.SkillId);
        return Format("RotationExplorer_TipDelay", node.DelayMs.ToString("N0", CultureInfo.CurrentCulture),
            times is { } seen && ms == node.DelayMs ? Format("RotationExplorer_TipDelayMeasured", seen) : "");
    }

    // " (11,827 direct + 20 × 1,183 over time) + 2,268 from procs it sets off": the parts a cast has.
    private string Breakdown(CastValue cast) =>
        (cast.Ticks > 0 ? " " + Format("RotationExplorer_TipCastTicks", N0(cast.Direct), cast.Ticks, N0(cast.Tick))
            : cast.Strikes > 0 ? " " + Format("RotationExplorer_TipCastStrikes", cast.Strikes, N0(cast.Strike)) : "")
        + (cast.Procs >= 0.5 ? " " + Format("RotationExplorer_TipCastProcs", N0(cast.Procs)) : "");

    // The top bar: where the stats come from ("example stats"), then the selected path's casts and time a pass, its loop
    // DPS and its damage once.
    private void UpdateSummary()
    {
        PathSummaryTip = StatsNote;
        var example = _localization[_base.Source switch
        {
            StatsSource.Saved => "RotationExplorer_StatsSavedShort",
            StatsSource.Read => "RotationExplorer_StatsReadShort",
            _ => "RotationExplorer_ExampleShort",
        }];
        if (_failed)
        {
            PathSummary = _localization["RotationExplorer_ComputeFailed"];
            return;
        }

        if (SelectedId is not { } id || !_inRoot.Contains(id) || !IsModelled || Tree is not { } tree
            || !_values.TryGetValue(id, out var value) || value.Result.Steps.Length == 0)
        {
            PathSummary = example;
            return;
        }

        var (result, path) = (value.Result, tree.Path(id));
        var passes = Math.Max(1, result.Passes);
        var casts = Enumerable.Range(0, Math.Min(path.Count, result.Steps.Length))
            .Where(i => path[i].Kind == RotationNodeKind.Skill).Sum(i => result.Steps[i].Cast) / passes;
        PathSummary = example + " · " + Format("RotationExplorer_PathSummary", casts.ToString("0.#", CultureInfo.CurrentCulture),
            Seconds(value.LoopMinutes * 60_000 / passes), FightGraph.Compact(result.LoopDps), FightGraph.Compact(result.PathDamage));
    }

    private HashSet<int> RootTree() => Tree is { RootId: { } root } tree ? [.. tree.Branch(root).Select(static node => node.Id)] : [];

    // After an edit of the plane: saved a second later, worked out 150 ms later, drawn now.
    private void TreeEdited()
    {
        if (SelectedId is { } id && Tree?.Find(id) is null)
            SelectedId = null;
        _inRoot = RootTree();
        Changed();
        Resubmit();
        UpdateSummary();
        PlaneChanged?.Invoke();
    }

    // The engine's numbers (posted from its thread): only the newest submission's, never after closing.
    private void Show(RotationResults results)
    {
        if (_disposed || results.Tree.Serial != _serial)
            return;

        foreach (var node in results.Nodes)
            _values[node.NodeId] = (node.Result, results.Tree.LoopMinutes);
        (_possiblyOpen, _complete, _failed) = (results.PossiblyOpen, results.Complete, results.Failed);
        UpdateSummary();
        PlaneChanged?.Invoke();
    }

    private void Resubmit()
    {
        if (_disposed)
            return;

        _submitTimer.Stop();
        _submitTimer.Start();
    }

    // The root's tree with fresh inputs (the worker reads them on its own thread), the selected node's path first; and its
    // marks.
    private void Submit()
    {
        _submitTimer.Stop();
        if (_file is null || _disposed)
            return;

        _complete = false;
        var specs = Specs();
        _worker.Submit(new RotationTreeSnapshot(++_serial, _inputs, specs, SelectedId, StatsOf(_character), TargetOf(_character), _file.LoopMinutes));
        if (UpdateMarks(specs))
            PlaneChanged?.Invoke();
    }

    // The marks of the kinds switched on, from the root's tree as it goes to the engine (specs) with the inputs the hovers
    // use, at the layout's times (any scale: they don't depend on it); none worked out while all four are off. True when
    // they changed. A tree they can't be worked out for has none, as the engine's numbers say Failed.
    private bool UpdateMarks(RotationNodeSpec[] specs)
    {
        var (buffStarts, buffEnds, debuffStarts, debuffEnds) = (_settings.RotationExplorerBuffStarts, _settings.RotationExplorerBuffEnds,
            _settings.RotationExplorerDebuffStarts, _settings.RotationExplorerDebuffEnds);
        IReadOnlyList<AuraMark> marks = [];
        if (specs.Length > 0 && Tree is { } tree && (buffStarts || buffEnds || debuffStarts || debuffEnds))
        {
            try
            {
                marks = [.. RotationMarks.Of(specs, _stats, _target, RotationLayout.Place(tree.Nodes, 1).Nodes)
                    .Where(mark => mark.Side == AuraSide.Owner ? mark.Start ? buffStarts : buffEnds : mark.Start ? debuffStarts : debuffEnds)];
            }
            catch (Exception ex)
            {
                AppLog.Write(AppLogLevel.Warning, $"Working out the rotation explorer's buff and debuff marks failed: {ex}");
            }
        }

        if (marks.SequenceEqual(Marks))
            return false;

        Marks = marks;
        return true;
    }

    // Something kept in the file changed: saved a second after the last change (closed, it was saved already).
    private void Changed()
    {
        if (_disposed)
            return;

        _saveTimer.Stop();
        _saveTimer.Start();
    }

    // A save that fails is in the log (RotationExplorerFile.Save) and tried again with the next change.
    private void Save()
    {
        _saveTimer.Stop();
        if (_file is not null)
            RotationExplorerFile.Save(_path, _file);
    }

    private string Format(string key, params object?[] args) => string.Format(CultureInfo.CurrentCulture, _localization[key], args);

    // The lines given, on lines of their own; null without any.
    private static string? Lines(params IEnumerable<string?> lines) =>
        string.Join(Environment.NewLine, lines.Where(static line => !string.IsNullOrEmpty(line))) is { Length: > 0 } text ? text : null;

    private static string N0(double value) => value.ToString("N0", CultureInfo.CurrentCulture);

    // Damage and DPS: "48.2K" from 10K up, "9,610" below.
    private static string Number(double value) => Math.Abs(value) >= 10_000 ? FightGraph.Compact(value) : N0(value);

    // "6.2 s".
    private static string Seconds(double ms) => (ms / 1_000).ToString("0.0", CultureInfo.CurrentCulture) + " s";

    // A mark's span: "288 s" in whole seconds from 10 s on, "9.5 s" below.
    private static string Span(double ms) => (ms / 1_000).ToString(ms < 9_950 ? "0.0" : "N0", CultureInfo.CurrentCulture) + " s";

    // A step's skip badge over its node's icon (the plane, on the selected loop's path): how often it was left out of the
    // passes it came up in, "1899/2200" in whole visits, or as their share with one decimal ("86.3%"; the hover keeps the
    // counts), 0.1% at least and 99.9% at most while it was cast in a whole visit, so that it never reads "0.0%" or a
    // "100.0%" the counts don't; none while less than half a visit was left out.
    internal static string? SkipBadge(StepResult step, bool asPercent)
    {
        var left = step.Visits - step.Cast;
        return left < 0.5 ? null
            : asPercent ? Math.Clamp(left / step.Visits * 100, 0.1, step.Cast < 0.5 ? 100 : 99.9).ToString("0.0", CultureInfo.CurrentCulture) + "%"
            : string.Create(CultureInfo.CurrentCulture, $"{left:0}/{step.Visits:0}");
    }
}

// A target in the top bar's drop-down: its key (RotationCharacter.Target) and name.
public sealed record TargetOption(string Key, string Name);

// The game's stat table of a map arrival (OwnStats.Arrival), the character it came for and when it came.
public sealed record StatsArrival(int ServerId, string Name, IReadOnlyDictionary<int, int> Table, DateTimeOffset At);

// Where the explorer's stats come from.
internal enum StatsSource { Example, Read, Saved }

// The stats before the user's edits, their dummy, where they come from, since when (local time) and the game's table they
// were made from (the example: none of these two).
internal sealed record StatsBase(PlayerStats Stats, TargetModel Target, StatsSource Source, DateTimeOffset At, IReadOnlyDictionary<int, int>? Table)
{
    public static StatsBase Example { get; } = new(PlayerStats.Example, TargetModel.Dummy, StatsSource.Example, default, null);
}

// A loop length in the top bar's drop-down: "2 min".
public sealed record LoopChoice(int Minutes, string Text);

// A group of the palette: active skills, stigmas or passives.
public sealed record PaletteGroup(string Title, IReadOnlyList<PaletteRow> Rows);

// A stigma's tier pip (on from the level that unlocks it, its hover what it does) or an active skill's pick ("· 4", on
// from the level that unlocks it).
public sealed record StigmaTier(string Text, bool IsOn, string Tip);

// What the plane draws for a node: its icon; its delay from the parent ("402"; none for a parentless node or a mark); its
// loop DPS and path damage ("…" while worked out, "–" outside the root's tree or for a class not modelled); an Add node's
// duration ("20s", "∞"); Free: in a fragment (dimmed); Skipped: left out in the path's own pass; Invalid: never cast in its
// loop, or a Remove with nothing to remove; Luck: a draw decides it (the dice); Warning: "!"; NotModelled: "?".
public sealed record NodeLook(string? Icon, string Delay, string Dps, string Damage, string? Duration, bool Free, bool Skipped, bool Invalid,
    bool Luck, bool Warning, bool NotModelled);

// A skill in the palette (4.5): icon, name, the level with its steppers (a chain skill takes its parent's and has none), a
// stigma's tier pips or an active skill's picks, the hover. SkillId and CanPlace are the plane's, for a click or a drag
// (passives are always on and stay off the plane).
public sealed partial class PaletteRow(int skillId, RotationExplorerViewModel explorer) : ObservableObject
{
    public int SkillId { get; } = skillId;

    public string Name { get; init; } = "";

    public string? IconAssetName { get; init; }

    public RotationSkillKind Kind { get; init; }

    public int Max { get; init; } = 1;

    public bool IsChain => Kind == RotationSkillKind.Chain;

    public bool IsPassive => Kind == RotationSkillKind.Passive;

    public bool CanPlace => !IsPassive;

    public bool HasLevel => !IsChain;

    // An active skill's specializations are picked from its row's right-click menu.
    public bool CanPickSpecs => RotationCharacter.CanPick(SkillId);

    [ObservableProperty]
    public partial int Level { get; set; }

    // Set by hand (gold), or as a fight sent it (in italics).
    [ObservableProperty]
    public partial bool IsLevelEdited { get; set; }

    [ObservableProperty]
    public partial bool IsLevelSeen { get; set; }

    [ObservableProperty]
    public partial string LevelTip { get; set; } = "";

    [ObservableProperty]
    public partial SkillTip? Tip { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<StigmaTier> Tiers { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<StigmaTier> Picks { get; set; } = [];

    // The picks' hover: whose specializations they are (yours or the example's) and what they do.
    [ObservableProperty]
    public partial string? SpecsTip { get; set; }

    [ObservableProperty]
    public partial bool HasDetail { get; set; }

    [RelayCommand]
    private void LevelDown() => explorer.SetLevel(this, Level - 1);

    [RelayCommand]
    private void LevelUp() => explorer.SetLevel(this, Level + 1);
}

// A stat in the left panel (4.4): its label and hover, its value as a button to type yours (gold once edited, with the arrow
// back to the value the stats came with); a read-only row keeps its hover on its disabled button.
public sealed partial class StatRow(StatField stat, RotationExplorerViewModel explorer) : ObservableObject
{
    public StatField Field { get; } = stat;

    public string Key => Field.Key;

    public string Label { get; init; } = "";

    public string Tip { get; init; } = "";

    public bool IsEditable => Field.Editable;

    [ObservableProperty]
    public partial string Value { get; set; } = "";

    [ObservableProperty]
    public partial bool IsEdited { get; set; }

    [ObservableProperty]
    public partial string ValueTip { get; set; } = "";

    [RelayCommand]
    private void Reset() => explorer.ResetStat(this);
}
