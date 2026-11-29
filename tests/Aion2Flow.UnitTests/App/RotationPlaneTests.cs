using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.Services.Rotation;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;
using static Cloris.Aion2Flow.Tests.App.RotationExplorerWindowTests;

namespace Cloris.Aion2Flow.Tests.App;

// The rotation explorer's plane in its window: skills placed from the palette by click and by drag, a node dragged onto
// another, the keys, the wheel, the delays on the links, Fit and Unfit, the selected path with its loop, back loops with
// their editor and their lanes, a node grown to fit its numbers, and the buff and debuff marks. The character is made up.
[Collection(AvaloniaTestCollection.Name)]
public sealed class RotationPlaneTests
{
    private const int Fury = 12780000, Discharge = 17030000, ChainOfTorment = 17070000, DebilitatingMark = 17080000, Condemnation = 17350000,
        LightOfProtection = 17410000;

    // A click on a palette skill puts it after the selected node with the measured delay of the pair and selects it, so
    // clicks build a chain; the first one on an empty plane is the root.
    [Fact]
    public void Clicking_A_Palette_Skill_Appends_It_After_The_Selected_Node()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var (window, explorer) = Open(services);

            Assert.True(Drag(window, Row(window, EarthsRetribution), default).Handled);
            Assert.True(Drag(window, Row(window, ThunderAndLightning), default).Handled);
            window.UpdateLayout();

