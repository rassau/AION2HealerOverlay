using System.Globalization;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Projection;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Tests.Services;

// The player history (build 128): the runs taken from the live frames (PlayerHistoryRecorder), the file they're kept in
// (PlayerHistoryStore), the window's list and a player's page (PlayerHistoryViewModel) and the recap frame
// (PlayerRecapViewModel). You are Qrst; Abcd, Efgh, Ijkl and Mnop are made up, of servers 1001 and 2002. It opens no window,
// so it runs with the windowless tests; the window's reload, posted to the UI thread in the overlay, is called here.
public sealed class PlayerHistoryTests
{
    private const int Me = 300, Abcd = 301, Efgh = 302, Ijkl = 303, Mnop = 304;
    private static readonly DateTimeOffset At = new(2026, 12, 13, 20, 0, 0, TimeSpan.FromHours(1));

    // A run: arriving on a dungeon's map starts it, a teleport within the map (a wipe: a new scene) and a map not known yet go
    // on, arriving on another map ends it, its time from the one arrival to the other (its map's last frame half a minute
    // before). Its players: whoever was of your party at any time of it (Efgh, of your force first) as party members, the
    // rest of your force (also a later map scene's) as force members, each with their server, name and class as last seen;
    // one who leaves during it (Abcd) stays. Never you, nor one marked as having left before (Ijkl).
    [Fact]
    public void A_Run_Keeps_Your_Party_And_Force_But_Never_You()
    {
        using var history = new History();
        var town = Registry();
        Join(town, Abcd, "Abcd", 1001, CharacterClass.Templar, PlayerGroupKind.Party);
        history.See(Frame(1110, town), 0);

        var dungeon = Registry();
        Join(dungeon, Abcd, "Abcd", 1001, CharacterClass.Templar, PlayerGroupKind.Party);
        Join(dungeon, Efgh, "Efgh", 2002, null, PlayerGroupKind.Force);
        Join(dungeon, Ijkl, "Ijkl", 1001, CharacterClass.Chanter, PlayerGroupKind.Party);
        dungeon.MarkPlayerGroupLeft(Ijkl, "Ijkl");
        history.See(Frame(600013, dungeon), 1);
        dungeon.MarkPlayerGroupLeft(Abcd, "Abcd");
        Join(dungeon, Efgh, "Efgh", 2002, CharacterClass.Ranger, PlayerGroupKind.Party);
        history.See(Frame(600013, dungeon), 5);

        var wiped = Registry();
        Join(wiped, Efgh, "Efgh", 2002, null, PlayerGroupKind.Force);
        Join(wiped, Mnop, "Mnop", 1001, CharacterClass.Chanter, PlayerGroupKind.Force);
        history.See(Frame(600013, wiped, Guid.NewGuid()), 10);
        history.See(Frame(0, wiped), 11);
        history.See(Frame(600013, wiped), 30.5);
        Assert.Empty(history.Store.Summaries());

        history.See(Frame(1110, town), 31);
        Assert.Equal([("Abcd", 1001, CharacterClass.Templar, 1, 1), ("Efgh", 2002, CharacterClass.Ranger, 1, 1), ("Mnop", 1001, CharacterClass.Chanter, 1, 0)],
            history.Store.Summaries().OrderBy(static player => player.Name).Select(static player => (player.Name, player.ServerId, player.Class, player.Runs, player.Party)));
        var run = history.Store.RunsWith(1001, "Abcd").Single();
        Assert.Equal((600013u, At.AddMinutes(1), 30 * 60_000L, false, 0, 0), (run.MapId, run.Started, run.Milliseconds, run.Cleared, run.BossesKilled, run.BossFights));
        Assert.Equal((At.AddMinutes(1), At.AddMinutes(1)), history.Store.Summaries().Select(static player => (player.FirstMet, player.LastMet)).Distinct().Single());
    }

    // Only runs with others are kept: one alone (a stranger on the map isn't company) leaves nothing, not even the file; nor
    // does a group on a map that isn't an instance (the Abyss, a town). The instances: the dungeons (WorkflowTriggerTracker)
    // and the nightmare dungeon (200003), not the dream maps around it.
    [Fact]
    public void Only_Instance_Runs_With_Others_Are_Kept()
    {
        using var history = new History();
        var alone = Registry();
        alone.UpsertPcMetadata(Ijkl, "Ijkl", originServerId: 1001);
        history.See(Frame(600013, alone), 0);
        history.See(Frame(1110, alone), 20);
        var group = Registry();
        Join(group, Abcd, "Abcd", 1001, CharacterClass.Templar, PlayerGroupKind.Party);
        history.See(Frame(20, group), 21);
        history.See(Frame(1110, group), 40);

        Assert.Empty(history.Store.Summaries());
        Assert.False(File.Exists(history.Path));
        Assert.Equal([true, true, true, true, false, false, false],
            ((uint[])[600013, 910034, 504001, 200003, 200001, 1110, 20]).Select(PlayerHistoryRecorder.IsRunMap));
    }

