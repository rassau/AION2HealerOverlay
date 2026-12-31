using System.Collections.ObjectModel;
using System.Drawing;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Cloris.Aion2Flow.ViewModels;

// A frame's window while it's open (FrameChrome, the meter): where it is, as the corner its position setting keeps, and
// moving it there; Size, its size in pixels (the meter's, whose corner depends on where it grows); PlaceBy, putting it in
// place itself by a corner of either kind (true: its bottom right one), for the fight graphs: their corner depends on where
// they grow and their size on where they are (the room on the screen there).
public sealed record FramePlacement(Func<Point> Corner, Action<Point> MoveTo, Func<Size>? Size = null, Action<Point, bool>? PlaceBy = null)
{
    // A window's corner as another one: its top left one (false) or its bottom right one (true), by its size in pixels.
    public static Point MoveCorner(Point corner, Size size, bool bottomRight, bool toBottomRight) =>
        bottomRight == toBottomRight ? corner
        : toBottomRight ? new(corner.X + size.Width, corner.Y + size.Height)
        : new(corner.X - size.Width, corner.Y - size.Height);
}

// Scenes (Settings → Scenes): saved layouts of the frames, each frame open, folded or closed, where it was and where it
// takes clicks. Applied from the settings, with a scene's own shortcut or by a workflow; the "save scene" shortcut keeps the
// frames as they are under a name asked for then.
public sealed partial class SettingsFlyoutViewModel
{
    private readonly Dictionary<string, FramePlacement> _framePlacements = [];
    private int _nextSceneId = 1;

    public ObservableCollection<SceneViewModel> Scenes { get; } = [];

    // Whether a frame's corner is on a screen (the meter sets it); a corner off every screen isn't kept or applied.
    public Func<Point, bool>? IsOnScreen { get; set; }

    // The twin library opened or closed by a scene; the meter opens it (it has what the library needs).
    public event Action<bool>? TwinLibraryWanted;

    // The rotation explorer likewise, and the player history.
    public event Action<bool>? RotationExplorerWanted;