            var tree = explorer.Tree!;
            Assert.Equal(2, tree.Nodes.Count);
            var (root, thunder) = (tree.Nodes[0], tree.Nodes[1]);
            Assert.Equal((EarthsRetribution, null, root.Id), (root.SkillId, root.ParentId, tree.RootId));
            // Earth's Retribution into Thunder and Lightning as measured.
            Assert.Equal((ThunderAndLightning, root.Id, 402, thunder.Id), (thunder.SkillId, thunder.ParentId, thunder.DelayMs, explorer.SelectedId));
            Assert.Equal("+402", Text(Edge(window, thunder.Id), "RotDelay"));
            Assert.Contains("selected", View(window, thunder.Id).Classes);
            Assert.Contains("root", View(window, root.Id).Classes);
        });
    }

    // A palette skill dragged onto empty plane is a node there, the root on an empty plane; onto a node, that node's child;
    // onto empty plane next to a tree, a free node: dimmed, without values.
    [Fact]
    public void A_Drop_On_A_Node_Makes_A_Child_And_On_Empty_Plane_A_Free_Node()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var (window, explorer) = Open(services);
            var corner = window.Plane.TranslatePoint(default, window)!.Value;

            DragTo(window, Row(window, EarthsRetribution), corner + new Point(120, 100));
            window.UpdateLayout();
            var root = Assert.Single(explorer.Tree!.Nodes);
            Assert.Equal(root.Id, explorer.Tree.RootId);
            Assert.Contains("root", View(window, root.Id).Classes);
            Assert.InRange(Centre(window, root.Id).X - corner.X, 119.5, 120.5);
            Assert.InRange(Centre(window, root.Id).Y - corner.Y, 99.5, 100.5);

            DragTo(window, Row(window, ThunderAndLightning), Centre(window, root.Id));
            window.UpdateLayout();
            Assert.Equal(root.Id, explorer.Tree.Nodes[1].ParentId);

            DragTo(window, Row(window, EarthPunishment), corner + new Point(120, 260));
            window.UpdateLayout();
            var free = explorer.Tree.Nodes[2];
            var view = View(window, free.Id);
            Assert.Equal((null, root.Id), (free.ParentId, explorer.Tree.RootId));
            Assert.Equal((true, false, "–", "–"), (view.Classes.Contains("free"), view.Classes.Contains("root"), Text(view, "RotDps"), Text(view, "RotDamage")));
        });
    }

    // The root dragged onto a node of its own branch: that node turns red, the cursor says no, and letting go changes
    // nothing.
    [Fact]
    public void A_Node_Dragged_Into_Its_Own_Branch_Is_Refused()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var (root, thunder, punishment, tree) = Chain();
            var (window, explorer) = Open(services, tree);
            var plane = window.Plane;
            var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);

            Press(window, plane, pointer, Centre(window, root));
            Move(window, plane, pointer, Centre(window, punishment));
            Assert.Contains("dropRefused", View(window, punishment).Classes);
            Assert.Equal("No", plane.Cursor?.ToString());
            Release(window, plane, pointer, Centre(window, punishment));

            var after = explorer.Tree!;
            Assert.Equal((null, root, thunder), (after.Find(root)!.ParentId, after.Find(thunder)!.ParentId, after.Find(punishment)!.ParentId));
            Assert.DoesNotContain("dropRefused", View(window, punishment).Classes);
            Assert.Null(plane.Cursor);
        });
    }

    // Shift+Delete on the selected node first asks, on the hint line, with its branch red, the plane's bottom edge where it
    // was (on the narrowest body the hint takes two lines, the question one); any other key takes that back (Shift alone,
    // held down, doesn't). Held down, its repeats only ask again; the second Shift+Delete, once Delete went up, deletes the
    // branch.
    [Fact]
    public void Shift_Delete_Asks_Once()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            services.SettingsService.Update(static s => s.RotationExplorerWidth = 0);
            var (root, thunder, punishment, tree) = Chain();
            var (window, explorer) = Open(services, tree);
            var plane = window.Plane;
            var hint = services.Localization["RotationExplorer_Hint"];
            explorer.Select(thunder);
            window.UpdateLayout();
            var height = plane.Bounds.Height;

            KeyDown(plane, Key.Delete, KeyModifiers.Shift);
            window.UpdateLayout();
            Assert.Equal((3, string.Format(CultureInfo.CurrentCulture, services.Localization["RotationExplorer_DeleteBranchArmed"], 2), height),
                (explorer.Tree!.Nodes.Count, explorer.HintText, plane.Bounds.Height));
            Assert.Equal((false, true, true), (View(window, root).Classes.Contains("armed"), View(window, thunder).Classes.Contains("armed"),
                View(window, punishment).Classes.Contains("armed")));

            KeyDown(plane, Key.Up);
            Assert.Equal((3, hint, false), (explorer.Tree.Nodes.Count, explorer.HintText, View(window, thunder).Classes.Contains("armed")));

            KeyDown(plane, Key.Delete, KeyModifiers.Shift);
            KeyDown(plane, Key.Delete, KeyModifiers.Shift);
            Assert.Equal((3, true), (explorer.Tree.Nodes.Count, View(window, thunder).Classes.Contains("armed")));

            KeyUp(plane, Key.Delete, KeyModifiers.Shift);
            KeyDown(plane, Key.LeftShift, KeyModifiers.Shift);
            KeyDown(plane, Key.Delete, KeyModifiers.Shift);
            Assert.Equal([root], explorer.Tree.Nodes.Select(static node => node.Id));
            Assert.Equal((hint, null), (explorer.HintText, explorer.SelectedId));
        });
    }

    // A wheel notch zooms time 1.25 times around the cursor: the node on time under it stays there, no node moves up or
    // down, and the wheel goes no further.
    [Fact]
    public void The_Wheel_Zooms_Time_Under_The_Cursor_And_Keeps_The_Rows()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var tree = new RotationTree();
            var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, X = 60, Y = 140 });
            var thunder = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = ThunderAndLightning, ParentId = root.Id });
            // A second after the root: on its time at the scale it's fitted to at open, not pushed by its parent.
            var punishment = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthPunishment, ParentId = root.Id, DelayMs = 1_000 });
            var (window, _) = Open(services, tree);
            var plane = window.Plane;
            var views = plane.Children.OfType<Border>().Where(static view => view.Tag is int).ToList();
            var tops = views.Select(Canvas.GetTop).ToList();
            var at = Centre(window, punishment.Id);
            var before = Centre(window, thunder.Id);

            var wheel = new PointerWheelEventArgs(plane, new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true), window, at, 0,
                new PointerPointProperties(), KeyModifiers.None, new Vector(0, 1));
            plane.RaiseEvent(wheel);

            Assert.True(wheel.Handled);
            Assert.Equal(3, views.Count);
            Assert.Equal(tops, views.Select(Canvas.GetTop));
            Assert.InRange(Centre(window, punishment.Id).X, at.X - 1, at.X + 1);
            Assert.True(Centre(window, thunder.Id).X < before.X - 10, $"{Centre(window, thunder.Id)} from {before}");
        });
    }

    // The ruler and its grid only while every node stands within half a second of its time: a long chain fitted at open is
    // pushed off the time scale (no node may touch its parent). Unfit brings them back (200 px/s, where 400 ms is 80 px and
    // no node is pushed), Fit hides them again; zoomed in around the root its nodes are on their times again too.
    [Fact]
    public void The_Ruler_Shows_Only_While_It_Tells_The_Time()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var tree = new RotationTree();
            var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, X = 100, Y = 140 });
            var node = root;
            for (var i = 0; i < 20; i++)
                node = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = i % 2 == 0 ? ThunderAndLightning : EarthsRetribution, ParentId = node.Id, DelayMs = 400 });
            var (window, _) = Open(services, tree);
            var plane = window.Plane;
            var ruler = plane.Children.OfType<PlaybackTimelineRulerView>().Single();
            Assert.False(ruler.IsVisible);

            window.FitButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(ruler.IsVisible);
            window.FitButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.False(ruler.IsVisible);

            var at = Centre(window, root.Id);
            for (var notch = 0; notch < 12; notch++)
                plane.RaiseEvent(new PointerWheelEventArgs(plane, new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true), window, at, 0,
                    new PointerPointProperties(), KeyModifiers.None, new Vector(0, 1)));
            Assert.True(ruler.IsVisible);
        });
    }

    // ← and → move the selected node's delay by 10 ms, with Shift by 100, never below 0.
    [Fact]
    public void Arrows_Nudge_The_Selected_Delay()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var (_, thunder, _, tree) = Chain();
            var (window, explorer) = Open(services, tree);
            var plane = window.Plane;
            int Delay() => explorer.Tree!.Find(thunder)!.DelayMs;
            explorer.Select(thunder);

            KeyDown(plane, Key.Right);
            Assert.Equal(412, Delay());
            KeyDown(plane, Key.Right, KeyModifiers.Shift);
            Assert.Equal(512, Delay());
            explorer.SetDelay(thunder, 5);
            KeyDown(plane, Key.Left);
            Assert.Equal(0, Delay());
            Assert.Equal("+0", Text(Edge(window, thunder), "RotDelay"));
        });
    }

    // Every skill node but the root has its delay, "+N", on a label of its incoming link: in the band above its view, on
    // the link between its parent and itself (on its parent's row and on another), covering no view: the lower child of the
    // root's branch, half a row down and pushed against it at the Fit's zoom, keeps its label right of the root. A mark has
    // none. Its hover is the node's delay line; red on the selected path, faded in a fragment. A node selected on the lower
    // row has its loop's label over the tree, on no view and no delay.
    [Fact]
    public void Each_Link_Into_A_Skill_Node_Carries_Its_Delay()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var tree = new RotationTree();
            var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, X = 100, Y = 140 });
            var thunder = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = ThunderAndLightning, ParentId = root.Id, DelayMs = 402 });
            var punishment = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthPunishment, ParentId = thunder.Id, DelayMs = 1_250 });
            var lower = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthPunishment, ParentId = root.Id, DelayMs = 100 });
            var fury = tree.Add(new RotationNode { Kind = RotationNodeKind.Add, SkillId = Fury, BuffKey = "Fury", ParentId = lower.Id });
            var after = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, ParentId = fury.Id, DelayMs = 2_400 });
            var fragment = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, X = 100, Y = 600 });
            var free = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = ThunderAndLightning, ParentId = fragment.Id, DelayMs = 400 });
            var (window, explorer) = Open(services, tree);
            static Rect Place(Control control) => new(Canvas.GetLeft(control), Canvas.GetTop(control), control.Bounds.Width, control.Bounds.Height);
            var views = window.Plane.Children.OfType<Border>().Where(static view => view.Tag is int).Select(Place).ToList();

            foreach (var node in new[] { thunder, punishment, lower, after, free })
            {
                var (label, view, parent) = (Edge(window, node.Id), View(window, node.Id), View(window, node.ParentId!.Value));
                Assert.Equal((true, "+" + node.DelayMs.ToString("N0", CultureInfo.CurrentCulture), explorer.DelayTipOf(node.Id)),
                    (label.IsVisible, Text(label, "RotDelay"), ToolTip.GetTip(label)));
                Assert.InRange(Canvas.GetLeft(label) + label.Bounds.Width / 2, Canvas.GetLeft(parent) + parent.Width / 2, Canvas.GetLeft(view) + view.Width / 2);
                Assert.InRange(Canvas.GetTop(label), Canvas.GetTop(view) - 12.5, Canvas.GetTop(view) - label.Bounds.Height + 0.5);
                Assert.DoesNotContain(views, other => other.Intersects(Place(label).Deflate(0.5)));
            }

            Assert.All(new[] { root, fury, fragment }, node => Assert.False(Edge(window, node.Id).IsVisible));
            Assert.Equal((false, true), (Edge(window, after.Id).Classes.Contains("free"), Edge(window, free.Id).Classes.Contains("free")));
            explorer.Select(punishment.Id);
            Assert.Equal((true, true, false), (Edge(window, thunder.Id).Classes.Contains("onPath"), Edge(window, punishment.Id).Classes.Contains("onPath"),
                Edge(window, lower.Id).Classes.Contains("onPath")));

            explorer.Select(after.Id);
            window.UpdateLayout();
            var loop = window.Plane.Children.OfType<Border>().Single(static label => label.Classes.Contains("RotLoopLabel"));
            var taken = window.Plane.Children.OfType<Border>().Where(static other => other.Tag is int || (other.Classes.Contains("RotEdge") && other.IsVisible)).Select(Place);
            Assert.True(loop.IsVisible);
            Assert.DoesNotContain(taken, other => other.Intersects(Place(loop)));
        });
    }

    // A press on a link's label selects its node and opens its delay's box (no drag starts); what's typed there is kept.
    [Fact]
    public void A_Press_On_A_Delay_Label_Types_That_Delay()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var (_, thunder, _, tree) = Chain();
            var (window, explorer) = Open(services, tree);
            var plane = window.Plane;
            var label = Edge(window, thunder);
            var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
            TextBox? box = null;
            using var opened = Control.LoadedEvent.AddClassHandler<TextBox>((loaded, _) => box = loaded);

            var at = label.TranslatePoint(new Point(label.Bounds.Width / 2, label.Bounds.Height / 2), window)!.Value;
            Press(window, plane, pointer, at);
            Assert.Null(pointer.Captured);
            Release(window, plane, pointer, at);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((thunder, "402"), (explorer.SelectedId, box?.Text));

            box!.Text = "450";
            box.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((450, "+450"), (explorer.Tree!.Find(thunder)!.DelayMs, Text(Edge(window, thunder), "RotDelay")));
        });
    }

    // Fit is a toggle. The Fit at open reads "Unfit", and Unfit goes to 200 px/s with the root where it stands; F fits and
    // keeps the view before it, Home puts that back; a wheel notch or a pan after a Fit ends it, so F fits once more.
    [Fact]
    public void Fit_Toggles_And_Unfit_Puts_The_View_Back()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var tree = new RotationTree();
            var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, X = 60, Y = 140 });
            var punishment = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthPunishment, ParentId = root.Id, DelayMs = 1_000 });
            var (window, _) = Open(services, tree);
            var plane = window.Plane;
            var (fit, unfit) = (services.Localization["RotationExplorer_Fit"], services.Localization["RotationExplorer_Unfit"]);
            string? Word() => window.FitButton.GetVisualDescendants().OfType<TextBlock>().Single(static word => word.Opacity == 1).Text;
            (Point Root, Point Punishment) Places() => (Centre(window, root.Id), Centre(window, punishment.Id));
            void Wheel() => plane.RaiseEvent(new PointerWheelEventArgs(plane, new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true), window,
                Centre(window, punishment.Id), 0, new PointerPointProperties(), KeyModifiers.None, new Vector(0, 1)));

            var fitted = Places();
            Assert.Equal((unfit, services.Localization["RotationExplorer_UnfitTip"]), (Word(), ToolTip.GetTip(window.FitButton)));
            window.FitButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var first = Places();
            Assert.Equal((fit, services.Localization["RotationExplorer_FitTip"], fitted.Root), (Word(), ToolTip.GetTip(window.FitButton), first.Root));
            Assert.Equal(200, first.Punishment.X - first.Root.X, 0.5);

            Wheel();
            var zoomed = Places();
            KeyDown(plane, Key.F);
            Assert.Equal((unfit, fitted), (Word(), Places()));
            KeyDown(plane, Key.Home);
            Assert.Equal((fit, zoomed), (Word(), Places()));

            KeyDown(plane, Key.F);
            Wheel();
            Assert.Equal(fit, Word());
            KeyDown(plane, Key.F);
            Assert.Equal((unfit, fitted), (Word(), Places()));

            var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
            var empty = plane.TranslatePoint(new Point(plane.Bounds.Width - 10, plane.Bounds.Height - 10), window)!.Value;
            Press(window, plane, pointer, empty);
            Move(window, plane, pointer, empty - new Vector(30, 0));
            Release(window, plane, pointer, empty - new Vector(30, 0));
            Assert.Equal(fit, Word());
        });
    }

    // A click selects a node: its path from the root is marked, and the loop back to the root carries its closing delay,
    // as measured from Thunder and Lightning into Earth's Retribution, then as typed (a press on the label opens its box,
    // starts no drag and keeps the selection); Esc clears the selection and the loop.
    [Fact]
    public void The_Selected_Path_Is_Red_And_The_Loop_Label_Shows_Its_Closing_Delay()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var (root, thunder, punishment, tree) = Chain();
            var (window, explorer) = Open(services, tree);
            var plane = window.Plane;
            var label = plane.Children.OfType<Border>().Single(static view => view.Classes.Contains("RotLoopLabel"));
            var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
            Assert.False(label.IsVisible);
            // Over the ruler, where grown nodes on the path can lift the arc's apex.
            Assert.True(label.ZIndex > plane.Children.OfType<PlaybackTimelineRulerView>().Single().ZIndex);

            Press(window, plane, pointer, Centre(window, thunder));
            Release(window, plane, pointer, Centre(window, thunder));
            Assert.Equal(thunder, explorer.SelectedId);
            Assert.Equal((true, true, false), (View(window, root).Classes.Contains("onPath"), View(window, thunder).Classes.Contains("onPath"),
                View(window, punishment).Classes.Contains("onPath")));
            Assert.Equal((true, "↺ +650 ms"), (label.IsVisible, ((TextBlock)label.Child!).Text));

            window.UpdateLayout();
            var onLabel = label.TranslatePoint(new Point(label.Bounds.Width / 2, label.Bounds.Height / 2), window)!.Value;
            Press(window, plane, pointer, onLabel);
            Assert.Null(pointer.Captured);
            Release(window, plane, pointer, onLabel);
            Assert.Equal((thunder, true), (explorer.SelectedId, label.IsVisible));
            plane.TypeClosingDelay(thunder, "900");
            Assert.Equal((900, "↺ +900 ms"), (explorer.Tree!.Find(thunder)!.CloseDelayMs, ((TextBlock)label.Child!).Text));

            KeyDown(plane, Key.Escape);
            Assert.Equal((null, false, false), (explorer.SelectedId, label.IsVisible, View(window, thunder).Classes.Contains("onPath")));
        });
    }

    // Pan and zoom aren't kept: at open the plane fits its tree into view, here one saved far off the first view.
    [Fact]
    public void The_Plane_Fits_Its_Tree_At_Open()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var tree = new RotationTree();
            var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, X = 3_000, Y = 900 });
            var thunder = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = ThunderAndLightning, ParentId = root.Id });
            var (window, _) = Open(services, tree);

            var plane = new Rect(window.Plane.Bounds.Size);
            foreach (var view in new[] { View(window, root.Id), View(window, thunder.Id) })
                Assert.True(plane.Contains(new Rect(Canvas.GetLeft(view), Canvas.GetTop(view), view.Width, view.Height)), $"{Canvas.GetLeft(view)}, {Canvas.GetTop(view)} in {plane}");
        });
    }

    // A skill node's menu offers a back loop; its editor starts on the node itself with the default delay into it, which
    // follows the target picked until typed. Earth's Retribution picked, 3 times back, 540 ms typed, kept with Enter: the
    // loop's label shows its count and delay, its hover the node's loop line.
    [Fact]
    public void The_Menu_Adds_A_Back_Loop_Through_Its_Editor()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var (root, thunder, _, tree) = Chain();
            var (window, explorer) = Open(services, tree);
            var localization = services.Localization;
            List<MenuItem> items = [];
            ListBox? targets = null;
            using var menu = Control.LoadedEvent.AddClassHandler<MenuItem>((item, _) => items.Add(item));
            using var editor = Control.LoadedEvent.AddClassHandler<ListBox>((list, _) => targets = list);
            string Ms(int ms) => ms.ToString(CultureInfo.CurrentCulture);

            RightPress(window, window.Plane, Centre(window, thunder));
            Dispatcher.UIThread.RunJobs();
            Assert.DoesNotContain(items, item => Equals(item.Header, localization["RotationExplorer_MenuLoopRemove"]));
            items.Single(item => Equals(item.Header, localization["RotationExplorer_MenuLoopBack"])).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Dispatcher.UIThread.RunJobs();

            var (count, delay, buttons) = Editor(targets!);
            Assert.Equal((2, 1, "1", Ms(explorer.DefaultLoopDelay(thunder, thunder))), (targets!.ItemCount, targets.SelectedIndex, count.Text, delay.Text));
            Assert.DoesNotContain(buttons, button => Equals(button.Content, localization["RotationExplorer_MenuLoopRemove"]));
            targets.SelectedIndex = 0;
            Assert.Equal(Ms(explorer.DefaultLoopDelay(thunder, root)), delay.Text);
            count.Text = "3";
            delay.Text = "540";
            count.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            Dispatcher.UIThread.RunJobs();

            var node = explorer.Tree!.Find(thunder)!;
            Assert.Equal(((int?)root, 3, (int?)540), (node.LoopToId, node.LoopCount, node.LoopDelayMs));
            var label = Edge(window, thunder, "RotLoopBack");
            Assert.Equal((true, "×3 · +540 ms", explorer.LoopTipOf(thunder)), (label.IsVisible, Text(label, "RotDelay"), ToolTip.GetTip(label)));
        });
    }

    // A press on a back loop's label selects its node and opens the loop's editor as the loop is (into Earth's Retribution,
    // twice, 540 ms), with Remove; Esc keeps it as it was. The node's menu then offers to change it or remove it: removed,
    // its label goes too.
    [Fact]
    public void A_Back_Loop_Label_Opens_Its_Editor_And_The_Menu_Removes_The_Loop()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var (root, thunder, _, tree) = Chain();
            var looped = tree.Find(thunder)!;
            (looped.LoopToId, looped.LoopCount, looped.LoopDelayMs) = (root, 2, 540);
            var (window, explorer) = Open(services, tree);
            var (plane, localization) = (window.Plane, services.Localization);
            List<MenuItem> items = [];
            ListBox? targets = null;
            using var menu = Control.LoadedEvent.AddClassHandler<MenuItem>((item, _) => items.Add(item));
            using var editor = Control.LoadedEvent.AddClassHandler<ListBox>((list, _) => targets = list);
            var label = Edge(window, thunder, "RotLoopBack");
            var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);

            var at = label.TranslatePoint(new Point(label.Bounds.Width / 2, label.Bounds.Height / 2), window)!.Value;
            Press(window, plane, pointer, at);
            Assert.Null(pointer.Captured);
            Release(window, plane, pointer, at);
            Dispatcher.UIThread.RunJobs();
            var (count, delay, buttons) = Editor(targets!);
            Assert.Equal((thunder, 0, "2", "540"), (explorer.SelectedId, targets!.SelectedIndex, count.Text, delay.Text));
            Assert.Contains(buttons, button => Equals(button.Content, localization["RotationExplorer_MenuLoopRemove"]));
            count.Text = "5";
            count.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(2, explorer.Tree!.Find(thunder)!.LoopCount);

            RightPress(window, plane, Centre(window, thunder));
            Dispatcher.UIThread.RunJobs();
            Assert.Contains(items, item => Equals(item.Header, localization["RotationExplorer_MenuLoopEdit"]));
            Assert.DoesNotContain(items, item => Equals(item.Header, localization["RotationExplorer_MenuLoopBack"]));
            items.Single(item => Equals(item.Header, localization["RotationExplorer_MenuLoopRemove"])).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(((int?)null, false), (explorer.Tree.Find(thunder)!.LoopToId, label.IsVisible));
        });
    }

    // A self loop, here the root's, leaves its node's bottom right of the centre and comes back left of it: its label hangs
    // centred under the node, in the gap before the next row.
    [Fact]
    public void A_Self_Loop_Hangs_Under_Its_Own_Node()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var (root, _, _, tree) = Chain();
            (tree.Find(root)!.LoopToId, tree.Find(root)!.LoopCount) = (root, 2);
            var (window, explorer) = Open(services, tree);
            var (label, view) = (Edge(window, root, "RotLoopBack"), View(window, root));

            var text = string.Format(CultureInfo.CurrentCulture, services.Localization["RotationExplorer_LoopBackLabel"], 2,
                explorer.DefaultLoopDelay(root, root).ToString("N0", CultureInfo.CurrentCulture));
            Assert.Equal((true, text), (label.IsVisible, Text(label, "RotDelay")));
            Assert.Equal(Canvas.GetLeft(view) + view.Width / 2, Canvas.GetLeft(label) + label.Bounds.Width / 2, 0.5);
            var bottom = Canvas.GetTop(view) + view.Height;
            Assert.InRange(Canvas.GetTop(label), bottom, bottom + RotationLayout.Row - RotationLayout.BoxHeight - label.Bounds.Height);
        });
    }

    // The rows leave room for the back loops: a loop on its node's row keeps its label clear of the next row's edge labels
    // and views, and one into a node between two rows (the root, midway between its children) runs under the lower row. No
    // loop label covers a view or an edge label.
    [Fact]
    public void Back_Loop_Labels_Stay_Clear_Of_The_Rows()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var tree = new RotationTree();
            var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, X = 100, Y = 140 });
            var thunder = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = ThunderAndLightning, ParentId = root.Id, DelayMs = 1_000 });
            var punishment = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthPunishment, ParentId = thunder.Id, DelayMs = 1_000 });
            var lower = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthPunishment, ParentId = root.Id, DelayMs = 1_000 });
            tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, ParentId = lower.Id, DelayMs = 1_000 });
            (thunder.LoopToId, thunder.LoopCount, punishment.LoopToId, punishment.LoopCount) = (root.Id, 2, thunder.Id, 1);
            var (window, _) = Open(services, tree);
            var plane = window.Plane;
            static Rect Place(Control control) => new(Canvas.GetLeft(control), Canvas.GetTop(control), control.Bounds.Width, control.Bounds.Height);
            var taken = plane.Children.OfType<Border>().Where(static view => view.Tag is int || (view.Classes.Contains("RotEdge") && view.IsVisible)).Select(Place).ToList();

            var (onRow, between, below) = (Edge(window, punishment.Id, "RotLoopBack"), Edge(window, thunder.Id, "RotLoopBack"), View(window, lower.Id));
            Assert.All(new[] { onRow, between }, label => Assert.DoesNotContain(taken, other => other.Intersects(Place(label))));
            Assert.True(Place(onRow).Bottom <= Canvas.GetTop(Edge(window, lower.Id)), $"{Place(onRow)} over the next row");
            Assert.True(Place(between).Top >= Place(below).Bottom, $"{Place(between)} not under {Place(below)}");
        });
    }

    // Back loops take lanes of their own: on a chain of sixteen, one loop back three nodes around one back a single node,
    // and two loops into one node; the root's second branch on the row below. At the Fit at open (neighbours 56 px apart)
    // and at 200 px/s the outer loop runs a lane under the inner one, the two into one node come up 6 px apart, and the
    // loops read apart (LoopsReadApart).
    [Fact]
    public void Back_Loops_Take_Lanes_And_Their_Labels_Stay_Clear()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var tree = new RotationTree();
            List<RotationNode> chain = [tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, X = 100, Y = 140 })];
            for (var i = 1; i < 16; i++)
                chain.Add(tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = i % 2 == 0 ? EarthsRetribution : ThunderAndLightning, ParentId = chain[^1].Id, DelayMs = 400 }));
            var lower = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthPunishment, ParentId = chain[0].Id, DelayMs = 400 });
            tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, ParentId = lower.Id, DelayMs = 400 });
            (chain[7].LoopToId, chain[7].LoopCount, chain[8].LoopToId, chain[8].LoopCount) = (chain[6].Id, 2, chain[5].Id, 3);
            (chain[12].LoopToId, chain[12].LoopCount, chain[13].LoopToId, chain[13].LoopCount) = (chain[11].Id, 2, chain[11].Id, 2);
            var (window, explorer) = Open(services, tree);
            var plane = window.Plane;
            void Check()
            {
                LoopsReadApart(window, explorer);
                Assert.Equal(plane.LoopOf(chain[7].Id).Low + RotationLayout.Lane, plane.LoopOf(chain[8].Id).Low);
                Assert.Equal(6, plane.LoopOf(chain[12].Id).To.X - plane.LoopOf(chain[13].Id).To.X, 1e-9);
            }

            Check();
            Assert.Equal(56, Centre(window, chain[1].Id).X - Centre(window, chain[0].Id).X, 0.5);
            window.FitButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(80, Centre(window, chain[1].Id).X - Centre(window, chain[0].Id).X, 0.5);
            Check();
        });
    }

    // Loops on branches and loops that cross read apart (L1-L6), at the Fit at open and at 200 px/s, in the review's shapes: a
    // loop back to a fork from its upper branch and a self loop on the lower, 100 ms after it ("siblings"), and loops on the
    // fork's two branches ("branches") take lanes of their own, the shorter above (the upper loop's leg steps around a node of
    // the lower branch, and the self loop's label stays beside its own legs, not past the upper one's); a loop out of a node
    // and one into it from the row below ("outin"): the outgoing run breaks at the incoming leg (a line jump) and its label
    // leaves that leg free; a self loop and a loop into its node from two nodes on ("selfin") and crossing loops with a long
    // label ("crossing") likewise; a loop back over a branch that hangs off it between two rows runs under that branch
    // ("halfrow"); and a parent with a whole row stands on its line, so the deepest of three lanes under it keeps clear of the
    // next row's edge labels ("parent"). A loop's leg down from its node slides or steps around the views in its way (Steps):
    // the lower child of a fork that starts with the looped upper one stands at its x at every zoom, a step right with the
    // loop's label right of the leg, off the view ("fork"; 200 ms later, 10 px right of the leg at 200 px/s, it takes none
    // there: "fork600"; 100 ms sooner, the leg passes it on its right at the Fit, slid or stepped, and its label stands right
    // of the leg too: "fork300"); 160 ms later, 2 px right of the leg at 200 px/s, the leg slides 4 px left of it on its
    // node's bottom ("graze"); 90 ms later, 12 px left of the leg and out of the slide's reach, one step left, the run and its
    // label left of it ("leftstep"); a fork half a row down that the Fit of the narrowest plane puts against the root, under
    // the loop's node, takes one there and none at 200 px/s, and the loop's label hangs under no view ("forkparent"); views on
    // two rows below: the leg slides past the first where its side lies in the node's right half and steps around the second
    // ("stairs"); with nothing in its way the leg drops straight onto its run ("straight"); legs past three views: at 200 px/s
    // the shallower one steps left around the view left of its centre and left again around the next (a leg that stepped
    // left keeps left), its run and label turning away from both, the deeper one right, and at every zoom the deeper loop's
    // last column is 6 px or more right of the shallower one's ("converge"); a fork half a row under the run, 2 px right of
    // the leg at 160 px/s: the leg slides or steps left and the run passes no view ("g4"); two loops into the root from two
    // nodes at one x over two more, the deeper one's leg goes down right of the shallower one's, so it crosses no run at its
    // corner ("nested"); a free node 2 px right of the view a leg steps around on its right, at its height: the leg steps
    // right around both, not back and forth ("sameheight").
    [Theory]
    [InlineData("siblings")]
    [InlineData("branches")]
    [InlineData("outin")]
    [InlineData("selfin")]
    [InlineData("crossing")]
    [InlineData("halfrow")]
    [InlineData("parent")]
    [InlineData("fork")]
    [InlineData("fork600")]
    [InlineData("fork300")]
    [InlineData("forkparent")]
    [InlineData("stairs")]
    [InlineData("straight")]
    [InlineData("converge")]
    [InlineData("graze")]
    [InlineData("leftstep")]
    [InlineData("g4")]
    [InlineData("nested")]
    [InlineData("sameheight")]
    public void Loops_On_Branches_And_Crossing_Loops_Read_Apart(string shape)
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var tree = new RotationTree();
            var check = Shape(shape, tree, services);
            var (window, explorer) = Open(services, tree);
            void Check()
            {
                LoopsReadApart(window, explorer);
                check(window);
            }

            Check();
            window.FitButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check();
        });
    }

    // A shape of the theory above on an empty tree, its root at (100, 140): its nodes and loops, and its own check.
    private static Action<RotationExplorerWindow> Shape(string shape, RotationTree tree, ExplorerServices services)
    {
        int Add(int? parentId, int delayMs, int skillId = EarthsRetribution) =>
            tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = skillId, ParentId = parentId, DelayMs = delayMs, X = 100, Y = 140 }).Id;
        void Loop(int id, int to, int count = 2, int? delayMs = null) => (tree.Find(id)!.LoopToId, tree.Find(id)!.LoopCount, tree.Find(id)!.LoopDelayMs) = (to, count, delayMs);
        var root = Add(null, 0);
        Action<RotationExplorerWindow> check;
        switch (shape)
        {
            case "siblings":
            {
                var fork = Add(root, 1_000, ThunderAndLightning);
                var (upper, lower) = (Add(Add(fork, 600), 600, ThunderAndLightning), Add(Add(fork, 600), 700, EarthPunishment));
                Loop(upper, fork);
                Loop(lower, lower, 3);
                check = window => Assert.Equal(window.Plane.LoopOf(lower).Low + RotationLayout.Lane, window.Plane.LoopOf(upper).Low);
                break;
            }

            case "branches":
            {
                var fork = Add(root, 1_000, ThunderAndLightning);
                var upper = Add(Add(Add(fork, 300), 300, ThunderAndLightning), 300);
                var turn = Add(Add(fork, 1_000, ThunderAndLightning), 300);
                var lower = Add(turn, 300, ThunderAndLightning);
                Loop(upper, fork);
                Loop(lower, turn);
                check = window => Assert.Equal(window.Plane.LoopOf(lower).Low + RotationLayout.Lane, window.Plane.LoopOf(upper).Low);
                break;
            }

            case "outin":
            {
                var node = Add(root, 650, ThunderAndLightning);
                Add(Add(node, 650), 650, ThunderAndLightning);
                var lower = Add(node, 650, EarthPunishment);
                Loop(node, root);
                Loop(lower, node);
                check = window => Assert.Equal([window.Plane.LoopOf(lower).To.X], window.Plane.JumpsOf(node));
                break;
            }

            case "selfin":
            {
                var node = Add(root, 650, ThunderAndLightning);
                var later = Add(Add(node, 650), 650, ThunderAndLightning);
                Add(later, 650);
                Loop(node, node);
                Loop(later, node);
                check = window => Assert.Equal(RotationLayout.Lane, window.Plane.LoopOf(later).Low - window.Plane.LoopOf(node).Low);
                break;
            }

            case "crossing":
            {
                var second = Add(root, 650, ThunderAndLightning);
                var third = Add(second, 650);
                var fourth = Add(third, 650, ThunderAndLightning);
                Add(fourth, 650);
                Loop(third, root, 12, 1_250);
                Loop(fourth, second);
                check = window => Assert.Equal([window.Plane.LoopOf(fourth).To.X], window.Plane.JumpsOf(third));
                break;
            }

            case "halfrow":
            {
                var looped = Add(root, 1_000, ThunderAndLightning);
                var fork = Add(root, 800, EarthPunishment);
                Add(fork, 600);
                Add(fork, 600, ThunderAndLightning);
                Loop(looped, root);
                check = window => Assert.True(window.Plane.LoopOf(looped).Low + window.Plane.Pan.Y - 6 > Box(View(window, fork)).Bottom, $"{window.Plane.LoopOf(looped)} through the fork");
                break;
            }

            case "fork":
            case "fork600":
            case "fork300":
            {
                var fork = Add(root, 1_000, EarthPunishment);
                var upper = Add(fork, 400);
                var lower = Add(fork, shape switch { "fork" => 400, "fork600" => 600, _ => 300 }, DebilitatingMark);
                Loop(upper, root);
                check = window =>
                {
                    var (plane, label) = (window.Plane, Box(Edge(window, upper, "RotLoopBack")));
                    if (shape == "fork")
                    {
                        Steps(plane, upper, Box(View(window, lower)));
                        Assert.Equal(plane.LegOf(upper)[^1].X + plane.Pan.X + 4, label.Left, 1e-6);
                    }
                    else if (shape == "fork300" && plane.IsFitted)
                    {
                        // At the Fit the lower child, pushed right to keep 16 px off the fork, stands in the leg's way:
                        // the leg slides past it on its node's bottom (the default plane) or steps around it (CI's and
                        // the narrowest), on its right either way, and its label stands right of the leg, not under it.
                        Assert.True(plane.LegOf(upper)[^1].X > plane.LoopOf(upper).From.X, "The leg didn't pass the lower child on its right");
                        Assert.Equal(plane.LegOf(upper)[^1].X + plane.Pan.X + 4, label.Left, 1e-6);
                    }
                    else if (shape == "fork600" && !plane.IsFitted)
                    {
                        Steps(plane, upper);
                        Assert.Equal(Box(View(window, lower)).Left - 10, plane.LoopOf(upper).From.X + plane.Pan.X, 1e-6);
                    }
                };
                break;
            }

            case "forkparent":
            {
                var looped = Add(root, 1_000);
                var fork = Add(root, 860, EarthPunishment);
                Add(fork, 600);
                Add(fork, 600, ThunderAndLightning);
                Loop(looped, root);
                // The smallest body (a 336 px plane): its Fit puts the fork against the root, under the loop's node.
                // The leg steps right around it; right of the leg the label would hang 8 px under the fork's lower
                // child, so it stays left of it, under no view.
                services.SettingsService.Update(static s => s.RotationExplorerWidth = 0);
                check = window =>
                {
                    Steps(window.Plane, looped, window.Plane.IsFitted ? [Box(View(window, fork))] : []);
                    var label = Box(Edge(window, looped, "RotLoopBack"));
                    Assert.DoesNotContain(window.Plane.Children.OfType<Border>().Where(static view => view.IsVisible && view.Tag is int).Select(Box),
                        view => view.Left < label.Right && view.Right > label.Left && view.Bottom > label.Top - 40 && view.Top < label.Top);
                };
                break;
            }

            case "stairs":
            {
                var looped = Add(root, 1_000);
                var (first, second) = (Add(root, 950, ThunderAndLightning), Add(root, 1_000, EarthPunishment));
                Loop(looped, root);
                // Where the first view's right side, 4 px off, lies in the looped node's right half (at 200 px/s and
                // at the Fit of the default plane), the leg slides there and steps around the second only; else
                // around both.
                check = window =>
                {
                    var (plane, view, upper) = (window.Plane, Box(View(window, looped)), Box(View(window, first)));
                    if (upper.Right + 4 <= view.Right - 4)
                    {
                        Assert.Equal(upper.Right + 4, plane.LegOf(looped)[0].X + plane.Pan.X, 1e-6);
                        Steps(plane, looped, Box(View(window, second)));
                    }
                    else
                    {
                        Steps(plane, looped, upper, Box(View(window, second)));
                    }
                };
                break;
            }

            case "straight":
            {
                var looped = Add(Add(root, 650, ThunderAndLightning), 650);
                Loop(looped, root);
                check = window =>
                {
                    var (from, _, low) = window.Plane.LoopOf(looped);
                    Assert.Equal([from, new Point(from.X, low)], window.Plane.LegOf(looped));
                };
                break;
            }

            case "converge":
            {
                var (first, second) = (Add(root, 1_000), Add(root, 1_100, ThunderAndLightning));
                var punishment = Add(root, 1_150, EarthPunishment);
                var mark = Add(root, 900, DebilitatingMark);
                Loop(first, root);
                Loop(second, root);
                check = window =>
                {
                    var (plane, pan) = (window.Plane, window.Plane.Pan);
                    var (shallow, deep) = (plane.LegOf(first), plane.LegOf(second));
                    Assert.True(deep[^1].X - shallow[^1].X >= 6 - 1e-6, $"{deep[^1]} not right of {shallow[^1]}");
                    if (plane.IsFitted)
                        return;

                    // At 200 px/s the shallower leg comes down left of Thunder and Lightning's centre: a step left
                    // around it, then left again around Debilitating Mark, with its label left of its run's corner;
                    // the deeper one steps right around Earth Punishment.
                    Assert.Equal(Box(View(window, second)).Left - 4, shallow[2].X + pan.X, 1e-6);
                    Assert.Equal(Box(View(window, mark)).Left - 4, shallow[^1].X + pan.X, 1e-6);
                    Assert.True(Box(Edge(window, first, "RotLoopBack")).Right <= shallow[^1].X + pan.X, "The shallower loop's label not left of its corner");
                    Assert.Equal(Box(View(window, punishment)).Right + 4, deep[^1].X + pan.X, 1e-6);
                };
                break;
            }

            case "graze":
            case "leftstep":
            {
                var fork = Add(root, 1_000, EarthPunishment);
                var upper = Add(fork, 400);
                // At 200 px/s 160 ms later is 32 px right of the upper node, its view's left edge 2 px right of the
                // leg; 90 ms later 18 px, its left edge 12 px left of the leg.
                var lower = Add(fork, shape == "graze" ? 560 : 490, DebilitatingMark);
                Loop(upper, root);
                check = window =>
                {
                    if (window.Plane.IsFitted)
                        return;

                    var (plane, pan) = (window.Plane, window.Plane.Pan);
                    var (view, beside, leg) = (Box(View(window, upper)), Box(View(window, lower)), plane.LegOf(upper));
                    var from = plane.LoopOf(upper).From.X + pan.X;
                    if (shape == "graze")
                    {
                        Assert.InRange(beside.Left - from, 0.5, 3);
                        Assert.Equal(2, leg.Length);
                        Assert.Equal(beside.Left - 4, leg[0].X + pan.X, 1e-6);
                        Assert.InRange(leg[0].X + pan.X, view.Center.X, view.Right - 4);
                    }
                    else
                    {
                        Assert.InRange(from - beside.Left, 8, 15);
                        Assert.Equal(4, leg.Length);
                        Assert.Equal(beside.Top - 6, leg[1].Y + pan.Y, 1e-6);
                        Assert.Equal(beside.Left - 4, leg[^1].X + pan.X, 1e-6);
                        var label = Box(Edge(window, upper, "RotLoopBack"));
                        Assert.True(label.Right <= leg[^1].X + pan.X, $"{label} not left of the run's corner {leg[^1].X + pan.X}");
                    }
                };
                break;
            }

            case "g4":
            {
                var looped = Add(root, 800, ThunderAndLightning);
                var fork = Add(root, 1_000, EarthPunishment);
                Add(fork, 600);
                Add(fork, 600, ThunderAndLightning);
                Loop(looped, root);
                check = window =>
                {
                    if (window.Plane.IsFitted)
                        return;

                    // A notch out of 200 px/s: 160 px/s, where the leg comes down 2 px left of the fork's view, which
                    // reaches below the run.
                    var plane = window.Plane;
                    plane.RaiseEvent(new PointerWheelEventArgs(plane, new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true), window, Centre(window, root), 0,
                        new PointerPointProperties(), KeyModifiers.None, new Vector(0, -1)));
                    LoopsReadApart(window, Loaded(window));
                    var (pan, (from, to, low), corner) = (plane.Pan, plane.LoopOf(looped), plane.LegOf(looped)[^1].X);
                    Assert.True(corner < from.X, $"{corner} neither slid nor stepped left of {from.X}");
                    Assert.DoesNotContain(plane.Children.OfType<Border>().Where(static view => view.IsVisible && view.Tag is int or AuraMark).Select(Box),
                        view => view.Left < corner + pan.X && view.Right > to.X + pan.X && view.Top < low + pan.Y && view.Bottom > low + pan.Y);
                };
                break;
            }

            case "nested":
            {
                // At the Fit of the default plane the shallower leg slides left of Earth Punishment's view; the deeper
                // one, after a step right around the shallower node, comes down left of that view's centre, where the
                // column left of it is taken: it steps right (6 px further left it crossed the shallower run at its
                // corner, with no line jump). At 200 px/s that column is free: right, then left, and its label stands
                // left of its run's corner, not under Earth Punishment.
                var deeper = Add(root, 300, ThunderAndLightning);
                var shallower = Add(root, 100);
                Add(root, 500, EarthPunishment);
                Add(root, 1_100, DebilitatingMark);
                Loop(deeper, root);
                Loop(shallower, root);
                check = window =>
                {
                    var (plane, leg) = (window.Plane, window.Plane.LegOf(deeper));
                    Assert.True(leg[^1].X > plane.LegOf(shallower)[^1].X, "The deeper leg not right of the shallower one");
                    if (plane.IsFitted)
                        return;

                    Assert.True(leg.Length == 6 && leg[2].X > leg[1].X && leg[4].X < leg[3].X, $"Not right, then left: {string.Join(" ", leg)}");
                    Assert.True(Box(Edge(window, deeper, "RotLoopBack")).Right <= leg[^1].X + plane.Pan.X, "The deeper loop's label not left of its corner");
                };
                break;
            }

            case "sameheight":
            {
                // At 200 px/s a free Earth Punishment 2 px right of Thunder and Lightning, on its row.
                var looped = Add(root, 1_000);
                var thunder = Add(root, 1_000, ThunderAndLightning);
                var free = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthPunishment, X = 342, Y = 188 }).Id;
                Loop(looped, root);
                check = window =>
                {
                    if (!window.Plane.IsFitted)
                        Steps(window.Plane, looped, Box(View(window, thunder)), Box(View(window, free)));
                };
                break;
            }

            default:
            {
                Add(root, 700, ThunderAndLightning);
                var middle = Add(root, 700, ThunderAndLightning);
                var target = Add(middle, 700);
                var second = Add(target, 700, ThunderAndLightning);
                var third = Add(second, 700);
                var fourth = Add(third, 700, ThunderAndLightning);
                var below = Add(root, 700, EarthPunishment);
                Add(Add(below, 700), 700, ThunderAndLightning);
                foreach (var looped in new[] { second, third, fourth })
                    Loop(looped, target);
                check = window =>
                {
                    Assert.Equal(Centre(window, middle).Y, Centre(window, root).Y, 0.5);
                    Assert.Equal(Box(Edge(window, fourth, "RotLoopBack")).Bottom + 2, Box(Edge(window, below)).Top, 0.5);
                };
                break;
            }
        }

        return check;
    }

    // The Fit at open has every node, mark, label and back loop in view where the plane's width allows it, on the default
    // plane, CI's (998) and the narrowest (0: 840), in the shapes above, whose loops read apart there too, and in the layout
    // check's tree (Probe). "crossing" (a 98-s span) needs less than 20 px/s. Where nothing fits, the box's left side: the
    // probe's nodes and marks, pushed against each other, are wider than the planes under the default width at any scale (on
    // CI's 1024 px screen the default width is 998 too), and on the narrowest plane (336 px) so are "parent", and "branches"
    // and "crossing" with their loop labels beside their runs (at least 335 and 334 px at any scale).
    [Theory]
    [InlineData("siblings")]
    [InlineData("branches")]
    [InlineData("outin")]
    [InlineData("selfin")]
    [InlineData("crossing")]
    [InlineData("halfrow")]
    [InlineData("parent")]
    [InlineData("fork")]
    [InlineData("fork600")]
    [InlineData("fork300")]
    [InlineData("forkparent")]
    [InlineData("stairs")]
    [InlineData("straight")]
    [InlineData("converge")]
    [InlineData("graze")]
    [InlineData("leftstep")]
    [InlineData("g4")]
    [InlineData("nested")]
    [InlineData("sameheight")]
    [InlineData("probe")]
    public void The_Fit_Has_Every_Node_In_View_Where_The_Width_Allows(string shape)
    {
        AvaloniaTestHost.Run(() =>
        {
            foreach (var width in new[] { 1_180, 998, 0 })
            {
                using var services = new ExplorerServices();
                var tree = new RotationTree();
                if (shape == "probe")
                    Probe(tree, services);
                else
                    Shape(shape, tree, services);
                services.SettingsService.Update(s => s.RotationExplorerWidth = width);
                var (window, explorer) = Open(services, tree);
                if (shape != "probe")
                    LoopsReadApart(window, explorer);
                InView(window, (shape, window.ExplorerBody.Width) is ("parent" or "branches" or "crossing", < 900d) or ("probe", < 1_180d),
                    $"{shape} at {window.ExplorerBody.Width}");
            }
        });
    }

    // Fitted, the plane fits again when what comes after the Fit pushes the tree past its sides, and stays fitted: Earth
    // Punishment 30 s after Earth's Retribution (on the default plane at 17.4 px/s, under the old 20 px/s floor: the first
    // scale, the span and 2 s into the plane, kept as it fits), then the buff and debuff ends switched on (Earth's Blessing
    // and Earth Punishment's debuff still on after it: the largest scale that fits, the last end 10 px from the right edge),
    // its delay made 45 s, and the numbers of its selection. Unfit then goes to 200 px/s with the root where the last Fit
    // left it.
    [Fact]
    public void A_Fit_Fits_Again_When_Marks_Edits_And_Numbers_Come_After_It()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var tree = new RotationTree();
            var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, X = 100, Y = 140 });
            var later = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthPunishment, ParentId = root.Id, DelayMs = 30_000 });
            var (window, explorer) = Open(services, tree);
            InView(window, false, "at open");
            Assert.Equal(30_000 * (window.Plane.Bounds.Width - 120) / 32_000, Centre(window, later.Id).X - Centre(window, root.Id).X, 0.5);

            (services.Settings.RotationExplorerBuffEnds, services.Settings.RotationExplorerDebuffEnds) = (true, true);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(2, Marks(window).Count);
            InView(window, false, "with the ends");
            Assert.InRange(window.Plane.Children.OfType<Border>().Where(static view => view.IsVisible).Max(static view => view.Bounds.Right),
                window.Plane.Bounds.Width - 12, window.Plane.Bounds.Width - 9.5);

            explorer.SetDelay(later.Id, 45_000);
            Pump(() => Marks(window).All(view => MarkOf(view).T >= 45_000));
            InView(window, false, "after the edit");

            explorer.Select(later.Id);
            Pump(() => explorer.ResultOf(later.Id) is not null);
            InView(window, false, "with the numbers");

            var centre = Centre(window, root.Id);
            window.FitButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal((false, centre), (window.Plane.IsFitted, Centre(window, root.Id)));
            Assert.Equal(45_000 * 0.2, Centre(window, later.Id).X - Centre(window, root.Id).X, 0.5);
        });
    }

    // Fitted, a selection alone fits nothing again, so a click leaves every node where it was (the second click of a double
    // click types the delay of the node the first one selected): Fury's skip counts ("190/399" in a 10-min loop) grow it and
    // push Thunder and Lightning past the right edge of the Fit, which ended 10 px before it, and Earth's Retribution, on its
    // time 20 s after the root, stays where it was. A palette add, which selects its new node, fits again.
    [Fact]
    public void A_Selection_Alone_Keeps_The_Fitted_View()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var tree = new RotationTree();
            var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthPunishment, X = 100, Y = 140 });
            var retribution = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, ParentId = root.Id, DelayMs = 20_000 });
            var fury = tree.Add(new RotationNode { Kind = RotationNodeKind.Add, SkillId = Fury, BuffKey = "Fury", ParentId = retribution.Id });
            var thunder = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = ThunderAndLightning, ParentId = fury.Id, DelayMs = 402,
                LoopToId = retribution.Id, LoopCount = 20, LoopDelayMs = 100 });
            services.Write(new RotationExplorerFile { LoopMinutes = 10, Characters = [new RotationCharacter { ServerId = Server, Character = "abcd", Class = CharacterClass.Cleric, Tree = tree }] });
            var (window, explorer) = Open(services);
            Pump(() => explorer.ResultOf(thunder.Id) is not null);
            window.UpdateLayout();
            InView(window, false, "at open");
            var (plane, at) = (window.Plane, Centre(window, retribution.Id));

            var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
            Press(window, plane, pointer, Centre(window, thunder.Id));
            Release(window, plane, pointer, Centre(window, thunder.Id));
            window.UpdateLayout();
            Assert.Equal((thunder.Id, true), (explorer.SelectedId, View(window, fury.Id).Width > RotationLayout.MarkWidth));
            Assert.True(plane.Children.OfType<Border>().Where(static view => view.IsVisible).Max(static view => view.Bounds.Right) > plane.Bounds.Width);
            Assert.Equal((true, at), (plane.IsFitted, Centre(window, retribution.Id)));

            var added = explorer.AddSkill(EarthsRetribution, thunder.Id, 0, 0);
            Pump(() => explorer.ResultOf(added) is not null);
            InView(window, false, "after an add");
        });
    }

    // The Fit's view: every child of the plane shown (the link layer and the ruler too) and every back loop's run with its
    // legs (drawn on the link layer) inside it, with half a pixel's grace; where that can't be (fallback), the box's left
    // side: none left of the plane, above or below it, and a wheel notch out has no more of the tree in view (from the
    // leftmost view to the rightmost).
    private static void InView(RotationExplorerWindow window, bool fallback, string what)
    {
        window.UpdateLayout();
        var plane = window.Plane;
        Assert.True(plane.IsFitted, $"{what}: not fitted");
        List<(string Name, Rect At)> shown = [.. plane.Children.Where(static child => child.IsVisible).Select(static child => ($"{child.GetType().Name} {(child as Border)?.Tag}", child.Bounds)),
            .. plane.Explorer!.Tree!.Nodes.Where(static node => node.LoopToId is not null)
                .Select(node => ($"the loop of {node.Id}", new Rect(plane.LoopOf(node.Id).To, plane.LegOf(node.Id)[^1]).Translate(plane.Pan)))];
        if (shown.Find(thing => !new Rect(plane.Bounds.Size).Inflate(0.5).Contains(thing.At)) is not ({ } outside, var at))
            return;

        Assert.True(fallback, $"{what}: {outside} at {at} out of {plane.Bounds.Size}");
        Assert.All(shown, thing => Assert.True(thing.At.Left >= -0.5 && thing.At.Top >= -0.5 && thing.At.Bottom <= plane.Bounds.Height + 0.5,
            $"{what}: {thing.Name} at {thing.At} out of {plane.Bounds.Size}"));
        double Extent()
        {
            window.UpdateLayout();
            var views = plane.Children.OfType<Border>().Where(static view => view.IsVisible).Select(static view => view.Bounds).ToList();
            return views.Max(static view => view.Right) - views.Min(static view => view.Left);
        }

        var extent = Extent();
        plane.RaiseEvent(new PointerWheelEventArgs(plane, new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true), window, Middle(window, plane), 0,
            new PointerPointProperties(), KeyModifiers.None, new Vector(0, -1)));
        var notch = Extent();
        Assert.True(notch >= extent - 1, $"{what}: a notch out shows {notch} px of the tree, the Fit {extent}");
    }

    // No back loop's label covers a view, an edge label, a mark, another loop's label (L6) or another loop's leg, any piece
    // of a stepped one too (a label over a leg hid where it crosses a run, and an outgoing loop and one coming up then read
    // as one, L5), and none stands off its run further than its width or past another loop's leg; no piece of a loop's leg
    // down from its node passes through a node's or a mark's view; no two loops' legs run within 2 px of each other at the
    // same depths (L5: no two share one), and none crosses another loop's run but at one of its line jumps (at a corner, with
    // no jump, the two read as one line).
    private static void LoopsReadApart(RotationExplorerWindow window, RotationExplorerViewModel explorer)
    {
        window.UpdateLayout();
        var plane = window.Plane;
        var looped = explorer.Tree!.Nodes.Where(static node => node.LoopToId is not null).Select(static node => node.Id).ToList();
        var labels = looped.Select(id => (Id: id, Box: Box(Edge(window, id, "RotLoopBack")))).ToList();
        var views = plane.Children.OfType<Border>().Where(static view => view.IsVisible && view.Tag is int or AuraMark).Select(Box).ToList();
        var taken = plane.Children.OfType<Border>().Where(static view => view.IsVisible && (view.Tag is int or AuraMark || view.Classes.Contains("RotEdge"))).Select(Box).ToList();
        // A loop's vertical pieces, their tops and bottoms in world px: its leg down's (a stepped one has one per column) and
        // its leg up.
        List<Point[]> Pieces(int id)
        {
            var (_, to, low) = plane.LoopOf(id);
            return [.. plane.LegOf(id).Chunk(2), [to, new Point(to.X, low)]];
        }

        var pieces = looped.ToDictionary(static id => id, Pieces);
        // A vertical piece through a box on the plane.
        bool Through(Point[] piece, Rect box) => piece[0].X + plane.Pan.X > box.Left && piece[0].X + plane.Pan.X < box.Right
            && piece[0].Y + plane.Pan.Y < box.Bottom && piece[1].Y + plane.Pan.Y > box.Top;
        foreach (var (id, label) in labels)
        {
            Assert.DoesNotContain(taken, other => other.Intersects(label));
            Assert.DoesNotContain(labels, other => other.Id != id && other.Box.Intersects(label));
            var others = pieces.Where(pair => pair.Key != id).SelectMany(static pair => pair.Value).ToList();
            Assert.All(others, piece => Assert.False(Through(piece, label), $"A leg at {piece[0] + plane.Pan} under {id}'s label {label}"));
            // What lies between the label and its run (from its leg up to its leg down's last column), off it at its side.
            var (start, end) = (plane.LoopOf(id).To.X + plane.Pan.X, plane.LegOf(id)[^1].X + plane.Pan.X);
            var between = label.Left > end ? new Rect(end, label.Top, label.Left - end, label.Height)
                : label.Right < start ? new Rect(label.Right, label.Top, start - label.Right, label.Height) : default;
            Assert.True(between.Width <= label.Width, $"{id}'s label {label} far off its run {start}-{end}");
            Assert.All(others, piece => Assert.False(Through(piece, between), $"A leg at {piece[0] + plane.Pan} between {id}'s label {label} and its run"));

            // Its own node's view ends where its leg starts (half a pixel's grace).
            Assert.All(plane.LegOf(id).Chunk(2), piece => Assert.False(views.Exists(view => Through(piece, view.Deflate(0.5))), $"{id}'s leg at {piece[0] + plane.Pan} through a view"));
        }

        foreach (var (id, mine) in pieces)
        {
            foreach (var (other, theirs) in pieces.Where(pair => pair.Key > id))
                Assert.False(mine.Exists(a => theirs.Exists(b => Math.Abs(a[0].X - b[0].X) < 2 && a[0].Y < b[1].Y && b[0].Y < a[1].Y)), $"{id}'s and {other}'s legs share a column");

            var (_, to, low) = plane.LoopOf(id);
            var (corner, jumps) = (plane.LegOf(id)[^1].X, plane.JumpsOf(id).ToList());
            Assert.All(pieces.Where(pair => pair.Key != id).SelectMany(static pair => pair.Value), piece => Assert.False(piece[0].Y < low && piece[1].Y > low
                && piece[0].X > to.X && piece[0].X < corner && !jumps.Contains(piece[0].X), $"A leg at {piece[0] + plane.Pan} crosses {id}'s run with no jump"));
        }
    }

    // A loop's leg down from its node, from where it starts, steps around each of these views in turn (none: it drops
    // straight): 6 px above it (a node's: in the middle of the band of its edge label) to 4 px right of it.
    private static void Steps(RotationPlane plane, int id, params Rect[] views)
    {
        var leg = plane.LegOf(id);
        Assert.Equal(2 + 2 * views.Length, leg.Length);
        for (var i = 0; i < views.Length; i++)
        {
            Assert.Equal(views[i].Top - 6, leg[2 * i + 1].Y + plane.Pan.Y, 1e-6);
            Assert.Equal(views[i].Top - 6, leg[2 * i + 2].Y + plane.Pan.Y, 1e-6);
            Assert.Equal(views[i].Right + 4, leg[2 * i + 2].X + plane.Pan.X, 1e-6);
        }
    }

    // A node whose skip counts don't fit its icon grows, the counts' text at its size: a self loop of 20 on Earth Punishment,
    // whose cooldown leaves out almost every turn, reads wider than 32 px once selected; its icon grows square to the
    // counts' width and 2 px, its box to 8 px more, its view taller around its icon's centre (the link's height); its
    // neighbours keep 40 px. As a percentage the badge fits again and the node is back to its usual size.
    [Fact]
    public void A_Node_Grows_To_Fit_Its_Skip_Counts()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var tree = new RotationTree();
            var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, X = 100, Y = 140 });
            var punishment = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthPunishment, ParentId = root.Id, DelayMs = 600 });
            var after = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, ParentId = punishment.Id, DelayMs = 600 });
            (punishment.LoopToId, punishment.LoopCount) = (punishment.Id, 20);
            var (window, explorer) = Open(services, tree);
            var (view, first) = (View(window, punishment.Id), View(window, root.Id));
            TextBlock Line(Border node, string line) => node.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Classes.Contains(line));
            var badge = Line(view, "RotSkip");
            explorer.Select(punishment.Id);
            Pump(() => badge.IsVisible && view.Width > RotationLayout.SkillWidth);
            window.UpdateLayout();

            var icon = (Panel)badge.Parent!;
            badge.Measure(Size.Infinity);
            Assert.True(badge.DesiredSize.Width > RotationLayout.SkillSide, $"{badge.Text}: {badge.DesiredSize.Width}");
            Assert.Equal((Math.Ceiling(badge.DesiredSize.Width + 2), icon.Width), (icon.Width, icon.Height));
            Assert.Equal((icon.Width + 8, RotationLayout.BoxHeight - 12 + icon.Width - RotationLayout.SkillSide), (view.Width, view.Height));
            Assert.Equal(badge.DesiredSize.Width, badge.Bounds.Width);
            Assert.Equal([RotationLayout.SkillWidth, RotationLayout.SkillWidth], new[] { first, View(window, after.Id) }.Select(static node => node.Width));
            Point Middle(Border node)
            {
                var square = (Panel)Line(node, "RotSkip").Parent!;
                return square.TranslatePoint(new Point(square.Bounds.Width / 2, square.Bounds.Height / 2), window.Plane)!.Value;
            }

            Assert.Equal(Middle(first).Y, Middle(view).Y, 0.5);
            Assert.All(new[] { "RotSkip", "RotDps", "RotDamage" }, line => Assert.Equal(Line(first, line).FontSize, Line(view, line).FontSize));

            services.Settings.RotationExplorerLeftOutAsPercent = true;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.EndsWith("%", badge.Text);
            Assert.Equal((RotationLayout.SkillWidth, RotationLayout.SkillSide, RotationLayout.SkillSide), (view.Width, icon.Width, icon.Height));
        });
    }

    // An Add node whose skip counts don't fit its 20 px icon grows as a skill node does (G), from its own size: Fury, added
    // between Earth's Retribution and Thunder and Lightning, which goes back to Earth's Retribution twice, 100 ms back, comes
    // up every 0.5 s, before its giver's 1-s cooldown is over, and is left out of some of its visits. Its icon grows square
    // to the counts' width and 2 px, its box to 4 px more, its view taller around its icon's centre, which stays where it
    // was (its links' height); the loop still runs under it, its neighbours keep 40 px and the next link's label keeps off
    // it. As a percentage the badge is still wider than 20 px: the node stays grown, to the percentage's width.
    [Fact]
    public void An_Add_Node_Grows_To_Fit_Its_Skip_Counts()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var tree = new RotationTree();
            var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, X = 100, Y = 140 });
            var fury = tree.Add(new RotationNode { Kind = RotationNodeKind.Add, SkillId = Fury, BuffKey = "Fury", ParentId = root.Id });
            var thunder = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = ThunderAndLightning, ParentId = fury.Id, DelayMs = 402,
                LoopToId = root.Id, LoopCount = 2, LoopDelayMs = 100 });
            var (window, explorer) = Open(services, tree);
            var (view, first) = (View(window, fury.Id), View(window, root.Id));
            var badge = view.GetVisualDescendants().OfType<TextBlock>().Single(static text => text.Classes.Contains("RotSkip"));
            var (icon, middle) = ((Panel)badge.Parent!, IconMiddle(window, view).Y);
            explorer.Select(thunder.Id);
            Pump(() => badge.IsVisible);
            window.UpdateLayout();

            void Grown()
            {
                badge.Measure(Size.Infinity);
                Assert.True(badge.DesiredSize.Width > RotationLayout.MarkSide, $"{badge.Text}: {badge.DesiredSize.Width}");
                Assert.Equal((Math.Ceiling(badge.DesiredSize.Width + 2), icon.Width), (icon.Width, icon.Height));
                Assert.Equal((icon.Width + 4, RotationLayout.BoxHeight - 12 + icon.Width - RotationLayout.MarkSide), (view.Width, view.Height));
                Assert.Equal(badge.DesiredSize.Width, badge.Bounds.Width);
                Assert.Equal(middle, IconMiddle(window, view).Y, 0.5);
                var loop = window.Plane.LoopOf(thunder.Id);
                Assert.True(loop.Low + window.Plane.Pan.Y >= Box(view).Bottom + RotationLayout.Lane - 0.5, $"{loop} {Box(view)}");
                // Its view reaches up into the band of the next link's label, which keeps right of it.
                Assert.False(Box(Edge(window, thunder.Id)).Intersects(Box(view)), $"{Box(Edge(window, thunder.Id))} {Box(view)}");
            }

            Grown();
            Assert.Equal([RotationLayout.SkillWidth, RotationLayout.SkillWidth], new[] { first, View(window, thunder.Id) }.Select(static node => node.Width));

            services.Settings.RotationExplorerLeftOutAsPercent = true;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.EndsWith("%", badge.Text);
            Grown();
        });
    }

    // Each mark setting shows its kind of mark at once and takes it away again (Marked's tree): buff starts Earth's
    // Blessing's behind Earth Punishment, buff ends Earth's Blessing still on after the last node, debuff starts Earth
    // Punishment's and Chain of Torment's, debuff ends Chain of Torment's and Earth Punishment's (still on). A buff's frame
    // is dashed blue, a debuff's dashed red on red; a start carries its sign, an end's icon is crossed out. The start's hover
    // says what starts, on whom, for how long and from which cast.
    [Fact]
    public void Each_Mark_Setting_Shows_Its_Kind_And_Hides_It_Again()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            var (root, chain, last, tree) = Marked();
            var (window, explorer) = Open(services, tree);
            var settings = services.Settings;
            (Action<bool> Set, bool Buff, bool Start, (string, int, int?)[] Marks)[] kinds =
            [
                (on => settings.RotationExplorerBuffStarts = on, true, true, [("EB", root, chain)]),
                (on => settings.RotationExplorerBuffEnds = on, true, false, [("EB", last, null)]),
                (on => settings.RotationExplorerDebuffStarts = on, false, true, [("EPd", root, chain), ("CoT", chain, last)]),
                (on => settings.RotationExplorerDebuffEnds = on, false, false, [("CoT", chain, last), ("EPd", last, null)]),
            ];

            foreach (var (set, buff, start, expected) in kinds)
            {
                set(true);
                Dispatcher.UIThread.RunJobs();
                var shown = Marks(window);
                Assert.Equal(expected.Order(), shown.Select(static view => (MarkOf(view).Key, MarkOf(view).ParentId, MarkOf(view).ChildId)).Order());
                foreach (var view in shown)
                {
                    var (frame, sign) = (view.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Rectangle>().Single(), view.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().Single());
                    Assert.Equal((buff, !buff, start, !start), (view.Classes.Contains("buff"), view.Classes.Contains("debuff"), view.Classes.Contains("start"), view.Classes.Contains("end")));
                    Assert.Equal((Color.Parse(buff ? "#8FB8E8" : "#F07C82"), true), (Assert.IsAssignableFrom<ISolidColorBrush>(frame.Stroke).Color, frame.StrokeDashArray is [_, ..]));
                    Assert.Equal(Color.Parse(buff ? "#D0101418" : "#D05A1A1E"), Assert.IsAssignableFrom<ISolidColorBrush>(view.Background).Color);
                    Assert.Contains(start ? "RotMarkStart" : "RotMarkCross", sign.Classes);
                }

                set(false);
                Dispatcher.UIThread.RunJobs();
                Assert.DoesNotContain(window.Plane.Children, static child => child.Classes.Contains("RotMark"));
            }

            settings.RotationExplorerBuffStarts = true;
            Dispatcher.UIThread.RunJobs();
            string Say(string key, params object[] args) => string.Format(CultureInfo.CurrentCulture, services.Localization[key], args);
            Assert.Equal(string.Join(Environment.NewLine, Say("RotationExplorer_MarkStartsOnYou", services.Localization["RotationExplorer_EarthsBlessing"]),
                Say("RotationExplorer_MarkFor", Seconds(20, "N0"), explorer.NameOf(root), Seconds(0, "0.0"))), ToolTip.GetTip(Assert.Single(Marks(window))));
        });
    }

    // An end stands where its window runs out (Marked's tree, the ends on): Chain of Torment's 13 s on the link from it to
    // Earth's Retribution, between their views, its icon on the link's height, with that link's delay after it; Earth's
    // Blessing and Earth Punishment's debuff, still on after the last node, right after it in that order, the time left
    // under their icons ("+4.1 s"), wider for it. The Fit at open has them all in view. The hovers say what ends where and
    // how long after which cast; one still on says it lasts past the path, how long it's on from which cast and what's left;
    // a start's that renews its window and comes in a back loop's turn says so.
    [Fact]
    public void An_End_Stands_Where_It_Runs_Out_And_One_Still_On_After_The_Last_Node()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            (services.Settings.RotationExplorerBuffEnds, services.Settings.RotationExplorerDebuffEnds) = (true, true);
            var (root, chain, last, tree) = Marked();
            var (window, explorer) = Open(services, tree);
            var localization = services.Localization;
            string Say(string key, params object[] args) => string.Format(CultureInfo.CurrentCulture, localization[key], args);
            string Tip(params string[] lines) => string.Join(Environment.NewLine, lines);
            var (torment, blessing, debuff) = (Mark(window, "CoT", false), Mark(window, "EB", false), Mark(window, "EPd", false));
            var (view, after) = (View(window, chain), View(window, last));

            Assert.InRange(Box(torment).Left, Box(view).Right, Box(after).Left - torment.Bounds.Width);
            Assert.InRange(Box(Edge(window, last)).Center.X, Box(torment).Right, Box(after).Left);
            Assert.Equal((IconMiddle(window, after).Y, IconMiddle(window, after).Y, IconMiddle(window, after).Y),
                (IconMiddle(window, torment).Y, IconMiddle(window, blessing).Y, IconMiddle(window, debuff).Y));
            Assert.True(Box(after).Right <= Box(blessing).Left && Box(blessing).Right <= Box(debuff).Left, $"{Box(after)} {Box(blessing)} {Box(debuff)}");
            Assert.Equal(("+" + Seconds(4.15, "0.0"), "+" + Seconds(4.1, "0.0")), (Text(blessing, "RotDelay"), Text(debuff, "RotDelay")));
            Assert.All(new[] { blessing, debuff }, mark => Assert.True(mark.Width > RotationLayout.MarkWidth, $"{mark.Width}"));
            Assert.All(Marks(window), mark => Assert.True(new Rect(window.Plane.Bounds.Size).Contains(Box(mark)), $"{Box(mark)} out of {window.Plane.Bounds}"));

            var (cast, punishment) = (explorer.NameOf(chain), explorer.NameOf(root));
            Assert.Equal(Tip(Say("RotationExplorer_MarkEndsOnTarget", cast), Say("RotationExplorer_MarkAfterCast", Seconds(13, "N0"), cast, Seconds(0.9, "0.0"))),
                ToolTip.GetTip(torment));
            Assert.Equal(Tip(Say("RotationExplorer_MarkLastsOnTarget", punishment), Say("RotationExplorer_MarkFor", Seconds(20, "N0"), punishment, Seconds(0, "0.0")),
                Say("RotationExplorer_MarkStillOn", Seconds(4.1, "0.0"))), ToolTip.GetTip(debuff));
            Assert.StartsWith(Say("RotationExplorer_MarkLastsOnYou", localization["RotationExplorer_EarthsBlessing"]), (string?)ToolTip.GetTip(blessing));
            var again = new AuraMark(true, AuraSide.Target, "CoT", ChainOfTorment, chain, chain, last, 900, 12_400, 13_000, 12_400, 3, true, null);
            Assert.Equal(Tip(Say("RotationExplorer_MarkStartsOnTarget", cast), Say("RotationExplorer_MarkFor", Seconds(13, "N0"), cast, Seconds(12.4, "0.0")),
                localization["RotationExplorer_MarkRenews"], Say("RotationExplorer_MarkTurn", Seconds(12.4, "0.0"), 3)), explorer.MarkLookOf(again).Tip);

            // A mark keeps its view while it's shown, through a selection and the numbers that come with it.
            explorer.Select(last);
            Pump(() => explorer.ResultOf(last) is not null);
            Assert.Same(torment, Mark(window, "CoT", false));
        });
    }

    // An Add node's buff and a toggle say where they come from (M6): Light of Protection's start behind it is on until
    // removed from its cast; Fury, added for 2 s, ends on the link after the next node, 2 s after it was added.
    [Fact]
    public void An_Added_Buff_And_A_Toggle_Say_Where_They_Come_From()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            (services.Settings.RotationExplorerBuffStarts, services.Settings.RotationExplorerBuffEnds) = (true, true);
            var tree = new RotationTree();
            var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = LightOfProtection, X = 100, Y = 140 });
            var next = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, ParentId = root.Id, DelayMs = 1_000 });
            var fury = tree.Add(new RotationNode { Kind = RotationNodeKind.Add, SkillId = Fury, BuffKey = "Fury", ParentId = next.Id, DurationMs = 2_000 });
            var after = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, ParentId = fury.Id, DelayMs = 1_000 });
            tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, ParentId = after.Id, DelayMs = 2_000 });
            var (window, explorer) = Open(services, tree);
            string Say(string key, params object[] args) => string.Format(CultureInfo.CurrentCulture, services.Localization[key], args);
            var (light, added) = (explorer.NameOf(root.Id), explorer.NameOf(fury.Id));

            Assert.Equal(string.Join(Environment.NewLine, Say("RotationExplorer_MarkStartsOnYou", light), Say("RotationExplorer_MarkUntilRemoved", light, Seconds(0, "0.0"))),
                ToolTip.GetTip(Mark(window, "LoP", true)));
            var end = Mark(window, "buff:Fury", false);
            Assert.Equal(after.Id, MarkOf(end).ParentId);
            Assert.Equal(string.Join(Environment.NewLine, Say("RotationExplorer_MarkEndsOnYou", added),
                Say("RotationExplorer_MarkAfterAdded", Seconds(2, "0.0"), added, Seconds(1, "0.0"))), ToolTip.GetTip(end));
        });
    }

    // A mark on the links several paths share is one, and after a branch each branch has its own: Chain of Torment's start
    // behind it on each of its links, its end on each branch where it runs out there, on that branch's row. The lower end's
    // arrow to its source goes over the upper row. A folded node's hidden links have none (unfolded, its branch has its end
    // too), nor has a fragment.
    [Fact]
    public void Each_Branch_Has_Its_Own_Marks_And_Hidden_Links_And_Fragments_None()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            (services.Settings.RotationExplorerDebuffStarts, services.Settings.RotationExplorerDebuffEnds) = (true, true);
            var tree = new RotationTree();
            int Add(int skillId, int? parentId, int delayMs, bool collapsed = false, double y = 140) =>
                tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = skillId, ParentId = parentId, DelayMs = delayMs, Collapsed = collapsed, X = 100, Y = y }).Id;
            var root = Add(ChainOfTorment, null, 0);
            var fork = Add(EarthsRetribution, root, 5_000);
            var upper = Add(EarthsRetribution, fork, 10_000);
            var lower = Add(EarthsRetribution, fork, 5_000);
            var end = Add(EarthsRetribution, lower, 5_000);
            var folded = Add(EarthsRetribution, root, 5_000, collapsed: true);
            var hidden = Add(EarthsRetribution, folded, 10_000);
            var fragment = Add(ChainOfTorment, null, 0, y: 700);
            Add(EarthsRetribution, fragment, 15_000);
            var (window, explorer) = Open(services, tree);

            var shown = Marks(window);
            Assert.Equal(new[] { (true, root, (int?)fork), (true, root, folded), (false, fork, upper), (false, lower, end) }.Order(),
                shown.Select(static view => (MarkOf(view).Start, MarkOf(view).ParentId, MarkOf(view).ChildId)).Order());
            Assert.Equal(shown.Count, explorer.Marks.Count);
            var (onUpper, onLower) = (Mark(window, "CoT", false, upper), Mark(window, "CoT", false, end));
            Assert.Equal((IconMiddle(window, View(window, upper)).Y, IconMiddle(window, View(window, end)).Y), (IconMiddle(window, onUpper).Y, IconMiddle(window, onLower).Y));
            Assert.True(Box(onUpper).Bottom < Box(onLower).Top, $"{Box(onUpper)} {Box(onLower)}");
            var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
            Press(window, window.Plane, pointer, Middle(window, onLower));
            Release(window, window.Plane, pointer, Middle(window, onLower));
            Assert.True(window.Plane.SourceArrow()!.Value.Middle.Y < Box(onUpper).Top, $"{window.Plane.SourceArrow()} under {Box(onUpper)}");

            explorer.Tree!.Find(folded)!.Collapsed = false;
            explorer.SetDelay(hidden, 10_001);              // an edit: the marks are worked out again
            Pump(() => Marks(window).Count == 5);
            Assert.Equal(folded, MarkOf(Mark(window, "CoT", false, hidden)).ParentId);
        });
    }

    // A press on a mark draws its arrow into its source, Chain of Torment's end into Chain of Torment: from the top of the
    // mark into the top of its source's view. The selection stays and no drag starts; a press on empty plane takes the arrow
    // away, and so does Esc, which keeps the selection then (the next Esc clears it).
    [Fact]
    public void A_Press_On_A_Mark_Points_To_Its_Source()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            services.Settings.RotationExplorerDebuffEnds = true;
            var (_, chain, last, tree) = Marked();
            var (window, explorer) = Open(services, tree);
            Pump(() => explorer.ResultOf(last) is not null);
            var plane = window.Plane;
            var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
            var empty = plane.TranslatePoint(new Point(plane.Bounds.Width - 10, plane.Bounds.Height - 10), window)!.Value;
            explorer.Select(last);
            window.UpdateLayout();
            var (torment, source) = (Mark(window, "CoT", false), View(window, chain));
            var at = Middle(window, torment);

            Press(window, plane, pointer, at);
            Assert.Null(pointer.Captured);
            Release(window, plane, pointer, at);
            Assert.Equal(last, explorer.SelectedId);
            var (from, _, to) = plane.SourceArrow()!.Value;
            Assert.Equal(Box(torment).Center.X, from.X, 1e-6);
            Assert.Equal(Box(torment).Top, from.Y, 1e-6);
            Assert.Equal(Box(source).Center.X, to.X, 1e-6);
            Assert.Equal(Box(source).Top, to.Y, 1e-6);

            Press(window, plane, pointer, empty);
            Release(window, plane, pointer, empty);
            Assert.Null(plane.SourceArrow());

            explorer.Select(last);
            window.UpdateLayout();
            Press(window, plane, pointer, at);
            Release(window, plane, pointer, at);
            Assert.NotNull(plane.SourceArrow());
            KeyDown(plane, Key.Escape);
            Assert.Null(plane.SourceArrow());
            Assert.Equal(last, explorer.SelectedId);
            KeyDown(plane, Key.Escape);
            Assert.Null(explorer.SelectedId);
        });
    }

    // Jump to source, a mark's menu's only entry, selects the mark's source and pans the plane only as far as it takes to
    // bring it into view: panned off the left edge, Chain of Torment comes back with its left edge on the plane's; already
    // in view, nothing moves.
    [Fact]
    public void Jump_To_Source_Selects_It_And_Brings_It_Into_View()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            services.Settings.RotationExplorerDebuffEnds = true;
            var (_, chain, _, tree) = Marked();
            var (window, explorer) = Open(services, tree);
            Pump(() => explorer.ResultOf(chain) is not null);
            window.UpdateLayout();
            var plane = window.Plane;
            List<MenuItem> items = [];
            using var menu = Control.LoadedEvent.AddClassHandler<MenuItem>((item, _) => items.Add(item));
            var (torment, source) = (Mark(window, "CoT", false), View(window, chain));
            void Jump()
            {
                items.Clear();
                RightPress(window, plane, Middle(window, torment));
                Dispatcher.UIThread.RunJobs();
                Assert.Single(items).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }

            var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
            var empty = plane.TranslatePoint(new Point(plane.Bounds.Width - 10, plane.Bounds.Height - 10), window)!.Value;
            var by = new Vector(Box(source).Right + 10, 0);
            Press(window, plane, pointer, empty);
            Move(window, plane, pointer, empty - by);
            Release(window, plane, pointer, empty - by);
            window.UpdateLayout();
            var top = Box(source).Top;
            Assert.True(Box(source).Right < 0 && Box(torment).Left > 0, $"{Box(source)} {Box(torment)}");

            Jump();
            Assert.Equal((chain, items[0].Header), (explorer.SelectedId, (object?)services.Localization["RotationExplorer_MenuJumpToSource"]));
            Assert.Equal(0, Box(source).Left, 1e-6);
            Assert.Equal(top, Box(source).Top);
            var places = plane.Children.Select(static child => (Canvas.GetLeft(child), Canvas.GetTop(child))).ToList();
            Jump();
            Assert.Equal(places, plane.Children.Select(static child => (Canvas.GetLeft(child), Canvas.GetTop(child))));
        });
    }

    // A mark is no node: a press and drag on it moves nothing, neither the plane nor a node, and keeps the selection; a node
    // dragged onto it shows the No cursor and stays where it was; a palette skill let go on it makes no node.
    [Fact]
    public void A_Mark_Takes_No_Drag_And_No_Drop()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ExplorerServices();
            services.Settings.RotationExplorerDebuffEnds = true;
            var (_, chain, last, tree) = Marked();
            var (window, explorer) = Open(services, tree);
            Pump(() => explorer.ResultOf(last) is not null);
            var plane = window.Plane;
            explorer.Select(chain);
            window.UpdateLayout();
            var torment = Mark(window, "CoT", false);
            var at = Middle(window, torment);
            List<(double, double)> Places() => [.. plane.Children.Select(static child => (Canvas.GetLeft(child), Canvas.GetTop(child)))];
            var places = Places();

            var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
            Press(window, plane, pointer, at);
            Assert.Null(pointer.Captured);
            Move(window, plane, pointer, at + new Vector(60, 40));
            Release(window, plane, pointer, at + new Vector(60, 40));
            Assert.Equal(places, Places());
            Assert.Equal(chain, explorer.SelectedId);

            pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
            Press(window, plane, pointer, Centre(window, last));
            Move(window, plane, pointer, at);
            Assert.Equal("No", plane.Cursor?.ToString());
            Release(window, plane, pointer, at);
            Assert.Equal((chain, 3), (explorer.Tree!.Find(last)!.ParentId, explorer.Tree.Nodes.Count));

            DragTo(window, Row(window, EarthsRetribution), at);
            window.UpdateLayout();
            Assert.Equal(3, explorer.Tree.Nodes.Count);
        });
    }

    // Earth's Retribution, the root, then Thunder and Lightning, then Earth Punishment, each after the one before (as ids).
    private static (int Root, int Thunder, int Punishment, RotationTree Tree) Chain()
    {
        var tree = new RotationTree();
        var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, X = 100, Y = 140 });
        var thunder = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = ThunderAndLightning, ParentId = root.Id });
        var punishment = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthPunishment, ParentId = thunder.Id });
        return (root.Id, thunder.Id, punishment.Id, tree);
    }

    // Earth Punishment, the root (its debuff on the target and Earth's Blessing on you 50 ms later, 20 s each), Chain of
    // Torment 0.9 s later (13 s on the target), Earth's Retribution 15 s after that (as ids).
    private static (int Root, int Chain, int Last, RotationTree Tree) Marked()
    {
        var tree = new RotationTree();
        var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthPunishment, X = 100, Y = 140 });
        var chain = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = ChainOfTorment, ParentId = root.Id, DelayMs = 900 });
        var last = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, ParentId = chain.Id, DelayMs = 15_000 });
        return (root.Id, chain.Id, last.Id, tree);
    }

    // The layout check's tree, all four kinds of marks on: Earth Punishment, the root; Chain of Torment 0.9 s later, Earth's
    // Retribution, Thunder and Lightning and Discharge, back to Earth's Retribution twice; under the root Condemnation, Fury
    // added for 2 s, Earth's Retribution and Earth Punishment with a self loop of 20; a fragment, Earth Punishment with
    // Thunder and Lightning.
    private static void Probe(RotationTree tree, ExplorerServices services)
    {
        var root = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthPunishment, X = 100, Y = 140 });
        var chain = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = ChainOfTorment, ParentId = root.Id, DelayMs = 900 });
        var retribution = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, ParentId = chain.Id, DelayMs = 1_000 });
        var thunder = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = ThunderAndLightning, ParentId = retribution.Id, DelayMs = 402 });
        tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = Discharge, ParentId = thunder.Id, DelayMs = 540, LoopToId = retribution.Id, LoopCount = 2 });
        var condemnation = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = Condemnation, ParentId = root.Id, DelayMs = 600 });
        var fury = tree.Add(new RotationNode { Kind = RotationNodeKind.Add, SkillId = Fury, BuffKey = "Fury", ParentId = condemnation.Id, DurationMs = 2_000 });
        var after = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthsRetribution, ParentId = fury.Id, DelayMs = 1_000 });
        var looped = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthPunishment, ParentId = after.Id, DelayMs = 600 });
        (looped.LoopToId, looped.LoopCount) = (looped.Id, 20);
        var fragment = tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = EarthPunishment, X = 400, Y = 420 });
        tree.Add(new RotationNode { Kind = RotationNodeKind.Skill, SkillId = ThunderAndLightning, ParentId = fragment.Id, DelayMs = 400 });
        var settings = services.Settings;
        (settings.RotationExplorerBuffStarts, settings.RotationExplorerBuffEnds, settings.RotationExplorerDebuffStarts, settings.RotationExplorerDebuffEnds) =
            (true, true, true, true);
    }

    // The marks the plane shows (their Tag is their mark), and one by its window's key, start or end, and its link's child.
    private static List<Border> Marks(RotationExplorerWindow window) =>
        [.. window.Plane.Children.OfType<Border>().Where(static view => view.Classes.Contains("RotMark") && view.IsVisible)];

    private static Border Mark(RotationExplorerWindow window, string key, bool start, int? childId = null) =>
        Marks(window).Single(view => MarkOf(view) is var mark && mark.Key == key && mark.Start == start && (childId is null || mark.ChildId == childId));

    private static AuraMark MarkOf(Border view) => Assert.IsType<AuraMark>(view.Tag);

    // A child's place on the plane.
    private static Rect Box(Control control) => new(Canvas.GetLeft(control), Canvas.GetTop(control), control.Bounds.Width, control.Bounds.Height);

    // A control's middle in the window, where the mouse presses it.
    private static Point Middle(Window window, Control control) =>
        control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;

    // The middle of a node's or a mark's icon on the plane: the height of the link through it.
    private static Point IconMiddle(RotationExplorerWindow window, Border view)
    {
        var icon = view.GetVisualDescendants().OfType<SkillIcon>().Single();
        return icon.TranslatePoint(new Point(icon.Bounds.Width / 2, icon.Bounds.Height / 2), window.Plane)!.Value;
    }

    // Seconds as the explorer writes them: "4.1 s".
    private static string Seconds(double seconds, string format) => seconds.ToString(format, CultureInfo.CurrentCulture) + " s";

    // The explorer for a made-up Cleric (with this tree in its file), loaded and laid out.
    private static (RotationExplorerWindow Window, RotationExplorerViewModel Explorer) Open(ExplorerServices services, RotationTree? tree = null)
    {
        if (tree is not null)
            services.Write(new RotationExplorerFile { Characters = [new RotationCharacter { ServerId = Server, Character = "abcd", Class = CharacterClass.Cleric, Tree = tree }] });
        var window = services.Open(Me("Abcd"));
        var explorer = Loaded(window);
        window.UpdateLayout();
        return (window, explorer);
    }

    private static Border Row(Window window, int skillId) =>
        window.GetVisualDescendants().OfType<Border>().Single(row => row.Classes.Contains("PaletteRow") && row.DataContext is PaletteRow found && found.SkillId == skillId);

    // A node's view on the plane: its Tag is the node's id.
    private static Border View(RotationExplorerWindow window, int id) => window.Plane.Children.OfType<Border>().Single(view => Equals(view.Tag, id));

    // A node's edge label on the plane, or its back loop's label (RotLoopBack): its Tag is the node's view.
    private static Border Edge(RotationExplorerWindow window, int id, string kind = "RotEdge")
    {
        var view = View(window, id);
        return window.Plane.Children.OfType<Border>().Single(label => label.Classes.Contains(kind) && ReferenceEquals(label.Tag, view));
    }

    // The back loop editor's boxes, times back and delay back, and its buttons, from its list of targets.
    private static (TextBox Count, TextBox Delay, Button[] Buttons) Editor(ListBox targets)
    {
        var card = (Control)targets.Parent!;
        var boxes = card.GetVisualDescendants().OfType<TextBox>().ToArray();
        return (boxes[0], boxes[1], [.. card.GetVisualDescendants().OfType<Button>()]);
    }

    // The right button at a point of the window: a node's menu.
    private static void RightPress(Window window, Control target, Point at) =>
        target.RaiseEvent(new PointerPressedEventArgs(target, new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true), window, at, 0,
            new PointerPointProperties(RawInputModifiers.RightMouseButton, PointerUpdateKind.RightButtonPressed), KeyModifiers.None));

    // A node's centre in the window: its slot's (RotationLayout's), whose top band above the view holds the edge label, 6 px
    // above the view's middle (a grown view grows around that middle as much up as down).
    private static Point Centre(RotationExplorerWindow window, int id)
    {
        var view = View(window, id);
        return window.Plane.TranslatePoint(new Point(Canvas.GetLeft(view) + view.Width / 2, Canvas.GetTop(view) + view.Height / 2 - 6), window)!.Value;
    }

    private static string? Text(Border view, string line) => view.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Classes.Contains(line)).Text;

    // A palette row pressed, dragged to a point of the window and let go there.
    private static void DragTo(Window window, Control row, Point to) =>
        Drag(window, row, to - row.TranslatePoint(new Point(row.Bounds.Width / 2, row.Bounds.Height / 2), window)!.Value);

    // The left button at a point of the window, raised on the target as the mouse sends it.
    private static void Press(Window window, Control target, IPointer pointer, Point at) =>
        target.RaiseEvent(new PointerPressedEventArgs(target, pointer, window, at, 0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None));

    private static void Move(Window window, Control target, IPointer pointer, Point at) =>
        target.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, target, pointer, window, at, 1,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other), KeyModifiers.None));

    private static void Release(Window window, Control target, IPointer pointer, Point at) =>
        target.RaiseEvent(new PointerReleasedEventArgs(target, pointer, window, at, 2,
            new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased), KeyModifiers.None, MouseButton.Left));

    private static void KeyDown(Control target, Key key, KeyModifiers modifiers = KeyModifiers.None) =>
        target.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers });

    private static void KeyUp(Control target, Key key, KeyModifiers modifiers = KeyModifiers.None) =>
        target.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = key, KeyModifiers = modifiers });
}
