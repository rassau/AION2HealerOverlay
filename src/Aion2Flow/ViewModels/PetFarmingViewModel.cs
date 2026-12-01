using System.Collections.ObjectModel;
using System.Globalization;
using System.Numerics;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Cloris.Aion2Flow.ViewModels;

// The pet farming frame: a line per pet whose count rose in the last 5 minutes (PetProgress), in the order they came in,
// with the creature that gave it its last point and its count towards the next level ("14/25"), "max" at the last, or
// this session's points ("+3") while the log-in list's counts aren't known. Beside it the distance in gold and the arrow,
// like a group frame member's (see OwnHeading), to the nearest living creature in sight whose loot fed that pet
// (NpcSight). With the sound on, it plays when such a creature comes into sight while none was.
public sealed partial class PetFarmingViewModel(WinDivertCaptureService captureService, LocalizationService localization, SettingsFlyoutViewModel settings,
    GameResourceService resources) : ObservableObject
{
    private readonly OwnHeading _heading = new();
    private readonly List<PetProgress.Pet> _listed = [];
    private readonly HashSet<int> _codes = [];
    // The codes watched at the last frame, to tell a creature coming into sight from one that was there when it got watched.
    private readonly HashSet<int> _lastCodes = [];
    private readonly List<NpcSight.Npc> _feeding = [];
    // Whether a creature of a listed pet was in sight at the last frame; null until the frame's first (no sound then).
    private bool? _inSight;

    public ObservableCollection<GroupFrameMemberRow> Pets { get; } = [];

    // No pet in the frame: a line says what will show.
    [ObservableProperty]
    public partial bool IsEmpty { get; private set; } = true;

    // The frame's own gear opens its part of these.
    public SettingsFlyoutViewModel Settings => settings;

    public void ProcessUiFrame()
    {
        if (!captureService.IsDriverActive)
        {
            Pets.Clear();
            IsEmpty = true;
            _inSight = null;
            return;
        }

        // The capture clock's, which stamps the pets' points and the NPCs' places.
        var now = captureService.CaptureNow.ToUnixTimeMilliseconds();
        var (me, guessed) = _heading.Locate(captureService.Scene.Owner.MetadataRegistry.LocalPlayerEntityId, now);
        UpdatePets(me, guessed, now);
    }

    internal void TrackHeading(PlayerPositions.Fix fix) => _heading.Track(fix);

    // Whether it played the sound.
    internal bool UpdatePets(Vector3? me, bool guessed, long now)
    {
        PetProgress.CopyListed(now, _listed, _codes);
        // A pet keeps its place while it's listed; a new one goes to the bottom.
        _listed.Sort(static (left, right) => left.ListedAt != right.ListedAt ? left.ListedAt.CompareTo(right.ListedAt) : left.Id.CompareTo(right.Id));
        if (!SamePets())
        {
            Pets.Clear();
            foreach (var pet in _listed)
                Pets.Add(new GroupFrameMemberRow(pet.Id));
        }

        NpcSight.CopyAlive(_codes, _feeding);
        for (var i = 0; i < _listed.Count; i++)
        {
            var (pet, row) = (_listed[i], Pets[i]);
            // The name in the UI's language, as the game data has it; the count where a member's HP goes.
            row.Name = pet.LastCode > 0
                ? resources.ResolveNpcName(pet.LastCode)
                : string.Format(CultureInfo.InvariantCulture, localization["PetFarming_Pet"], pet.Id);
            row.HpText = pet.IsMax ? localization["PetFarming_Max"]
                : pet.Count is { } count ? string.Create(CultureInfo.InvariantCulture, $"{count}/{pet.Target}")
                : string.Create(CultureInfo.InvariantCulture, $"+{pet.Gained}");
            Point(row, pet, me, guessed);
        }

        IsEmpty = Pets.Count == 0;
        var inSight = _feeding.Count > 0;
        // A creature watched since this frame (its pet joined the frame or learned it) was in sight already: like the first frame,
        // that sets the state without a sound. ponytail: one of an older code coming into sight in that same frame goes unheard.
        var grown = !_codes.IsSubsetOf(_lastCodes);
        _lastCodes.Clear();
        _lastCodes.UnionWith(_codes);
        var sound = !grown && _inSight == false && inSight && settings.PetFarmingSoundEnabled;
        _inSight = inSight;
        if (sound)
            settings.PlayPetFarmingSound();
        return sound;
    }

    private bool SamePets()
    {
        if (Pets.Count != _listed.Count)
            return false;

        for (var i = 0; i < _listed.Count; i++)
        {
            if (Pets[i].EntityId != _listed[i].Id)
                return false;
        }

        return true;
    }

    // To the nearest creature in sight of the pet's (none for a pet at max, nor without your own position).
    private void Point(GroupFrameMemberRow row, PetProgress.Pet pet, Vector3? me, bool guessed)
    {
        Vector3? nearest = null;
        var nearestMeters = double.MaxValue;
        if (!pet.IsMax && me is { } mine)
        {
            foreach (var npc in _feeding)
            {
                if (Array.IndexOf(pet.Codes, npc.Code) < 0)
                    continue;

                var meters = PlayerPositions.Between(mine, npc.Position).Meters;
                if (meters < nearestMeters)
                    (nearest, nearestMeters) = (npc.Position, meters);
            }
        }

        if (me is not { } from || nearest is not { } to)
        {
            row.HasArrow = false;
            return;
        }

        var (distance, bearing, rise) = PlayerPositions.Between(from, to);
        row.HasArrow = true;
        row.IsPlacementGuessed = guessed;
        row.DistanceText = string.Create(CultureInfo.InvariantCulture, $"{(int)Math.Round(distance)} m");
        row.DistanceBrush = HiddenCubesViewModel.CubeBrush;
        _heading.Point(row, distance, bearing, rise);
    }
}
