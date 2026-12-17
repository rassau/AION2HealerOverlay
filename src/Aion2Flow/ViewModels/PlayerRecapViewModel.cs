using System.Collections.ObjectModel;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Cloris.Aion2Flow.ViewModels;

// The player recap frame (build 128): the players of your group you've been in a run with before (PlayerHistoryStore), your
// party first, then your force's under a line of their own; each with their server, class, the runs together and cleared,
// the day you last played together and the note's first line (the whole note on hover). Players met for the first time
// aren't listed. Your group is the live scene's registry as the meter has it (by relation; one who left on this map is
// out), read again whenever it changes, and so is the history (a run that ends, a note). A click on a player opens them in
// the history window (PlayerRecapWindow). Below them, under a line of their own, those met before who ask to join your
// group finder listing, while each request is open (build 129, JoinRequests). Your force's players and the join requests
// can each be left out, your party's are always listed (the user's wish, 17 Dec 2026).
// group: the live scene's registry (null while capture is off); requests: the open join requests' home server and name, the
// same list while nothing changed (the game's, JoinRequests.Live, by default); shows: whether your force's players and the
// join requests are listed (Settings → Player history), read at each update like the rest; both at first.
public sealed partial class PlayerRecapViewModel(PlayerHistoryStore store, LocalizationService localization, Func<int, string> serverName,
    Func<RuntimeMetadataRegistry?>? group = null, Func<IReadOnlyList<(int ServerId, string Name)>>? requests = null,
    Func<(bool Force, bool Requests)>? shows = null) : ObservableObject
{
    private readonly Func<IReadOnlyList<(int ServerId, string Name)>> _requests = requests ?? (static () => JoinRequests.Live.Open(Environment.TickCount64));
    private readonly Func<(bool Force, bool Requests)> _shows = shows ?? (static () => (true, true));
    private readonly List<PlayerSummary> _party = [];
    private readonly List<PlayerSummary> _force = [];
    private readonly List<PlayerSummary> _asking = [];
    private readonly HashSet<(int ServerId, string Name)> _listed = [];
    private Dictionary<(int ServerId, string Name), PlayerSummary> _known = [];
    // What the rows were made from: the registry, its revisions (names and relations; leaves), the history's, the language,
    // the requests and whom to list.
    private RuntimeMetadataRegistry? _registry;
    private (long Names, long Group) _revision = (-1, -1);
    private int _version = -1;
    private string? _language;
    private IReadOnlyList<(int ServerId, string Name)>? _asked;
    private (bool Force, bool Requests) _shown;

    public ObservableCollection<PlayerHistoryRow> Party { get; } = [];

    public ObservableCollection<PlayerHistoryRow> Force { get; } = [];

    public ObservableCollection<PlayerHistoryRow> Requests { get; } = [];

    [ObservableProperty]
    public partial bool HasForce { get; set; }

    [ObservableProperty]
    public partial bool HasRequests { get; set; }

    // Each animation frame; nothing to do while nothing changed.
    public void ProcessUiFrame() => Update(group?.Invoke());

    internal void Update(RuntimeMetadataRegistry? registry)
    {
        var (version, revision, language, asked, shown) = (store.Version, registry is null ? (-1L, -1L) : (registry.Revision, registry.GroupRevision),
            localization.CurrentLanguage, _requests(), _shows());
        if (ReferenceEquals(registry, _registry) && revision == _revision && version == _version && language == _language && ReferenceEquals(asked, _asked) &&
            shown == _shown)
            return;

        if (version != _version)
            _known = store.Summaries().ToDictionary(static player => DigitalTwinLibrary.PlayerKey(player.ServerId, player.Name));
        var anew = language != _language;
        (_registry, _revision, _version, _language, _asked, _shown) = (registry, revision, version, language, asked, shown);
        _party.Clear();
        _force.Clear();
        _asking.Clear();
        _listed.Clear();
        foreach (var (serverId, name) in shown.Requests ? asked : [])
        {
            if (_known.TryGetValue(DigitalTwinLibrary.PlayerKey(serverId, name), out var player) && !_asking.Contains(player))
                _asking.Add(player);
        }

        if (registry is not null)
        {
            foreach (var id in registry.PcEntityIds)
            {
                // Your party's players into its list, your force's into theirs unless they're left out.
                if (id == registry.LocalPlayerEntityId || !registry.TryGetPcMetadata(id, out var pc) || pc.IsLocalPlayer || !pc.HasNickname || registry.IsLeftGroup(id) ||
                    (pc.GroupRelation switch { PlayerGroupRelation.PartyMember => _party, PlayerGroupRelation.ForceMember when shown.Force => _force, _ => null }) is not { } list ||
                    pc.OriginServerId is not int serverId || serverId <= 0)
                    continue;

                // One character with two ids here (SameCharacterIds) once.
                var key = DigitalTwinLibrary.PlayerKey(serverId, pc.Nickname);
                if (_known.TryGetValue(key, out var player) && _listed.Add(key))
                    list.Add(player);
            }
        }

        Show(Party, _party, anew);
        Show(Force, _force, anew);
        Show(Requests, _asking, anew);
        HasForce = Force.Count > 0;
        HasRequests = Requests.Count > 0;
    }

    // Made anew only when someone or something of theirs changed, so a frame in a crowd (names coming all the time) keeps its rows.
    private void Show(ObservableCollection<PlayerHistoryRow> rows, List<PlayerSummary> players, bool anew)
    {
        if (!anew && rows.Select(static row => row.Player).SequenceEqual(players))
            return;

        rows.Clear();
        foreach (var player in players)
            rows.Add(PlayerHistoryRow.Of(player, localization, serverName));
    }
}
