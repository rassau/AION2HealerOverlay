using System.Globalization;
using System.Numerics;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Presentation;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Projection;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Audio;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.Tests.Capture;
using Cloris.Aion2Flow.Tests.Support;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Tests.Services;

// The Players in sight frame's lines (PlayerListViewModel), updated as each read does (Update) from the players in sight as
// the capture copies them (PlayerPositions.CopyInSight: where they are, whom they aimed at) and as the scene knows them
// (CopySightPlayersTo: side, group, rank, combat power, damage on you; see PlayerSightTests and DeathRecapTests). The players
// and their numbers are made up; positions in cm, x east, y south. It opens no window, so it runs with the windowless tests, but
// apart from the others that parse frames: the match in the Abyss Outland is the process's (CaptureStoresCollection).
[Collection(CaptureStoresCollection.Name)]
public sealed class PlayerListViewModelTests
{
    private const int Self = 1;
    private static readonly Vector3 Me = new(50_000, 50_000, 1_000);

    // Enemies first, then allies, each by Abyss rank at first: the highest (1) first, ranks not known last, of the same rank
    // the nearest first; as many as set; each section's head counts all of them in sight. Allies shown 0 hides their
    // section.
    [Fact]
    public void Enemies_And_Allies_Go_To_Their_Sections_Highest_Rank_First_Up_To_The_Set_Numbers()
    {
        using var frame = new ListFrame();
        var viewModel = frame.ViewModel;
        frame.Settings.PlayerListMaxEnemies = 3;
        frame.Settings.PlayerListMaxAllies = 2;
        InSight[] players =
        [
            Enemy(11, "Abcd", 30, rank: 12), Enemy(12, "Efgh", 10), Enemy(13, "Ijkl", 50, rank: 12), Enemy(14, "Mnop", 20, rank: 9),
            Ally(21, "Qrst", 40), Ally(22, "Abcd", 15), Ally(23, "Efgh", 25),
        ];

        frame.Update(players);

        // The 1★ Officer, then the two of Soldier 3, the nearer first; Efgh, the nearest but of no rank known, comes last and
        // isn't shown. No ally's rank is known: the nearest first.
        Assert.Equal([("Mnop", "20 m"), ("Abcd", "30 m"), ("Ijkl", "50 m")], viewModel.Enemies.Select(static row => (row.Name, row.DistanceText)));
        Assert.Equal(["15 m", "25 m"], viewModel.Allies.Select(static row => row.DistanceText));
        Assert.Equal(("Enemies · 4", "Allies · 3", true), (viewModel.EnemiesHead, viewModel.AlliesHead, viewModel.ShowAllies));

        frame.Settings.PlayerListMaxAllies = 0;
        frame.Update(players);
        Assert.Equal((false, 0, "Allies · 3"), (viewModel.ShowAllies, viewModel.Allies.Count, viewModel.AlliesHead));
    }

    // Your party and force are left out at first (the group frame shows them); you and an id the scene has no player for
    // (Known false) never show.
    [Fact]
    public void Party_And_Force_Members_Are_Left_Out_Unless_Set_Otherwise()
    {
        using var frame = new ListFrame();
        var viewModel = frame.ViewModel;
        InSight[] players = [Enemy(11, "Abcd", 10), Ally(21, "Efgh", 5, inGroup: true), Ally(22, "Ijkl", 20), new(new SightPlayer(Self), 0), new(new SightPlayer(999), 1)];

        frame.Update(players);
        Assert.True(frame.Settings.PlayerListHideGroup);
        Assert.Equal(["Abcd"], viewModel.Enemies.Select(static row => row.Name));
        Assert.Equal(["Ijkl"], viewModel.Allies.Select(static row => row.Name));
        Assert.Equal("Allies · 1", viewModel.AlliesHead);

        frame.Settings.PlayerListHideGroup = false;
        frame.Update(players);
        Assert.Equal(["Efgh", "Ijkl"], viewModel.Allies.Select(static row => row.Name));
        Assert.Equal(("Enemies · 1", "Allies · 2"), (viewModel.EnemiesHead, viewModel.AlliesHead));
    }

    // One who left your party or force (GroupLeaves.Mark's flag) is listed again at once, Leave out party and force on; a
    // member still in it isn't.
    [Fact]
    public void A_Player_Who_Left_Your_Group_Is_Listed_Again()
    {
        using var frame = new ListFrame();
        InSight[] players = [Ally(21, "Efgh", 5, inGroup: true) with { LeftGroup = true }, Ally(22, "Ijkl", 10, inGroup: true)];

        frame.Update(players);

        Assert.True(frame.Settings.PlayerListHideGroup);
        Assert.Equal(["Efgh"], frame.ViewModel.Allies.Select(static row => row.Name));
    }

