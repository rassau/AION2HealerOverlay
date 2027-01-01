using System.Runtime.InteropServices;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Model;

namespace Cloris.Aion2Flow.SceneRuntime.Stores;

// One character on more than one id: the game gives one who comes back to a map (from another map, after logging out) a
// new id, and the meter counts all of a character's as one row (the user's wish, 9 Dec 2026), under the one that came last
// (yours: your current one, once it does something). A character is their server and name as the player metadata has them
// now: an id the game gave someone else since is theirs, other servers are other players, a name without its server is no
// one yet. Only ids that did or took something in the scene (one that hasn't needs no counting: the next map's id named as
// you before this one ended), that are no NPC or summon now, and never two active at once: one character's ids follow each
// other (none of 37 such groups in 69 recordings overlapped, 9 Dec 2026), and two of a server and name doing something
// together are two players (until build 168 a spawn could give a party member another server than before). The scene's
// projection and its boss fights share it (SceneCombatSnapshotAdapter), so a fight counts a player under the row the table
// does. Read and refreshed under the scene's lock.
public sealed class SameCharacterIds(EntityStore entities, RuntimeMetadataRegistry players, CombatStore combat, MechanicStore mechanics)
{
    // Out of order by more than this, two ids' doings count as at once.
    private const long AtOnceGraceMilliseconds = 1_000;
    private static readonly Dictionary<int, int> None = [];

    private readonly Dictionary<int, (int Id, long First)[]> _members = [];
    private (long Identities, long Players, long Combat, long Mechanics) _readAt = (-1, -1, -1, -1);
    private int _active = -1;

    // Every id of a character that isn't their row's, to the row's; a new dictionary each change, never changed after
    // (frames and history entries hold it).
    public Dictionary<int, int> Rows { get; private set; } = None;

    // Goes up with each change of Rows.
    public long Version { get; private set; }

    public int RowOf(int entityId) => Rows.TryGetValue(entityId, out var row) ? row : entityId;

    // A row's ids in the order they came, each with its first doing (its time counts up to the next one's); null for a row
    // of one id.
    public (int Id, long First)[]? MembersOf(int row) => _members.TryGetValue(row, out var ids) ? ids : null;

    // Looks again when an identity changed or someone new did something; with rows, at every new doing too, as which came
    // last and whether two overlap go by them.
    public void Refresh()
    {
        (long Identities, long Players, long Combat, long Mechanics) at = (entities.IdentityRevision, players.Revision, combat.Revision, mechanics.Revision);
        if (at == _readAt)
            return;

        var active = combat.Combatants.Count + mechanics.Combatants.Count;
        var unchanged = at.Identities == _readAt.Identities && at.Players == _readAt.Players && active == _active;
        _readAt = at;
        _active = active;
        if (unchanged && Rows.Count == 0)
            return;

        Find();
    }

    private void Find()
    {
        Dictionary<(int Server, string Name), List<(int Id, long First, long Last)>>? characters = null;
        var byId = players.PcMetadataByEntityId;
        foreach (var id in players.PcEntityIds)
        {
            if (!byId.TryGetValue(id, out var pc) || !pc.HasNickname || pc.OriginServerId is not int server || server <= 0 ||
                !TryGetDoings(id, out var first, out var last) ||
                entities.TryGet(id, out var entity) && (entity.NpcCode.HasValue || entity.OwnerEntityId.HasValue || entity.Kind != NpcKind.Unknown))
                continue;

            characters ??= [];
            ref var ids = ref CollectionsMarshal.GetValueRefOrAddDefault(characters, (server, pc.Nickname), out _);
            (ids ??= []).Add((id, first, last));
        }

        Dictionary<int, int>? rows = null;
        _members.Clear();
        foreach (var ids in (characters ??= []).Values)
        {
            if (ids.Count < 2)
                continue;

            ids.Sort(static (a, b) => a.First != b.First ? a.First.CompareTo(b.First) : a.Id.CompareTo(b.Id));
            if (AtOnce(ids))
                continue;

            var row = ids[^1].Id;
            rows ??= [];
            foreach (var (id, _, _) in ids)
            {
                if (id != row)
                    rows[id] = row;
            }

            _members[row] = [.. ids.Select(static each => (each.Id, each.First))];
        }

        rows ??= None;
        if (rows.Count == Rows.Count && rows.All(pair => Rows.TryGetValue(pair.Key, out var row) && row == pair.Value))
            return;

        Rows = rows;
        Version++;
    }

    // By first doing: one beginning more than the grace before those before it were done.
    private static bool AtOnce(List<(int Id, long First, long Last)> ids)
    {
        var doneBy = ids[0].Last;
        for (var i = 1; i < ids.Count; i++)
        {
            if (ids[i].First + AtOnceGraceMilliseconds < doneBy)
                return true;
            doneBy = Math.Max(doneBy, ids[i].Last);
        }

        return false;
    }

    private bool TryGetDoings(int id, out long first, out long last)
    {
        (first, last) = (long.MaxValue, long.MinValue);
        if (combat.Combatants.TryGetValue(id, out var record))
            (first, last) = (record.FirstObserved, record.LastObserved);
        if (mechanics.Combatants.TryGetValue(id, out var mechanic))
            (first, last) = (Math.Min(first, mechanic.FirstObserved), Math.Max(last, mechanic.LastObserved));
        return first != long.MaxValue;
    }
}
