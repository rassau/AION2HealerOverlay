using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Journal;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Projection;
using Cloris.Aion2Flow.SceneRuntime.Stores;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Logging;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Cloris.Aion2Flow.ViewModels;

// The MVP frame (the user's wish, 7 Dec 2026): the last boss fight that ended (killed, a wipe or left; never a training
// dummy) with you or your party or force in it, and the best of you in four cards: who took the least damage (who died in
// it after everyone who didn't), dealt the most to the boss, made the most perfect dodges (the user's wish, 11 Dec 2026:
// each dodge that caught an attack once, evades left out) and traveled the farthest; first place large, second and third
// below, each with their picture from the official website (their class icon without one). The numbers are the meter's
// boss fight's, the perfect dodges the mechanic events' and the distance the journal's (FightMoves). Live frames only: the
// meter's history never changes it; a fight of strangers alone, a reset, a map change or a restart keep what it shows until
// the next fight of yours ends. It works only while in use: the frame on, or a scene that shows it (a workflow may open it
// at a fight's end only); otherwise it reads nothing and asks for no picture. A singleton, so a frame closed and opened
// again still shows its last fight.
public sealed partial class MvpViewModel : ObservableObject
{
    private static readonly (MvpCategoryKind Kind, string Key)[] Kinds =
        [(MvpCategoryKind.LeastTaken, "Mvp_LeastTaken"), (MvpCategoryKind.MostDamage, "Mvp_MostDamage"), (MvpCategoryKind.MostDodged, "Mvp_MostDodged"),
            (MvpCategoryKind.Farthest, "Mvp_Farthest")];

    private readonly WinDivertCaptureService _capture;
    private readonly SettingsFlyoutViewModel _settings;
    private readonly LocalizationService _localization;
    private readonly GameResourceService _resources;
    private readonly PlayerNameDisplayService _names;
    private readonly ProfilePictures _pictures;
    private readonly List<long> _numbers = [];
    // ponytail: decoded pictures kept for the session (tens, ~150 KB each).
    private readonly Dictionary<long, Bitmap?> _decoded = [];
    // When the group's pictures were asked for last (Environment.TickCount64); the first frame asks at once.
    private long _askedAt = -1_000;
    // The last ended fight looked at (a kill's record is made anew for about a second after it, so it's read again).
    // ponytail: only the last ended fight is compared; a strangers' fight ending in the second a kill of yours is made anew
    // leaves that kill's first numbers. Compare the fight picked too if that ever shows.
    private SceneBossFight? _checked;
    private CancellationTokenSource? _cancel;
    private MvpPick? _shown;

    public MvpViewModel(WinDivertCaptureService capture, SettingsFlyoutViewModel settings, LocalizationService localization, GameResourceService resources,
        PlayerNameDisplayService names, ProfilePictures pictures)
    {
        (_capture, _settings, _localization, _resources, _names, _pictures) = (capture, settings, localization, resources, names, pictures);
        pictures.Loaded += () => Dispatcher.UIThread.Post(RefreshPictures);
        // Also after a language switch.
        names.DisplayChanged += (_, _) => Build();
        settings.PropertyChanged += (_, e) =>
        {
            // At once, not only at the next live frame (none come while the game is closed).
            if (e.PropertyName is nameof(SettingsFlyoutViewModel.MvpPictures) or nameof(SettingsFlyoutViewModel.MvpEnabled) or nameof(SettingsFlyoutViewModel.MvpFeatureEnabled))
                pictures.Paused = !(settings.MvpPictures && InUse);
            if (e.PropertyName == nameof(SettingsFlyoutViewModel.MvpPictures))
                RefreshPictures();
        };
    }

    public SettingsFlyoutViewModel Settings => _settings;

    public ObservableCollection<MvpCategory> Categories { get; } = [];

    // "Boss #2 (Name) failed attempt 3"; null until a fight shows (the frame's empty text then).
    [ObservableProperty]
    public partial string? Subtitle { get; private set; }

    // The fight being worked out (for the tests).
    internal Task Pending { get; private set; } = Task.CompletedTask;

    // Not at all while its feature is switched off (build 138), whatever its own switch and the scenes say.
    private bool InUse => _settings.MvpFeatureEnabled && (_settings.MvpEnabled || _settings.SceneShows(SettingsFlyoutViewModel.MvpKey));