    // A click on a column's head sorts by it in its own order: rank the highest (1) first with ranks not known last (as at
    // first), name A to Z, combat power and damage the most first, distance the nearest first; a click on the column sorted
    // by turns it round; ties go the nearest first. The arrow beside the head says which way (▾ the most first), and the
    // choice is kept with the settings.
    [Fact]
    public void A_Click_On_A_Column_Head_Sorts_By_It_And_A_Second_Click_Turns_It_Round()
    {
        using var frame = new ListFrame();
        var viewModel = frame.ViewModel;
        InSight[] players =
        [
            Enemy(11, "Abcd", 30, rank: 5, power: 150_000, damage: 500),
            Enemy(12, "Efgh", 10, rank: 1, power: 300_000),
            Enemy(13, "Ijkl", 20, rank: 12, power: 192_378, damage: 2_000),
            Enemy(14, "Mnop", 40, rank: 4, power: 300_000, damage: 2_000),
            Enemy(15, "Qrst", 50),
        ];
        void Click(PlayerListSort column)
        {
            viewModel.SortByCommand.Execute(column);
            frame.Update(players);
        }

        (PlayerListSort, bool) Kept()
        {
            var saved = new SettingsService(frame.SettingsService.FilePath).Current;
            return (saved.PlayerListSort, saved.PlayerListSortReversed);
        }

        frame.Update(players);
        Assert.Equal(["Efgh", "Mnop", "Abcd", "Ijkl", "Qrst"], frame.EnemyNames());
        Assert.Equal((PlayerListSort.Rank, " ▾"), (viewModel.SortColumn, viewModel.SortArrow));

        Click(PlayerListSort.Rank);
        Assert.Equal(["Qrst", "Ijkl", "Abcd", "Mnop", "Efgh"], frame.EnemyNames());
        Assert.Equal((" ▴", (PlayerListSort.Rank, true)), (viewModel.SortArrow, Kept()));

        Click(PlayerListSort.Name);
        Assert.Equal(["Abcd", "Efgh", "Ijkl", "Mnop", "Qrst"], frame.EnemyNames());
        Assert.Equal((" ▴", (PlayerListSort.Name, false)), (viewModel.SortArrow, Kept()));
        Click(PlayerListSort.Name);
        Assert.Equal(["Qrst", "Mnop", "Ijkl", "Efgh", "Abcd"], frame.EnemyNames());
        Assert.Equal(" ▾", viewModel.SortArrow);

        Click(PlayerListSort.CombatPower);
        Assert.Equal(["Efgh", "Mnop", "Ijkl", "Abcd", "Qrst"], frame.EnemyNames());
        Assert.Equal(" ▾", viewModel.SortArrow);

        Click(PlayerListSort.Damage);
        Assert.Equal(["Ijkl", "Mnop", "Abcd", "Efgh", "Qrst"], frame.EnemyNames());
        Assert.Equal((" ▾", (PlayerListSort.Damage, false)), (viewModel.SortArrow, Kept()));
        Click(PlayerListSort.Damage);
        Assert.Equal(["Efgh", "Qrst", "Abcd", "Ijkl", "Mnop"], frame.EnemyNames());
        Assert.Equal((" ▴", (PlayerListSort.Damage, true)), (viewModel.SortArrow, Kept()));

        Click(PlayerListSort.Distance);
        Assert.Equal(["Efgh", "Ijkl", "Abcd", "Mnop", "Qrst"], frame.EnemyNames());
        Assert.Equal((PlayerListSort.Distance, " ▴", (PlayerListSort.Distance, false)), (viewModel.SortColumn, viewModel.SortArrow, Kept()));
        Click(PlayerListSort.Rank);
        Assert.Equal(["Efgh", "Mnop", "Abcd", "Ijkl", "Qrst"], frame.EnemyNames());
        Assert.Equal((PlayerListSort.Rank, " ▾", (PlayerListSort.Rank, false)), (viewModel.SortColumn, viewModel.SortArrow, Kept()));
    }

    // A line: the class (its icon), the name, the rank by name (on hover its number), the combat power, the share of all the
    // damage you took (NPCs' too: 4,000 here, of which the players did 3,000 and 1,000) and the distance coloured by the group
    // frame's marks (green up to 25 m, orange up to 35, grey past the 40 m range), faded while your position is a guess. The
    // bar compares the players: the top attacker's is full, in their class's bar colour.
    [Fact]
    public void Each_Line_Shows_Class_Name_Rank_Power_Share_And_Distance()
    {
        using var frame = new ListFrame();
        var viewModel = frame.ViewModel;
        InSight[] players =
        [
            Enemy(11, "Efgh", 23, rank: 4, power: 192_378, damage: 3_000),
            Enemy(12, "Ijkl", 30, CharacterClass.Sorcerer, power: 1_234_567, damage: 1_000),
            Ally(21, "Mnop", 45),
        ];

        frame.Update(players, totalDamage: 4_000);

        var (efgh, ijkl, mnop) = (viewModel.Enemies[0], viewModel.Enemies[1], viewModel.Allies[0]);
        Assert.Equal((CharacterClass.Ranger, "General", "192k", "75%", "23 m", false),
            (efgh.Class, efgh.RankText, efgh.PowerText, efgh.ShareText, efgh.DistanceText, efgh.IsPlacementGuessed));
        Assert.StartsWith("General: rank 4 of 19", efgh.RankTip);
        Assert.Equal(("–", (string?)null, "1.2M", "25%", "30 m"), (ijkl.RankText, ijkl.RankTip, ijkl.PowerText, ijkl.ShareText, ijkl.DistanceText));
        Assert.Equal(("", "", "45 m", (ProgressSegment?)null), (mnop.PowerText, mnop.ShareText, mnop.DistanceText, mnop.Bar));
        Assert.Equal(new ProgressSegment(1, MainViewModel.ClassBarBrushOf(CharacterClass.Ranger)), efgh.Bar);
        Assert.Equal(1 / 3d, ijkl.Bar!.Value.Ratio, 6);
        Assert.Same(MainViewModel.ClassBarBrushOf(CharacterClass.Sorcerer), ijkl.Bar.Value.Brush);
        Assert.Equal([GroupFrameViewModel.DistanceGreenBrush, GroupFrameViewModel.DistanceOrangeBrush, GroupFrameViewModel.DistanceOutOfRangeBrush],
            new[] { efgh.DistanceBrush, ijkl.DistanceBrush, mnop.DistanceBrush });

        frame.Update(players, totalDamage: 4_000, guessed: true);
        Assert.True(efgh.IsPlacementGuessed);

        // Every grade by name: 1-4, the officers, the soldiers, the trainee, and one not known.
        Assert.Equal(["Supreme Commander", "General", "5★ Officer", "1★ Officer", "Soldier 1", "Soldier 9", "Trainee", "–"],
            new[] { 1, 4, 5, 9, 10, 18, 19, 0 }.Select(rank => PlayerListViewModel.RankName(rank, frame.Localization)));
    }