    // Cleared: the game's "dungeon cleared" came during the run, whatever its bosses; without it a dungeon (600000-699999)
    // isn't cleared even with every boss down, while the maps that never send it (the tiered instances, the nightmare
    // dungeon) are cleared when the last boss pull was a kill. The bosses killed of the pulls, each pull once however many
    // frames show it, a training dummy's left out; a wipe's new scene on the map starts its pulls at the first place again,
    // each a pull of its own (the last tiered run: a kill, then a reset after the wipe).
    [Fact]
    public void A_Run_Is_Cleared_By_The_Games_Word_Or_Off_Dungeons_By_Its_Last_Kill()
    {
        using var history = new History();
        var group = Registry();
        Join(group, Abcd, "Abcd", 1001, CharacterClass.Templar, PlayerGroupKind.Party);

        var scene = Guid.NewGuid();
        history.See(Frame(600073, group, scene, Fight(1, BossFightOutcome.Killed)), 0);
        history.See(Frame(600073, group, scene, Fight(1, BossFightOutcome.Killed), Fight(2, BossFightOutcome.Reset)), 5);
        history.See(Frame(600073, group, scene, Fight(1, BossFightOutcome.Killed), Fight(2, BossFightOutcome.Reset), Fight(3, BossFightOutcome.Killed)), 9);
        history.See(Frame(1110, group), 10);

        history.See(Frame(600073, group, Guid.NewGuid(), Fight(1, BossFightOutcome.Ongoing)), 20);
        history.Clears++;
        history.See(Frame(1110, group), 30);

        var tiered = Guid.NewGuid();
        history.See(Frame(910034, group, tiered, Fight(1, BossFightOutcome.Reset)), 40);
        history.See(Frame(910034, group, tiered, Fight(1, BossFightOutcome.Reset), Fight(2, BossFightOutcome.Killed), Fight(3, BossFightOutcome.Ongoing, dummy: true)), 45);
        history.See(Frame(200003, group, Guid.NewGuid(), Fight(1, BossFightOutcome.Killed), Fight(2, BossFightOutcome.Reset)), 50);
        history.See(Frame(1110, group), 60);

        history.See(Frame(910034, group, Guid.NewGuid(), Fight(1, BossFightOutcome.Killed)), 70);
        history.See(Frame(910034, group, Guid.NewGuid(), Fight(1, BossFightOutcome.Reset)), 75);
        history.See(Frame(1110, group), 75.5);

        Assert.Equal([(910034u, false, 1, 2), (200003u, false, 1, 2), (910034u, true, 1, 2), (600073u, true, 0, 1), (600073u, false, 2, 3)],
            history.Store.RunsWith(1001, "Abcd").Select(static run => (run.MapId, run.Cleared, run.BossesKilled, run.BossFights)));
    }

    // A run the game says is cleared ends there (build 129): kept at once, its time to that frame, and the rest of the visit
    // adds nothing (Efgh, joining after the clear, isn't of it). Off 600000-699999 its last pull's kill clears it, its time
    // then to the frame that first showed that kill, however long you stay.
    [Fact]
    public void A_Cleared_Run_Ends_At_The_Clear_Or_At_Its_Last_Kill()
    {
        using var history = new History();
        var group = Registry();
        Join(group, Abcd, "Abcd", 1001, CharacterClass.Templar, PlayerGroupKind.Party);
        var scene = Guid.NewGuid();
        history.See(Frame(600073, group, scene, Fight(1, BossFightOutcome.Ongoing)), 0);
        history.See(Frame(600073, group, scene, Fight(1, BossFightOutcome.Killed)), 20);
        history.Clears++;
        history.See(Frame(600073, group, scene, Fight(1, BossFightOutcome.Killed)), 21);
        Assert.Equal([(600073u, 21 * 60_000L, true, 1)],
            history.Store.RunsWith(1001, "Abcd").Select(static run => (run.MapId, run.Milliseconds, run.Cleared, run.BossesKilled)));

        Join(group, Efgh, "Efgh", 2002, CharacterClass.Ranger, PlayerGroupKind.Party);
        history.See(Frame(600073, group, scene, Fight(1, BossFightOutcome.Killed)), 25);
        history.See(Frame(1110, group), 30);
        Assert.Single(history.Store.RunsWith(1001, "Abcd"));
        Assert.Empty(history.Store.RunsWith(2002, "Efgh"));

        var tiered = Guid.NewGuid();
        history.See(Frame(910034, group, tiered, Fight(1, BossFightOutcome.Ongoing)), 40);
        history.See(Frame(910034, group, tiered, Fight(1, BossFightOutcome.Killed)), 45);
        history.See(Frame(910034, group, tiered, Fight(1, BossFightOutcome.Killed)), 50);
        history.See(Frame(1110, group), 60);
        Assert.Equal([(910034u, At.AddMinutes(40), 5 * 60_000L, true)],
            history.Store.RunsWith(2002, "Efgh").Select(static run => (run.MapId, run.Started, run.Milliseconds, run.Cleared)));
    }