    public event Action<bool>? PlayerHistoryWanted;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SaveSceneHotkeyDisplay))]
    [NotifyPropertyChangedFor(nameof(HasSaveSceneHotkey))]
    public partial HotkeyDefinition? SaveSceneHotkey { get; private set; }

    public string SaveSceneHotkeyDisplay => CapturingHotkeyAction == GlobalHotkeyAction.SaveScene
        ? Localization["Settings_Hotkey_PressKeys"]
        : SaveSceneHotkey?.Display ?? Localization["Settings_Hotkey_None"];

    public bool HasSaveSceneHotkey => SaveSceneHotkey is not null;

    public bool HasScenes => Scenes.Count > 0;

    public static string FrameLabelKey(string frame) => frame switch
    {
        MeterKey => "Settings_TabMeter",
        GroupFrameKey => "Settings_GroupFrame",
        SkillMonitorKey => "Settings_SkillMonitor",
        FightGraphsKey => "Settings_FightGraphs",
        HiddenCubesKey => "HiddenCubes_Title",
        PetFarmingKey => "PetFarming_Title",
        MapKey => "Map_Title",
        PvpRecapKey => "PvpRecap_Title",
        PlayerListKey => "PlayerList_Title",
        MvpKey => "Mvp_Title",
        PlayerRecapKey => "PlayerRecap_Title",
        LudraTrialKey => "LudraTrial_Title",
        NextMechanicKey => "NextMechanic_Title",
        WorldBossesKey => "WorldBosses_Title",
        BattleRoyaleKey => "BattleRoyale_Title",
        LeaderBoardKey => "LeaderBoard_Title",
        TwinLibraryKey => "TwinLibrary_Title",
        PlayerHistoryKey => "PlayerHistory_Title",
        RotationExplorerKey => "RotationExplorer_Title",
        _ => throw new ArgumentOutOfRangeException(nameof(frame), frame, "Not a frame.")
    };

    // Whether one of the scenes opens the frame, open or folded (the MVP frame works then too: a workflow may open it only
    // at a fight's end). None does while its feature is switched off.
    public bool SceneShows(string frame) =>
        IsFeatureEnabled(frame) && Scenes.Any(scene => scene.Frames.Any(row => row.Frame == frame && row.State != SceneFrameState.Closed));

    public void AttachFramePlacement(string frame, FramePlacement placement) => _framePlacements[frame] = placement;

    public void DetachFramePlacement(string frame, FramePlacement placement)
    {
        if (_framePlacements.TryGetValue(frame, out var attached) && ReferenceEquals(attached, placement))
            _framePlacements.Remove(frame);
    }

    // The frames as they are now: each one's state, where it is (an open window's own corner, else its saved one) and where
    // it takes clicks. One whose feature is switched off is closed, with no place (a scene saved again keeps its own).
    public FrameScene CaptureFrames()
    {
        var saved = _settingsService.Current;
        var scene = new FrameScene();
        foreach (var frame in SceneFrames)
        {
            var position = _framePlacements.TryGetValue(frame, out var placement) ? placement.Corner() : StoredPosition(saved, frame);
            scene.Frames[frame] = new SceneFrame
            {
                State = !IsFrameOn(frame) ? SceneFrameState.Closed : IsMinimized(frame) ? SceneFrameState.Folded : SceneFrameState.Open,
                Position = IsFeatureEnabled(frame) && position is { } corner && OnScreen(corner) ? corner : null,
                RightCorner = frame == GroupFrameKey ? GroupFrameAuraSide == GroupFrameSide.Left : null,
                // By where it grows; a closed fight graphs' saved place is the kind kept with it.
                BottomCorner = placement is null && frame == FightGraphsKey ? saved.FightGraphsBottomCorner : GrowsUp(frame),
                ClickableWithoutFocus = IsClickableWithoutFocus(frame),
                TitleClickable = IsTitleClickable(frame)
            };
        }

        return scene;
    }

    // A new scene with the frames as they are (or as captured before a name was asked for). A name that's taken saves that
    // scene anew, keeping its shortcut; an empty one adds nothing, and so does the tour (its frames aren't the user's).
    public SceneViewModel? AddScene(string? name, FrameScene? captured = null)
    {
        name = name?.Trim();
        if (TutorialRunning || string.IsNullOrEmpty(name))
            return null;

        captured ??= CaptureFrames();
        if (Scenes.FirstOrDefault(scene => string.Equals(scene.Name, name, StringComparison.OrdinalIgnoreCase)) is { } existing)
        {
            existing.Replace(captured);
            SaveScenes();
            return existing;
        }

        if (_nextSceneId > GlobalHotkeyService.MaxSceneId)
            return null;

        captured.Id = _nextSceneId++;
        captured.Name = name;
        var added = new SceneViewModel(this, captured, hotkey: null);
        Scenes.Add(added);
        OnPropertyChanged(nameof(HasScenes));
        SaveScenes();
        return added;
    }

    // An empty name, or one another scene has, leaves it as it was.
    public void RenameScene(SceneViewModel scene, string? name)
    {
        name = name?.Trim();
        if (string.IsNullOrEmpty(name) || Scenes.Any(other => other != scene && string.Equals(other.Name, name, StringComparison.OrdinalIgnoreCase)))
            return;

        scene.Name = name;
        SaveScenes();
    }

    // A scene's trash button: the first click asks ("Delete?"), the second deletes it.
    public void DeleteSceneOrAsk(SceneViewModel scene)
    {
        if (scene.IsDeleteArmed)
        {
            DeleteScene(scene);
            return;
        }

        DisarmScenes();
        scene.IsDeleteArmed = true;
    }

    // A scene's Overwrite button: the first click asks ("Overwrite?"), the second keeps the frames as they are now in it, as
    // adding it would; its name, its place in the list, its shortcut and its workflows stay. Not during the tour.
    public void OverwriteSceneOrAsk(SceneViewModel scene)
    {
        if (TutorialRunning)
            return;

        if (!scene.IsOverwriteArmed)
        {
            DisarmScenes();
            scene.IsOverwriteArmed = true;
            return;
        }

        scene.IsOverwriteArmed = false;
        scene.Replace(CaptureFrames());
        SaveScenes();
    }

    // A scene's positions button: the first click asks ("Positions?"), the second keeps only where the frames are now in it.
    // Each frame's state and clicks, the scene's name, its place in the list, its shortcut and its workflows stay; a frame
    // with no place now (off every screen, or the twin library while it's closed) keeps the scene's. Not during the tour.
    public void OverwriteScenePositionsOrAsk(SceneViewModel scene)
    {
        if (TutorialRunning)
            return;

        if (!scene.IsPositionsArmed)
        {
            DisarmScenes();
            scene.IsPositionsArmed = true;
            return;
        }

        scene.IsPositionsArmed = false;
        scene.ReplacePlaces(CaptureFrames());
        SaveScenes();
    }

    // One question at a time: a scene's trash, Overwrite or positions asking takes back any other.
    private void DisarmScenes()
    {
        foreach (var other in Scenes)
            (other.IsDeleteArmed, other.IsOverwriteArmed, other.IsPositionsArmed) = (false, false, false);
    }

    public void DeleteScene(SceneViewModel scene)
    {
        if (!Scenes.Contains(scene))
            return;

        if (CapturingHotkeyAction == scene.HotkeyAction)
            CapturingHotkeyAction = null;
        if (scene.Hotkey is not null)
            _globalHotkeyService.TrySetHotkey(scene.HotkeyAction, null);
        Scenes.Remove(scene);
        ForgetSceneInWorkflows(scene);
        OnPropertyChanged(nameof(HasScenes));
        RefreshHotkeyRegistrationError();
        SaveScenes();
    }

    public bool ApplyScene(int id)
    {
        if (FindScene(id) is not { } scene)
            return false;

        ApplyScene(scene);
        return true;
    }

    // Each frame as the scene has it: its place first (a frame the scene turns on opens there), folded or not (a frame the
    // scene closes keeps its own), where it takes clicks (unless the scene leaves that as it is), on or off, and an open
    // window moved to its place. A place off every screen stays unused, and so does the group frame's when its auras
    // changed sides since (its corner is another one then); the meter's, kept while it grew the other way, is moved by its
    // size now (AsKept), and the fight graphs place themselves by theirs (PlaceBy).
    public void ApplyScene(SceneViewModel scene) => ApplyFrames(scene.ToModel());

    // The frames as CaptureFrames had them (a scene's, or those the tutorial puts back: a hand switched during the tour
    // goes back too, as build 73's pin did). A frame whose feature is switched off is left as it is (the user's wish, 18 Dec
    // 2026): on or off, folded or not, its place and its clicks; the scene keeps what it has for it.
    public void ApplyFrames(FrameScene model)
    {
        var frames = model.Frames.Where(pair => IsFeatureEnabled(pair.Key)).ToDictionary();
        var auraSideRight = GroupFrameAuraSide == GroupFrameSide.Left;
        var places = frames
            .Where(pair => pair.Value.Position is { } corner && OnScreen(corner) && (pair.Value.RightCorner is not { } right || right == auraSideRight))
            .ToDictionary(static pair => pair.Key, pair => AsKept(pair.Key, pair.Value.Position!.Value, pair.Value.BottomCorner ?? false));
        _settingsService.Update(settings =>
        {
            foreach (var (frame, place) in places)
                StorePosition(settings, frame, place.Corner, place.Bottom);
        });
        MinimizedFrames = [.. Frames.Where(frame => frames.TryGetValue(frame, out var saved)
            ? saved.State == SceneFrameState.Folded || saved.State == SceneFrameState.Closed && IsMinimized(frame)
            : IsMinimized(frame))];
        var (clickable, title) = (ClickableWithoutFocus, TitleClickable);
        foreach (var (frame, saved) in frames)
        {
            if (saved.ClickableWithoutFocus is { } clickableOn)
                clickable = WithFrame(clickable, frame, clickableOn);
            if (saved.TitleClickable is { } titleOn)
                title = WithFrame(title, frame, titleOn);
        }

        (ClickableWithoutFocus, TitleClickable) = (clickable, title);
        foreach (var (frame, saved) in frames)
            SetFrameOn(frame, saved.State != SceneFrameState.Closed);
        // Open windows to their place (a frame the scene just turned on opened there); the fight graphs by the scene's corner
        // of either kind, as tall as they were there (PlaceBy).
        foreach (var (frame, place) in places)
        {
            if (!_framePlacements.TryGetValue(frame, out var placement))
                continue;

            if (placement.PlaceBy is { } placeBy)
                placeBy(place.Corner, place.Bottom);
            else
                placement.MoveTo(place.Corner);
        }
    }

    // Whether a frame grows upward, its place then its bottom right corner; null for those that only grow downward.
    private bool? GrowsUp(string frame) => frame switch
    {
        MeterKey => MeterGrowsUp,
        FightGraphsKey => FightGraphsGrowsUp,
        _ => null
    };

    // A frame's place (bottom: its bottom right corner) as the corner it keeps now: the meter's moved by its open window's
    // size where it grows the other way. As it is otherwise, with its kind: the fight graphs place themselves by it
    // (PlaceBy), and closed they open by the kind kept with their place (FightGraphsBottomCorner).
    // ponytail: by the size the meter has now, before the scene's fold applies; keep the size in the scene if a meter
    // folded in one and open in the other lands too far off.
    private (Point Corner, bool Bottom) AsKept(string frame, Point corner, bool bottom) =>
        GrowsUp(frame) is { } up && _framePlacements.GetValueOrDefault(frame)?.Size is { } size
            ? (FramePlacement.MoveCorner(corner, size(), bottom, up), up)
            : (corner, bottom);

    private bool OnScreen(Point corner) => IsOnScreen?.Invoke(corner) != false;

    internal void SaveScenes() => PersistSettings();

    private SceneViewModel? FindScene(int id) => Scenes.FirstOrDefault(scene => scene.Id == id);

    // A frame whose feature is switched off counts as off, whatever its own switch says.
    internal bool IsFrameOn(string frame) => IsFeatureEnabled(frame) && frame switch
    {
        MeterKey => MeterShown,
        GroupFrameKey => GroupFrameEnabled,
        SkillMonitorKey => SkillMonitorEnabled,
        FightGraphsKey => FightGraphsEnabled,
        HiddenCubesKey => HiddenCubesEnabled,
        PetFarmingKey => PetFarmingEnabled,
        MapKey => MapEnabled,
        PvpRecapKey => PvpRecapEnabled,
        PlayerListKey => PlayerListEnabled,
        MvpKey => MvpEnabled,
        PlayerRecapKey => PlayerRecapEnabled,
        LudraTrialKey => LudraTrialEnabled,
        NextMechanicKey => NextMechanicEnabled,
        WorldBossesKey => WorldBossesEnabled,
        BattleRoyaleKey => BattleRoyaleEnabled,
        LeaderBoardKey => LeaderBoardEnabled,
        TwinLibraryKey => _framePlacements.ContainsKey(TwinLibraryKey),
        PlayerHistoryKey => _framePlacements.ContainsKey(PlayerHistoryKey),
        RotationExplorerKey => _framePlacements.ContainsKey(RotationExplorerKey),
        _ => false
    };

    private void SetFrameOn(string frame, bool on)
    {
        if (IsFrameOn(frame) == on)
            return;

        switch (frame)
        {
            case MeterKey:
                MeterShown = on;
                break;
            case GroupFrameKey:
                GroupFrameEnabled = on;
                break;
            case SkillMonitorKey:
                SkillMonitorEnabled = on;
                break;
            case FightGraphsKey:
                FightGraphsEnabled = on;
                break;
            case HiddenCubesKey:
                HiddenCubesEnabled = on;
                break;
            case PetFarmingKey:
                PetFarmingEnabled = on;
                break;
            case MapKey:
                MapEnabled = on;
                break;
            case PvpRecapKey:
                PvpRecapEnabled = on;
                break;
            case PlayerListKey:
                PlayerListEnabled = on;
                break;
            case MvpKey:
                MvpEnabled = on;
                break;
            case PlayerRecapKey:
                PlayerRecapEnabled = on;
                break;
            case TwinLibraryKey:
                TwinLibraryWanted?.Invoke(on);
                break;
            case PlayerHistoryKey:
                PlayerHistoryWanted?.Invoke(on);
                break;
            case RotationExplorerKey:
                RotationExplorerWanted?.Invoke(on);
                break;
        }
    }

    private static Point? StoredPosition(AppSettings settings, string frame) => frame switch
    {
        MeterKey => settings.MainWindowPosition,
        GroupFrameKey => settings.GroupFramePosition,
        SkillMonitorKey => settings.SkillMonitorPosition,
        FightGraphsKey => settings.FightGraphsPosition,
        HiddenCubesKey => settings.HiddenCubesPosition,
        PetFarmingKey => settings.PetFarmingPosition,
        MapKey => settings.MapPosition,
        PvpRecapKey => settings.PvpRecapPosition,
        PlayerListKey => settings.PlayerListPosition,
        MvpKey => settings.MvpPosition,
        PlayerRecapKey => settings.PlayerRecapPosition,
        PlayerHistoryKey => settings.PlayerHistoryPosition,
        RotationExplorerKey => settings.RotationExplorerPosition,
        _ => null
    };

    // bottom: the place is a bottom right corner, kept with the fight graphs' place.
    private static void StorePosition(AppSettings settings, string frame, Point position, bool bottom)
    {
        switch (frame)
        {
            case MeterKey:
                settings.MainWindowPosition = position;
                break;
            case GroupFrameKey:
                settings.GroupFramePosition = position;
                break;
            case SkillMonitorKey:
                settings.SkillMonitorPosition = position;
                break;
            case FightGraphsKey:
                (settings.FightGraphsPosition, settings.FightGraphsBottomCorner) = (position, bottom);
                break;
            case HiddenCubesKey:
                settings.HiddenCubesPosition = position;
                break;
            case PetFarmingKey:
                settings.PetFarmingPosition = position;
                break;
            case MapKey:
                settings.MapPosition = position;
                break;
            case PvpRecapKey:
                settings.PvpRecapPosition = position;
                break;
            case PlayerListKey:
                settings.PlayerListPosition = position;
                break;
            case MvpKey:
                settings.MvpPosition = position;
                break;
            case PlayerRecapKey:
                settings.PlayerRecapPosition = position;
                break;
            case PlayerHistoryKey:
                settings.PlayerHistoryPosition = position;
                break;
            case RotationExplorerKey:
                settings.RotationExplorerPosition = position;
                break;
        }
    }

    // From the settings: each scene with its shortcut, unless another action (or an earlier scene) has those keys.
    private void LoadScenes(AppSettings persisted)
    {
        _nextSceneId = Math.Max(persisted.NextSceneId, persisted.Scenes.Count == 0 ? 1 : persisted.Scenes.Max(static scene => scene.Id) + 1);
        SaveSceneHotkey = CreateHotkey(persisted.SaveSceneHotkeyModifiers, persisted.SaveSceneHotkeyVirtualKey);
        HotkeyDefinition?[] taken = [BattleResetHotkey, OverlayInteractionHotkey, MinimizeAllHotkey];
        if (SaveSceneHotkey is not null && taken.Contains(SaveSceneHotkey))
            SaveSceneHotkey = null;
        var used = new HashSet<HotkeyDefinition>(taken.Append(SaveSceneHotkey).OfType<HotkeyDefinition>());
        var ids = new HashSet<int>();
        foreach (var scene in persisted.Scenes)
        {
            if (scene.Id is <= 0 or > GlobalHotkeyService.MaxSceneId || !ids.Add(scene.Id) || string.IsNullOrWhiteSpace(scene.Name))
                continue;

            var hotkey = CreateHotkey(scene.HotkeyModifiers, scene.HotkeyVirtualKey);
            if (hotkey is not null && !used.Add(hotkey))
                hotkey = null;
            Scenes.Add(new SceneViewModel(this, scene, hotkey));
        }
    }

    private void SaveScenes(AppSettings settings)
    {
        settings.Scenes = [.. Scenes.Select(static scene => scene.ToModel())];
        settings.NextSceneId = _nextSceneId;
        settings.SaveSceneHotkeyModifiers = SaveSceneHotkey is null ? null : (uint)SaveSceneHotkey.Modifiers;
        settings.SaveSceneHotkeyVirtualKey = SaveSceneHotkey?.VirtualKey;
    }

    // The named actions and every scene's.
    private GlobalHotkeyAction[] AllHotkeyActions() => [.. Enum.GetValues<GlobalHotkeyAction>(), .. Scenes.Select(static scene => scene.HotkeyAction)];

    partial void OnCapturingHotkeyActionChanged(GlobalHotkeyAction? value)
    {
        OnPropertyChanged(nameof(SaveSceneHotkeyDisplay));
        foreach (var scene in Scenes)
            scene.Refresh();
    }
}