    // Under the lines all the damage you took in the window, players' and NPCs' (0 too) while you're alive; dead, the bars
    // are empty and the sum goes (the PvP death recap shows the death). Without capture the frame is empty.
    [Fact]
    public void The_Damage_Taken_Adds_Up_Under_The_Lines_While_You_Are_Alive()
    {
        using var frame = new ListFrame();
        var viewModel = frame.ViewModel;
        frame.Update([Enemy(11, "Abcd", 10, damage: 1_000)], totalDamage: 12_345);
        Assert.Equal($"Damage taken: {12_345.ToString("N0", CultureInfo.CurrentCulture)}", viewModel.TotalDamage);

        frame.Update([Enemy(11, "Abcd", 10)], totalDamage: 0);
        Assert.Equal("Damage taken: 0", viewModel.TotalDamage);

        // Dead, the scene gives no one any damage.
        frame.Update([Enemy(11, "Abcd", 10)], alive: false);
        Assert.Equal(((string?)null, (ProgressSegment?)null, ""), (viewModel.TotalDamage, viewModel.Enemies[0].Bar, viewModel.Enemies[0].ShareText));

        frame.Update([Enemy(11, "Abcd", 10, damage: 1_000)], totalDamage: 1_000);
        viewModel.ProcessUiFrame();
        Assert.Equal((0, "Enemies · 0", (string?)null), (viewModel.Enemies.Count, viewModel.EnemiesHead, viewModel.TotalDamage));
    }

    // With "Show player names" off, as the meter: by class and a number, given as each player is first named on this map, so
    // they keep it as the order changes ("Player" without a class); a new map numbers anew.
    [Fact]
    public void Anonymous_Names_Keep_Their_Number_When_The_Order_Changes()
    {
        using var frame = new ListFrame();
        frame.Settings.ShowPlayerNames = false;

        frame.Update([Enemy(11, "Abcd", 10), Enemy(12, "Efgh", 20)]);
        Assert.Equal(["Ranger 1", "Ranger 2"], frame.EnemyNames());

        frame.Update([Enemy(11, "Abcd", 30), Enemy(12, "Efgh", 20), Enemy(13, "Ijkl", 5, CharacterClass.Sorcerer), Enemy(14, "", 40, characterClass: null)]);
        Assert.Equal(["Sorcerer 1", "Ranger 2", "Ranger 1", "Player 1"], frame.EnemyNames());

        frame.Update([Enemy(11, "Abcd", 30), Enemy(12, "Efgh", 20)], self: 2);
        Assert.Equal(["Ranger 1", "Ranger 2"], frame.EnemyNames());

        frame.Settings.ShowPlayerNames = true;
        frame.Update([Enemy(11, "Abcd", 30), Enemy(12, "Efgh", 20)], self: 2);
        Assert.Equal(["Efgh", "Abcd"], frame.EnemyNames());
    }

    // The server of a player from another one than yours, apart from their name (the user's wish, 1 Jan 2027): by the frame's own
    // setting, else by General's, for an ally too, none for one whose server isn't known and none with the names hidden. The list is
    // 38 px wider while the names can have them. The alert's line has it too.
    [Fact]
    public void Players_Of_Other_Servers_Have_Theirs_Behind_Their_Name()
    {
        using var frame = new ListFrame();
        var (settings, viewModel) = (frame.Settings, frame.ViewModel);
        InSight[] players = [From(1_001, Enemy(11, "Abcd", 10, rank: 4)), From(1_301, Enemy(12, "Efgh", 20)), Enemy(13, "Ijkl", 30), From(1_001, Ally(21, "Mnop", 5))];
        settings.RememberLocalPlayer(1_301, "Self");
        Shown(360);

        settings.ShowPlayerShortServerName = true;
        Shown(398, "[SIE]");
        Own(AggroColumnMode.Hide);
        Shown(360);
        settings.ShowPlayerShortServerName = false;
        Shown(360);
        Own(AggroColumnMode.Show);
        Shown(398, "[SIE]");

        frame.Update([From(1_001, Enemy(14, "Qrst", 10, rank: 4))], now: 10_000);
        Assert.Equal("Qrst[SIE] (General) came into sight · 10 m", viewModel.Note);
        viewModel.SortByCommand.Execute(PlayerListSort.Name);
        frame.Update([From(1_001, Enemy(15, "Abcd", 10)), From(1_301, Enemy(16, "AbcdE", 20))], now: 20_000);
        Assert.Equal(["Abcd", "AbcdE"], frame.EnemyNames());

        settings.ShowPlayerNames = false;
        frame.Update(players, self: 2, now: 30_000);
        Assert.Equal((360d, ""), (viewModel.ListWidth, string.Concat(viewModel.Enemies.Concat(viewModel.Allies).Select(static row => row.Server))));

        void Own(AggroColumnMode mode) => settings.ServerNamesByFrame = new Dictionary<string, AggroColumnMode> { [SettingsFlyoutViewModel.PlayerListKey] = mode };

        void Shown(double width, string server = "")
        {
            frame.Update(players);
            Assert.Equal([("Abcd", server), ("Efgh", ""), ("Ijkl", ""), ("Mnop", server)], viewModel.Enemies.Concat(viewModel.Allies).Select(static row => (row.Name, row.Server)));
            Assert.Equal(width, viewModel.ListWidth);
        }

        static InSight From(int server, InSight player) => player with { Player = player.Player with { OriginServerId = server } };
    }