    // One character is one player of a run: Abcd, whose spawn gave another server than the group rows (2002 after 1001; the
    // last word counts), once. And you never are, not even when your party's rows took you (Qrst) for one of them before
    // the game named you.
    [Fact]
    public void A_Character_Is_One_Player_Of_A_Run_And_You_Are_None()
    {
        using var history = new History();
        var group = new RuntimeMetadataRegistry();
        Join(group, Me, "Qrst", 1001, CharacterClass.Cleric, PlayerGroupKind.Party);
        Join(group, Abcd, "Abcd", 1001, CharacterClass.Templar, PlayerGroupKind.Party);
        history.See(Frame(600013, group), 1);
        group.UpsertPcMetadata(Abcd, "Abcd", originServerId: 2002);
        group.UpsertPcMetadata(Me, "Qrst", isLocalPlayer: true, originServerId: 1001);
        history.See(Frame(600013, group), 2);
        history.See(Frame(1110, group), 2.5);

        Assert.Equal([("Abcd", 2002, CharacterClass.Templar, 1, 1)],
            history.Store.Summaries().Select(static player => (player.Name, player.ServerId, player.Class, player.Runs, player.Party)));
    }

    // Another copy of the same dungeon is another run (b135), by your copy as your 0x3336 gives it (GroupLeaves.OwnPlace,
    // made up here). A copy not known yet at the arrival (your 0x3336 still of the map before) and known a frame later goes
    // on, as does a respawn in the same copy (a new scene); a new copy ends the run, kept as it was, and starts the next.
    [Fact]
    public void Another_Copy_Of_The_Map_Is_Another_Run()
    {
        using var history = new History();
        var group = Registry();
        Join(group, Abcd, "Abcd", 1001, CharacterClass.Templar, PlayerGroupKind.Party);
        history.Place = (1110, 7);
        history.See(Frame(600123, group), 0);
        history.Place = (600123, 11);
        history.See(Frame(600123, group), 0.5);
        history.See(Frame(600123, group, Guid.NewGuid()), 5);
        history.See(Frame(600123, group), 9.5);
        Assert.Empty(history.Store.Summaries());

        history.Place = (600123, 12);
        history.See(Frame(600123, group), 10);
        Assert.Equal([(At, 10 * 60_000L)], history.Store.RunsWith(1001, "Abcd").Select(static run => (run.Started, run.Milliseconds)));
        history.See(Frame(600123, group), 14.5);
        history.See(Frame(1110, group), 15);
        Assert.Equal([(600123u, At.AddMinutes(10), 5 * 60_000L), (600123u, At, 10 * 60_000L)],
            history.Store.RunsWith(1001, "Abcd").Select(static run => (run.MapId, run.Started, run.Milliseconds)));
    }

    // A clear ends its run (build 129), and a new copy of the map after it is the next run, cleared by its own clear: two
    // cleared runs, as the group's on 16 Dec 2026. A clear counted twice (DungeonCleared: 0x0044 at the kill, the late
    // 0x0244) finds no run open the second time.
    [Fact]
    public void A_Clear_A_New_Copy_And_Another_Clear_Are_Two_Cleared_Runs()
    {
        using var history = new History();
        var group = Registry();
        Join(group, Abcd, "Abcd", 1001, CharacterClass.Templar, PlayerGroupKind.Party);
        history.Place = (600123, 11);
        history.See(Frame(600123, group), 0);
        history.Clears++;
        history.See(Frame(600123, group), 16);
        history.Clears++;
        history.See(Frame(600123, group), 16.1);
        history.Place = (600123, 12);
        history.See(Frame(600123, group), 17);
        history.Clears++;
        history.See(Frame(600123, group), 30);
        history.See(Frame(1110, group), 31);

        Assert.Equal([(At.AddMinutes(17), 13 * 60_000L, true), (At, 16 * 60_000L, true)],
            history.Store.RunsWith(1001, "Abcd").Select(static run => (run.Started, run.Milliseconds, run.Cleared)));
    }

    // A run lasts from its map's first frame (an overlay started inside, no map known yet, counts it from there) to the
    // arrival elsewhere, or to its map's last frame when that came over a minute before: the game closed inside, the next
    // frame the next login's arrival 10 hours later. The overlay's end keeps a run still on alike, once.
    [Fact]
    public void A_Run_Lasts_From_Its_Maps_First_Frame_To_Its_Last()
    {
        using var history = new History();
        var group = Registry();
        Join(group, Abcd, "Abcd", 1001, CharacterClass.Templar, PlayerGroupKind.Party);
        history.See(Frame(0, group), 0);
        history.See(Frame(600013, group), 2);
        history.See(Frame(600013, group), 12);
        history.See(Frame(1110, Registry()), 612);

        history.See(Frame(600033, group), 700);
        history.See(Frame(600033, group), 705);
        history.Recorder.End(At.AddMinutes(705.5));
        history.Recorder.End(At.AddMinutes(706));

        history.See(Frame(1110, group), 800);
        history.See(Frame(600073, group), 801);
        history.See(Frame(600073, group), 811);
        history.Recorder.End(At.AddMinutes(900));

        Assert.Equal([(600073u, At.AddMinutes(801), 10 * 60_000L), (600033u, At.AddMinutes(700), 330_000L), (600013u, At.AddMinutes(2), 10 * 60_000L)],
            history.Store.RunsWith(1001, "Abcd").Select(static run => (run.MapId, run.Started, run.Milliseconds)));
    }