    // Each live frame (UI thread): the group's pictures asked for once a second, and a fight of yours that ended worked out.
    // Pictures not wanted (the switch off, or not in use): those still waiting aren't asked either (ProfilePictures.Paused).
    public void Observe(SceneReadModelFrame frame)
    {
        var inUse = InUse;
        _pictures.Paused = !(_settings.MvpPictures && inUse);
        if (!inUse)
            return;

        if (_settings.MvpPictures && Environment.TickCount64 - _askedAt >= 1_000)
        {
            _askedAt = Environment.TickCount64;
            _numbers.Clear();
            GroupLeaves.CopyCharacters(_numbers);
            foreach (var number in _numbers)
                _pictures.Request(number);
        }

        var fights = frame.BossFights;
        SceneBossFight? last = null;
        MvpPick? pick = null;
        for (var i = fights.Count - 1; i >= 0 && pick is null; i--)
        {
            if (fights[i].Outcome == BossFightOutcome.Ongoing || fights[i].IsTrainingDummy)
                continue;

            if (last is null)
            {
                last = fights[i];
                if (ReferenceEquals(last, _checked))
                    return;

                _checked = last;
            }

            pick = Pick(frame, fights[i]);
        }

        if (pick is null)
            return;

        // The journal here, on the UI thread, as the best runs take theirs; GroupLeaves never under the scene's lock.
        var owner = _capture.Scene.Owner;
        var journal = owner.CreateLiveTimelineSegment(out var encounter, out _).CreateBoundedSnapshot();
        if (encounter != frame.Snapshot.EncounterId)
            return;

        var mechanics = owner.ReadLocked(static (_, _, _, _, mechanics, _, _) => mechanics.FreezeEventSegment());
        var me = pick.Me;
        pick = pick with { Players = [.. pick.Players.Select(player => player with { Number = player.Id == me ? GroupLeaves.OwnCharacter : GroupLeaves.CharacterNumberOf(player.Id) })] };
        if (_settings.MvpPictures)
        {
            foreach (var player in pick.Players)
                _pictures.Request(player.Number);
        }

        _cancel?.Cancel();
        _cancel = new CancellationTokenSource();
        Pending = ShowAsync(pick, journal, mechanics, encounter, _cancel.Token);
    }

    // The fight's players who are you or of your party or force (one who left it on this map too), with the meter's numbers
    // of the fight; null without one.
    internal static MvpPick? Pick(SceneReadModelFrame frame, SceneBossFight fight)
    {
        if (frame.MetadataRegistry is not { } registry)
            return null;

        var me = registry.LocalPlayerEntityId;
        List<MvpPlayer> players = [];
        foreach (var id in BestRunRecorder.PlayersOf(fight))
        {
            if (id != me && !(registry.TryGetPcMetadata(id, out var pc) && pc.HasGroupRelation))
                continue;

            var metrics = fight.Snapshot.Combatants[id];
            players.Add(new MvpPlayer(id, metrics.CharacterClass, metrics.DamageAmount, metrics.DamageTakenAmount));
        }

        return players.Count > 0 ? new MvpPick(fight, registry, me, players, frame.SamePlayers) : null;
    }

    // A fight to show, its players' moves added (ShowAsync; the tests give them).
    internal void Show(MvpPick pick)
    {
        _shown = pick;
        Build();
    }

    // The top three of a card: the least damage taken (who died after who didn't), or the most of the others, only players
    // with some (a metre at least); ties by entity.
    internal static IReadOnlyList<MvpRow> Rank(MvpCategoryKind kind, IReadOnlyList<MvpPlayer> players) => kind == MvpCategoryKind.LeastTaken
        ? [.. players.OrderBy(static player => player.Died).ThenBy(static player => player.Taken).ThenBy(static player => player.Id).Take(3)
            .Select(static player => new MvpRow(player, player.Taken))]
        : [.. players.Select(player => new MvpRow(player, kind switch
            {
                MvpCategoryKind.MostDamage => player.Damage,
                MvpCategoryKind.MostDodged => player.PerfectDodges,
                _ => player.Meters ?? 0,
            }))
            .Where(static row => row.Value >= 1).OrderByDescending(static row => row.Value).ThenBy(static row => row.Player.Id).Take(3)];

    // As the meter shows damage ("76.3k"), perfect dodges and metres whole ("412 m"); the same in every language, as Players
    // in sight.
    internal static string Format(MvpCategoryKind kind, double value)
    {
        if (kind is MvpCategoryKind.MostDodged or MvpCategoryKind.Farthest)
            return value.ToString("N0", CultureInfo.InvariantCulture) + (kind == MvpCategoryKind.Farthest ? " m" : "");

        Span<char> text = stackalloc char[32];
        return NumericFormatter.TryFormat(value, text, new NumericFormatOptions(true, 1000, 3, "N0", null, null), out var written)
            ? new string(text[..written])
            : value.ToString("N0", CultureInfo.InvariantCulture);
    }

    // A player's moves over all their ids: the perfect dodges and metres added, died if they died on any.
    internal static MvpPlayer WithMoves(MvpPlayer player, IReadOnlyList<int> ids, IReadOnlyDictionary<int, FightMoves.Moves> moves)
    {
        var (seen, dodges, meters, died) = (false, 0, (double?)null, false);
        foreach (var id in ids)
        {
            if (!moves.TryGetValue(id, out var moved))
                continue;

            (seen, dodges, died) = (true, dodges + moved.PerfectDodges, died || moved.Died);
            if (moved.Meters is { } walked)
                meters = (meters ?? 0) + walked;
        }

        return seen ? player with { PerfectDodges = dodges, Meters = meters, Died = died } : player;
    }