    // The red frame: an enemy whose last aimed skill went at you (PlayerPositions.Aimed, until they target someone else);
    // not an ally's (a heal or a buff), not an enemy's at someone else, and none while you aren't known.
    [Fact]
    public void An_Enemy_Whose_Aimed_Skill_Went_At_You_Is_Framed()
    {
        using var frame = new ListFrame();
        var viewModel = frame.ViewModel;
        InSight[] players = [Enemy(11, "Abcd", 10, aimedAt: Self), Enemy(12, "Efgh", 20, aimedAt: 77), Ally(21, "Ijkl", 5, aimedAt: Self)];

        frame.Update(players);
        Assert.Equal([true, false], viewModel.Enemies.Select(static row => row.TargetsYou));
        Assert.False(viewModel.Allies[0].TargetsYou);

        frame.Update([Enemy(11, "Abcd", 10)]);
        Assert.False(viewModel.Enemies[0].TargetsYou);

        frame.Update(players, self: 0);
        Assert.Equal([false, false], viewModel.Enemies.Select(static row => row.TargetsYou));
    }

    // An enemy on you (the red frame) is never cut off by Enemies shown, whatever the column sorted by: with 3 shown
    // of 5, Qrst, the lowest rank (18) and the least combat power, takes the third line, the order kept; the head
    // counts all 5. With two on you the last line of one who isn't makes room; with more on you than shown, the first
    // of them by the sort. Without any aim the first 3, as before. An ally's aim at you (a heal or a buff) keeps no
    // ally.
    [Fact]
    public void An_Enemy_Who_Targets_You_Is_Always_Listed_In_The_Sorts_Order()
    {
        using var frame = new ListFrame();
        var viewModel = frame.ViewModel;
        (frame.Settings.PlayerListMaxEnemies, frame.Settings.PlayerListMaxAllies) = (3, 1);
        (string, bool)[] Listed(params int[] onYou)
        {
            int Aim(int id) => onYou.Contains(id) ? Self : 0;
            frame.Update(
            [
                Enemy(11, "Abcd", 10, rank: 1, power: 150_000, aimedAt: Aim(11)),
                Enemy(12, "Efgh", 20, rank: 4, power: 200_000, aimedAt: Aim(12)),
                Enemy(13, "Ijkl", 30, rank: 5, power: 250_000, aimedAt: Aim(13)),
                Enemy(14, "Mnop", 40, rank: 9, power: 300_000, aimedAt: Aim(14)),
                Enemy(15, "Qrst", 50, rank: 18, power: 100_000, aimedAt: Aim(15)),
                Ally(21, "Abcd", 30, aimedAt: Self), Ally(22, "Efgh", 20),
            ]);
            return [.. viewModel.Enemies.Select(static row => (row.Name, row.TargetsYou))];
        }

        // By rank (at first), the highest first: Abcd, Efgh, Ijkl, Mnop, Qrst.
        Assert.Equal([("Abcd", false), ("Efgh", false), ("Ijkl", false)], Listed());
        Assert.Equal([("Abcd", false), ("Efgh", false), ("Qrst", true)], Listed(15));
        Assert.Equal(("Enemies · 5", "Allies · 2"), (viewModel.EnemiesHead, viewModel.AlliesHead));
        Assert.Equal([("Efgh", false)], viewModel.Allies.Select(static row => (row.Name, row.TargetsYou)));
        Assert.Equal([("Abcd", false), ("Ijkl", true), ("Qrst", true)], Listed(13, 15));
        // One on you above the line kept for the others keeps its place above it: the sort's order, not theirs last.
        Assert.Equal([("Abcd", true), ("Efgh", false), ("Qrst", true)], Listed(11, 15));
        Assert.Equal([("Efgh", true), ("Ijkl", true), ("Mnop", true)], Listed(12, 13, 14, 15));

        // By combat power, the most first: Mnop, Ijkl, Efgh, Abcd, Qrst.
        viewModel.SortByCommand.Execute(PlayerListSort.CombatPower);
        Assert.Equal([("Mnop", false), ("Ijkl", false), ("Efgh", false)], Listed());
        Assert.Equal([("Mnop", false), ("Ijkl", false), ("Qrst", true)], Listed(15));
    }

    // Without your position no distance and no arrow, and by distance the lines go by id; with it the distance, and the arrow
    // (and its column) only once turned on: it points as seen facing the way you went, 5 m north, at an enemy 10 m east.
    [Fact]
    public void Without_Your_Position_There_Is_No_Distance_And_Arrows_Show_Only_When_Turned_On()
    {
        using var frame = new ListFrame();
        var viewModel = frame.ViewModel;
        frame.Settings.PlayerListSort = PlayerListSort.Distance;
        InSight[] players = [Enemy(13, "Abcd", 30), Enemy(11, "Efgh", 10), Enemy(12, "Ijkl", 20)];

        frame.Update(players, located: false);
        Assert.Equal(["Efgh", "Ijkl", "Abcd"], frame.EnemyNames());
        Assert.All(viewModel.Enemies, static row => Assert.Equal(("", false), (row.DistanceText, row.HasArrow)));
        Assert.False(viewModel.ShowArrows);

        frame.Update(players);
        Assert.Equal((false, false, "10 m"), (viewModel.ShowArrows, viewModel.Enemies[0].HasArrow, viewModel.Enemies[0].DistanceText));

        frame.Settings.PlayerListShowArrows = true;
        viewModel.TrackHeading(new PlayerPositions.Fix(Me + new Vector3(0, 500, 0), 1_000));
        viewModel.TrackHeading(new PlayerPositions.Fix(Me, 2_000));
        frame.Update(players);
        Assert.Equal((true, true), (viewModel.ShowArrows, viewModel.Enemies[0].HasArrow));
        Assert.Equal(90, viewModel.Enemies[0].ArrowYaw, 3);

        frame.Update(players, located: false);
        Assert.Equal((false, false), (viewModel.ShowArrows, viewModel.Enemies[0].HasArrow));
    }

