using System.Globalization;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.SceneRuntime.Twins;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.Tests.Capture;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Tests.App;

// Hovering a buff in the group frame: the numbers at the caster's skill level, with the note naming that caster, and
// every text in the language just chosen.
[Collection(AvaloniaTestCollection.Name)]
public sealed class GroupFrameAuraTipTests
{
    private const int Me = 100;
    private const int OtherHealer = 200;
    private const int Tank = 300;
    // A cleric's buff whose numbers follow the skill level (see SkillEffectsTests).
    private const int Buff = 17410030;
    private const int CourageScroll = 2210105;
    // Theostone: Ariel's Protection.
    private const int TheostoneProc = 3001228;

    // Two clerics at the same level of the same buff: each icon names its own caster (the first one's name showed on both).
    [Fact]
    public void Each_Buff_Names_Its_Own_Caster()
    {
        AvaloniaTestHost.Run(() =>
        {
            var language = new LanguageService();
            language.SetLanguage(LanguageService.English);
            using var party = Party.Create(language);

            party.ViewModel.UpdateMembers();

            var mine = Assert.Single(party.Row(Tank).MyAuras);
            var theirs = Assert.Single(party.Row(Me).OtherAuras);
            Assert.Equal((Buff, Buff), (mine.SkillId, theirs.SkillId));
            Assert.Contains("Healer A", mine.EffectNote);
            Assert.Contains("Healer B", theirs.EffectNote);
        });
    }

    // Names, effect texts and notes follow a language switch on the next frame, for icons already shown too.
    [Fact]
    public void Aura_Texts_Follow_A_Language_Switch()
    {
        AvaloniaTestHost.Run(() =>
        {
            var language = new LanguageService();
            language.SetLanguage(LanguageService.English);
            try
            {
                using var party = Party.Create(language, theirBuff: false);
                party.ViewModel.UpdateMembers();
                var english = Assert.Single(party.Row(Tank).MyAuras);
                party.AssertShownInCurrentLanguage(english);

                language.SetLanguage(LanguageService.German);
                party.ViewModel.UpdateMembers();

                var german = Assert.Single(party.Row(Tank).MyAuras);
                party.AssertShownInCurrentLanguage(german);
                Assert.NotEqual(english.EffectNote, german.EffectNote);
            }
            finally
            {
                language.SetLanguage(LanguageService.English);
                CombatResourceRegistry.LoadSkillMap(LanguageService.English);
            }
        });
    }

    // A scroll on yourself (Courage Scroll, the game data's Item category like food) shows with your buffs unless
    // "Scroll and food buffs" is hidden; a Theostone's proc (Item too, but no used-up item) and your class buff on the
    // tank stay either way.
    [Fact]
    public void Scroll_And_Food_Buffs_Hide_With_Their_Setting()
    {
        AvaloniaTestHost.Run(() =>
        {
            var language = new LanguageService();
            language.SetLanguage(LanguageService.English);
            using var party = Party.Create(language, theirBuff: false, scroll: true);

            party.ViewModel.UpdateMembers();
            Assert.Equal([CourageScroll, TheostoneProc], party.Row(Me).MyAuras.Select(static icon => icon.SkillId));
            Assert.Equal(Buff, Assert.Single(party.Row(Tank).MyAuras).SkillId);

            party.Settings.GroupFrameShowItemBuffs = false;
            party.ViewModel.UpdateMembers();
            Assert.Equal(TheostoneProc, Assert.Single(party.Row(Me).MyAuras).SkillId);
            Assert.Equal(Buff, Assert.Single(party.Row(Tank).MyAuras).SkillId);
        });
    }

