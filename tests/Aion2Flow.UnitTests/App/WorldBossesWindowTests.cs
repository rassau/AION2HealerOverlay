using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Cloris.Aion2Flow.Assets.Icons;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Audio;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Overlay;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.Tests.Capture;
using Cloris.Aion2Flow.Tests.Support;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;
using CommunityToolkit.Mvvm.DependencyInjection;
using SkiaSharp;

namespace Cloris.Aion2Flow.Tests.App;

// The window of the frame "World bosses" (build 159, WorldBossesWindow) under a stand-in meter on the primary screen, and the
// bosses on its settings page (WorldBossListView), both with the bosses the app's services have. The clock is stopped: the
// steps are the tests' (Step), at a time of their own. WorldBossesTests has the rule and the rows.
[Collection(AvaloniaTestCollection.Name)]
public sealed class WorldBossesWindowTests
{
    private const int Gartua = 2400800, Newbold = 2400424, Danar = 2400017, Enraged = 2600479;
    private const long Now = 1_798_653_600_000, Minute = 60_000;

    // On, with the game in focus and no boss ticked, nothing of it is to be seen and the mouse goes through it; with the
    // overlay in focus its title, gear, eye, cross and corner grip show and a note on what it's for. One ticked to always show is
    // there at once, without the title: name, time and how long until then, the times right behind the longest name, and a line
    // taller for each (the map off: that's a test of its own). One ticked for its notice comes on top a few minutes before, in gold,
    // and is green once it's up; gone again a while later.
    [Fact]
    public void The_Ticked_Bosses_Show_By_Themselves()
    {
        Run((meter, settings, _, bosses) =>
        {
            settings.WorldBossesMap = AggroColumnMode.Hide;
            var frame = TurnOn(meter, settings);
            Control[] chrome = [.. frame.TitleLine.Children, frame.Grip];
            Assert.Equal(5, chrome.Length);
            var clickThrough = FrameClickThrough.Of(frame)!;
            clickThrough.SetAppFocused(false);
            Assert.Equal((OverlayWindowInputState.ClickThrough, false), (clickThrough.State, frame.IsActive));
            Step(0);
            Assert.All(chrome, static part => Assert.Equal((0d, false), (part.Opacity, part.IsHitTestVisible)));
            Assert.Equal(0d, frame.Body.Opacity);

            frame.Classes.Set("interactive", true);
            Step(0);
            Assert.All(chrome, static part => Assert.True(part.Opacity > 0 && part.IsHitTestVisible));
            Assert.Equal((1d, true), (frame.Body.Opacity, frame.Note.IsEffectivelyVisible));
            frame.Classes.Set("interactive", false);

            Row(bosses, Newbold).Always = true;
            Settle(frame);
            Assert.All(chrome, static part => Assert.Equal((0d, false), (part.Opacity, part.IsHitTestVisible)));
            Assert.Equal((1d, false), (frame.Body.Opacity, frame.Note.IsEffectivelyVisible));
            Assert.Equal([(Row(bosses, Newbold).Name, Row(bosses, Newbold).Time, "3h")], Rows());
            var (one, white) = (frame.Bounds.Size, Colour(0));
            AssertFits();

            Row(bosses, Gartua).Notify = true;
            Step(0);
            Assert.Single(Rows());
            Step(Minute);
            Assert.Equal([(Row(bosses, Gartua).Name, Row(bosses, Gartua).Time, "5m 00s"), (Row(bosses, Newbold).Name, Row(bosses, Newbold).Time, "2h 59m")], Rows());
            Assert.Equal(one.Height + 20, frame.Bounds.Height);
            AssertFits();
            var gold = Colour(0);
            Assert.NotEqual(white, gold);
            Assert.Equal(white, Colour(1));
            Step(6 * Minute);
            Assert.Equal(settings.Localization["WorldBosses_Up"], Rows()[0].Left);
            Assert.DoesNotContain(Colour(0), (IBrush?[])[white, gold]);
            Step(8 * Minute);
            Assert.Equal(Row(bosses, Newbold).Name, Assert.Single(Rows()).Name);
            Assert.Equal(one, frame.Bounds.Size);
            Row(bosses, Enraged).Always = true;
            Settle(frame);
            Assert.True(frame.Bounds.Width > one.Width, $"{frame.Bounds.Size} with a long name, {one} without");
            AssertFits();
            Row(bosses, Enraged).Always = false;
            Settle(frame);
            Assert.Equal(one, frame.Bounds.Size);

            void Step(long at)
            {
                bosses.Step(Now + at);
                Settle(frame);
            }

            // By the texts' own widths: the first time begins 8 px behind the longest name, and nothing is cut off.
            void AssertFits()
            {
                TextBlock[][] texts = [.. Lines().Select(static line => line.GetVisualDescendants().OfType<TextBlock>().ToArray())];
                Assert.Equal(8d, texts.Min(line => Left(line[1]) + line[1].Bounds.Width - line[1].DesiredSize.Width) - texts.Max(line => Left(line[0]) + line[0].DesiredSize.Width), 1d);
                Assert.All(texts, line => Assert.True(Left(line[2]) + line[2].DesiredSize.Width <= frame.Body.Bounds.Width, $"{line[0].Text} is wider than {frame.Body.Bounds}"));

                double Left(TextBlock text) => text.TranslatePoint(default, frame.Body)!.Value.X;
            }

            Grid[] Lines() => [.. frame.Body.GetVisualDescendants().OfType<Grid>().Where(static grid => grid.Classes.Contains("WorldBossesRow"))];
            (string? Name, string? Time, string? Left)[] Rows() => [.. Lines().Select(static line => line.GetVisualDescendants().OfType<TextBlock>().Select(static text => text.Text).ToArray())
                .Select(static texts => (texts[0], texts[1], texts[2]))];
            IBrush? Colour(int row) => Assert.Single(Lines()[row].GetVisualDescendants().OfType<TextBlock>().Select(static text => text.Foreground).Distinct());
        });
    }