    // Pins the direction arrows' setting (build 138): hidden, no line shows a distance or an arrow, Players in sight's own
    // arrows on too, and the lines still go by distance; Auto shows them for a Chanter (or a Cleric), not for another class
    // or before any is known.
    [Fact]
    public void Hidden_Direction_Arrows_Leave_No_Distance_Or_Arrow_But_The_Order()
    {
        using var frame = new ListFrame();
        var viewModel = frame.ViewModel;
        (frame.Settings.PlayerListSort, frame.Settings.PlayerListShowArrows) = (PlayerListSort.Distance, true);
        InSight[] players = [Enemy(13, "Abcd", 30), Enemy(11, "Efgh", 10)];
        (bool, bool, string) Shown()
        {
            frame.Update(players);
            return (viewModel.ShowArrows, viewModel.Enemies[0].HasArrow, viewModel.Enemies[0].DistanceText);
        }

        frame.Settings.DirectionArrows = AggroColumnMode.Hide;
        Assert.Equal((false, false, ""), Shown());
        Assert.Equal(["Efgh", "Abcd"], frame.EnemyNames());

        frame.Settings.DirectionArrows = AggroColumnMode.Auto;
        Assert.Equal((false, false, ""), Shown());
        frame.Settings.LocalPlayerClass = CharacterClass.Chanter;
        Assert.Equal((true, true, "10 m"), Shown());
        frame.Settings.LocalPlayerClass = CharacterClass.Gladiator;
        Assert.Equal((false, false, ""), Shown());
    }

    // An enemy of the rank set under Alert from or higher (3★ Officer, grade 7, at first) coming into sight: the alert sound
    // (the sonar at first, at 100 %) and a line naming them, their rank and distance; their rank in gold. Each enemy once per
    // map, one sound every 5 s at most (a group coming into sight sounds once), none while you're dead, so one still there
    // after the respawn sounds then; never for a lower rank, a rank not known or an ally.
    [Fact]
    public void A_High_Ranked_Enemy_Coming_Into_Sight_Sounds_The_Alert_Once()
    {
        using var frame = new ListFrame();
        var viewModel = frame.ViewModel;
        var sonar = ((string?)AlertSounds.SonarName, 100);
        List<InSight> players = [Enemy(11, "Efgh", 48, rank: 4)];

        Assert.Equal(sonar, frame.Update(players, now: 1_000));
        Assert.Equal(("Efgh (General) came into sight · 48 m", true), (viewModel.Note, viewModel.Enemies[0].HighRank));
        Assert.Null(frame.Update(players, now: 1_100));

        // 2 s later: marked and named, but no sound so soon; nor once the 5 s are over, as they've been alerted of.
        players.Add(Enemy(12, "Ijkl", 30, rank: 5));
        Assert.Null(frame.Update(players, now: 3_000));
        Assert.Equal("Ijkl (5★ Officer) came into sight · 30 m", viewModel.Note);
        Assert.Null(frame.Update(players, now: 6_500));
        players.Add(Enemy(13, "Mnop", 20, rank: 7));
        Assert.Equal(sonar, frame.Update(players, now: 7_000));
        Assert.Equal("Mnop (3★ Officer) came into sight · 20 m", viewModel.Note);

        // A 2★ Officer, a rank not known and an ally of the highest rank: none, and no gold.
        players.AddRange([Enemy(14, "Qrst", 10, rank: 8), Enemy(15, "Abcd", 15), Ally(21, "Efgh", 5, rank: 1)]);
        Assert.Null(frame.Update(players, now: 13_000));
        Assert.Equal([false, false], viewModel.Enemies.Where(static row => row.Name is "Qrst" or "Abcd").Select(static row => row.HighRank));
        Assert.False(viewModel.Allies[0].HighRank);

        // Every enemy: those in sight count as new to it, the strongest named.
        frame.Settings.PlayerListAlertRank = 19;
        players.Add(Enemy(16, "Ijkl", 60, rank: 12));
        Assert.Equal(sonar, frame.Update(players, now: 19_000));
        Assert.Equal("Qrst (2★ Officer) came into sight · 10 m", viewModel.Note);
        frame.Settings.PlayerListAlertRank = 7;

        // Dead: none marked, so one still there after the respawn sounds then.
        players.Add(Enemy(17, "Mnop", 25, rank: 2));
        Assert.Null(frame.Update(players, alive: false, now: 25_000));
        Assert.Equal(sonar, frame.Update(players, now: 25_100));
        Assert.Equal("Mnop (Commander) came into sight · 25 m", viewModel.Note);

        frame.Settings.PlayerListAlert = false;
        players.Add(Enemy(18, "Qrst", 35, rank: 1));
        Assert.Null(frame.Update(players, now: 31_000));
        frame.Settings.PlayerListAlert = true;

        // "Boss battles only" between pulls: your HP isn't journaled, so a revive there goes unseen; not collecting counts as
        // alive (as the recap takes it): Qrst, unmarked while the alert was off, sounds now.
        Assert.Equal(sonar, frame.Update(players, alive: false, collecting: false, now: 34_000));
        Assert.Equal("Qrst (Supreme Commander) came into sight · 35 m", viewModel.Note);

        // Another map (you have a new id there): the same id alerts again.
        Assert.Equal(sonar, frame.Update([Enemy(11, "Efgh", 48, rank: 4)], self: 2, now: 40_000));
    }