    private async Task ShowAsync(MvpPick pick, SceneJournalSegment journal, EventSegment<CombatMechanicEventRecord> mechanics, Guid encounter, CancellationToken token)
    {
        try
        {
            var (from, to) = (pick.Fight.Snapshot.EncounterStartTime, pick.Fight.Snapshot.EncounterEndTime);
            // A row of one character's ids (SameCharacterIds) moved on all of them.
            var idsOf = pick.Players.ToDictionary(static player => player.Id, static player => new List<int> { player.Id });
            foreach (var (id, row) in pick.SamePlayers ?? new Dictionary<int, int>())
            {
                if (idsOf.TryGetValue(row, out var ids))
                    ids.Add(id);
            }

            int[] players = [.. idsOf.Values.SelectMany(static ids => ids)];
            var moves = await Task.Run(() => FightMoves.Read(journal, mechanics, from, to, players, token), token);
            // The scene moved on meanwhile (a map change, the next pull in boss mode): what was read may be the next one's.
            if (token.IsCancellationRequested || _capture.Scene.Owner.EncounterId != encounter)
                return;

            Show(pick with { Players = [.. pick.Players.Select(player => WithMoves(player, idsOf[player.Id], moves))] });
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            AppLog.Write(AppLogLevel.Warning, $"Working out the MVP frame failed: {ex}");
        }
    }

    // The cards anew: the fight's title, each card's places with their names as the meter gives them now (the servers by the frame's own setting).
    private void Build()
    {
        if (_shown is not { } pick)
            return;

        var context = new SceneDisplayContext(SceneIdentityScope.Empty, pick.Registry, pick.Fight.Snapshot, _resources, _localization["Scene_Unknown"]);
        Subtitle = MainViewModel.BossFightTitle(pick.Fight, context, _localization, archived: false);
        Categories.Clear();
        foreach (var (kind, key) in Kinds)
        {
            MvpPlace[] places = [.. Rank(kind, pick.Players).Select((row, i) =>
                new MvpPlace(i + 1, row.Player.Number, _names.FormatPcName(context, row.Player.Id, SettingsFlyoutViewModel.MvpKey), Format(kind, row.Value), row.Player.Class))];
            Categories.Add(new MvpCategory(_localization[key], _localization[key + "Tip"], places.FirstOrDefault(), places.Skip(1).ToArray()));
        }

        RefreshPictures();
    }

    // Each place's picture once it came and with the switch on; its class icon otherwise.
    private void RefreshPictures()
    {
        foreach (var category in Categories)
        {
            foreach (var place in (IEnumerable<MvpPlace?>)[category.First, .. category.Others])
            {
                if (place is not null)
                    place.Picture = _settings.MvpPictures && place.Number != 0 ? Decoded(place.Number) : null;
            }
        }
    }

    // A picture Avalonia can't read stays the class icon too.
    private Bitmap? Decoded(long number)
    {
        if (_decoded.TryGetValue(number, out var bitmap))
            return bitmap;

        if (_pictures.Get(number) is not { } bytes)
            return null;

        try
        {
            using var stream = new MemoryStream(bytes);
            bitmap = Bitmap.DecodeToWidth(stream, 192);
        }
        catch (Exception)
        {
            bitmap = null;
        }

        _decoded[number] = bitmap;
        return bitmap;
    }
}

internal enum MvpCategoryKind
{
    LeastTaken,
    MostDamage,
    MostDodged,
    Farthest,
}

// A player of the fight: the meter's damage on the boss and damage taken, their character number (0: not known) and their
// moves (FightMoves).
internal readonly record struct MvpPlayer(int Id, CharacterClass? Class, long Damage, long Taken, long Number = 0, int PerfectDodges = 0, double? Meters = null, bool Died = false);

internal readonly record struct MvpRow(MvpPlayer Player, double Value);

// The fight shown: its registry names the players (also after a map change), Me is your entity (0: not known).
// SamePlayers: one character's ids and the row each counts under (SceneReadModelFrame.SamePlayers), for their moves.
internal sealed record MvpPick(SceneBossFight Fight, RuntimeMetadataRegistry Registry, int Me, IReadOnlyList<MvpPlayer> Players,
    IReadOnlyDictionary<int, int>? SamePlayers = null);

// A card: its title, its hover text, first place (null: no one placed) and the second and third.
public sealed record MvpCategory(string Title, string Tip, MvpPlace? First, IReadOnlyList<MvpPlace> Others);

// A place on a card: its rank, the player's character number, name, number as shown ("76.3k"), class (its icon, a sprite
// sheet: the window shows its top half) and picture (null: none).
public sealed partial class MvpPlace(int rank, long number, string name, string value, CharacterClass? characterClass) : ObservableObject
{
    public int Rank { get; } = rank;

    public long Number { get; } = number;

    public string Name { get; } = name;

    public string Value { get; } = value;

    public CharacterClass? Class { get; } = characterClass;

    public IImage? ClassIcon => DisplayIconCache.ResolveClassIcon(Class);

    [ObservableProperty]
    public partial IImage? Picture { get; set; }
}