    // The violet frame marks a member with a debuff a heal can take off (build 162, the user's wish, 31 Dec 2026), or with one no heal has
    // been tried on yet, also without an end, as what a dungeon puts on everyone (build 163). After a Radiant Recovery that took nothing
    // off neither can be taken off: the frame goes at once, the icons stay, it's kept in the settings, and the next start knows it.
    [Fact]
    public void The_Violet_Frame_Is_For_Debuffs_A_Heal_Can_Take_Off()
    {
        AvaloniaTestHost.Run(() =>
        {
            const int Dungeon = 999_000_001, Curse = 999_000_002;
            var language = new LanguageService();
            language.SetLanguage(LanguageService.English);
            using var party = Party.Create(language);
            Assert.True(party.Settings.GroupFrameLearnDebuffs);
            Assert.Equal((true, $"{Dungeon}"), Violet(party, (Dungeon, ushort.MaxValue)));
            Assert.Equal((true, $"{Dungeon} {Curse}"), Violet(party, (Curse, 60_000)));

            var at = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            party.Sink.AppendCombatWireObservation(Party.Source(at, 0x0438), Me, Tank, new CombatWireObservation { SkillCode = 17_120_050, Damage = 1_000, HitCount = 1, AttemptCount = 1 });
            party.Sink.AppendNpcHp(Party.Source(at + 400, 0x008D), Tank, 5_000, 10_000);
            Assert.Equal((false, $"{Dungeon} {Curse}"), Violet(party));
            Assert.Equal([(Dungeon, false), (Curse, false)], party.Settings.GroupFrameDebuffsLearned.Select(static one => ((int)one.Key, one.Value)).OrderBy(static one => one.Item1));

            using var next = Party.Create(language, learned: party.Settings.GroupFrameDebuffsLearned);
            Assert.Equal((false, $"{Curse}"), Violet(next, (Curse, 60_000)));
        });

        // With those debuffs put on the tank too: whether their frame is violet, and their debuffs' icons.
        static (bool, string) Violet(Party party, params (int Effect, ushort Milliseconds)[] debuffs)
        {
            foreach (var (effect, milliseconds) in debuffs)
                Party.OpenBuff(party.Sink, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), Tank, caster: 500, sequence: effect, effect, milliseconds, opensWith: (uint)effect);
            party.ViewModel.UpdateMembers();
            var row = party.Row(Tank);
            return (row.HasDebuff, string.Join(' ', row.Debuffs.Select(static icon => icon.SkillId)));
        }
    }

    // A member the game sent no HP of on this map yet (b126): their bar shows the HP a group row gave (9,000 of 10,000) in the
    // frame's grey, saying so on hover, with the combat power and gear score their heartbeat sent; their first status row here
    // gives the bar its colour, the power stays. A member nothing is known of shows "–" and no hover text, and your own row
    // never shows a power (here an id of yours tied to a character with one).
    [Fact]
    public void A_Members_Bar_Shows_Their_Last_Hp_In_Grey_And_Their_Power()
    {
        AvaloniaTestHost.Run(() =>
        {
            const long tank = 0x0515_0000_0000_1003, mine = 0x0515_0000_0000_1001;
            var language = new LanguageService();
            language.SetLanguage(LanguageService.English);
            using var localization = new LocalizationService(language);
            using var party = Party.Create(language, theirBuff: false);
            using var parser = new PacketFrameParser(party.Sink, null, null, new PacketPlayerGroupState());
            GroupLeaves.Clear();
            try
            {
                Parse(parser, GroupLeavesTests.Join(Tank, tank, "Tank", classCode: 9, hp: 9_000, maxHp: 10_000));
                Parse(parser, GroupLeavesTests.Position(0x1c, 0x92, tank, gear: 3_000, power: 182_318));
                Parse(parser, GroupLeavesTests.Position(0x1c, 0x92, mine, gear: 2_900, power: 150_000));
                GroupLeaves.Spawned(Me, [.. new byte[40], .. BitConverter.GetBytes(mine), .. new byte[8]]);
                Assert.Equal(150_000, GroupLeaves.MemberOf(Me).Power);

                party.ViewModel.UpdateMembers();

                var tankRow = party.Row(Tank);
                Assert.Equal(0.9, tankRow.HpBar!.Value.Ratio);
                Assert.Same(GroupFrameViewModel.LastKnownHpBrush, tankRow.HpBar.Value.Brush);
                Assert.Equal("90%", tankRow.HpText);
                Assert.Equal(TankTip(localization["GroupFrame_HpFromBeforeTip"]), tankRow.HpToolTip);
                Assert.Equal(("–", null), (party.Row(OtherHealer).HpText, party.Row(OtherHealer).HpToolTip));
                Assert.Null(party.Row(Me).HpToolTip);

                Parse(parser, GroupLeavesTests.Status(0x1b, 0x92, Tank, 9_000, 10_000));
                party.ViewModel.UpdateMembers();

                tankRow = party.Row(Tank);
                Assert.Same(GroupFrameViewModel.DistanceGreenBrush, tankRow.HpBar!.Value.Brush);
                Assert.Equal(TankTip(null), tankRow.HpToolTip);
            }
            finally
            {
                GroupLeaves.Clear();
                PetProgress.Clear();
                PlayerPositions.Clear();
            }

            // As the frame writes it, in the culture and the texts of now.
            string? TankTip(string? note) =>
                GroupFrameViewModel.MemberToolTip(GroupFrameViewModel.HpToolTip(9_000, 10_000, [], localization["GroupFrame_ShieldTip"], CultureInfo.CurrentCulture), note, 182_318, 3_000,
                    localization["GroupFrame_PowerTip"], CultureInfo.CurrentCulture);

            static void Parse(PacketFrameParser parser, byte[] frame) =>
                parser.ParsePacketEntry(frame, new TcpConnection(1, 2, 3, 4), new PacketProcessingTimestamp(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), 0), 1);
        });
    }

    // A member of another server than yours has it behind their name (the user's wish, 1 Jan 2027), by the group frame's own
    // setting, else by General's, with the names hidden elsewhere too: the group frame always shows them.
    [Fact]
    public void Members_Of_Other_Servers_Have_Theirs_Behind_Their_Name()
    {
        AvaloniaTestHost.Run(() =>
        {
            var language = new LanguageService();
            language.SetLanguage(LanguageService.English);
            using var party = Party.Create(language);
            party.Sink.AppendNickname(Party.Source(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), 0x048D), Tank, "Tank", originServerId: 1001);
            party.Settings.RememberLocalPlayer(1301, "Healer A");
            Assert.Equal(["Healer A", "Healer B", "Tank"], Names());

            party.Settings.ShowPlayerShortServerName = true;
            party.Settings.ShowPlayerNames = false;
            Assert.Equal(["Healer A", "Healer B", "Tank[SIE]"], Names());
            party.Settings.ServerNamesByFrame = new Dictionary<string, AggroColumnMode> { [SettingsFlyoutViewModel.GroupFrameKey] = AggroColumnMode.Hide };
            Assert.Equal(["Healer A", "Healer B", "Tank"], Names());

            string[] Names()
            {
                party.ViewModel.UpdateMembers();
                return [.. new[] { Me, OtherHealer, Tank }.Select(party.Row).Select(static row => row.Name)];
            }
        });
    }

    // A note for the level (one the game sent in a fight) stands in for the website's where the numbers are at that level;
    // a skill without numbers per level keeps its range.
    [Fact]
    public void A_Level_Note_Stands_In_Only_Where_The_Numbers_Are_At_A_Level()
    {
        using var localization = new LocalizationService(new LanguageService());

        Assert.Equal("seen", GroupFrameViewModel.DescribeAura(Buff, localization, 21, "Healer A", levelNote: "seen").EffectNote);
        Assert.Equal(string.Format(System.Globalization.CultureInfo.CurrentCulture, localization["GroupFrame_EffectLevels"], SkillEffects.Get(17390000)!.MaxLevel),
            GroupFrameViewModel.DescribeAura(17390000, localization, 5, "Healer A", levelNote: "seen").EffectNote);
    }

    // You (Healer A) and another cleric (Healer B), both at level 21 of the buff by their digital twins: yours on the
    // tank, theirs (unless left out) on you. learned: which debuffs a heal can take off, as the settings have it from before.
    private sealed class Party : IDisposable
    {
        private readonly LocalizationService _localization;
        private readonly GameResourceService _resources;
        private readonly UiScaleService _uiScale;
        private readonly DigitalTwinService _twins;

        private Party(GroupFrameViewModel viewModel, SettingsFlyoutViewModel settings, IRuntimeObservationSink sink, LocalizationService localization, GameResourceService resources,
            UiScaleService uiScale, DigitalTwinService twins)
        {
            ViewModel = viewModel;
            Settings = settings;
            Sink = sink;
            _localization = localization;
            _resources = resources;
            _uiScale = uiScale;
            _twins = twins;
        }

        public GroupFrameViewModel ViewModel { get; }

        public SettingsFlyoutViewModel Settings { get; }

        // The capture's scene, as the frames parsed into it reach it.
        public IRuntimeObservationSink Sink { get; }

        public static Party Create(LanguageService language, bool theirBuff = true, bool scroll = false, Dictionary<uint, bool>? learned = null)
        {
            CombatResourceRegistry.EnsureCombatResources();
            var localization = new LocalizationService(language);
            var resources = new GameResourceService(language);
            var settingsService = new SettingsService(Path.Combine(Path.GetTempPath(), $"aion2flow-aura-tips-{Guid.NewGuid():N}.json"));
            var uiScale = new UiScaleService(settingsService);
            var settings = new SettingsFlyoutViewModel(localization, language, settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService()) { GroupFrameShowOtherBuffs = true };
            settings.GroupFrameDebuffsLearned = learned ?? [];
            var twins = new DigitalTwinService();
            twins.Preload([Twin("Healer A"), Twin("Healer B")]);

            var capture = new WinDivertCaptureService(new ProcessPortDiscoveryService());
            capture.Scene.Reset(DateTimeOffset.Now);
            var sink = SceneSinkFactory.CreateForLive(capture.Scene)();
            var at = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            sink.AppendNickname(Source(at, 0x048D), Me, "Healer A", isLocalPlayer: true, originServerId: 1301);
            sink.AppendNickname(Source(at, 0x048D), OtherHealer, "Healer B", originServerId: 1301);
            sink.AppendNickname(Source(at, 0x048D), Tank, "Tank", originServerId: 1301);
            sink.AppendPlayerGroupMember(Source(at, 0x0092, sequence: 1), Me, PlayerGroupMembership.Party(0));
            sink.AppendPlayerGroupMember(Source(at, 0x0092, sequence: 1), OtherHealer, PlayerGroupMembership.Party(1));
            sink.AppendPlayerGroupMember(Source(at, 0x0092, sequence: 1), Tank, PlayerGroupMembership.Party(2));
            OpenBuff(sink, at, target: Tank, caster: Me, sequence: 1);
            if (theirBuff)
                OpenBuff(sink, at, target: Me, caster: OtherHealer, sequence: 2);
            if (scroll)
            {
                OpenBuff(sink, at, target: Me, caster: Me, sequence: 3, effect: CourageScroll);
                OpenBuff(sink, at, target: Me, caster: Me, sequence: 4, effect: TheostoneProc);
            }

            return new Party(new GroupFrameViewModel(capture, resources, localization, settings, twins), settings, sink, localization, resources, uiScale, twins);
        }

        public GroupFrameMemberRow Row(int entityId) => ViewModel.Members.Single(row => row.EntityId == entityId);

        // As a newly made icon of Healer A's buff shows it in the language now chosen.
        public void AssertShownInCurrentLanguage(GroupFrameAuraIcon icon)
        {
            var name = _resources.ResolveSkillName(Buff);
            var (effect, note, _) = GroupFrameViewModel.DescribeAura(Buff, _localization, 21, "Healer A", name, _resources.ResolveSkillName(Buff / 10_000 * 10_000));
            Assert.Equal(name, icon.ToolTip);
            Assert.Equal(effect, icon.Effect);
            Assert.Equal(note, icon.EffectNote);
            Assert.Contains("Healer A", icon.EffectNote);
        }

        public void Dispose()
        {
            _twins.Dispose();
            _uiScale.Dispose();
            _resources.Dispose();
            _localization.Dispose();
        }

        private static DigitalTwin Twin(string name) =>
            new(name, 1301, "Server", "Cleric", 45, 0, 0, DateTimeOffset.UnixEpoch, [], [], [new TwinSkill(Buff / 10_000 * 10_000, "Buff", 21, "Passive", true)], [], [], []);

        public static void OpenBuff(IRuntimeObservationSink sink, long at, int target, int caster, int sequence, int effect = Buff, ushort milliseconds = 60_000, uint opensWith = 0) =>
            sink.RegisterObservation2A38(Source(at, 0x2A38), target, 1, 19, sequence, opensWith, milliseconds, 0, 0, 0, caster, 1, ResourceEffectRef.FromRaw((uint)effect), 0, 0, 0);

        public static PacketObservationSource Source(long at, ushort opcode, long sequence = 0) => new(at, 0, opcode, 0, sequence, default);
    }
}