    // An enemy listed in the last read (shown, or past Enemies shown) going into stealth in sight: the stealth sound (the knock
    // at first) and a line with their class only, never who or where. None for an ally or one never listed, none with the
    // note off or while you're dead; the line goes after 6 s.
    [Fact]
    public void A_Visible_Enemy_Going_Into_Stealth_Gives_A_Note_And_Its_Sound()
    {
        using var frame = new ListFrame();
        var viewModel = frame.ViewModel;
        frame.Settings.PlayerListMaxEnemies = 1;
        var knock = ((string?)AlertSounds.KnockName, 100);
        InSight efgh = Enemy(11, "Efgh", 23), ijkl = Enemy(12, "Ijkl", 40, CharacterClass.Assassin), mnop = Enemy(13, "Mnop", 45, characterClass: null),
            qrst = Ally(21, "Qrst", 10);
        frame.Update([efgh, ijkl, mnop, qrst], now: 1_000);
        Assert.Equal(["Efgh"], frame.EnemyNames());

        // Ijkl, listed but not shown, gone from the read: in stealth.
        Assert.Equal(knock, frame.Update([efgh, mnop, qrst], now: 1_100, stealthStarts: [12]));
        Assert.Equal("An enemy Assassin went into stealth in sight", viewModel.Note);
        Assert.Equal(knock, frame.Update([efgh, qrst], now: 1_200, stealthStarts: [13]));
        Assert.Equal("An enemy went into stealth in sight", viewModel.Note);

        // An ally, and one never listed.
        Assert.Null(frame.Update([efgh], now: 1_300, stealthStarts: [21, 99]));
        frame.Settings.PlayerListStealthNote = false;
        Assert.Null(frame.Update([], now: 1_400, stealthStarts: [11]));
        frame.Settings.PlayerListStealthNote = true;
        frame.Update([efgh], now: 1_500);
        Assert.Null(frame.Update([], alive: false, now: 1_600, stealthStarts: [11]));

        Assert.Equal("An enemy went into stealth in sight", viewModel.Note);
        frame.Update([], now: 7_199);
        Assert.NotNull(viewModel.Note);
        frame.Update([], now: 7_200);
        Assert.Null(viewModel.Note);
    }

    // A high-ranked enemy coming into sight as another goes into stealth: the alert's sound and line. A stealth start while
    // the alert's sound still plays: its line, but no sound (it would stop the alert's); once that's over, the knock. A quiet
    // alert leaves the line to a stealth start of the same read.
    [Fact]
    public void The_Alert_Wins_Over_The_Stealth_Note_And_Isnt_Cut_Off()
    {
        using var frame = new ListFrame();
        var viewModel = frame.ViewModel;
        var sonar = frame.Settings.AlertSounds.Load(AlertSounds.SonarName);
        var sonarOver = 1_100 + sonar.Samples.Length * 1_000L / sonar.SampleRate;
        InSight efgh = Enemy(11, "Efgh", 23), ijkl = Enemy(12, "Ijkl", 30), mnop = Enemy(13, "Mnop", 35), qrst = Enemy(14, "Qrst", 20, rank: 1);
        Assert.Null(frame.Update([efgh, ijkl, mnop], now: 1_000));

        Assert.Equal(((string?)AlertSounds.SonarName, 100), frame.Update([ijkl, mnop, qrst], now: 1_100, stealthStarts: [11]));
        Assert.Equal("Qrst (Supreme Commander) came into sight · 20 m", viewModel.Note);

        Assert.Null(frame.Update([mnop, qrst], now: sonarOver - 1, stealthStarts: [12]));
        Assert.Equal("An enemy Ranger went into stealth in sight", viewModel.Note);
        Assert.Equal(((string?)AlertSounds.KnockName, 100), frame.Update([qrst], now: sonarOver, stealthStarts: [13]));

        // Within 5 s of the alert's sound a new high-ranked enemy is quiet: a stealth start of the same read keeps its line
        // and sound (the new one is alerted of all the same).
        Assert.Equal(((string?)AlertSounds.KnockName, 100), frame.Update([Enemy(15, "Abcd", 40, rank: 2)], now: sonarOver + 100, stealthStarts: [14]));
        Assert.Equal("An enemy Ranger went into stealth in sight", viewModel.Note);
    }