    // The file: the runs and players come back at the next start, a note too (saved at once, blank: none, the same: no
    // change); forgetting a player takes them out of their runs, and a run left with no one goes.
    [Fact]
    public void The_History_Keeps_Notes_And_Forgetting_Takes_A_Player_Out()
    {
        using var history = new History();
        var changes = 0;
        history.Store.Changed += () => changes++;
        history.Store.AddRun(Run(600013, 0, true, ("Abcd", 1001, PlayerGroupRelation.PartyMember), ("Efgh", 2002, PlayerGroupRelation.ForceMember)));
        history.Store.AddRun(Run(600033, 60, false, ("Abcd", 1001, PlayerGroupRelation.ForceMember)));
        history.Store.AddRun(Run(910034, 120, true, ("Efgh", 2002, PlayerGroupRelation.PartyMember)));
        Assert.True(history.Store.SetNote(1001, "abcd", "Good tank\nlate at times  "));
        Assert.False(history.Store.SetNote(1001, "Abcd", "Good tank\nlate at times"));
        Assert.False(history.Store.SetNote(1001, "Ijkl", "Not met"));
        Assert.Equal(4, changes);

        var kept = history.Reopened();
        var abcd = kept.Summaries().Single(static player => player.Name == "Abcd");
        Assert.Equal((2, 1, 1, 1, "Good tank\nlate at times", At, At.AddMinutes(60), CharacterClass.Templar),
            (abcd.Runs, abcd.Cleared, abcd.Party, abcd.Force, abcd.Note, abcd.FirstMet, abcd.LastMet, abcd.Class));
        Assert.Equal([(600033u, PlayerGroupRelation.ForceMember), (600013u, PlayerGroupRelation.PartyMember)],
            kept.RunsWith(1001, "Abcd").Select(static run => (run.MapId, run.Relation)));

        Assert.True(kept.SetNote(1001, "Abcd", "  "));
        Assert.True(kept.Forget(2002, "efgh"));
        Assert.False(kept.Forget(2002, "Efgh"));
        var after = history.Reopened();
        Assert.Equal([("Abcd", (string?)null)], after.Summaries().Select(static player => (player.Name, player.Note)));
        Assert.Equal([600033u, 600013u], after.RunsWith(1001, "Abcd").Select(static run => run.MapId));
        Assert.DoesNotContain("910034", File.ReadAllText(history.Path));
        Assert.DoesNotContain("Efgh", File.ReadAllText(history.Path));
    }