    // Off it isn't there. On, it opens by the meter, and closed again where it was, but by the meter once that place is off
    // every screen. The cross turns it off, and so does Alt+F4; its feature's switch closes it and brings it back. Folded with
    // its eye it keeps its width. The gear opens its tab: its rows, and below them each boss with its two ticks inside the page
    // and a hover text each; a tick there counts in the frame at once, how many minutes ahead at its next step. The map's row goes
    // from "With the game's map" through Always and Off, and round again.
    [Fact]
    public void Opens_While_It_Is_On_And_Has_Its_Bosses_In_The_Settings()
    {
        Run((meter, settings, settingsService, bosses) =>
        {
            Assert.Empty(meter.OwnedWindows);
            var frame = TurnOn(meter, settings);
            frame.Position += new PixelVector(40, 30);
            Dispatcher.UIThread.RunJobs();
            var place = frame.Position;
            frame.TitleLine.Children.OfType<Button>().Last().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((false, 0), (settings.WorldBossesEnabled, meter.OwnedWindows.Count));
            Assert.Equal(new System.Drawing.Point(place.X, place.Y), settingsService.Current.WorldBossesPosition);

            frame = TurnOn(meter, settings);
            Assert.Equal(place, frame.Position);
            settings.WorldBossesFeatureEnabled = false;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((true, 0), (settings.WorldBossesEnabled, meter.OwnedWindows.Count));
            settings.WorldBossesFeatureEnabled = true;
            frame = TurnOn(meter, settings);
            Assert.Equal(place, frame.Position);

            Row(bosses, Newbold).Always = true;
            Settle(frame);
            var open = frame.Bounds.Size;
            settings.ToggleMinimized(SettingsFlyoutViewModel.WorldBossesKey);
            Settle(frame);
            Assert.False(frame.Body.IsEffectivelyVisible);
            Assert.True(frame.Bounds.Height < open.Height && Math.Abs(frame.Bounds.Width - open.Width) < 1, $"{frame.Bounds.Size} folded, {open} open");
            settings.ToggleMinimized(SettingsFlyoutViewModel.WorldBossesKey);
            Settle(frame);
            Assert.Equal((true, open), (frame.Body.IsEffectivelyVisible, frame.Bounds.Size));

            frame.TitleLine.Children.OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(SettingsTab.WorldBosses, settings.Tab);
            var window = SettingsWindow.Open(settings);
            window.UpdateLayout();
            var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
            var list = Assert.IsType<WorldBossListView>(view.FindControl<ContentControl>("WorldBossesHost")!.Content);
            var page = view.FindControl<ScrollViewer>("PageScroll")!;
            Grid[] lines = [.. list.GetVisualDescendants().OfType<Grid>().Where(static grid => grid.Classes.Contains("WorldBossLine"))];
            Assert.Equal(bosses.Regions.SelectMany(static region => region.Rows), lines.Select(static line => (WorldBossRow)line.DataContext!));
            Assert.All(lines, line =>
            {
                CheckBox[] ticks = [.. line.Children.OfType<CheckBox>()];
                Assert.Equal(2, ticks.Length);
                Assert.All((Control[])[line, .. ticks], static part => Assert.False(string.IsNullOrEmpty(ToolTip.GetTip(part) as string)));
                Assert.True(ticks[1].TranslatePoint(new Point(ticks[1].Bounds.Width, 0), page)!.Value.X <= page.Viewport.Width, $"{line.Bounds} ends right of the page");
            });
            var gartua = lines.Single(static line => ((WorldBossRow)line.DataContext!).Boss.Code == Gartua);
            Assert.Equal([Row(bosses, Gartua).Name, Row(bosses, Gartua).Time, "6m 00s"], gartua.Children.OfType<TextBlock>().Select(static text => text.Text));
            var danar = lines.Single(static line => ((WorldBossRow)line.DataContext!).Boss.Code == Danar);
            Assert.NotEqual(gartua.Children.OfType<TextBlock>().First().Foreground, danar.Children.OfType<TextBlock>().First().Foreground);

            var ticks = gartua.Children.OfType<CheckBox>().ToArray();
            ticks[0].IsChecked = true;
            Assert.Equal([Newbold], bosses.Shown.Select(static row => row.Boss.Code));
            ticks[1].IsChecked = true;
            Assert.Equal([Gartua, Newbold], bosses.Shown.Select(static row => row.Boss.Code));
            ticks[1].IsChecked = false;
            Assert.Equal([Newbold], bosses.Shown.Select(static row => row.Boss.Code));

            var rows = view.FindControl<Menu>("WorldBossesMenu")!.Items.Cast<MenuItem>().ToArray();
            Assert.Equal(11, rows.Length);
            // The next three, on and off again.
            foreach (var three in (bool[])[true, false])
            {
                rows[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Assert.Equal((three, three), (settings.WorldBossesNextThree, settingsService.Current.WorldBossesNextThree));
                bosses.Step(Now);
                Settle(frame);
                Assert.Equal(three ? 4 : 1, bosses.Shown.Count);
            }

            var (minutes, second) = (rows[1].GetLogicalDescendants().OfType<Slider>().Single(), rows[7].GetLogicalDescendants().OfType<Slider>().Single());
            Assert.Equal((5d, 1d, 60d), (minutes.Value, minutes.Minimum, minutes.Maximum));
            Assert.Equal((1d, 1d, 60d), (second.Value, second.Minimum, second.Maximum));
            // The second reminder's minutes count too, while it's on.
            second.Value = 7;
            bosses.Step(Now);
            Settle(frame);
            Assert.Equal([Gartua, Newbold], bosses.Shown.Select(static row => row.Boss.Code));
            rows[6].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.False(settingsService.Current.WorldBossesSecondEnabled);
            bosses.Step(Now);
            Settle(frame);
            Assert.Equal([Newbold], bosses.Shown.Select(static row => row.Boss.Code));
            minutes.Value = 10;
            bosses.Step(Now);
            Settle(frame);
            Assert.Equal([Gartua, Newbold], bosses.Shown.Select(static row => row.Boss.Code));
            rows[2].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.False(settingsService.Current.WorldBossesSoundEnabled);

            var visuals = view.FindControl<Menu>("WorldBossesVisualsMenu")!.Items.Cast<MenuItem>().ToArray();
            Assert.Equal((AggroColumnMode.Auto, "Settings_WorldBosses_MapAuto"), MapRow());
            foreach (var expected in ((AggroColumnMode, string)[])[(AggroColumnMode.Show, "WorldBosses_Always"), (AggroColumnMode.Hide, "Settings_SkillMonitor_Off"), (AggroColumnMode.Auto, "Settings_WorldBosses_MapAuto")])
            {
                visuals[2].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Assert.Equal(expected, MapRow());
            }

            (AggroColumnMode, string) MapRow() => (settingsService.Current.WorldBossesMap, ((string[])["Settings_WorldBosses_MapAuto", "WorldBosses_Always", "Settings_SkillMonitor_Off"])
                .Single(key => settings.Localization[key] == visuals[2].GetLogicalDescendants().OfType<TextBlock>().Last().Text));

            var scale = visuals[0].GetLogicalDescendants().OfType<Slider>().Single();
            Assert.Equal((100d, 50d, 200d), (scale.Value, scale.Minimum, scale.Maximum));
            frame.SizeToContent = SizeToContent.Manual;
            scale.Value = 150;
            bosses.Step(Now);
            Settle(frame);
            Settle(frame);
            Assert.Equal(open.Width * 1.5, frame.Bounds.Width, 3d);

            // Its corner grip sets the same size, the corner with the mouse, and leaves the frame where it is; never past the
            // slider's ends, and kept once let go.
            foreach (var (share, percent) in ((double, int)[])[(-1 / 3d, 100), (0.2, 120), (9, 200), (-9, 50), (1, 100)])
            {
                Assert.True(RotationExplorerWindowTests.Drag(frame, frame.Grip, new Vector(frame.Bounds.Width, frame.Bounds.Height) * share).Handled);
                bosses.Step(Now);
                Settle(frame);
                Settle(frame);
                Assert.Equal((percent, percent, place), (settings.WorldBossesScalePercent, settingsService.Current.WorldBossesScalePercent, frame.Position));
                Assert.Equal(open.Width * percent / 100, frame.Bounds.Width, 3d);
            }

            // As Windows closes it.
            var closing = (Func<WindowCloseReason, bool>)frame.PlatformImpl!.GetType().GetProperty("Closing")!.GetValue(frame.PlatformImpl)!;
            Assert.False(closing(WindowCloseReason.WindowClosing));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((false, 0), (settings.WorldBossesEnabled, meter.OwnedWindows.Count));

            settings.IsOnScreen = static _ => false;
            Assert.NotEqual(place, TurnOn(meter, settings).Position);
            settings.WorldBossesEnabled = false;
            meter.Close();
            Dispatcher.UIThread.RunJobs();
            settings.WorldBossesEnabled = true;
            Assert.Empty(meter.OwnedWindows);
        });
    }

    // The map below the lines: with the game in focus only while the game's own map window is open, with no boss in the lines too, and
    // gone a moment after the last sign of that; or always, as set. With the overlay in focus it shows unless it's off. It's as large
    // as set at once, and with it off the frame is as wide as its lines again. The next boss's name and teleport point stand below
    // it. With every boss ticked no time lies on another, on a marked dot or outside, and the next one's is there, whichever that is,
    // on the smallest map too. The mouse over a dot shows its boss's hover text, which goes on counting, beside it none.
    [Fact]
    public void Its_Map_Has_The_Next_Boss()
    {
        Run((meter, settings, _, bosses) =>
        {
            var frame = TurnOn(meter, settings);
            // Settle ticks a timer that's due too: with its real 1.4 s the map could close again while it's first drawn.
            frame.GameMap.Interval = TimeSpan.FromMinutes(1);
            frame.Classes.Set("interactive", false);
            Settle(frame);
            var empty = frame.Bounds.Size;
            Assert.Equal((false, 0d), (frame.Map.IsEffectivelyVisible, frame.Body.Opacity));
            OpenGameMap();
            Assert.Equal((true, 1d, false), (frame.Map.IsEffectivelyVisible, frame.Body.Opacity, frame.Note.IsEffectivelyVisible));
            AssertInside();
            bosses.Step(Now);
            Settle(frame);
            Assert.True(frame.Map.IsEffectivelyVisible);
            frame.GameMap.Interval = TimeSpan.FromMilliseconds(20);
            RotationExplorerWindowTests.Pump(() => !frame.GameMap.IsEnabled);
            frame.GameMap.Interval = TimeSpan.FromMinutes(1);
            Settle(frame);
            Assert.Equal((false, 0d, empty), (frame.Map.IsEffectivelyVisible, frame.Body.Opacity, frame.Bounds.Size));

            Row(bosses, Enraged).Always = true;
            Settle(frame);
            Assert.False(frame.Map.IsEffectivelyVisible);
            var lines = frame.Bounds.Size;
            frame.Classes.Set("interactive", true);
            Settle(frame);
            Assert.True(frame.Map.IsEffectivelyVisible);
            settings.WorldBossesMap = AggroColumnMode.Hide;
            Settle(frame);
            Assert.False(frame.Map.IsEffectivelyVisible);
            frame.Classes.Set("interactive", false);
            OpenGameMap();
            Assert.Equal((false, lines), (frame.Map.IsEffectivelyVisible, frame.Bounds.Size));
            frame.GameMap.Stop();

            Row(bosses, Newbold).Always = true;
            Settle(frame);
            var without = frame.Bounds.Width;
            settings.WorldBossesMap = AggroColumnMode.Show;
            bosses.Step(Now);
            Settle(frame);
            Assert.Equal((true, new Size(320, 320), bosses.Route), (frame.Map.IsEffectivelyVisible, frame.Map.Bounds.Size, frame.Route.Text));
            Assert.Contains(Row(bosses, Newbold).Name, frame.Route.Text);
            AssertInside();
            settings.WorldBossesMapSize = 500;
            Settle(frame);
            Assert.Equal(new Size(500, 500), frame.Map.Bounds.Size);
            AssertInside();
            settings.WorldBossesMap = AggroColumnMode.Hide;
            Settle(frame);
            Assert.Equal((false, without), (frame.Map.IsEffectivelyVisible, frame.Bounds.Width));
            settings.WorldBossesMap = AggroColumnMode.Show;

            foreach (var row in bosses.Regions[0].Rows)
                row.Always = true;
            foreach (var size in (int[])[200, 320, 800])
            {
                settings.WorldBossesMapSize = size;
                Settle(frame);
                using var target = new RenderTargetBitmap(new PixelSize(size, size));
                target.Render(frame.Map);
                var (texts, all) = (frame.Map.Texts, new Rect(frame.Map.Bounds.Size));
                Assert.Equal("6m 00s", texts[0].Text);
                Assert.True(texts.Count > 12, $"{texts.Count} of 24 times on a map of {size} px");
                Assert.All(texts, text =>
                {
                    Assert.True(all.Contains(text.Place), $"{text} is outside {all}");
                    Assert.DoesNotContain(texts, other => other != text && other.Place.Intersects(text.Place));
                    Assert.DoesNotContain(frame.Map.Spots, spot => text.Place.Contains(frame.Map.At(spot)));
                });
            }

            var next = frame.Map.Spots.Single(static spot => spot.Mark == WorldBossMark.Next);
            Assert.Equal((next.Tip, null), (Hover(frame.Map.At(next) + new Vector(3, 2)), Hover(default)));
            Hover(frame.Map.At(next));
            bosses.Step(Now + 1_000);
            Assert.Contains("5m 59s", ToolTip.GetTip(frame.Map) as string);

            settings.WorldBossesMapSize = 200;
            Settle(frame);
            for (var i = 0; i < 24; i++)
            {
                var at = i;
                frame.Map.Show(1110, [.. frame.Map.Spots.Select((spot, n) => spot with { Mark = n == at ? WorldBossMark.Next : WorldBossMark.Ticked, Left = n == at ? "59m 59s" : string.Empty })]);
                using var target = new RenderTargetBitmap(new PixelSize(200, 200));
                target.Render(frame.Map);
                Assert.True(new Rect(0, 0, 200, 200).Contains(Assert.Single(frame.Map.Texts).Place), $"boss {at}");
            }

            void OpenGameMap()
            {
                WorldBossTimes.Observe(0x0c, 0x91, [0, 0, .. BitConverter.GetBytes(1110), 0], Now);
                Settle(frame);
            }

            string? Hover(Point at)
            {
                frame.Map.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, frame.Map, new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true), frame,
                    frame.Map.TranslatePoint(at, frame)!.Value, 1, new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.Other), KeyModifiers.None));
                return ToolTip.GetTip(frame.Map) as string;
            }