    // In the Abyss Outland the third column has the level in the match with the gear's points in brackets, the fourth the six
    // slots, on hover what's in each; they sort by the level and by the points, whoever isn't known last. Your party is listed
    // too, and a high rank is neither gold nor sounds the alert. Once you leave it's all as before, but whoever was in sight
    // there doesn't sound it.
    [Fact]
    public void In_The_Outland_The_Columns_Have_Level_And_Gear()
    {
        using var frame = new ListFrame();
        var viewModel = frame.ViewModel;
        var mate = Enemy(13, "Ijkl", 30);
        InSight[] players = [Enemy(11, "Abcd", 10, rank: 1, power: 300_000), Enemy(12, "Efgh", 20, rank: 9, power: 100_000), mate with { Player = mate.Player with { InYourGroup = true } }];
        try
        {
            Outland.Clear();
            Outland.Entering(190);
            Outland.Spawned(11, Spawn(level: 3, 118_050_001));
            Outland.Spawned(12, Spawn(level: 5, 118_030_001, 218_040_001, 218_350_002));
            frame.Settings.PlayerListAlert = true;

            Assert.Null(frame.Update(players));
            Assert.Equal([("Efgh", "5 (9)", "", false), ("Abcd", "3 (2)", "", false), ("Ijkl", "–", "", false)], viewModel.Enemies.Select(static row => (row.Name, row.RankText, row.PowerText, row.HighRank)));
            // Yellow weapon, blue helm, green boots; a green weapon alone.
            Assert.Equal<int?>([3 | 4 << 6 | 5 << 15, 5, null], viewModel.Enemies.Select(static row => row.Gear));
            Assert.Equal([null, "Gear 9 of 24\nWeapon: yellow\nGuard: –\nHelm: blue\nBreastplate: –\nGreaves: –\nBoots: green", null],
                [viewModel.Enemies[0].RankTip, viewModel.Enemies[0].GearTip, viewModel.Enemies[2].GearTip]);
            Assert.Equal(("Level", "Gear"), (viewModel.RankHead, viewModel.PowerHead));
            viewModel.SortByCommand.Execute(PlayerListSort.CombatPower);
            viewModel.SortByCommand.Execute(PlayerListSort.CombatPower);
            frame.Update(players);
            Assert.Equal(["Ijkl", "Abcd", "Efgh"], frame.EnemyNames());

            Outland.Entering(1_010);
            Assert.Null(frame.Update(players));
            Assert.Equal<(string, string, string, int?, string?)>([("Efgh", "1★ Officer", "100k", null, null), ("Abcd", "Supreme Commander", "300k", null, null)],
                viewModel.Enemies.Select(static row => (row.Name, row.RankText, row.PowerText, row.Gear, row.GearTip)));
            Assert.Equal(("Rank", "CP"), (viewModel.RankHead, viewModel.PowerHead));
            Assert.NotNull(frame.Update([.. players, Enemy(14, "Mnop", 40, rank: 2)]));
        }
        finally
        {
            Outland.Clear();
        }
    }

    // Behind the name there, how many each has killed by the kill feed, nothing for none. Its head sorts by it, the most first, and
    // turns the order round like the others; it's gone once you leave, where the list goes by the column picked before, and not kept
    // with the settings. In the next match it's the order again, until another head is clicked.
    [Fact]
    public void In_The_Outland_The_Names_Have_Their_Kills()
    {
        using var frame = new ListFrame();
        var (viewModel, settings) = (frame.ViewModel, frame.Settings);
        InSight[] players = [Enemy(11, "Abcd", 10), Enemy(12, "Efgh", 20), Enemy(13, "Ijkl", 30)];
        try
        {
            Outland.Clear();
            frame.Update(players);
            Assert.False(viewModel.ShowKills);

            Outland.Entering(190);
            Come();
            OutlandTests.Kill(("Efgh", 3, 2_304), ("Mnop", 4, 1_301));
            OutlandTests.Kill(("Ijkl", 3, 2_304), ("Qrst", 4, 1_301));
            OutlandTests.Kill(("Ijkl", 3, 2_304), ("Qrst", 4, 1_302));
            OutlandTests.Kill(("Abcd", 3, 1_301), ("Qrst", 4, 1_303));
            frame.Update(players);
            Assert.True(viewModel.ShowKills);
            Assert.Equal([("Abcd", null), ("Efgh", "1"), ("Ijkl", "2")], viewModel.Enemies.Select(static row => (row.Name, row.KillsText)));
            Sorted(PlayerListSort.Rank, " ▾", "Abcd", "Efgh", "Ijkl");
            viewModel.SortByCommand.Execute(PlayerListSort.Kills);
            Sorted(PlayerListSort.Kills, " ▾", "Ijkl", "Efgh", "Abcd");
            viewModel.SortByCommand.Execute(PlayerListSort.Kills);
            Sorted(PlayerListSort.Kills, " ▴", "Abcd", "Efgh", "Ijkl");
            Assert.Equal((PlayerListSort.Rank, false), (settings.PlayerListSort, settings.PlayerListSortReversed));

            Outland.Entering(1_010);
            Sorted(PlayerListSort.Rank, " ▾", "Abcd", "Efgh", "Ijkl");
            Assert.False(viewModel.ShowKills);
            Assert.All(viewModel.Enemies, static row => Assert.Null(row.KillsText));
            Outland.Entering(190);
            Come();
            OutlandTests.Kill(("Abcd", 3, 2_304), ("Qrst", 4, 1_301));
            Sorted(PlayerListSort.Kills, " ▴", "Efgh", "Ijkl", "Abcd");
            // Turned off and on again in between, the frame has a new view model: the order stays.
            using (var again = new ListFrame())
            {
                again.Update(players);
                Assert.Equal((PlayerListSort.Kills, " ▴"), (again.ViewModel.SortColumn, again.ViewModel.SortArrow));
            }

            viewModel.SortByCommand.Execute(PlayerListSort.Name);
            Sorted(PlayerListSort.Name, " ▴", "Abcd", "Efgh", "Ijkl");
            viewModel.SortByCommand.Execute(PlayerListSort.Name);
            Sorted(PlayerListSort.Name, " ▾", "Ijkl", "Efgh", "Abcd");
            Assert.Equal((PlayerListSort.Name, true), (settings.PlayerListSort, settings.PlayerListSortReversed));
        }
        finally
        {
            Outland.Clear();
        }

        void Come()
        {
            foreach (var player in players)
                Outland.Spawned(player.Player.EntityId, Spawn(level: 3), player.Player.Nickname);
        }

        void Sorted(PlayerListSort column, string arrow, params string[] order)
        {
            frame.Update(players);
            Assert.Equal((column, arrow), (viewModel.SortColumn, viewModel.SortArrow));
            Assert.Equal(order, frame.EnemyNames());
        }
    }