    // A file that isn't the history is moved aside (a second one with the time in its name) and the history starts empty;
    // one another program holds (longer than the half second the start waits for it) is left alone, and nothing is saved
    // over it.
    [Fact]
    public void A_File_That_Cannot_Be_Read_Is_Never_Written_Over()
    {
        using var history = new History();
        Directory.CreateDirectory(Path.GetDirectoryName(history.Path)!);
        File.WriteAllText(history.Path, "{ not the history");
        var store = history.Reopened();
        Assert.Empty(store.Summaries());
        Assert.Equal("{ not the history", File.ReadAllText(history.Path + ".unreadable"));
        store.AddRun(Run(600013, 0, true, ("Abcd", 1001, PlayerGroupRelation.PartyMember)));
        Assert.Single(history.Reopened().Summaries());

        File.WriteAllText(history.Path, "[]");
        Assert.Empty(history.Reopened().Summaries());
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(history.Path)!, "player-history.json.unreadable-*"));

        File.WriteAllText(history.Path, "{}");
        using (File.Open(history.Path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var held = history.Reopened();
            Assert.Empty(held.Summaries());
            held.AddRun(Run(600013, 0, true, ("Abcd", 1001, PlayerGroupRelation.PartyMember)));
            Assert.Single(held.Summaries());
        }

        Assert.Equal("{}", File.ReadAllText(history.Path));
    }

    // A save another program kept from the file for a moment is made at the overlay's end (Flush; a later change's would
    // make it too). The session's first save keeps the file it found as .bak, the last session's; later saves leave it.
    [Fact]
    public void A_Failed_Save_Is_Made_At_The_End_And_The_Last_Sessions_File_Is_Kept()
    {
        using var history = new History();
        history.Store.AddRun(Run(600013, 0, true, ("Abcd", 1001, PlayerGroupRelation.PartyMember)));
        Assert.False(File.Exists(history.Path + ".bak"));

        var store = history.Reopened();
        using (File.Open(history.Path, FileMode.Open, FileAccess.Read, FileShare.None))
            store.AddRun(Run(600033, 60, false, ("Efgh", 2002, PlayerGroupRelation.ForceMember)));
        Assert.Single(history.Reopened().Summaries());
        store.Flush();
        Assert.Equal(["Abcd", "Efgh"], history.Reopened().Summaries().Select(static player => player.Name).Order());

        store.AddRun(Run(600073, 90, true, ("Ijkl", 1001, PlayerGroupRelation.PartyMember)));
        Assert.Equal(3, history.Reopened().Summaries().Count);
        Assert.Equal(["Abcd"], new PlayerHistoryStore(history.Path + ".bak").Summaries().Select(static player => player.Name));
    }

    // The window: everyone, the last played with first; found by name or server in any case. A click on a heading sorts by its
    // column: the most runs together or cleared first (ties the last played with first), A first for the character (then the
    // server), the server (then the character) and the note (those with one first); a second click turns the order round,
    // and the order is kept for the next start (the user's wish, 16 Dec 2026). A click opens a player's page: who, when met,
    // the runs together, the note (kept as it changes) and each run, the newest first. Forget asks once, then takes them out
    // and the list shows again.
    [Fact]
    public void The_Window_Lists_Finds_Sorts_And_Opens_Players()
    {
        using var history = new History();
        using var localization = English();
        var culture = CultureInfo.CurrentCulture;
        var window = new PlayerHistoryViewModel(history.Store, localization, static map => $"Map {map}", static server => server == 1001 ? "Alpha" : "Beta",
            new SettingsService(history.SettingsPath));
        Assert.Equal("No one yet. Players come in as a dungeon you're in with a party or force is cleared, or as you leave it.", window.EmptyText);

        history.Store.AddRun(Run(600013, 0, true, ("Abcd", 1001, PlayerGroupRelation.PartyMember), ("Efgh", 2002, PlayerGroupRelation.ForceMember)));
        history.Store.AddRun(Run(600033, 60, false, ("Abcd", 1001, PlayerGroupRelation.ForceMember)));
        history.Store.AddRun(Run(600073, 90, true, ("Ijkl", 1001, PlayerGroupRelation.PartyMember)));
        history.Store.AddRun(Run(910034, 120, true, ("Efgh", 2002, PlayerGroupRelation.PartyMember)));
        window.Reload();
        Assert.Equal(["Efgh", "Ijkl", "Abcd"], Names(window));
        Assert.Equal((PlayerHistorySort.LastPlayed, false, " ▾"), (window.SortColumn, window.SortReversed, window.SortArrow));
        Assert.Null(window.EmptyText);

        window.SearchText = "bET";
        Assert.Equal(["Efgh"], Names(window));
        window.SearchText = "ij";
        Assert.Equal(["Ijkl"], Names(window));
        window.SearchText = "zz";
        Assert.Equal(("No player matches the search.", 0), (window.EmptyText, window.ShownPlayers.Count));
        window.SearchText = "";
        window.SortByCommand.Execute(PlayerHistorySort.Runs);
        Assert.Equal(["Efgh", "Abcd", "Ijkl"], Names(window));
        window.SortByCommand.Execute(PlayerHistorySort.Runs);
        Assert.Equal(["Ijkl", "Abcd", "Efgh"], Names(window));
        Assert.Equal((PlayerHistorySort.Runs, true, " ▴"), (window.SortColumn, window.SortReversed, window.SortArrow));
        window.SortByCommand.Execute(PlayerHistorySort.Cleared);
        Assert.Equal(["Efgh", "Ijkl", "Abcd"], Names(window));
        Assert.Equal((PlayerHistorySort.Cleared, false, " ▾"), (window.SortColumn, window.SortReversed, window.SortArrow));
        window.SortByCommand.Execute(PlayerHistorySort.Server);
        Assert.Equal(["Abcd", "Ijkl", "Efgh"], Names(window));
        Assert.Equal((PlayerHistorySort.Server, false, " ▴"), (window.SortColumn, window.SortReversed, window.SortArrow));
        window.SortByCommand.Execute(PlayerHistorySort.Name);
        window.SortByCommand.Execute(PlayerHistorySort.Name);
        Assert.Equal(["Ijkl", "Efgh", "Abcd"], Names(window));
        Assert.Equal((PlayerHistorySort.Name, true, " ▾"), (window.SortColumn, window.SortReversed, window.SortArrow));

        // The next start: the list goes by the name, turned round, as it was left.
        using (var restarted = new PlayerHistoryViewModel(history.Store, localization, static map => $"Map {map}", static server => server == 1001 ? "Alpha" : "Beta",
            new SettingsService(history.SettingsPath)))
        {
            Assert.Equal((PlayerHistorySort.Name, true), (restarted.SortColumn, restarted.SortReversed));
            Assert.Equal(["Ijkl", "Efgh", "Abcd"], Names(restarted));
        }

        window.SortByCommand.Execute(PlayerHistorySort.Name);
        Assert.Equal(["Abcd", "Efgh", "Ijkl"], Names(window));

        var row = window.ShownPlayers[0];
        Assert.Equal(("Alpha", "Templar", "2 runs, 1 cleared", At.AddMinutes(60).ToLocalTime().ToString("d", culture)), (row.Server, row.ClassName, row.Runs, row.LastPlayed));
        row.OpenCommand.Execute(null);
        Assert.Equal((true, "Abcd", "Alpha · Templar", "Runs together: 2, cleared 1 of 2 · in your party 1, only in your force 1"),
            (window.IsPlayerTab, window.OpenedName, window.OpenedDetails, window.OpenedTogether));
        Assert.Equal(string.Format(culture, "First met {0} · last {1}", At.ToLocalTime().ToString("g", culture), At.AddMinutes(60).ToLocalTime().ToString("g", culture)),
            window.OpenedMet);
        Assert.Equal(
        [
            new PlayerRunRow("Map 600033", At.AddMinutes(60).ToLocalTime().ToString("g", culture), "25:00", "Not cleared", false, "1 of 3", "Force"),
            new PlayerRunRow("Map 600013", At.ToLocalTime().ToString("g", culture), "25:00", "Cleared", true, "3 of 3", "Party"),
        ], window.OpenedRuns);
        Assert.Equal("1:02:03", PlayerHistoryViewModel.TimeInside(3_723_000, CultureInfo.InvariantCulture));

        window.OpenedNote = "Keeps aggro\nask for buffs";
        window.Reload();
        Assert.Equal(("Keeps aggro\nask for buffs", "Keeps aggro", "Abcd"), (history.Store.Summaries().Single(static player => player.Name == "Abcd").Note,
            window.ShownPlayers[0].NoteLine, window.OpenedName));
        history.Store.SetNote(1001, "Ijkl", "Calm healer");
        window.Reload();
        window.SortByCommand.Execute(PlayerHistorySort.Note);
        Assert.Equal(["Ijkl", "Abcd", "Efgh"], Names(window));
        Assert.Equal(" ▴", window.SortArrow);
        window.SortByCommand.Execute(PlayerHistorySort.Note);
        Assert.Equal(["Efgh", "Abcd", "Ijkl"], Names(window));

        window.ForgetCommand.Execute(null);
        Assert.True(window.IsForgetArmed);
        Assert.Equal(3, history.Store.Summaries().Count);
        window.ForgetCommand.Execute(null);
        window.Reload();
        Assert.Equal((true, (PlayerHistoryRow?)null), (window.IsListTab, window.Opened));
        Assert.Equal(["Efgh", "Ijkl"], Names(window));

        window.Select(2002, "efgh");
        Assert.Equal((true, "Efgh"), (window.IsPlayerTab, window.OpenedName));
        window.Dispose();
    }

    // The settings' tab of both windows (the user's wish, 16 Dec 2026): the history's and the recap frame's size and opacity,
    // 100 % at first, saved as their sliders are let go, through the other saves, and read back at the next start.
    [Fact]
    public void Both_Windows_Size_And_Opacity_Are_Saved_And_Read_Back_At_The_Next_Start()
    {
        using var history = new History();
        var language = new LanguageService();
        language.SetLanguage(LanguageService.English);
        using var localization = new LocalizationService(language);
        using var watcher = new ProcessForegroundWatcher();
        static (int, int, int, int) Look(SettingsFlyoutViewModel s) =>
            (s.PlayerHistoryScalePercent, s.PlayerHistoryOpacityPercent, s.PlayerRecapScalePercent, s.PlayerRecapOpacityPercent);

        var settingsService = new SettingsService(history.SettingsPath);
        using var uiScale = new UiScaleService(settingsService);
        using var names = new PlayerNameDisplayService(settingsService, localization);
        var settings = new SettingsFlyoutViewModel(localization, language, settingsService, names, uiScale, new AppUpdateService(), watcher, new GlobalHotkeyService());
        Assert.Equal((100, 100, 100, 100), Look(settings));
        (settings.PlayerHistoryScalePercent, settings.PlayerHistoryOpacityPercent, settings.PlayerRecapScalePercent, settings.PlayerRecapOpacityPercent) = (125, 60, 150, 40);
        settings.SaveOverlayOpacity();
        settingsService.Update(static s => s.MaxVisibleCombatantRows = 7);

        var restarted = new SettingsService(history.SettingsPath);
        using var uiScaleAgain = new UiScaleService(restarted);
        using var namesAgain = new PlayerNameDisplayService(restarted, localization);
        Assert.Equal((125, 60, 150, 40),
            Look(new SettingsFlyoutViewModel(localization, language, restarted, namesAgain, uiScaleAgain, new AppUpdateService(), watcher, new GlobalHotkeyService())));
    }

    // The recap frame: of your group only those met before, your party first and then your force's (the line between shown
    // with them), one row each however many ids they have here; not a stranger, nor one who left on this map. It follows the
    // registry (a join, a leave) and the history (a note: its first line, all of it on hover); nothing new keeps its rows.
    [Fact]
    public void The_Recap_Shows_Known_Players_Of_Your_Group_Party_First()
    {
        using var history = new History();
        using var localization = English();
        history.Store.AddRun(Run(600013, 0, true, ("Abcd", 1001, PlayerGroupRelation.PartyMember), ("Efgh", 2002, PlayerGroupRelation.ForceMember),
            ("Mnop", 1001, PlayerGroupRelation.PartyMember)));
        var recap = new PlayerRecapViewModel(history.Store, localization, static server => server == 1001 ? "Alpha" : "Beta");
        recap.Update(null);
        Assert.Equal((0, 0, false), (recap.Party.Count, recap.Force.Count, recap.HasForce));

        var group = Registry();
        Join(group, Efgh, "Efgh", 2002, CharacterClass.Ranger, PlayerGroupKind.Party);
        Join(group, 305, "Efgh", 2002, CharacterClass.Ranger, PlayerGroupKind.Party);
        Join(group, Ijkl, "Ijkl", 1001, CharacterClass.Chanter, PlayerGroupKind.Party);
        Join(group, Abcd, "Abcd", 1001, CharacterClass.Templar, PlayerGroupKind.Force);
        recap.Update(group);
        Assert.Equal(["Efgh"], Names(recap.Party));
        Assert.Equal(["Abcd"], Names(recap.Force));
        Assert.True(recap.HasForce);
        var row = recap.Party[0];
        Assert.Equal(("Beta", "1 run, 1 cleared", At.ToLocalTime().ToString("d", CultureInfo.CurrentCulture), (string?)null), (row.Server, row.Runs, row.LastPlayed, row.NoteLine));

        Join(group, Mnop, "Mnop", 1001, CharacterClass.Gladiator, PlayerGroupKind.Party);
        recap.Update(group);
        Assert.Equal(["Efgh", "Mnop"], Names(recap.Party));
        Assert.Equal(["Abcd"], Names(recap.Force));
        var efgh = recap.Party[0];
        group.MarkPlayerGroupLeft(Abcd, "Abcd");
        recap.Update(group);
        Assert.Equal(["Efgh", "Mnop"], Names(recap.Party));
        Assert.Equal((0, false), (recap.Force.Count, recap.HasForce));
        Assert.Same(efgh, recap.Party[0]);

        history.Store.SetNote(2002, "Efgh", "Heals well\nfrom the EU");
        recap.Update(group);
        Assert.Equal(("Heals well", "Heals well\nfrom the EU"), (recap.Party[0].NoteLine, recap.Party[0].Note));
        var noted = recap.Party[0];
        recap.Update(group);
        Assert.Same(noted, recap.Party[0]);
    }

    // Join requests to your listing (JoinRequests): of the open ones, the players met before, in the order they asked, once
    // each, under a line of their own; they go as their requests close.
    [Fact]
    public void The_Recap_Lists_Known_Players_Asking_To_Join()
    {
        using var history = new History();
        using var localization = English();
        history.Store.AddRun(Run(600013, 0, true, ("Abcd", 1001, PlayerGroupRelation.PartyMember), ("Efgh", 2002, PlayerGroupRelation.ForceMember)));
        (int ServerId, string Name)[] asked = [];
        var recap = new PlayerRecapViewModel(history.Store, localization, static server => server == 1001 ? "Alpha" : "Beta", requests: () => asked);
        recap.Update(null);
        Assert.Equal((0, false), (recap.Requests.Count, recap.HasRequests));

        asked = [(2002, "efgh"), (1001, "Ijkl"), (1001, "Abcd"), (2002, "Efgh")];
        recap.Update(null);
        Assert.Equal(["Efgh", "Abcd"], Names(recap.Requests));
        Assert.Equal((true, "Beta", "1 run, 1 cleared"), (recap.HasRequests, recap.Requests[0].Server, recap.Requests[0].Runs));
        Assert.Empty(recap.Party);

        asked = [(1001, "Abcd")];
        recap.Update(null);
        Assert.Equal(["Abcd"], Names(recap.Requests));
        asked = [];
        recap.Update(null);
        Assert.Equal((0, false), (recap.Requests.Count, recap.HasRequests));
    }

    // Your force's players can be left out (Force members, the user's wish of 17 Dec 2026): then the recap lists your party's
    // alone, without the force's line, your party's rows kept as they were. Switched on again, the force's are there at the
    // next update, with nothing else changed, and gone again at the one after it's switched off.
    [Fact]
    public void The_Recap_Leaves_Out_Your_Force_While_It_Is_Hidden()
    {
        using var history = new History();
        using var localization = English();
        history.Store.AddRun(Run(600013, 0, true, ("Abcd", 1001, PlayerGroupRelation.PartyMember), ("Efgh", 2002, PlayerGroupRelation.ForceMember)));
        var forceShown = false;
        // No join requests, the same list at every update: the process's (JoinRequests.Live), which another class's test may
        // fill meanwhile, could rerun an update that only the switch should.
        (int ServerId, string Name)[] none = [];
        var recap = new PlayerRecapViewModel(history.Store, localization, static server => server == 1001 ? "Alpha" : "Beta", requests: () => none,
            shows: () => (forceShown, true));
        var group = Registry();
        Join(group, Abcd, "Abcd", 1001, CharacterClass.Templar, PlayerGroupKind.Party);
        Join(group, Efgh, "Efgh", 2002, CharacterClass.Ranger, PlayerGroupKind.Force);
        recap.Update(group);
        Assert.Equal(["Abcd"], Names(recap.Party));
        Assert.Equal((0, false), (recap.Force.Count, recap.HasForce));
        var abcd = recap.Party[0];

        forceShown = true;
        recap.Update(group);
        Assert.Equal(["Efgh"], Names(recap.Force));
        Assert.True(recap.HasForce);
        Assert.Same(abcd, Assert.Single(recap.Party));

        forceShown = false;
        recap.Update(group);
        Assert.Equal((0, false), (recap.Force.Count, recap.HasForce));
        Assert.Same(abcd, Assert.Single(recap.Party));
    }

    // The join requests likewise (Join requests, the same day): none listed and no line for them while they're hidden, your
    // party's still listed; switched on again, the open ones are there at the next update, and gone again once switched off.
    [Fact]
    public void The_Recap_Leaves_Out_Join_Requests_While_They_Are_Hidden()
    {
        using var history = new History();
        using var localization = English();
        history.Store.AddRun(Run(600013, 0, true, ("Abcd", 1001, PlayerGroupRelation.PartyMember), ("Efgh", 2002, PlayerGroupRelation.ForceMember)));
        (int ServerId, string Name)[] asked = [(2002, "Efgh")];
        var requestsShown = false;
        var recap = new PlayerRecapViewModel(history.Store, localization, static server => server == 1001 ? "Alpha" : "Beta", requests: () => asked,
            shows: () => (true, requestsShown));
        var group = Registry();
        Join(group, Abcd, "Abcd", 1001, CharacterClass.Templar, PlayerGroupKind.Party);
        recap.Update(group);
        Assert.Equal((0, false), (recap.Requests.Count, recap.HasRequests));
        Assert.Equal(["Abcd"], Names(recap.Party));

        requestsShown = true;
        recap.Update(group);
        Assert.Equal(["Efgh"], Names(recap.Requests));
        Assert.True(recap.HasRequests);

        requestsShown = false;
        recap.Update(group);
        Assert.Equal((0, false), (recap.Requests.Count, recap.HasRequests));
        Assert.Equal(["Abcd"], Names(recap.Party));
    }

    private static string[] Names(PlayerHistoryViewModel window) => [.. window.ShownPlayers.Select(static row => row.Name)];

    private static string[] Names(IEnumerable<PlayerHistoryRow> rows) => [.. rows.Select(static row => row.Name)];

    private static LocalizationService English()
    {
        var language = new LanguageService();
        language.SetLanguage(LanguageService.English);
        return new LocalizationService(language);
    }

    // A map's registry with you (Qrst of server 1001) in it.
    private static RuntimeMetadataRegistry Registry()
    {
        var registry = new RuntimeMetadataRegistry();
        registry.UpsertPcMetadata(Me, "Qrst", characterClass: CharacterClass.Cleric, isLocalPlayer: true, originServerId: 1001);
        return registry;
    }

    // A player of your party or force on the map, as their spawn and a group row name them.
    private static void Join(RuntimeMetadataRegistry registry, int id, string name, int server, CharacterClass? characterClass, PlayerGroupKind kind)
    {
        registry.UpsertPcMetadata(id, name, characterClass: characterClass, originServerId: server);
        registry.UpsertPlayerGroupMembership(id, kind == PlayerGroupKind.Party ? PlayerGroupMembership.Party(1) : PlayerGroupMembership.Force(0, 2, 0));
    }

    private static SceneReadModelFrame Frame(uint mapId, RuntimeMetadataRegistry? registry = null, Guid scene = default, params SceneBossFight[] fights) => new()
    {
        Snapshot = new SceneCombatSnapshot(scene, SceneKind.Standard, 0, 0, mapId, 0, 0, 0, 0, [], null, EncounterSummarySnapshot.Empty, [], []),
        MetadataRegistry = registry,
        BossFights = fights,
    };

    private static SceneBossFight Fight(int number, BossFightOutcome outcome, bool dummy = false) =>
        new(BossId: 100 + number, BossNumber: number, Attempt: 1, outcome, BossHp: 1, BossMaxHp: 1, SceneCombatSnapshot.Empty, IsTrainingDummy: dummy);

    // A run as the recorder keeps it, minutes after At: 25 minutes inside, 3 boss pulls (all of them kills when cleared, else 1).
    private static HistoryRun Run(uint mapId, double minutes, bool cleared, params (string Name, int Server, PlayerGroupRelation Relation)[] members) => new()
    {
        MapId = mapId,
        Started = At.AddMinutes(minutes),
        Milliseconds = 25 * 60_000,
        Cleared = cleared,
        BossesKilled = cleared ? 3 : 1,
        BossFights = 3,
        Members =
        [
            .. members.Select(static member => new HistoryMember
            {
                ServerId = member.Server,
                Name = member.Name,
                Relation = member.Relation,
                Class = member.Name switch
                {
                    "Abcd" => CharacterClass.Templar,
                    "Efgh" => CharacterClass.Ranger,
                    "Ijkl" => CharacterClass.Chanter,
                    _ => CharacterClass.Gladiator,
                },
            }),
        ],
    };

    // The history in a folder of its own, its runs taken from frames at minutes after At, with the game's clears counted here
    // and your place (map, copy) set here, as GroupLeaves is the process's: none known (0, 0) unless a test sets it.
    private sealed class History : IDisposable
    {
        private readonly string _folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"aion2heal-history-{Guid.NewGuid():N}");

        public History()
        {
            Store = new PlayerHistoryStore(Path);
            Recorder = new PlayerHistoryRecorder(Store, () => Clears, () => Place);
        }

        public long Clears { get; set; }

        public (uint Map, uint Instance) Place { get; set; }

        public string Path => System.IO.Path.Combine(_folder, "player-history.json");

        // The app's settings beside it, where the window keeps its list's order.
        public string SettingsPath => System.IO.Path.Combine(_folder, "settings.json");

        public PlayerHistoryStore Store { get; }

        public PlayerHistoryRecorder Recorder { get; }

        public PlayerHistoryStore Reopened() => new(Path);

        public void See(SceneReadModelFrame frame, double minutes) => Recorder.Observe(frame, At.AddMinutes(minutes));

        public void Dispose()
        {
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, recursive: true);
        }
    }
}