            // The lines and the map, whichever is wider, and nothing cut off on the right.
            void AssertInside()
            {
                var body = frame.Body.Bounds.Width - 2;
                Assert.Equal(Math.Max(frame.Map.Bounds.Width, frame.Inside.Bounds.Width), body, 1d);
                Assert.True(frame.Route.Bounds.Width <= body && frame.Bounds.Width < body + 20, $"{frame.Bounds} for {frame.Map.Bounds}");
            }
        });
    }

    // With the next three on, their lines are there without a tick, numbered, those with a tick in gold and the others in white, their
    // rings on the map too, and below it their three teleport points, nothing cut off. On the smallest map each of the three has its time
    // inside the map and on no other of them, with the closest neighbours too.
    [Fact]
    public void The_Next_Three_Have_Their_Lines_And_Marks()
    {
        Run((meter, settings, _, bosses) =>
        {
            settings.WorldBossesNextThree = true;
            settings.WorldBossesMap = AggroColumnMode.Show;
            var frame = TurnOn(meter, settings);
            frame.Classes.Set("interactive", false);
            bosses.Step(Now);
            Settle(frame);
            Assert.Equal((1d, false), (frame.Body.Opacity, frame.Note.IsEffectivelyVisible));
            var second = bosses.Shown[1];
            Assert.Equal((3, 2), (bosses.Shown.Count, second.Number));
            var white = Assert.Single(Colours().Distinct());
            second.Notify = true;
            bosses.Step(Now);
            Settle(frame);
            Assert.Equal(bosses.Shown.Select(static row => row.Line), Lines().Select(static line => line[0].Text));
            Assert.StartsWith("2. ", Lines()[1][0].Text);
            var colours = Colours();
            Assert.Equal([white, colours[1], white], colours);
            Assert.NotEqual(white, colours[1]);
            Assert.Equal([(true, true), (true, false), (true, true)], Rings());
            Assert.Equal((bosses.Route, 3), (frame.Route.Text, bosses.Route.Split(Environment.NewLine).Length));
            Assert.True(frame.Route.Bounds.Width <= frame.Body.Bounds.Width - 2 && frame.Route.TextLayout.TextLines.Count == 3, $"{frame.Route.Bounds} in {frame.Body.Bounds}");
            settings.WorldBossesMapSize = 200;
            Settle(frame);
            // The note, with the overlay in focus and no time known, is about the three.
            Assert.Equal(settings.Localization["WorldBosses_EmptyThree"], frame.Note.Text);

            var spots = frame.Map.Spots;
            foreach (var spot in spots)
            {
                var three = spots.OrderBy(other => Math.Pow(other.X - spot.X, 2) + Math.Pow(other.Y - spot.Y, 2)).Take(3).ToList();
                frame.Map.Show(1110, [.. spots.Select(other => three.IndexOf(other) is >= 0 and var n
                    ? other with { Mark = WorldBossMark.Next, Left = $"{n + 1}. 59m" }
                    : other with { Mark = WorldBossMark.Plain, Left = string.Empty })]);
                using var target = new RenderTargetBitmap(new PixelSize(200, 200));
                target.Render(frame.Map);
                var texts = frame.Map.Texts;
                Assert.Equal(["1. 59m", "2. 59m", "3. 59m"], texts.Select(static text => text.Text).Order());
                Assert.All(texts, text =>
                {
                    Assert.True(new Rect(0, 0, 200, 200).Contains(text.Place), $"{text} is outside");
                    Assert.DoesNotContain(texts, other => other != text && other.Place.Intersects(text.Place));
                });
            }

            TextBlock[][] Lines() => [.. frame.Body.GetVisualDescendants().OfType<Grid>().Where(static grid => grid.Classes.Contains("WorldBossesRow"))
                .Select(static line => line.GetVisualDescendants().OfType<TextBlock>().ToArray())];
            IBrush?[] Colours() => [.. Lines().Select(static line => Assert.Single(line.Select(static text => text.Foreground).Distinct()))];

            // The three rings in their order, each at its right edge: whether there's much red and much blue in it. White has both, the
            // gold little blue.
            (bool, bool)[] Rings()
            {
                using var target = new RenderTargetBitmap(PixelSize.FromSize(frame.Map.Bounds.Size, 1));
                target.Render(frame.Map);
                using var stream = new MemoryStream();
                target.Save(stream, PngBitmapEncoderOptions.Default);
                stream.Position = 0;
                using var bitmap = SKBitmap.Decode(stream);
                return [.. frame.Map.Spots.Where(static spot => spot.Mark == WorldBossMark.Next).OrderBy(static spot => spot.Left).Select(frame.Map.At)
                    .Select(at => bitmap.GetPixel((int)(at.X + 8.5), (int)at.Y)).Select(static pixel => (pixel.Red > 200, pixel.Blue > 170))];
            }
        });
    }

    private static WorldBossRow Row(WorldBossesViewModel bosses, int code) => bosses.Regions.SelectMany(static region => region.Rows).Single(row => row.Boss.Code == code);

    private static WorldBossesWindow TurnOn(Window meter, SettingsFlyoutViewModel settings)
    {
        settings.WorldBossesEnabled = true;
        Dispatcher.UIThread.RunJobs();
        return Assert.IsType<WorldBossesWindow>(Assert.Single(meter.OwnedWindows));
    }

    private static void Settle(Window frame)
    {
        Dispatcher.UIThread.RunJobs();
        frame.UpdateLayout();
    }

    // A meter on the primary screen the frame goes with (WorldBossesWindow.Follow), its clock stopped, settings in a file of
    // their own; the bosses with no ticks, in Altgard at Now: Gartua comes in 6 minutes, Danar is up, the rest come in 3 hours; the next
    // three off, as most tests go by the ticks. All of it gone again afterwards.
    private static void Run(Action<Window, SettingsFlyoutViewModel, SettingsService, WorldBossesViewModel> test)
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-world-bosses-{Guid.NewGuid():N}");
            var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
            using var uiScale = new UiScaleService(settingsService);
            using var names = new PlayerNameDisplayService(settingsService, localization);
            using var watcher = new ProcessForegroundWatcher();
            var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, names, uiScale, new AppUpdateService(), watcher, new GlobalHotkeyService())
            {
                WorldBossesNextThree = false
            };
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var meter = new Window
            {
                Width = 100,
                Height = 80,
                WindowDecorations = WindowDecorations.None,
                CanResize = false,
                ShowActivated = false,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
            };
            var area = meter.Screens.Primary!.WorkingArea;
            meter.Position = new PixelPoint(area.X + 400, area.Y + 300);
            var shared = Ioc.Default.GetRequiredService<SettingsService>();
            AlertSoundPlayer.Muted = true;
            try
            {
                var bosses = Ioc.Default.GetRequiredService<WorldBossesViewModel>();
                WorldBossTimes.Clear();
                WorldBossTimes.Observe(0x01, 0x91, WorldBossTimesTests.List(1110, [.. WorldBosses.All.Take(24).Select(static boss =>
                    (boss.Code == Danar, Now + (boss.Code switch { Danar => -1, Gartua => 6, _ => 180 }) * Minute))]), Now);
                bosses.Step(Now);
                meter.Show();
                Dispatcher.UIThread.RunJobs();
                WorldBossesWindow.Follow(meter, settings, settingsService, uiScale, bosses).Stop();
                test(meter, settings, settingsService, bosses);
            }
            finally
            {
                SettingsWindow.CloseOpen();
                meter.Close();
                Dispatcher.UIThread.RunJobs();
                WorldBossTimes.Clear();
                shared.Update(static s => (s.WorldBossesNotified, s.WorldBossesAlways, s.WorldBossReports) = ([], [], []));
                AlertSoundPlayer.Muted = false;
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }
}