    // A player's spawn in the Abyss Outland, as far as Outland reads it: their level and the items they wear.
    internal static byte[] Spawn(int level, params uint[] items) =>
        [.. Packet4536PcMetadataParserTests.GearBlock(0x0900_0000_0003_1234, [7, 21, 33, 150], level, items.Length + 1), .. items.SelectMany(BitConverter.GetBytes), 0];

    // A scene keeps the frame like the others: on or off and its place, put back when applied.
    [Fact]
    public void A_Scene_Keeps_The_Player_List_And_Its_Place()
    {
        using var frame = new ListFrame();
        var settings = frame.Settings;
        frame.SettingsService.Update(static s => s.PlayerListPosition = new System.Drawing.Point(50, 60));
        var scene = Assert.IsType<SceneViewModel>(settings.AddScene("Arena"));
        var kept = scene.ToModel().Frames[SettingsFlyoutViewModel.PlayerListKey];
        Assert.Equal((SceneFrameState.Open, (System.Drawing.Point?)new System.Drawing.Point(50, 60)), (kept.State, kept.Position));
        Assert.Equal("Players in sight", settings.Localization[SettingsFlyoutViewModel.FrameLabelKey(SettingsFlyoutViewModel.PlayerListKey)]);

        settings.PlayerListEnabled = false;
        frame.SettingsService.Update(static s => s.PlayerListPosition = new System.Drawing.Point(1, 2));
        settings.ApplyScene(scene);
        Assert.Equal((true, (System.Drawing.Point?)new System.Drawing.Point(50, 60)), (settings.PlayerListEnabled, frame.SettingsService.Current.PlayerListPosition));
    }

    private static InSight Enemy(int id, string name, double east, CharacterClass? characterClass = CharacterClass.Ranger, int rank = 0, int power = 0, long damage = 0,
        int aimedAt = 0) =>
        new(new SightPlayer(id, Known: true, name, characterClass, IsEnemy: true, Rank: rank, CombatPower: power, Damage: damage), east, aimedAt);

    private static InSight Ally(int id, string name, double east, bool inGroup = false, int aimedAt = 0, int rank = 0) =>
        new(new SightPlayer(id, Known: true, name, CharacterClass.Cleric, InYourGroup: inGroup, Rank: rank), east, aimedAt);

    // A player in sight in a read: as the scene knows them, how many metres east of you they stand, whom their last aimed
    // skill went at (0: no one) and whether they left your party or force (GroupLeaves.Mark).
    private readonly record struct InSight(SightPlayer Player, double East, int AimedAt = 0, bool LeftGroup = false);

    // The frame's view model with settings of its own, English texts and the game data.
    private sealed class ListFrame : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), $"aion2flow-players-{Guid.NewGuid():N}");
        private readonly LanguageService _language = new();
        private readonly UiScaleService _uiScale;
        private readonly ProcessForegroundWatcher _watcher = new();
        private readonly PlayerNameDisplayService _names;

        public ListFrame()
        {
            // The alert's and the stealth note's sounds stay quiet.
            AlertSoundPlayer.Muted = true;
            _language.SetLanguage(LanguageService.English);
            Localization = new LocalizationService(_language);
            SettingsService = new SettingsService(Path.Combine(_folder, "settings.json"));
            _uiScale = new UiScaleService(SettingsService);
            _names = new PlayerNameDisplayService(SettingsService, Localization);
            Settings = new SettingsFlyoutViewModel(Localization, _language, SettingsService, _names, _uiScale, new AppUpdateService(), _watcher, new GlobalHotkeyService())
            {
                PlayerListEnabled = true
            };
            Resources = new GameResourceService(_language);
            ViewModel = new PlayerListViewModel(new WinDivertCaptureService(new ProcessPortDiscoveryService()), Localization, Settings, Resources, _names);
        }

        public LocalizationService Localization { get; }

        public SettingsService SettingsService { get; }

        public SettingsFlyoutViewModel Settings { get; }

        public GameResourceService Resources { get; }

        public PlayerListViewModel ViewModel { get; }

        // A read as the frame's: these players in sight, in this order, you at Me (located) or nowhere known, at now on the
        // capture clock, with who went into stealth since the last read, while the scene journals your HP (collecting) or
        // not. Returns the sound it played.
        public (string? Sound, int VolumePercent)? Update(IReadOnlyList<InSight> players, long totalDamage = 0, bool alive = true, int self = Self, bool located = true,
            bool guessed = false, long now = 0, int[]? stealthStarts = null, bool collecting = true) =>
            ViewModel.Update([.. players.Select(static player => new PlayerPositions.Seen(player.Player.EntityId, Me + new Vector3((float)(player.East * 100), 0, 0), player.AimedAt, player.LeftGroup))],
                [.. players.Select(static player => player.Player)], alive, totalDamage, self, located ? Me : null, guessed, now, stealthStarts, collecting);

        public string[] EnemyNames() => [.. ViewModel.Enemies.Select(static row => row.Name)];

        public void Dispose()
        {
            AlertSoundPlayer.Muted = false;
            Resources.Dispose();
            _names.Dispose();
            _uiScale.Dispose();
            _watcher.Dispose();
            Localization.Dispose();
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, recursive: true);
        }
    }
}
