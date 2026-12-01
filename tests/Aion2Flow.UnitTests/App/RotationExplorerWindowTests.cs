using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Cloris.Aion2Flow.Assets.Icons;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Twins;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Rotation;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;

namespace Cloris.Aion2Flow.Tests.App;

// The rotation explorer's window: opened and closed like the twin library, its place and its body's size kept; the view
// model's class, palette, stats and specs for the engine. The characters are made up.
[Collection(AvaloniaTestCollection.Name)]
public sealed class RotationExplorerWindowTests
{
    internal const int Server = 2001, EarthsRetribution = 17010000, ThunderAndLightning = 17020000, EarthPunishment = 17400000;
    private const int Discharge = 17030000, JudgmentThunder = 17040000, ChainOfTorment = 17070000, DivineAura = 17150000, Condemnation = 17350000,
        Fury = 12780000, UndefeatedMantra = 18190000;

    // Open (minimized too) or not, for the meter's navigation button, which is gold while it is: told on opening and on
    // closing, also by the button's second click (CloseOpen). Its gear opens the settings at the explorer's tab, named on
    // hover; gear and hand show only while the overlay has focus; minimized, the gear goes with the body and the hand stays.
    // Every button explains itself on hover, the stats' (a read-only one's too) and the palette's included.
    [Fact]
    public void The_Explorer_Says_When_It_Opens_And_Closes()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var changes = 0;
            void Count() => changes++;
            RotationExplorerWindow.OpenChanged += Count;
            try
            {
                var window = services.Open(Me("Abcd"));
                Loaded(window);
                window.UpdateLayout();
                Assert.Equal((true, 1), (RotationExplorerWindow.IsOpen, changes));

                // Its gear and hand only while the overlay has focus: the window's "interactive" class (FocusClickThrough,
                // which has no services here).
                Assert.Equal((0d, false, 0d, false), (window.GearButton.Opacity, window.GearButton.IsHitTestVisible, window.HandButton.Opacity, window.HandButton.IsHitTestVisible));
                window.Classes.Set("interactive", true);
                Assert.Equal((1d, true, 1d, true), (window.GearButton.Opacity, window.GearButton.IsHitTestVisible, window.HandButton.Opacity, window.HandButton.IsHitTestVisible));

                Assert.Equal(services.Localization["RotationExplorer_Title"], ToolTip.GetTip(window.GearButton));
                var buttons = window.GetLogicalDescendants().Concat(window.GetVisualDescendants()).OfType<Button>().Distinct()
                    .Where(static button => button.TemplatedParent is null).ToArray();
                Assert.Contains(buttons, button => Equals(ToolTip.GetTip(button), services.Localization["RotationExplorer_FitTip"]));
                Assert.Contains(buttons, static button => button.Classes.Contains("StatValue") && !button.IsEnabled);
                Assert.Contains(buttons, static button => button.Classes.Contains("PaletteLevel"));
                Assert.DoesNotContain(buttons, static button => ToolTip.GetTip(button) is not string { Length: > 0 });
                window.GearButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(SettingsTab.RotationExplorer, services.Settings.Tab);

                services.Settings.ToggleMinimized(SettingsFlyoutViewModel.RotationExplorerKey);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((false, false, true), (window.GearButton.IsEffectivelyVisible, window.ExplorerBody.IsEffectivelyVisible, window.HandButton.IsEffectivelyVisible));

                RotationExplorerWindow.CloseOpen();
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((false, 2), (RotationExplorerWindow.IsOpen, changes));
                Assert.Null(RotationExplorerWindow.Current);
            }
            finally
            {
                RotationExplorerWindow.OpenChanged -= Count;
            }
        });
    }

    // Its place (kept 300 ms after a move and on closing) and its body's size (the corner grip, kept once let go) are there
    // when it opens again, and so is the loop length (its file's). Closed once more, as Avalonia's Shutdown() does, it keeps
    // them. Folded it's only as wide as its title line.
    [Fact]
    public void The_Explorer_Keeps_Its_Place_And_Its_Size()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            // The smallest body, so the grip's 100 by 50 more fits any screen.
            services.SettingsService.Update(static s => (s.RotationExplorerWidth, s.RotationExplorerHeight) = (0, 0));
            var window = services.Open();
            var room = window.Screens.Primary!.WorkingArea;
            var place = new PixelPoint(room.X + 20, room.Y + 20);
            window.Position = place;
            Dispatcher.UIThread.RunJobs();

            Assert.True(Drag(window, window.Grip, new Vector(100, 50)).Handled);
            Assert.Equal((940d, 470d), (window.ExplorerBody.Width, window.ExplorerBody.Height));
            Assert.Equal((940, 470), (services.SettingsService.Current.RotationExplorerWidth, services.SettingsService.Current.RotationExplorerHeight));
            var explorer = (RotationExplorerViewModel)window.DataContext!;
            RunUntil(() => explorer.IsLoaded);
            Assert.Equal([1, 2, 3, 4, 5, 10], explorer.LoopChoices.Select(static choice => choice.Minutes));
            explorer.SelectedLoop = explorer.LoopChoices.Single(static choice => choice.Minutes == 3);

            window.Close();
            Dispatcher.UIThread.RunJobs();
            var kept = services.SettingsService.Current;
            Assert.Equal((new System.Drawing.Point(place.X, place.Y), 940, 470), (kept.RotationExplorerPosition, kept.RotationExplorerWidth, kept.RotationExplorerHeight));
            window.Close();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((kept.RotationExplorerPosition, 940, 470), (services.SettingsService.Current.RotationExplorerPosition,
                services.SettingsService.Current.RotationExplorerWidth, services.SettingsService.Current.RotationExplorerHeight));

            window = services.Open();
            Assert.Equal((place, 940d, 470d), (window.Position, window.ExplorerBody.Width, window.ExplorerBody.Height));
            explorer = (RotationExplorerViewModel)window.DataContext!;
            RunUntil(() => explorer.IsLoaded);
            Assert.Equal(3, explorer.SelectedLoop!.Minutes);

            services.Settings.ToggleMinimized(SettingsFlyoutViewModel.RotationExplorerKey);
            Dispatcher.UIThread.RunJobs();
            Assert.True(window.Bounds.Width < window.ExplorerBody.Width, $"{window.Bounds.Width} folded");
        });
    }

    // A size kept from a bigger screen (or scale) shrinks to this screen's working area, never below 840 × 420, and its kept
    // corner moves in so that all of the window, the grip too, is on the screen.
    [Fact]
    public void A_Size_Kept_From_A_Bigger_Screen_Is_Shrunk_To_This_One()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var window = services.Open();
            var room = window.Screens.Primary!.WorkingArea;
            window.Close();
            Dispatcher.UIThread.RunJobs();
            services.SettingsService.Update(s =>
            {
                (s.RotationExplorerWidth, s.RotationExplorerHeight) = (20_000, 20_000);
                s.RotationExplorerPosition = new System.Drawing.Point(room.Right - 50, room.Y + 30);
            });

            window = services.Open();
            window.UpdateLayout();
            var size = PixelSize.FromSize(window.ClientSize, window.RenderScaling);
            Assert.InRange(window.ExplorerBody.Width, RotationExplorerWindow.MinBodyWidth, 19_999);
            Assert.InRange(window.ExplorerBody.Height, RotationExplorerWindow.MinBodyHeight, 19_999);
            Assert.True(window.Position.X < room.Right - 50, $"{window.Position} on {room}");
            Assert.True(room.Contains(new PixelRect(window.Position, size)), $"{window.Position} {size} on {room}");
        });
    }

    // The path summary and the hint line show whole at the default width, CI's (998) and the narrowest body (0: 840), in
    // German too, whose texts run longest (zh-TW's hint fits one line at 998): the summary in the top bar while its line fits
    // there (with its numbers on the default body only; CI's screen makes that 998), else on a line of its own under the
    // plane, where a click that empties the selection leaves it; the plane's top never moves. The hint wraps where one line
    // doesn't hold it.
    [Theory]
    [InlineData(1_180, LanguageService.English)]
    [InlineData(998, LanguageService.German)]
    [InlineData(0, null)]
    [InlineData(0, LanguageService.German)]
    public void The_Path_Summary_And_The_Hint_Show_Whole(int width, string? language)
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices(language);
            services.SettingsService.Update(s => s.RotationExplorerWidth = width);
            var tree = new RotationTree();
            var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, X = 100, Y = 100 });
            var thunder = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = ThunderAndLightning, ParentId = root.Id, DelayMs = 400 });
            services.Write(new RotationExplorerFile { Characters = [new RotationCharacter { ServerId = Server, Character = "abcd", Class = CharacterClass.Cleric, Tree = tree }] });
            var window = services.Open(Me("Abcd"));
            var explorer = Loaded(window);
            Pump(() => explorer.ResultOf(thunder.Id) is not null);
            double Top(Visual visual) => visual.TranslatePoint(default, window)!.Value.Y;

            // The copy shown (not hidden, not faded out): no line trimmed, every line inside its box; where it starts.
            double Whole(string text)
            {
                window.UpdateLayout();
                var shown = Assert.Single(window.GetVisualDescendants().OfType<TextBlock>(), block => block.Text == text && block.IsEffectivelyVisible && block.Opacity > 0);
                var layout = shown.TextLayout;
                Assert.True(!layout.TextLines.Any(static line => line.HasCollapsed) && layout.Width <= shown.Bounds.Width + 0.5 && layout.Height <= shown.Bounds.Height + 0.5,
                    $"'{text}' {layout.Width:0.#} x {layout.Height:0.#} in {shown.Bounds}");
                return Top(shown);
            }

            Whole(explorer.HintText);
            var (top, example, under) = (Top(window.Plane), explorer.PathSummary, window.ExplorerBody.Width < 1_180);
            // "example stats" in the top bar but on the narrowest body; with its numbers under the plane but on the default one.
            Assert.Equal(window.ExplorerBody.Width > 840, Whole(example) < top);
            explorer.Select(thunder.Id);
            Assert.NotEqual(example, explorer.PathSummary);
            Assert.Equal(under, Whole(explorer.PathSummary) > top);
            var height = window.Plane.Bounds.Height;
            explorer.Select(null);
            Assert.Equal(under, Whole(explorer.PathSummary) > top);
            Assert.Equal((top, height), (Top(window.Plane), window.Plane.Bounds.Height));
        });
    }

    // A press on the plane, on a palette row (a passive's too, which does nothing more) or on the corner grip is theirs: none
    // goes on to the window's root, which would move the window.
    [Fact]
    public void Presses_On_The_Plane_The_Palette_And_The_Grip_Never_Move_The_Window()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var window = services.Open(Me("Abcd"));
            Loaded(window);
            window.UpdateLayout();
            var rows = window.GetVisualDescendants().OfType<Border>().Where(static row => row.Classes.Contains("PaletteRow")).ToList();

            Assert.True(Drag(window, window.Plane, default).Handled);
            Assert.True(Drag(window, rows.First(static row => row.DataContext is PaletteRow { CanPlace: true }), default).Handled);
            Assert.True(Drag(window, rows.First(static row => row.DataContext is PaletteRow { IsPassive: true }), default).Handled);
            Assert.True(Drag(window, window.Grip, default).Handled);
        });
    }

    // The plane's node views take the window's Border.RotNode styles (their style key is Border): the selected one has the
    // strong border.
    [Fact]
    public void A_Selected_Node_Has_Its_Style()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var tree = new RotationTree();
            var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, X = 100, Y = 120 });
            services.Write(new RotationExplorerFile { Characters = [new RotationCharacter { ServerId = Server, Character = "abcd", Class = CharacterClass.Cleric, Tree = tree }] });
            var window = services.Open(Me("Abcd"));
            var explorer = Loaded(window);

            explorer.Select(root.Id);
            window.UpdateLayout();

            var view = window.Plane.Children.OfType<Border>().Single(view => Equals(view.Tag, root.Id));
            Assert.Contains("selected", view.Classes);
            Assert.True(window.TryFindResource("OverlayBrush.BorderStrong", out var strong));
            Assert.Equal(Assert.IsAssignableFrom<ISolidColorBrush>(strong).Color, Assert.IsAssignableFrom<ISolidColorBrush>(view.BorderBrush).Color);
        });
    }

    // The class (D12): the one the live meter knew last, kept per character in the file, then the character's newest twin's,
    // then the Cleric's with a note. The live meter's class is kept only for the character it's playing, not for one the
    // explorer still shows. A known class that isn't the Cleric shows "not modelled" and no skills; without a character
    // the explorer has no plane and says how to get one.
    [Fact]
    public void The_Class_Comes_From_The_File_Then_The_Twin_Then_The_Cleric()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var localization = services.Localization;
            services.Write(new RotationExplorerFile { Characters = [new RotationCharacter { ServerId = Server, Character = "abcd", Class = CharacterClass.Templar }] });
            services.Twins.Preload([Twin("Abcd", "Cleric"), Twin("Efgh", "Gladiator")]);

            var explorer = Loaded(services.Open());
            Assert.Equal((true, localization["RotationExplorer_NoCharacter"]), (explorer.Tree is null, explorer.Note));
            RotationExplorerWindow.CloseOpen();
            Dispatcher.UIThread.RunJobs();

            // The file's Templar over the twin's Cleric.
            var playing = "Abcd";
            explorer = Loaded(services.Open(() => (Server, playing)));
            Assert.Equal((localization["RotationExplorer_ClassNotModelled"], 0, 0), (explorer.Note, explorer.Groups.Count, explorer.PlayerRows.Count));

            // The live meter says Cleric: the character keeps it.
            services.Settings.LocalPlayerClass = CharacterClass.Cleric;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((null, true), (explorer.Note, explorer.IsModelled));
            Assert.Equal([localization["Twin_ActiveSkills"], localization["Twin_Stigmas"], localization["Twin_PassiveSkills"]], explorer.Groups.Select(static group => group.Title));

            // Another character played, the explorer not clicked since: their Gladiator isn't kept for this one.
            playing = "Efgh";
            services.Settings.LocalPlayerClass = CharacterClass.Gladiator;
            Dispatcher.UIThread.RunJobs();
            RotationExplorerWindow.CloseOpen();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(CharacterClass.Cleric, RotationExplorerFile.Load(services.ExplorerFile).Characters.Single(static character => character.Character == "abcd").Class);
            services.Settings.LocalPlayerClass = null;

            // Nothing in the file: the twin's Gladiator.
            explorer = Loaded(services.Open(Me("Efgh")));
            Assert.Equal((localization["RotationExplorer_ClassNotModelled"], 0), (explorer.Note, explorer.Groups.Count));
            RotationExplorerWindow.CloseOpen();
            Dispatcher.UIThread.RunJobs();

            // Nothing at all: the Cleric, said so.
            explorer = Loaded(services.Open(Me("Ijkl")));
            Assert.Equal((localization["RotationExplorer_ClassAssumed"], true, 3), (explorer.Note, explorer.IsModelled, explorer.Groups.Count));
        });
    }

    // The root's tree goes to the engine as specs, the root first: an Add node as its buff at the giver's palette level
    // (Fury at the 15 set by hand for 20 s, the Mantra at 20 until removed), a Remove node with the key it ends, every node
    // with its closing delay; a fragment and its branch stay out.
    [Fact]
    public void The_Tree_Goes_To_The_Engine_As_Specs()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var tree = new RotationTree();
            var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, X = 100, Y = 100 });
            var fury = tree.Add(new RotationNode { Kind = RotationNodeKind.Add, SkillId = Fury, BuffKey = "Fury", ParentId = root.Id });
            var thunder = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = ThunderAndLightning, ParentId = fury.Id });
            var mantra = tree.Add(new RotationNode { Kind = RotationNodeKind.Add, SkillId = UndefeatedMantra, BuffKey = "UndefeatedMantra", UntilRemoved = true, ParentId = thunder.Id });
            var remove = tree.Add(new RotationNode { Kind = RotationNodeKind.Remove, BuffKey = "Fury", ParentId = mantra.Id });
            var fragment = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthPunishment, X = 400, Y = 300 });
            tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, ParentId = fragment.Id });
            services.Write(new RotationExplorerFile
            {
                Characters = [new RotationCharacter { ServerId = Server, Character = "abcd", Class = CharacterClass.Cleric, Tree = tree, Levels = { [Fury] = 15 } }],
            });

            var specs = Loaded(services.Open(Me("Abcd"))).Specs();

            Assert.Equal([root.Id, fury.Id, thunder.Id, mantra.Id, remove.Id], specs.Select(static spec => spec.Id));
            Assert.Null(specs[0].ParentId);
            Assert.Null(specs[0].Buff);
            var furyBuff = RotationData.Buffs["Fury"];
            Assert.Equal(new BuffStep("Fury", AuraSide.Owner, 20_000, 1_000, RotationBuffs.Resolve("Fury", 15), furyBuff.NotReceivedWhile), specs[1].Buff);
            // Earth's Retribution into Thunder and Lightning, and back, as measured.
            Assert.Equal((402d, 650d), (specs[2].DelayMs, specs[2].ClosingDelayMs));
            Assert.Equal(new BuffStep("UndefeatedMantra", AuraSide.Owner, double.PositiveInfinity, 0, RotationBuffs.Resolve("UndefeatedMantra", 20),
                RotationData.Buffs["UndefeatedMantra"].NotReceivedWhile), specs[3].Buff);
            Assert.Equal((RotationNodeKind.Remove, 0, "buff:Fury"), (specs[4].Kind, specs[4].SkillId, specs[4].Buff?.AuraKey));
        });
    }

    // A back loop goes to the engine with its delay, by default the measured pair's (Thunder and Lightning back into Earth's
    // Retribution, 650 ms), as saved. One is set only from a skill node to the node itself or an ancestor, within 1-99 times
    // and 0-60,000 ms; the hover names it, says in orange when the loops make a pass too long to walk, and it can go again.
    // A node the cut walk never comes to has no time, path or reason of its own in its hover, only the cut.
    [Fact]
    public void A_Back_Loop_Goes_To_The_Engine_And_Shows_On_Hover()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var tree = new RotationTree();
            var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, X = 100, Y = 100 });
            var fury = tree.Add(new RotationNode { Kind = RotationNodeKind.Add, SkillId = Fury, BuffKey = "Fury", ParentId = root.Id });
            var thunder = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = ThunderAndLightning, ParentId = fury.Id, LoopToId = root.Id, LoopCount = 2 });
            var after = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthPunishment, ParentId = thunder.Id, DelayMs = 900 });
            var fragment = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthPunishment, X = 400, Y = 300 });
            services.Write(new RotationExplorerFile { Characters = [new RotationCharacter { ServerId = Server, Character = "abcd", Class = CharacterClass.Cleric, Tree = tree }] });
            var explorer = Loaded(services.Open(Me("Abcd")));
            BackLoop? LoopOf(int id) => explorer.Specs().Single(spec => spec.Id == id).Loop;

            Assert.Equal(new BackLoop(root.Id, 2, 650), LoopOf(thunder.Id));
            Assert.Equal(650, explorer.DefaultLoopDelay(thunder.Id, root.Id));
            var line = string.Format(CultureInfo.CurrentCulture, services.Localization["RotationExplorer_TipLoopBack"], explorer.TipOf(root.Id)!.Name, 2,
                650.ToString("N0", CultureInfo.CurrentCulture));
            Assert.Contains(line, explorer.TipOf(thunder.Id)!.EffectNote);
            Assert.Equal((true, false, false), (explorer.CanLoopTo(thunder.Id, thunder.Id), explorer.CanLoopTo(thunder.Id, fragment.Id), explorer.CanLoopTo(fury.Id, root.Id)));
            explorer.SetLoop(thunder.Id, fragment.Id, 3, null);
            Assert.Equal(new BackLoop(root.Id, 2, 650), LoopOf(thunder.Id));
            explorer.SetLoop(thunder.Id, thunder.Id, 500, -5);
            Assert.Equal(new BackLoop(thunder.Id, 99, 0), LoopOf(thunder.Id));

            // The root's 99 casts again in each of Thunder and Lightning's 99 turns: past 4,096 casts a pass, cut before Earth
            // Punishment after them.
            explorer.SetLoop(root.Id, root.Id, 99, 0);
            explorer.SetLoop(thunder.Id, root.Id, 99, null);
            Pump(() => explorer.ResultOf(thunder.Id)?.Flags.HasFlag(RotationFlags.LoopsCut) == true
                && explorer.ResultOf(after.Id)?.Flags.HasFlag(RotationFlags.LoopsCut) == true);
            Assert.Contains(services.Localization["RotationExplorer_TipLoopCut"], explorer.TipOf(thunder.Id)!.Warnings);
            var cut = explorer.TipOf(after.Id)!;
            string Start(string key) => services.Localization[key].Split("{0}")[0];
            Assert.Contains(services.Localization["RotationExplorer_TipLoopCut"], cut.Warnings);
            Assert.DoesNotContain(Start("RotationExplorer_TipTime"), cut.Expected);
            Assert.DoesNotContain(Start("RotationExplorer_TipSkippedHere"), cut.Problems ?? "");

            explorer.RemoveLoop(thunder.Id);
            Assert.Equal(((BackLoop?)null, (string?)null), (LoopOf(thunder.Id), explorer.LoopTipOf(thunder.Id)));
        });
    }

    // The plane's buff and debuff marks follow their settings: none are worked out while all four are off; each switch draws
    // the plane anew at once with the kinds switched on, and is saved. Earth Punishment, Chain of Torment 0.9 s later, Earth's
    // Retribution 15 s after that: the chain's debuff ends on its way to the last node, Earth Punishment's is still on after
    // it, and Earth's Blessing starts 50 ms after its cast. The skip badges' form follows its own setting.
    [Fact]
    public void The_Marks_Follow_Their_Settings()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var tree = new RotationTree();
            var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthPunishment, X = 100, Y = 100 });
            var chain = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = ChainOfTorment, ParentId = root.Id, DelayMs = 900 });
            var last = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, ParentId = chain.Id, DelayMs = 15_000 });
            services.Write(new RotationExplorerFile { Characters = [new RotationCharacter { ServerId = Server, Character = "abcd", Class = CharacterClass.Cleric, Tree = tree }] });
            var explorer = Loaded(services.Open(Me("Abcd")));
            // The last node's numbers come with the complete results: no other drawing is under way then.
            Pump(() => explorer.ResultOf(last.Id) is not null);
            Assert.Empty(explorer.Marks);
            var drawn = 0;
            explorer.PlaneChanged += () => drawn++;

            services.Settings.RotationExplorerDebuffEnds = true;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(1, drawn);
            Assert.Equal([("CoT", chain.Id, (int?)last.Id, 13_900d), ("EPd", last.Id, null, 15_900)],
                explorer.Marks.Select(static mark => (mark.Key, mark.ParentId, mark.ChildId, mark.T)));
            Assert.All(explorer.Marks, static mark => Assert.Equal((false, AuraSide.Target), (mark.Start, mark.Side)));
            Assert.True(services.SettingsService.Current.RotationExplorerDebuffEnds);

            services.Settings.RotationExplorerBuffStarts = true;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal([("EB", true, 50d), ("CoT", false, 13_900), ("EPd", false, 15_900)], explorer.Marks.Select(static mark => (mark.Key, mark.Start, mark.T)));

            services.Settings.RotationExplorerLeftOutAsPercent = true;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((true, 3), (explorer.LeftOutAsPercent, drawn));

            (services.Settings.RotationExplorerDebuffEnds, services.Settings.RotationExplorerBuffStarts) = (false, false);
            Dispatcher.UIThread.RunJobs();
            Assert.Empty(explorer.Marks);
        });
    }

    // A stat typed in shows gold, its hover names the example's value, and the numbers are worked out with it; the arrow
    // puts the example's value back, and the numbers with it.
    [Fact]
    public void A_Stat_Edit_Shows_Gold_Counts_And_The_Arrow_Puts_It_Back()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var tree = new RotationTree();
            var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, X = 100, Y = 100 });
            services.Write(new RotationExplorerFile { Characters = [new RotationCharacter { ServerId = Server, Character = "abcd", Class = CharacterClass.Cleric, Tree = tree }] });
            var window = services.Open(Me("Abcd"));
            var explorer = Loaded(window);
            Pump(() => explorer.ResultOf(root.Id) is not null);
            var before = explorer.ResultOf(root.Id)!.LoopDps;
            var attack = explorer.PlayerRows.Single(static row => row.Key == "attack");
            var example = attack.Value;
            string Text(string key) => string.Format(CultureInfo.CurrentCulture, services.Localization[key], example);
            Assert.Equal((false, Text("RotationExplorer_StatExample")), (attack.IsEdited, attack.ValueTip));

            explorer.SetStat(attack, 4_000.ToString("N0", CultureInfo.CurrentCulture));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var value = window.GetVisualDescendants().OfType<Button>().Single(button => button.DataContext == attack && button.Classes.Contains("StatValue"));
            var arrow = window.GetVisualDescendants().OfType<Button>().Single(button => button.DataContext == attack && button.Command == attack.ResetCommand);
            Assert.Equal((true, true, true), (attack.IsEdited, value.Classes.Contains("edited"), arrow.IsVisible));
            Assert.Equal(Color.Parse("#F5D37A"), Assert.IsAssignableFrom<ISolidColorBrush>(value.Foreground).Color);
            Assert.Equal(Text("RotationExplorer_StatEdited"), attack.ValueTip);
            Pump(() => explorer.ResultOf(root.Id)!.LoopDps > before * 1.1);

            attack.ResetCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((false, false, false, example), (attack.IsEdited, value.Classes.Contains("edited"), arrow.IsVisible, attack.Value));
            Pump(() => explorer.ResultOf(root.Id)!.LoopDps == before);
        });
    }

    // The stats come from the game once its arrival table is the shown character's: the panel says since when, offers Save,
    // shows Power Shards, and the numbers follow the table. Saved, they stay as they were (skill levels too) while the game
    // sends newer ones, which count again once the saved ones go. Another character's table changes nothing; the last read
    // one is in the file for the next open, with no table from the game then.
    [Fact]
    public void Stats_From_The_Game_Count_Until_Saved_And_Saved_Ones_Stay()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var tree = new RotationTree();
            var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, X = 100, Y = 100 });
            services.Write(new RotationExplorerFile { Characters = [new RotationCharacter { ServerId = Server, Character = "abcd", Class = CharacterClass.Cleric, Tree = tree }] });
            StatsArrival? arrival = null;
            var window = services.Open(Me("Abcd"), () => arrival);
            var explorer = Loaded(window);
            Pump(() => explorer.ResultOf(root.Id) is not null);
            string Text(string key, params object[] args) => string.Format(CultureInfo.CurrentCulture, services.Localization[key], args);
            string Attack() => explorer.PlayerRows.Single(static row => row.Key == "attack").Value;
            var example = (Attack(), explorer.ResultOf(root.Id)!.LoopDps);
            Assert.Equal((services.Localization["RotationExplorer_Example"], (string?)null), (explorer.StatsNote, explorer.StatsButtonText));
            Assert.DoesNotContain(explorer.PlayerRows, static row => row.Key == "powerShards");
            Assert.StartsWith(services.Localization["RotationExplorer_ExampleShort"], explorer.PathSummary);

            var at = new DateTimeOffset(2026, 11, 30, 21, 14, 3, TimeSpan.Zero);
            arrival = new StatsArrival(Server, "Abcd", Capture.OwnStatsTests.Values(Capture.OwnStatsTests.WithGear), at);
            explorer.StatsArrived();
            var read = PlayerStats.FromTable(arrival.Table);
            Assert.Equal((Text("RotationExplorer_StatsRead", at.ToLocalTime()), services.Localization["RotationExplorer_SaveStats"]), (explorer.StatsNote, explorer.StatsButtonText));
            Assert.Equal(read.Attack.ToString("N0", CultureInfo.CurrentCulture), Attack());
            var shards = explorer.PlayerRows.Single(static row => row.Key == "powerShards");
            Assert.Equal(Text("RotationExplorer_StatRead", shards.Value), shards.ValueTip);
            Assert.StartsWith(services.Localization["RotationExplorer_StatsReadShort"], explorer.PathSummary);
            Pump(() => explorer.ResultOf(root.Id) is { } result && result.LoopDps != example.LoopDps);
            var readDps = explorer.ResultOf(root.Id)!.LoopDps;

            // Saved (dated now): the levels with them; a newer table from the game is kept as read but doesn't count.
            var saving = DateTimeOffset.Now;
            explorer.ToggleSavedStatsCommand.Execute(null);
            var me = explorer.Character!;
            Assert.True(me.SavedStats!.At >= saving);
            Assert.Equal(138, me.SavedStats.Table.Count);
            Assert.Contains(EarthsRetribution, me.SavedStats.Levels.Keys);
            Assert.Equal((Text("RotationExplorer_StatsSaved", me.SavedStats.At.ToLocalTime()), services.Localization["RotationExplorer_UseGameStats"]),
                (explorer.StatsNote, explorer.StatsButtonText));
            var ringOff = new Dictionary<int, int>(arrival.Table) { [317] = 1_609 };
            arrival = arrival with { Table = ringOff, At = at.AddHours(1) };
            explorer.StatsArrived();
            Assert.Equal(1_609, me.ReadStats!.Table[317]);
            Assert.Equal(read.Attack.ToString("N0", CultureInfo.CurrentCulture), Attack());

            // Let go: the game's newer stats count.
            explorer.ToggleSavedStatsCommand.Execute(null);
            Assert.Null(me.SavedStats);
            Assert.Equal(PlayerStats.FromTable(ringOff).Attack.ToString("N0", CultureInfo.CurrentCulture), Attack());
            Pump(() => explorer.ResultOf(root.Id) is { } result && result.LoopDps < readDps);

            // Another character's table: nothing.
            arrival = new StatsArrival(Server, "Efgh", Capture.OwnStatsTests.Values(Capture.OwnStatsTests.WithoutGear), at.AddHours(2));
            explorer.StatsArrived();
            Assert.Equal(1_609, me.ReadStats!.Table[317]);

            RotationExplorerWindow.CloseOpen();
            Dispatcher.UIThread.RunJobs();
            arrival = null;
            var again = Loaded(services.Open(Me("Abcd"), () => arrival));
            Assert.Equal(Text("RotationExplorer_StatsRead", at.AddHours(1).ToLocalTime()), again.StatsNote);

            // Exported with its stats, the table and its levels go along: into a character with the example's they become
            // the saved stats, so every row reads as it did here. The example's stats can't go onto stats from the game.
            var exported = Written(again.Export(withStats: true));
            Assert.Equal(1_609, exported.Stats!.Table![317]);
            Assert.Contains(EarthsRetribution, exported.Stats.TableLevels!.Keys);
            var attack = AttackOf(again);
            RotationExplorerWindow.CloseOpen();
            Dispatcher.UIThread.RunJobs();
            var efgh = Loaded(services.Open(Me("Efgh")));
            var withExample = Written(efgh.Export(withStats: true));
            Assert.Null(withExample.Stats!.Table);
            Assert.True(efgh.CanUseStats(exported));
            efgh.Import(exported, useStats: true);
            Assert.Equal((1_609, attack), (efgh.Character!.SavedStats!.Table[317], AttackOf(efgh)));
            Assert.Equal(services.Localization["RotationExplorer_UseGameStats"], efgh.StatsButtonText);
            Assert.False(efgh.CanUseStats(withExample));
        });

        static string AttackOf(RotationExplorerViewModel explorer) => explorer.PlayerRows.Single(static row => row.Key == "attack").Value;
    }

    // A node a draw decides says on hover what is drawn and how likely: Discharge offered at the example's 57 %.
    [Fact]
    public void A_Node_That_Relies_On_Luck_Names_Its_Draw()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var tree = new RotationTree();
            var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, X = 100, Y = 100 });
            var thunder = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = ThunderAndLightning, ParentId = root.Id, DelayMs = 400 });
            var discharge = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = Discharge, ParentId = thunder.Id, DelayMs = 540 });
            services.Write(new RotationExplorerFile { Characters = [new RotationCharacter { ServerId = Server, Character = "abcd", Class = CharacterClass.Cleric, Tree = tree }] });
            var explorer = Loaded(services.Open(Me("Abcd")));

            Pump(() => explorer.ResultOf(discharge.Id) is { Steps: [.., { Luck: true }] });
            var draw = $"{services.Localization["RotationExplorer_Stat_DischargeOffer"]} {57.ToString(CultureInfo.CurrentCulture)}%";
            var mark = string.Format(CultureInfo.CurrentCulture, services.Localization["RotationExplorer_TipLuckMark"], draw, explorer.ResultOf(discharge.Id)!.Worlds);
            Assert.Contains(mark, explorer.TipOf(discharge.Id)!.Expected);
        });
    }

    // Condemnation without Chain of Torment on the target is left out: the hover says so among its problems (red), with
    // what the loop left out, and not among the numbers it expects. A Remove node with nothing to remove (no Fury on the way)
    // says that in red too.
    [Fact]
    public void A_Node_Left_Out_Says_So_Among_Its_Problems()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var tree = new RotationTree();
            var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, X = 100, Y = 100 });
            var condemnation = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = Condemnation, ParentId = root.Id, DelayMs = 600 });
            var remove = tree.Add(new RotationNode { Kind = RotationNodeKind.Remove, BuffKey = "Fury", ParentId = root.Id });
            services.Write(new RotationExplorerFile { Characters = [new RotationCharacter { ServerId = Server, Character = "abcd", Class = CharacterClass.Cleric, Tree = tree }] });
            var explorer = Loaded(services.Open(Me("Abcd")));

            Pump(() => explorer.ResultOf(condemnation.Id) is { Cast.CastShare: 0 } && explorer.LookOf(remove.Id).Invalid);
            var tip = explorer.TipOf(condemnation.Id)!;
            string Start(string key) => services.Localization[key].Split("{0}")[0];
            var problems = tip.Problems!.Split(Environment.NewLine);
            Assert.Equal(2, problems.Length);
            Assert.StartsWith(Start("RotationExplorer_TipSkips"), problems[0]);
            Assert.StartsWith(Start("RotationExplorer_TipSkippedHere"), problems[1]);
            Assert.DoesNotContain(Start("RotationExplorer_TipSkippedHere"), tip.Expected);
            Assert.Null(tip.Warnings);
            Assert.Equal(services.Localization["RotationExplorer_NothingToRemove"], explorer.TipOf(remove.Id)!.Problems);
        });
    }

    // A right press on an active skill's row opens its specializations: Divine Aura at the example's level 15 has two slots,
    // both taken by the example's 3 and 4, so 1 and 2 wait, and 5 comes at level 16. Unticking 4 makes the picks yours,
    // worked out anew (8 strikes, not 13) and saved; ticking 1 fills the slots again. The example's entry puts 3 and 4 back.
    [Fact]
    public void The_Specializations_Menu_Changes_The_Picks()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var tree = new RotationTree();
            var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = DivineAura, X = 100, Y = 100 });
            services.Write(new RotationExplorerFile { Characters = [new RotationCharacter { ServerId = Server, Character = "abcd", Class = CharacterClass.Cleric, Tree = tree }] });
            var localization = services.Localization;
            List<MenuItem> items = [];
            using var opened = Control.LoadedEvent.AddClassHandler<MenuItem>((item, _) => items.Add(item));
            string Text(string key, params object[] args) => string.Format(CultureInfo.CurrentCulture, localization[key], args);
            MenuItem Tick(int number) => items.Single(item => item.Header is string text && text.StartsWith($"{number} · ", StringComparison.Ordinal));
            (bool, bool)[] Ticks() => [.. Enumerable.Range(1, 5).Select(number => (Tick(number).Icon is not null, Tick(number).IsEnabled))];
            void Click(MenuItem item)
            {
                item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
            }

            (RotationExplorerViewModel, PaletteRow) Menu()
            {
                var window = services.Open(Me("Abcd"));
                var explorer = Loaded(window);
                window.UpdateLayout();
                var row = window.GetVisualDescendants().OfType<Border>().Single(static border => border.Classes.Contains("PaletteRow") && border.DataContext is PaletteRow { SkillId: DivineAura });
                items.Clear();
                RightPress(window, row);
                Dispatcher.UIThread.RunJobs();
                return (explorer, (PaletteRow)row.DataContext!);
            }

            var (explorer, skill) = Menu();
            Pump(() => explorer.ResultOf(root.Id) is not null);
            var thirteen = explorer.ResultOf(root.Id)!.PathDamage;
            var title = items.Single(static item => item.Classes.Contains("FlyoutMenuItemPlaceholder"));
            Assert.Equal((Text("RotationExplorer_SpecsMenuTitle", 15, 2, 2), false), (title.Header, title.IsEnabled));
            Assert.Equal([(false, false), (false, false), (true, true), (true, true), (false, false)], Ticks());
            Assert.EndsWith(Text("RotationExplorer_SpecsFromLevel", 16), (string)Tick(5).Header!);

            Click(Tick(4));
            Assert.Equal([(false, true), (false, true), (true, true), (false, true), (false, false)], Ticks());
            Assert.Equal((Text("RotationExplorer_SpecsMenuTitle", 15, 1, 2), "3"), (title.Header, string.Concat(skill.Picks.Select(static pick => pick.Text))));
            Assert.StartsWith($"{localization["RotationExplorer_SpecsTip"]} {localization["RotationExplorer_SpecsYours"]}", skill.SpecsTip);
            Pump(() => explorer.ResultOf(root.Id)!.PathDamage < thirteen * 0.7);

            Click(Tick(1));
            Assert.Equal([(true, true), (false, false), (true, true), (false, false), (false, false)], Ticks());
            RotationExplorerWindow.CloseOpen();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal([1, 3], RotationExplorerFile.Load(services.ExplorerFile).Characters.Single().Picks[DivineAura]);

            (explorer, skill) = Menu();
            Assert.Equal("1· 3", string.Concat(skill.Picks.Select(static pick => pick.Text)));
            Click(items.Single(item => Equals(item.Header, localization["RotationExplorer_SpecsBackToExample"])));
            Assert.Equal("3· 4", string.Concat(skill.Picks.Select(static pick => pick.Text)));
            Assert.StartsWith($"{localization["RotationExplorer_SpecsTip"]} {localization["RotationExplorer_SpecsExample"]}", skill.SpecsTip);
            Pump(() => explorer.ResultOf(root.Id)?.PathDamage == thirteen);
            RotationExplorerWindow.CloseOpen();
            Dispatcher.UIThread.RunJobs();
            Assert.Empty(RotationExplorerFile.Load(services.ExplorerFile).Characters.Single().Picks);
        });
    }

    // A pick the model can't price counts as not picked: Earth's Retribution's 3 (+50 % multi-hit), yours beside its 2,
    // marks its node "?" and says so in orange in the node's hover and in the palette's.
    [Fact]
    public void A_Pick_The_Model_Cannot_Price_Is_Marked()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var tree = new RotationTree();
            var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, X = 100, Y = 100 });
            services.Write(new RotationExplorerFile
            {
                Characters = [new RotationCharacter { ServerId = Server, Character = "abcd", Class = CharacterClass.Cleric, Tree = tree, Picks = { [EarthsRetribution] = [2, 3] } }],
            });
            var explorer = Loaded(services.Open(Me("Abcd")));
            Pump(() => explorer.ResultOf(root.Id) is not null);

            var line = string.Format(CultureInfo.CurrentCulture, services.Localization["RotationExplorer_TipSpecNotModelled"], 3, explorer.TipOf(root.Id)!.Name);
            var row = explorer.Groups[0].Rows.Single(static found => found.SkillId == EarthsRetribution);
            Assert.Equal((true, line, line), (explorer.LookOf(root.Id).NotModelled, explorer.TipOf(root.Id)!.Warnings, row.Tip!.Warnings));
        });
    }

    // The Export writes the tree with its back loop, the level the palette shows for every skill (Earth's Retribution's 18
    // set by hand) and Fury's giver level its Add node uses, every active skill's picks (Divine Aura's 3 yours) and, when
    // asked, every stat as the panel shows it. Imported into another made-up character it replaces their tree, levels,
    // picks and the loop length, nothing selected; what the palette shows anyway isn't stored as theirs (Judgment Thunder's
    // 15, the example's picks). "Keep mine" leaves their stats; "Use the file's stats" makes the file's that differ from the
    // example's theirs (Attack and the Perfect rate, not the read-only Perfect hit).
    [Fact]
    public void A_Rotation_Goes_Out_And_Into_Another_Character_With_Or_Without_The_Stats()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var localization = services.Localization;
            WriteTwo(services);
            var abcd = Loaded(services.Open(Me("Abcd")));
            var withStats = Written(abcd.Export(withStats: true));
            var without = Written(abcd.Export(withStats: false));

            var rows = abcd.Groups.SelectMany(static group => group.Rows).ToList();
            Assert.Equal((CharacterClass.Cleric, 3, "dummy", (RotationExportStats?)null), (withStats.Class, withStats.LoopMinutes, withStats.Target, without.Stats));
            Assert.Equal(rows.Where(static row => row.HasLevel).Select(static row => (row.SkillId, row.Level)).Append((Fury, 15)).Order(),
                withStats.Levels.Select(static pair => (pair.Key, pair.Value)).Order());
            Assert.Equal(18, withStats.Levels[EarthsRetribution]);
            Assert.Equal(rows.Where(static row => row.CanPickSpecs).Select(row => (row.SkillId, string.Join(",", abcd.PicksOf(row.SkillId).Picked))).Order(),
                withStats.Picks.Select(static pair => (pair.Key, string.Join(",", pair.Value))).Order());
            Assert.Equal([3], withStats.Picks[DivineAura]);
            var thunder = withStats.Tree.Nodes.Single(static node => node.SkillId == ThunderAndLightning);
            Assert.Equal((withStats.Tree.RootId, 2, (int?)700), (thunder.LoopToId, thunder.LoopCount, thunder.LoopDelayMs));
            var stats = withStats.Stats!;
            Assert.Equal(abcd.PlayerRows.Select(static row => row.Key), stats.Player.Keys);
            Assert.Equal(abcd.TargetRows.Select(static row => row.Key), stats.TargetStats.Keys);
            Assert.Equal((3_200d, 0.15, "dummy"), (stats.Player["attack"], stats.TargetStats["perfectRate"], stats.Target));
            RotationExplorerWindow.CloseOpen();
            Dispatcher.UIThread.RunJobs();

            RotationCharacter Efgh() => RotationExplorerFile.Load(services.ExplorerFile).Characters.Single(static character => character.Character == "efgh");
            // Efgh's explorer at 5-minute loops imports it with the given answer to the stats question, then closes (saved).
            void Import(RotationExport rotation, string answer)
            {
                var window = services.Open(Me("Efgh"));
                var explorer = Loaded(window);
                explorer.SelectedLoop = explorer.LoopChoices.Single(static choice => choice.Minutes == 5);
                List<Button> buttons = [];
                using (Control.LoadedEvent.AddClassHandler<Button>((button, _) => buttons.Add(button)))
                {
                    var import = window.ImportRotation(rotation);
                    Dispatcher.UIThread.RunJobs();
                    buttons.Last(button => Equals(button.Content, localization[answer])).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    RunUntil(() => import.IsCompleted);
                    Assert.True(import.IsCompletedSuccessfully, import.Exception?.ToString());
                }

                Assert.Equal(((int?)null, 3), (explorer.SelectedId, explorer.SelectedLoop!.Minutes));
                RotationExplorerWindow.CloseOpen();
                Dispatcher.UIThread.RunJobs();
            }

            Import(withStats, "RotationExplorer_ImportKeepStats");
            var efgh = Efgh();
            Assert.Equal(withStats.Tree.Nodes.Select(static node => (node.Id, node.SkillId, node.ParentId, node.LoopToId)),
                efgh.Tree.Nodes.Select(static node => (node.Id, node.SkillId, node.ParentId, node.LoopToId)));
            Assert.Equal(new Dictionary<int, int> { [EarthsRetribution] = 18, [Fury] = 15 }, efgh.Levels);
            Assert.Equal([DivineAura], efgh.Picks.Keys);
            Assert.Equal([3], efgh.Picks[DivineAura]);
            Assert.Equal(new Dictionary<string, double> { ["damageBoost"] = 0.2 }, efgh.Edits);
            Assert.Empty(efgh.TargetEdits);

            Import(withStats, "RotationExplorer_ImportUseStats");
            efgh = Efgh();
            Assert.Equal(new Dictionary<string, double> { ["attack"] = 3_200 }, efgh.Edits);
            Assert.Equal(new Dictionary<string, double> { ["perfectRate"] = 0.15 }, efgh.TargetEdits["dummy"]);
        });
    }

    // The Import says why a rotation can't come in (a file the explorer can't read, another class's) and changes nothing.
    // Without stats it asks before it replaces a plane with nodes: Esc changes nothing, Import replaces it (your stats stay)
    // and the new tree is fitted. Onto an empty plane it comes without a question.
    [Fact]
    public void An_Import_Says_Why_It_Cannot_And_Asks_Before_It_Replaces()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var localization = services.Localization;
            WriteTwo(services);
            List<string?> texts = [];
            List<Button> buttons = [];
            using var shown = Control.LoadedEvent.AddClassHandler<TextBlock>((text, _) => texts.Add(text.Text));
            using var asked = Control.LoadedEvent.AddClassHandler<Button>((button, _) => buttons.Add(button));
            var window = services.Open(Me("Efgh"));
            var explorer = Loaded(window);
            var tree = explorer.Tree;
            var mine = Written(explorer.Export(withStats: false));
            var other = Written(explorer.Export(withStats: false));
            other.Class = CharacterClass.Templar;
            Task Import(RotationExport? rotation)
            {
                var import = window.ImportRotation(rotation);
                Dispatcher.UIThread.RunJobs();
                return import;
            }

            Button Answer(string key) => buttons.Last(button => Equals(button.Content, localization[key]));

            Assert.True(Import(null).IsCompletedSuccessfully);
            Assert.Contains(localization["RotationExplorer_ImportRefused"], texts);
            Assert.True(Import(other).IsCompletedSuccessfully);
            Assert.Contains(string.Format(CultureInfo.CurrentCulture, localization["RotationExplorer_ImportOtherClass"], localization["CharacterClass_Templar"],
                localization["CharacterClass_Cleric"]), texts);
            Assert.Same(tree, explorer.Tree);

            var import = Import(mine);
            Assert.Contains(string.Format(CultureInfo.CurrentCulture, localization["RotationExplorer_ImportReplaceAsk"], 2), texts);
            Assert.False(import.IsCompleted);
            Answer("RotationExplorer_ImportReplace").RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
            RunUntil(() => import.IsCompleted);
            Assert.Same(tree, explorer.Tree);

            window.Plane.Fit();
            Assert.False(window.Plane.IsFitted);
            import = Import(mine);
            Answer("RotationExplorer_ImportReplace").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            RunUntil(() => import.IsCompleted);
            window.UpdateLayout();
            Assert.Equal((false, 2, true, true), (ReferenceEquals(tree, explorer.Tree), explorer.Tree!.Nodes.Count, window.Plane.IsFitted,
                explorer.PlayerRows.Single(static row => row.Key == "damageBoost").IsEdited));
            RotationExplorerWindow.CloseOpen();
            Dispatcher.UIThread.RunJobs();

            window = services.Open(Me("Ijkl"));
            explorer = Loaded(window);
            Assert.True(Import(mine).IsCompletedSuccessfully);
            Assert.Equal(2, explorer.Tree!.Nodes.Count);
        });
    }

    // Abcd: Earth's Retribution, Fury's buff, then Thunder and Lightning looped back to the root twice after 700 ms; Earth's
    // Retribution at 18 and Fury at 15 by hand, Divine Aura's 3 picked, Attack 3,200 and a Perfect rate of 15 %. Efgh: Divine
    // Aura then Condemnation, Judgment Thunder at 17, Condemnation's 5 picked, a damage boost of 20 %. Loops of 3 minutes.
    private static void WriteTwo(ExplorerServices services)
    {
        var tree = new RotationTree();
        var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, X = 100, Y = 100 });
        var fury = tree.Add(new RotationNode { Kind = RotationNodeKind.Add, SkillId = Fury, BuffKey = "Fury", ParentId = root.Id });
        tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = ThunderAndLightning, ParentId = fury.Id, LoopToId = root.Id, LoopCount = 2, LoopDelayMs = 700 });
        var theirs = new RotationTree();
        var top = theirs.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = DivineAura, X = 100, Y = 100 });
        theirs.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = Condemnation, ParentId = top.Id });
        services.Write(new RotationExplorerFile
        {
            LoopMinutes = 3,
            Characters =
            [
                new RotationCharacter
                {
                    ServerId = Server, Character = "abcd", Class = CharacterClass.Cleric, Tree = tree, Levels = { [EarthsRetribution] = 18, [Fury] = 15 },
                    Picks = { [DivineAura] = [3] }, Edits = { ["attack"] = 3_200 }, TargetEdits = { ["dummy"] = new() { ["perfectRate"] = 0.15 } },
                },
                new RotationCharacter
                {
                    ServerId = Server, Character = "efgh", Class = CharacterClass.Cleric, Tree = theirs, Levels = { [JudgmentThunder] = 17 },
                    Picks = { [Condemnation] = [5] }, Edits = { ["damageBoost"] = 0.2 },
                },
            ],
        });
    }

    // An export through its file and back, as the Import reads it.
    private static RotationExport Written(RotationExport rotation)
    {
        using var stream = new MemoryStream();
        RotationExport.Write(stream, rotation);
        stream.Position = 0;
        return Assert.IsType<RotationExport>(RotationExport.Read(stream));
    }

    // A right press in the middle of the target, as the mouse sends it.
    private static void RightPress(Window window, Control target) =>
        target.RaiseEvent(new PointerPressedEventArgs(target, new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true), window,
            target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value, 0,
            new PointerPointProperties(RawInputModifiers.RightMouseButton, PointerUpdateKind.RightButtonPressed), KeyModifiers.None));

    // A left press in the middle of the target, moved by the given distance and let go there, as the mouse sends it; the
    // press, to see whether it was handled.
    internal static PointerPressedEventArgs Drag(Window window, Control target, Vector by)
    {
        var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
        var start = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;
        var press = new PointerPressedEventArgs(target, pointer, window, start, 0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None);
        target.RaiseEvent(press);
        target.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, target, pointer, window, start + by, 1,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other), KeyModifiers.None));
        target.RaiseEvent(new PointerReleasedEventArgs(target, pointer, window, start + by, 2,
            new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased), KeyModifiers.None, MouseButton.Left));
        return press;
    }

    private static void RunUntil(Func<bool> done)
    {
        var until = DateTime.UtcNow.AddSeconds(10);
        while (!done() && DateTime.UtcNow < until)
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(10);
        }

        Assert.True(done());
    }

    // The real message loop, as the explorer's timers (the engine's 150 ms, the save's second) tick as window messages,
    // until done or 10 s are up.
    internal static void Pump(Func<bool> done)
    {
        using var stop = new CancellationTokenSource();
        var until = DateTime.UtcNow.AddSeconds(10);
        var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(10), DispatcherPriority.Background, (_, _) =>
        {
            if (done() || DateTime.UtcNow > until)
                stop.Cancel();
        });
        timer.Start();
        Dispatcher.UIThread.MainLoop(stop.Token);
        timer.Stop();
        Assert.True(done());
    }

    // The explorer of an open window, once its file is in.
    internal static RotationExplorerViewModel Loaded(RotationExplorerWindow window)
    {
        var explorer = (RotationExplorerViewModel)window.DataContext!;
        RunUntil(() => explorer.IsLoaded);
        return explorer;
    }

    // A made-up character as the game names it.
    internal static Func<(int ServerId, string Name)?> Me(string name) => () => (Server, name);

    private static DigitalTwin Twin(string name, string className) => new(name, Server, "Server", className, 45, 0, 0, DateTimeOffset.Now, [], [], [], [], [], []);

    // The explorer's services with its settings in a folder of their own (its file goes next to them), and the icons its
    // glyphs come from; disposing closes the windows it opened and deletes the folder.
    internal sealed class ExplorerServices : IDisposable
    {
        private readonly IconGeometries _icons = new();
        private readonly LanguageService _language = new();
        private readonly ProcessForegroundWatcher _watcher = new();
        private readonly GameResourceService _resources;
        private readonly DigitalTwinService _twins = new();
        private readonly LocalizationService? _ownLocalization;

        // language: the view model's texts (the path summary, the hint, the game data's names) in that language; the XAML's
        // stay the views' shared zh-TW.
        public ExplorerServices(string? language = null)
        {
            (Localization, _) = ViewTestServices.Get();
            if (language is not null)
            {
                _language.SetLanguage(language);
                Localization = _ownLocalization = new LocalizationService(_language);
            }

            Application.Current!.Resources.MergedDictionaries.Add(_icons);
            _resources = new GameResourceService(_language);
            SettingsService = new SettingsService(Path.Combine(Folder, "settings.json"));
            UiScale = new UiScaleService(SettingsService);
            Settings = new SettingsFlyoutViewModel(Localization, _language, SettingsService, new PlayerNameDisplayService(SettingsService, Localization), UiScale,
                new AppUpdateService(), _watcher, new GlobalHotkeyService());
        }

        public string Folder { get; } = Path.Combine(Path.GetTempPath(), $"aion2flow-rotation-{Guid.NewGuid():N}");

        public LocalizationService Localization { get; }

        public SettingsService SettingsService { get; }

        public UiScaleService UiScale { get; }

        public SettingsFlyoutViewModel Settings { get; }

        public DigitalTwinService Twins => _twins;

        // Where Open's explorer keeps its file (next to the settings).
        public string ExplorerFile => Path.Combine(Folder, "rotation-explorer", "explorer.json");

        public void Write(RotationExplorerFile file) => Assert.True(RotationExplorerFile.Save(ExplorerFile, file));

        // myself: the character the game named (none: not known yet); arrivalStats: the game's last arrival table with them.
        public RotationExplorerWindow Open(Func<(int ServerId, string Name)?>? myself = null, Func<StatsArrival?>? arrivalStats = null)
        {
            RotationExplorerWindow.Open(_resources, Localization, new DigitalTwinLibrary(Path.Combine(Folder, "twins")), _twins, Settings, SettingsService, UiScale,
                owner: null, myself: myself, arrivalStats: arrivalStats);
            Dispatcher.UIThread.RunJobs();
            return RotationExplorerWindow.Current!;
        }

        public void Dispose()
        {
            // The gear's settings window is one for the whole app: left open, a later test would get it.
            RotationExplorerWindow.CloseOpen();
            SettingsWindow.CloseOpen();
            Dispatcher.UIThread.RunJobs();
            Application.Current!.Resources.MergedDictionaries.Remove(_icons);
            _twins.Dispose();
            _resources.Dispose();
            // The thread's language back to English for the next new LanguageService, as the other language tests leave it.
            if (_ownLocalization is not null)
            {
                _ownLocalization.Dispose();
                _language.SetLanguage(LanguageService.English);
            }

            UiScale.Dispose();
            _watcher.Dispose();
            if (Directory.Exists(Folder))
                Directory.Delete(Folder, recursive: true);
        }
    }
}
