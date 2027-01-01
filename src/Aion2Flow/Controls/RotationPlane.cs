using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Cloris.Aion2Flow.Assets.Icons;
using Cloris.Aion2Flow.Presentation;
using Cloris.Aion2Flow.Services.Rotation;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;

namespace Cloris.Aion2Flow.Controls;

// The rotation explorer's plane (see RotationExplorerViewModel): its trees left to right, x is time after the root. Every
// child is placed at world + pan: the nodes (icon, numbers, the app's skill hover), the buff and debuff marks on their
// links, each skill node's delay on a label of its incoming link and its back loop's count and delay on a label under the
// views, the time ruler on top and the loop label over it; the 1-s grid, the links, the back loops (each one's leg down from
// its node sliding or stepping around the views in its way), the selected node's loop arc, a pressed mark's arrow to its
// source and a drag's ghost are one drawn layer under them.
// A zoom changes the time scale only, so hover texts and flyouts keep the window's UI scale. Its empty space takes presses
// and the wheel too (a background), and every press is handled, so none moves the window.
public sealed class RotationPlane : Canvas
{
    public static readonly StyledProperty<bool> IsFittedProperty = AvaloniaProperty.Register<RotationPlane, bool>(nameof(IsFitted));

    private const double MinScale = 0.002, MaxScale = 0.6, FirstScale = 0.2, RulerHeight = 18;    // px per ms: 2-600 px/s, 200 at first
    // A press that travels further is a drag.
    private const double Travel = 4;
    // The top of a node's slot (RotationLayout.BoxHeight) that holds its incoming link's label; its view is the rest.
    private const double EdgeBand = 12;
    // A back loop's corners; each loop into a target after the shallowest comes up ArrowStep px further left; a loop's run
    // breaks Jump px each side of another loop's leg it crosses; its leg down from its node slides or steps around a view it
    // would pass closer than Hug px, to Hug px beside it (a step right ArrowStep px further where another loop's leg is
    // there; a step left only where none is).
    private const double LoopCorner = 6, ArrowStep = 6, Jump = 3, Hug = 4;
    private static readonly IPen LinkPen = new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#B0C1D0"), 0.6), 1.5);
    private static readonly IPen FragmentPen = new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#B0C1D0"), 0.35), 1);
    private static readonly IPen PathPen = new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#F07C82")), 2.5);
    private static readonly IPen ArcPen = new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#F07C82")), 1.5, new ImmutableDashStyle([3, 3], 0));
    private static readonly ImmutableSolidColorBrush ArrowBrush = new(Color.Parse("#F07C82"));
    // Back loops in the group frame's buff blue, dashed unlike the links.
    private static readonly ImmutableSolidColorBrush LoopBrush = new(Color.Parse("#8FB8E8"));
    private static readonly IPen LoopPen = new ImmutablePen(LoopBrush, 1.5, new ImmutableDashStyle([4, 3], 0));
    // A pressed mark's arrow to its source, solid in the mark's colour: a buff's blue, a debuff's red.
    private static readonly IPen BuffArrowPen = new ImmutablePen(LoopBrush, 1.5), DebuffArrowPen = new ImmutablePen(ArrowBrush, 1.5);
    private readonly LinkLayer _links;
    private readonly PlaybackTimelineRulerView _ruler;
    private readonly TextBlock _loopText = new();
    private readonly Border _loopLabel;
    private readonly TextBlock _empty;
    private readonly Cursor _noCursor = new(StandardCursorType.No), _moveCursor = new(StandardCursorType.DragMove);
    private readonly Dictionary<int, NodeView> _views = [];
    // World px of each shown node (a folded branch has none), back loop and back loop's leg down from its node (LegOf), the
    // nodes grown to fit their numbers, the root's tree and the selected node's path.
    private Dictionary<int, PlacedNode> _placed = [];
    private Dictionary<int, PlacedLoop> _loops = [];
    private Dictionary<int, Point[]> _legs = [];
    private Dictionary<int, NodeSize> _sizes = [];
    // The back loops' labels as last placed, in world px (Fit's box takes them in).
    private readonly List<Rect> _labels = [];
    // The buff and debuff marks shown (the explorer's Marks) with a view each, laid out on their links as wide as their views,
    // and the one pressed last, whose arrow to its source shows until the next press elsewhere or Esc.
    private readonly Dictionary<AuraMark, MarkView> _marks = [];
    private EdgeMark[] _edgeMarks = [];
    private AuraMark? _pressed;
    private HashSet<int> _inRoot = [], _path = [];
    private (Point P0, Point P1, Point P2, Point P3, bool Lead)? _arc;
    private double _scale = FirstScale;
    // Where world (0, 0) is on the plane.
    private Vector _pan = new(40, 60);
    // While fitted: the view before the Fit, which Unfit puts back (a null pan: the pan the Fit left).
    private (double Scale, Vector? Pan)? _unfit;
    // While fitted: the box's width as last placed (PlaceOrFit fits again once it grows past the plane's sides); and the
    // selection and the node count the plane was last drawn with (a selection alone fits nothing again).
    private double _fitWidth;
    private (int? Selected, int Nodes) _drawn;
    private Gesture? _gesture;
    // A drag's ghost icon at the pointer, and the node under it: gold where it takes the drop, red where it can't.
    private (string? Icon, Point At)? _ghost;
    private (int? On, bool Refused) _drop;
    // The node whose branch the next Shift+Delete deletes; Delete went up since the last Shift+Delete (a held key's
    // repeats only arm it again).
    private int? _armed;
    private bool _deleteUp = true;
    // The tree shown: another one (the file read, another character) gets new views and, once laid out, a Fit.
    private RotationTree? _shown;
    private bool _fitPending;

    public RotationPlane()
    {
        Background = FightGraph.Surface;
        ClipToBounds = true;
        Focusable = true;
        Children.Add(_links = new LinkLayer(this) { IsHitTestVisible = false });
        Children.Add(_ruler = new PlaybackTimelineRulerView
        {
            IsHitTestVisible = false,
            ZIndex = 3,
            Height = RulerHeight,
            IsPlayheadVisible = false,
            TrackBrush = FightGraph.Surface,
            TickBrush = FightGraph.Muted,
            MinorTickBrush = FightGraph.Grid.Brush,
            Foreground = FightGraph.Muted,
            FontSize = 10,
            MajorTickLength = 5,
            MinorTickLength = 3,
        });
        // Over the ruler: grown nodes on the selected path lift the arc's apex under it.
        Children.Add(_loopLabel = new Border { Classes = { "RotLoopLabel" }, ZIndex = 4, IsVisible = false, Child = _loopText });
        Children.Add(_empty = new TextBlock
        {
            Classes = { "OverlayEmptyStateText" },
            IsHitTestVisible = false,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
        });
    }

    private enum GestureKind { Press, Pan, MoveNode }

    // Set by RotationExplorerWindow.Open: the plane is drawn anew whenever the explorer says so.
    public RotationExplorerViewModel? Explorer
    {
        get;
        set
        {
            if (field is not null)
                field.PlaneChanged -= Rebuild;
            field = value;
            if (value is not null)
                value.PlaneChanged += Rebuild;
            Rebuild();
        }
    }

    // The view is the last Fit's: the top bar's button reads "Unfit". A wheel zoom or a pan of yours ends it, tree edits
    // don't.
    public bool IsFitted
    {
        get => GetValue(IsFittedProperty);
        private set => SetValue(IsFittedProperty, value);
    }

    // F, Home and the top bar's button: the root's tree fitted into view, the view before it kept; fitted, that view comes
    // back. Every tree that comes in (open, another character) is fitted too, and its Unfit goes to the first scale with the
    // pan the Fit left, so the root stays where it stands.
    public void Fit()
    {
        if (_unfit is not { } before)
        {
            FitView((_scale, _pan));
            return;
        }

        (_scale, _pan) = (before.Scale, before.Pan ?? _pan);
        Fitted(null);
        Relayout();
    }

    // A palette skill dragged over the plane (RotationExplorerWindow's rows): its ghost at the pointer, the node under it
    // gold. The hovers stay shut meanwhile.
    public void Preview(PaletteRow row, Point at)
    {
        Tips(false);
        _ghost = (row.IconAssetName, at);
        ShowDrop(new Rect(Bounds.Size).Contains(at) ? NodeAt(at) : null, false);
        _links.InvalidateVisual();
    }

    // Let go at a point of the plane: onto a node, its last child; onto empty plane, a free node there (the root on an
    // empty plane); onto a mark or outside the plane, nothing.
    public void Drop(PaletteRow row, Point at)
    {
        Arm(null);
        if (Explorer is not { } explorer || !new Rect(Bounds.Size).Contains(at) || MarkAt(at) is not null)
            return;

        if (NodeAt(at) is { } parent)
            explorer.AddSkill(row.SkillId, parent, 0, 0);
        else
            explorer.AddSkill(row.SkillId, null, at.X - _pan.X, at.Y - _pan.Y);
    }

    // A click on a palette skill: after the selected node, else free in the middle of the view (the root on an empty plane).
    public void Append(PaletteRow row)
    {
        Arm(null);
        if (Explorer is { } explorer)
            explorer.AddSkill(row.SkillId, explorer.SelectedId, Bounds.Width / 2 - _pan.X, Bounds.Height / 2 - _pan.Y);
    }

    public void CancelPreview() => EndDrag();

    // The selected node's closing delay as typed in the loop label's box (0 ms or more); anything else changes nothing.
    internal void TypeClosingDelay(int id, string? text)
    {
        if (int.TryParse(text, NumberStyles.Integer | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var ms))
            Explorer?.SetClosingDelay(id, ms);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        (_links.Width, _links.Height) = (e.NewSize.Width, e.NewSize.Height);
        PlaceOrFit(again: false);
    }

    // A press handles itself and takes the focus (the keys). Left: on the loop label, its closing delay; on an edge label,
    // its node selected and its delay typed; on a back loop's label, its node selected and the loop's editor open; a double
    // click types a node's delay; a click selects (empty plane: nothing), a drag moves a node or pans. Middle: a pan. Right
    // on a node: its menu. Left or right on a buff or debuff mark: its arrow to its source, the selection kept and no drag
    // started; the right one with its menu. Any press disarms Shift+Delete; any but a left or right one on a mark takes the
    // arrow away.
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        e.Handled = true;
        Focus();
        Arm(null);
        var point = e.GetCurrentPoint(this);
        var (at, buttons) = (point.Position, point.Properties);
        var node = NodeAt(at);
        PressMark(buttons.IsMiddleButtonPressed ? null : MarkAt(at));
        if (_pressed is { } mark)
        {
            if (buttons.IsRightButtonPressed)
                ShowMenu(mark);
        }
        else if (buttons.IsLeftButtonPressed && _loopLabel.IsVisible && _loopLabel.Bounds.Contains(at))
        {
            EditClosingDelay();
        }
        else if (buttons.IsLeftButtonPressed && LabelAt(at) is { Tag: NodeView { Tag: int labelled } owner } label)
        {
            Explorer?.Select(labelled);
            if (label == owner.Edge)
                EditDelay(labelled);
            else
                EditLoop(labelled, label);
        }
        else if (buttons.IsRightButtonPressed)
        {
            if (node is { } clicked)
                ShowMenu(clicked);
        }
        else if (buttons.IsLeftButtonPressed && e.ClickCount == 2 && node is { } edited)
        {
            EditDelay(edited);
        }
        else if (buttons.IsLeftButtonPressed || buttons.IsMiddleButtonPressed)
        {
            Vector grab = node is { } hit ? at - Centre(hit) : default;
            e.Pointer.Capture(this);
            _gesture = new Gesture(buttons.IsMiddleButtonPressed ? GestureKind.Pan : GestureKind.Press, e.Pointer, at, node, grab, _pan);
        }
    }

    // Past 4 px a press becomes a pan (empty plane; it ends a Fit) or a node's move: the node under the pointer turns gold
    // where it would take the node with its branch, red with the No cursor where it can't (onto itself or into its own
    // branch); a mark takes no node (the No cursor).
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_gesture is not { } gesture || !ReferenceEquals(e.Pointer.Captured, this))
            return;

        var at = e.GetPosition(this);
        if (gesture.Kind == GestureKind.Press)
        {
            if (Math.Abs(at.X - gesture.Start.X) <= Travel && Math.Abs(at.Y - gesture.Start.Y) <= Travel)
                return;

            _gesture = gesture = gesture with { Kind = gesture.Node is null ? GestureKind.Pan : GestureKind.MoveNode };
        }

        Tips(false);
        if (gesture is not { Kind: GestureKind.MoveNode, Node: { } moved })
        {
            _pan = gesture.PanAtStart + (at - gesture.Start);
            Fitted(null);
            Place();
            return;
        }

        var target = new Rect(Bounds.Size).Contains(at) ? NodeAt(at) : null;
        var refused = target is { } on ? Explorer?.CanReparent(moved, on) != true : MarkAt(at) is not null;
        ShowDrop(target, refused);
        Cursor = refused ? _noCursor : _moveCursor;
        _ghost = (_views.GetValueOrDefault(moved)?.Icon.AssetName, at);
        _links.InvalidateVisual();
    }

    // A click selects its node (empty plane: none). A moved node goes under the node it's let go on with its branch
    // (refused there: nothing), or to empty plane without a parent where it was let go (a root takes its tree along);
    // on a mark or outside the plane nothing happens.
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_gesture is not { } gesture || Explorer is not { } explorer)
            return;

        _gesture = null;
        var at = e.GetPosition(this);
        if (gesture.Kind == GestureKind.Press)
        {
            explorer.Select(gesture.Node);
        }
        else if (gesture is { Kind: GestureKind.MoveNode, Node: { } moved } && new Rect(Bounds.Size).Contains(at) && MarkAt(at) is null)
        {
            if (NodeAt(at) is { } target)
                explorer.Reparent(moved, target);
            else
                explorer.Detach(moved, at.X - gesture.Grab.X - _pan.X, at.Y - gesture.Grab.Y - _pan.Y);
        }

        e.Pointer.Capture(null);
        EndDrag();
        e.Handled = true;
    }

    // Also Esc and alt-tab to the game.
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        EndDrag();
    }

    // The wheel zooms time around the time under the cursor, 1.25 times a notch; rows stay; it ends a Fit. Handled, so
    // nothing around scrolls (frames.md gotcha 12).
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        e.Handled = true;
        if (e.Delta.Y == 0)
            return;

        var (x, rootX) = (e.GetPosition(this).X, RootX());
        var time = (x - _pan.X - rootX) / _scale;
        _scale = Math.Clamp(_scale * Math.Pow(1.25, e.Delta.Y), MinScale, MaxScale);
        _pan = _pan.WithX(x - rootX - time * _scale);
        Fitted(null);
        Relayout();
    }

    // The selected node: ← → nudge its delay by 10 ms (100 with Shift, never below 0), Delete deletes it, Shift+Delete
    // asks once then deletes its branch (a second press, once Delete went up), Enter types its delay. Esc ends a drag,
    // else a pressed mark's arrow, else the selection; F and Home fit and unfit. Anything but the second Shift+Delete
    // disarms (Shift, Ctrl and Alt alone don't count).
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Explorer is not { Tree: { } tree } explorer
            || e.Key is Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt)
            return;

        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        var node = explorer.SelectedId is { } id ? tree.Find(id) : null;
        var armed = _armed;
        Arm(null);
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Escape when _gesture is { } gesture:
                gesture.Pointer.Capture(null);
                break;
            case Key.Escape when _pressed is not null:
                PressMark(null);
                break;
            case Key.Escape:
                explorer.Select(null);
                break;
            case Key.F or Key.Home:
                Fit();
                break;
            case Key.Left or Key.Right when node is not null:
                explorer.SetDelay(node.Id, node.DelayMs + (e.Key == Key.Left ? -1 : 1) * (shift ? 100 : 10));
                break;
            case Key.Delete when node is not null && shift:
                if (armed == node.Id && _deleteUp)
                    explorer.DeleteBranch(node.Id);
                else
                    Arm(node.Id);
                _deleteUp = false;
                break;
            case Key.Delete when node is not null:
                explorer.Delete(node.Id, _scale, _sizes, _edgeMarks);
                break;
            case Key.Enter when node is not null:
                EditDelay(node.Id);
                break;
            default:
                e.Handled = false;
                break;
        }
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (e.Key == Key.Delete)
            _deleteUp = true;
    }

    // The mark views with their looks and hovers (RotationExplorerViewModel.MarkLookOf) and widths, the node views by id with
    // their looks, classes and hovers (LookOf, TipOf), their edge and back loop labels, the loop label's text, each view's
    // size (laid out again where one changed), then every place. Runs on each change the explorer reports, a result every
    // 100 ms or so while it works.
    // ponytail: every view's look and hover anew each time (TipOf walks the node's path through the tree's list scans);
    // fine for the few dozen to hundred nodes a plane has, only the changed nodes if planes ever grow to many hundreds.
    internal void Rebuild()
    {
        var explorer = Explorer;
        var tree = explorer?.Tree;
        if (_armed is { } armed && (explorer?.SelectedId != armed || tree?.Find(armed) is null))
        {
            Arm(null);
            return;
        }

        // Another tree: none of the last one's views or sizes is kept (ids start at 1 in every tree), nor the last one's
        // Fit, and as pan and zoom aren't saved, it's fitted once it has nodes (DESIGN 5).
        if (!ReferenceEquals(tree, _shown))
        {
            foreach (var old in _views.Values)
                Children.RemoveAll([old, old.Edge, old.Loop]);
            _views.Clear();
            (_shown, _fitPending, _sizes) = (tree, tree is { Nodes.Count: > 0 }, []);
            Fitted(null);
        }

        // A view per mark while it's shown (one an edit moves is a new mark with a new view), laid out on its link as wide as
        // its view; one on a link that isn't shown (in a folded branch) is hidden, and its arrow goes with it.
        var marks = explorer?.Marks ?? [];
        foreach (var gone in _marks.Keys.Except(marks).ToList())
        {
            Children.Remove(_marks[gone]);
            _marks.Remove(gone);
        }

        _edgeMarks = new EdgeMark[marks.Count];
        for (var i = 0; i < marks.Count; i++)
        {
            var mark = marks[i];
            if (!_marks.TryGetValue(mark, out var view))
                Children.Add(_marks[mark] = view = new MarkView(mark));
            var (icon, left, tip) = explorer!.MarkLookOf(mark);
            view.Icon.AssetName = icon;
            Show(view.Left, left);
            ToolTip.SetTip(view, tip);
            view.Id = -1 - i;
            _edgeMarks[i] = new EdgeMark(view.Id, mark.ParentId, mark.ChildId, mark.T, view.Resize());
        }

        Layout();
        foreach (var view in _marks.Values)
            view.IsVisible = _placed.ContainsKey(view.Id);
        if (_pressed is { } pressed && _marks.GetValueOrDefault(pressed)?.IsVisible != true)
            _pressed = null;
        foreach (var gone in _views.Keys.Where(id => !_placed.ContainsKey(id)).ToList())
        {
            Children.RemoveAll([_views[gone], _views[gone].Edge, _views[gone].Loop]);
            _views.Remove(gone);
        }

        var selected = explorer?.SelectedId;
        _inRoot = tree?.RootId is { } root ? [.. tree.Branch(root).Select(static node => node.Id)] : [];
        _path = tree is not null && selected is { } chosen ? [.. tree.Path(chosen).Select(static node => node.Id)] : [];
        HashSet<int> branch = tree is not null && _armed is { } doomed ? [.. tree.Branch(doomed).Select(static node => node.Id)] : [];
        var skips = Skips();
        Dictionary<int, NodeSize> sizes = [];
        foreach (var node in tree?.Nodes ?? [])
        {
            if (!_placed.ContainsKey(node.Id))
                continue;

            if (!_views.TryGetValue(node.Id, out var view))
            {
                _views[node.Id] = view = new NodeView(node.Id);
                Children.AddRange([view, view.Edge, view.Loop]);
            }

            var look = explorer!.LookOf(node.Id);
            view.Icon.AssetName = look.Icon;
            // A skill node with a parent: its delay on its incoming link, orange where its timing warns ("!"), red on the
            // selected path, faded in a fragment.
            view.ParentId = look.Delay.Length > 0 ? node.ParentId : null;
            view.Edge.IsVisible = view.ParentId is not null;
            view.Delay.Text = "+" + look.Delay;
            view.Edge.Classes.Set("warn", look.Warning);
            view.Edge.Classes.Set("onPath", _path.Contains(node.Id));
            view.Edge.Classes.Set("free", look.Free);
            ToolTip.SetTip(view.Edge, explorer.DelayTipOf(node.Id));
            // A skill node's back loop (one the tree keeps goes to a node above it, so to a shown one): "×3 · +540 ms" on its
            // run, faded in a fragment.
            view.Loop.IsVisible = node.LoopToId is not null;
            if (node.LoopToId is { } to && tree!.Find(to) is { } target)
            {
                view.LoopText.Text = string.Format(CultureInfo.CurrentCulture, explorer.Localization["RotationExplorer_LoopBackLabel"], node.LoopCount,
                    node.LoopDelay(target).ToString("N0", CultureInfo.CurrentCulture));
                view.Loop.Classes.Set("free", look.Free);
                ToolTip.SetTip(view.Loop, explorer.LoopTipOf(node.Id));
            }

            // A mark (an Add or Remove node) shows its duration and no value lines.
            view.Dps.Text = node.Kind == RotationNodeKind.Skill ? look.Dps : look.Duration;
            view.Damage.Text = node.Kind == RotationNodeKind.Skill ? look.Damage : null;
            view.Luck.IsVisible = look.Luck;
            Show(view.Badge, (look.NotModelled ? "?" : "") + (look.Warning ? "!" : ""));
            Show(view.Skip, skips.GetValueOrDefault(node.Id));
            if (SizeOf(view, node.Kind == RotationNodeKind.Skill) is { } size)
                sizes[node.Id] = size;
            view.Classes.Set("root", node.Id == tree!.RootId);
            view.Classes.Set("selected", node.Id == selected);
            view.Classes.Set("onPath", _path.Contains(node.Id));
            view.Classes.Set("free", look.Free);
            view.Classes.Set("skipped", look.Skipped);
            view.Classes.Set("invalid", look.Invalid);
            view.Classes.Set("armed", branch.Contains(node.Id));
            view.Classes.Set("dropTarget", node.Id == _drop.On && !_drop.Refused);
            view.Classes.Set("dropRefused", node.Id == _drop.On && _drop.Refused);
            ToolTip.SetTip(view, explorer.TipOf(node.Id));
        }

        // The sizes follow the numbers shown: laid out again where one changed (a zoom keeps them).
        if (sizes.Count != _sizes.Count || sizes.Any(pair => _sizes.GetValueOrDefault(pair.Key) != pair.Value))
        {
            _sizes = sizes;
            Layout();
        }

        foreach (var (id, view) in _views)
            view.Resize(_placed[id]);

        if (selected is { } looped && _inRoot.Contains(looped))
        {
            var ms = explorer!.ClosingDelayOf(looped).ToString("N0", CultureInfo.CurrentCulture);
            _loopText.Text = $"↺ +{ms} ms";
            ToolTip.SetTip(_loopLabel, string.Format(CultureInfo.CurrentCulture, explorer.Localization["RotationExplorer_TipCloseDelay"], ms));
        }

        _empty.Text = explorer?.Localization["RotationExplorer_Empty"];
        _empty.IsVisible = tree is { Nodes.Count: 0 };
        // A selection alone (the node count kept: a palette add selects its new node) fits nothing again.
        (int? Selected, int Nodes) drawn = (selected, tree?.Nodes.Count ?? 0);
        PlaceOrFit(again: drawn.Selected == _drawn.Selected || drawn.Nodes != _drawn.Nodes);
        _drawn = drawn;
    }

    // A new tree's Fit once the plane has its size (the file can come in before the first layout), else every place. Fitted,
    // a box grown since the last place that sticks out of the plane's sides (an edit, marks switched on or worked out after
    // an edit, numbers come in) is fitted again, the view before the first Fit kept for Unfit; never during a press or a
    // drag, and not without again: a resize, or a selection alone, whose skip counts can grow nodes, as a click must leave
    // every node where it was (a double click types a delay). A box the Fit couldn't get in fits again only as it grows.
    private void PlaceOrFit(bool again)
    {
        if (_fitPending && Bounds.Width > 0)
        {
            _fitPending = false;
            FitView((FirstScale, null));
            return;
        }

        Place();
        if (_unfit is not { } before || _gesture is not null || _ghost is not null || _placed.Count == 0)
            return;

        var box = Box();
        if (again && box.Width > _fitWidth + 0.5 && (box.Left + _pan.X < 0 || box.Right + _pan.X > Bounds.Width))
            FitView(before);
        else
            _fitWidth = box.Width;
    }

    // The largest time scale, not above the first (the root tree's span and 2 s into the plane's width), at which all Box()
    // holds fits 40 px from the left and 10 px from the right: a bisection, as node and mark widths, gaps and labels don't
    // shrink with the scale and nodes pushed against each other not at all. Where none fits (nodes pushed apart by their
    // widths, a fragment far off), the largest at which the width stops shrinking (within 1 px of the smallest scale's),
    // the box's left side in view (the root's, but for a fragment or a loop label left of it). Then everything moved into
    // view under the ruler; before: the view Unfit puts back.
    // ponytail: a whole layout per step: one where the first scale fits, three where it is pushed already, thirteen
    // otherwise (~1-2 ms each at 500 nodes); the loop labels worked out without Place if Fits ever show up in a profile.
    private void FitView((double Scale, Vector? Pan) before)
    {
        if (Bounds.Width <= 0 || _placed.Count == 0)
            return;

        double WidthAt(double scale)
        {
            _scale = scale;
            Relayout();
            return Box().Width;
        }

        var span = _inRoot.Select(id => _placed.TryGetValue(id, out var node) ? node.T : 0).DefaultIfEmpty().Max();
        var first = Math.Clamp((Bounds.Width - 120) / (span + 2_000), MinScale, MaxScale);
        var room = Bounds.Width - 50;
        var width = WidthAt(first);
        if (width > room)
        {
            room = Math.Max(room, WidthAt(MinScale) + 1);
            var (fits, over) = (MinScale, first);
            if (width > room)
            {
                for (var step = 0; step < 10; step++)
                {
                    var middle = Math.Sqrt(fits * over);
                    (fits, over) = WidthAt(middle) <= room ? (middle, over) : (fits, middle);
                }
            }
            else
            {
                fits = first;                              // pushed already at the first scale
            }

            WidthAt(fits);
        }

        var box = Box();
        (_pan, _fitWidth) = (new Vector(40 - box.X, RulerHeight + 30 - box.Y), box.Width);
        Fitted(before);
        Place();
    }

    // Fitted with the view before it, or no longer (null: a zoom or pan of yours, another tree, the Unfit).
    private void Fitted((double Scale, Vector? Pan)? before) => (_unfit, IsFitted) = (before, before is not null);

    private void Relayout()
    {
        Layout();
        Place();
    }

    // The nodes, the marks and the back loops at the scale and the sizes, then each back loop's leg down from its node (Leg)
    // around the views shown, in world px and the highest first: every node's (a fragment's too), its slot under the band of
    // its edge label, and every mark's as drawn at MarkTop, its icon and the time left under it in its 1 px frame and 1 px
    // gap. The legs go the shallowest run first, so a deeper one that would step into a column a shallower one took goes on
    // right of it.
    private void Layout()
    {
        var placement = Explorer?.Tree is { } tree ? RotationLayout.Place(tree.Nodes, _scale, _sizes, _edgeMarks) : null;
        (_placed, _loops, _legs) = (placement?.Nodes ?? [], placement?.Loops ?? [], []);
        var views = _placed.Where(static pair => pair.Key >= 0).Select(static pair => (Id: pair.Key, Box: Slot(pair.Value).Deflate(new Thickness(0, EdgeBand, 0, 0))))
            .Concat(_marks.Values.Where(view => _placed.ContainsKey(view.Id)).Select(view => (view.Id, Box: new Rect(_placed[view.Id].X - view.Width / 2, MarkTop(view.Mark),
                view.Width, RotationLayout.MarkSide + 4 + view.Left.DesiredSize.Height))))
            .OrderBy(static view => view.Box.Top).ToList();
        foreach (var id in _loops.Keys.OrderBy(id => _loops[id].Depth))
            _legs[id] = Leg(id, views);
    }

    // Every child where world + pan puts it: the nodes under the band of their slot, the marks on their links, each edge
    // label in the band after the last mark on its link (EdgeX), each back loop's label at its lane's depth (LoopLabel), the
    // loop label on its arc's apex, the ruler from t = 0 (or the left edge, its viewport never below 0), the empty plane's
    // text; then the layer is drawn anew.
    private void Place()
    {
        foreach (var view in _marks.Values)
        {
            if (!_placed.TryGetValue(view.Id, out var mark))
                continue;

            Canvas.SetLeft(view, _pan.X + mark.X - mark.Width / 2);
            Canvas.SetTop(view, _pan.Y + MarkTop(view.Mark));
        }

        foreach (var (id, view) in _views)
        {
            var node = _placed[id];
            Canvas.SetLeft(view, _pan.X + node.X - node.Width / 2);
            Canvas.SetTop(view, _pan.Y + ViewTop(node));
            if (view.ParentId is { } parentId)
            {
                view.Edge.Measure(Size.Infinity);
                var width = view.Edge.DesiredSize.Width;
                Canvas.SetLeft(view.Edge, _pan.X + EdgeX(Before(id, parentId), node, width) - width / 2);
                Canvas.SetTop(view.Edge, _pan.Y + node.Top);
            }
        }

        _labels.Clear();
        foreach (var (id, view) in _views)
        {
            if (!view.Loop.IsVisible || !_loops.ContainsKey(id))
                continue;

            view.Loop.Measure(Size.Infinity);
            var label = LoopLabel(id, view.Loop.DesiredSize, _labels);
            _labels.Add(label);
            Canvas.SetLeft(view.Loop, _pan.X + label.X);
            Canvas.SetTop(view.Loop, _pan.Y + label.Y);
        }

        _arc = Arc();
        _loopLabel.IsVisible = _arc is not null;
        if (_arc is { } arc)
        {
            _loopLabel.Measure(Size.Infinity);
            var size = _loopLabel.DesiredSize;
            Canvas.SetLeft(_loopLabel, _pan.X + (arc.P0.X + 3 * (arc.P1.X + arc.P2.X) + arc.P3.X) / 8 - size.Width / 2);
            Canvas.SetTop(_loopLabel, _pan.Y + (arc.P0.Y + 3 * (arc.P1.Y + arc.P2.Y) + arc.P3.Y) / 8 - size.Height / 2);
        }

        var zero = _pan.X + RootX();
        var left = Math.Max(0, zero);
        _ruler.IsVisible = Explorer?.Tree?.RootId is not null && Bounds.Width > left && TellsTheTime();
        if (_ruler.IsVisible)
        {
            Canvas.SetLeft(_ruler, left);
            _ruler.Width = Bounds.Width - left;
            _ruler.Viewport = new PlaybackTimelineViewport((left - zero) / _scale, (Bounds.Width - zero) / _scale);
        }

        _empty.Width = Math.Max(0, Bounds.Width - 40);
        Canvas.SetLeft(_empty, 20);
        Canvas.SetTop(_empty, Bounds.Height / 2 - 10);
        _links.InvalidateVisual();
    }

    // The selected node's loop when it's in the root's tree, in world px: straight up from the top of its view through the
    // band of its edge label (Lead), over the tree with its middle 24 px above the highest slot, edge labels included, and
    // straight down through the root's band into the top of its view, through neither. On the root itself, a small loop over
    // it from its icon's right to its left, as high. The curve's middle, where the loop label sits, is at that height: its
    // control points are put where they bring it there, as a deeper node would otherwise pull it into the rows above.
    private (Point P0, Point P1, Point P2, Point P3, bool Lead)? Arc()
    {
        if (Explorer is not { SelectedId: { } id, Tree.RootId: { } rootId } || !_inRoot.Contains(id)
            || !_placed.TryGetValue(id, out var node) || !_placed.TryGetValue(rootId, out var root))
            return null;

        var top = _inRoot.Where(_placed.ContainsKey).Min(shown => _placed[shown].Top) - 24;
        var lead = id != rootId;
        var (from, to) = lead
            ? (new Point(node.X, node.Top), new Point(root.X, root.Top))
            : (new Point(root.X + root.Width / 2, IconY(root)), new Point(root.X - root.Width / 2, IconY(root)));
        var over = (8 * top - from.Y - to.Y) / 6;
        return lead
            ? (from, new Point(node.X, over), new Point(root.X, over), to, true)
            : (from, new Point(from.X + 40, over), new Point(to.X - 40, over), to, false);
    }

    // Under the nodes, in world px: the root tree's 1-s grid, the links (one geometry per look: normal, the selected path,
    // fragments) through the marks on them, and a leaf's straight on through its marks after it, the back loops (a
    // fragment's faded), the loop arc with its arrowhead into the root, a pressed mark's arrow into its source, a moved
    // node's line to the pointer; then a drag's ghost. No text here (labels are children), so no clip is pushed before any
    // (PingGraph's note).
    private void DrawLinks(DrawingContext context)
    {
        if (Explorer?.Tree is not { } tree)
            return;

        using (context.PushTransform(Matrix.CreateTranslation(_pan.X, _pan.Y)))
        {
            // The grid while a second is 6 px wide at least: further out (the floor is 2 px/s) its lines would grey the plane.
            var second = 1_000 * _scale;
            if (_ruler.IsVisible && second >= 6 && tree.RootId is { } rootId && _placed.TryGetValue(rootId, out var root))
            {
                for (var x = root.X + Math.Max(0, Math.Ceiling((-_pan.X - root.X) / second)) * second; x + _pan.X <= Bounds.Width; x += second)
                    context.DrawLine(FightGraph.Grid, new Point(x, RulerHeight - _pan.Y), new Point(x, Bounds.Height - _pan.Y));
            }

            StreamGeometry normal = new(), onPath = new(), fragments = new();
            using (var normalFigures = normal.Open())
            using (var pathFigures = onPath.Open())
            using (var fragmentFigures = fragments.Open())
            {
                foreach (var node in tree.Nodes)
                {
                    if (node.ParentId is { } parentId && _placed.TryGetValue(node.Id, out var child) && _placed.TryGetValue(parentId, out var parent))
                        AddLink(_path.Contains(node.Id) ? pathFigures : _inRoot.Contains(node.Id) ? normalFigures : fragmentFigures, parent, child);
                }

                // A leaf's marks after it: straight on from it through them, in the normal look (only the root's tree has
                // marks, and the selected path ends at the leaf, before them).
                foreach (var after in _edgeMarks.Where(mark => mark.ChildId is null && _placed.ContainsKey(mark.Id)).GroupBy(static mark => mark.ParentId))
                {
                    var leaf = _placed[after.Key];
                    normalFigures.BeginFigure(new Point(leaf.X + leaf.Width / 2, IconY(leaf)), false);
                    normalFigures.LineTo(new Point(after.Max(mark => _placed[mark.Id].X - _placed[mark.Id].Width / 2), IconY(leaf)));
                    normalFigures.EndFigure(false);
                }
            }

            context.DrawGeometry(null, FragmentPen, fragments);
            context.DrawGeometry(null, LinkPen, normal);
            context.DrawGeometry(null, PathPen, onPath);
            // Each back loop broken where another one's leg crosses its run (a line jump), so that no two read as one.
            foreach (var id in _loops.Keys)
            {
                using (context.PushOpacity(_inRoot.Contains(id) ? 1 : 0.45))
                    DrawLoop(context, _legs[id], LoopOf(id).To, JumpsOf(id));
            }

            if (_arc is { } arc)
                DrawArc(context, arc);
            if (Pressed() is { } arrow)
            {
                var curve = new StreamGeometry();
                using (var figure = curve.Open())
                {
                    figure.BeginFigure(arrow.P0, false);
                    figure.CubicBezierTo(arrow.P1, arrow.P2, arrow.P3);
                    figure.EndFigure(false);
                }

                context.DrawGeometry(null, arrow.Buff ? BuffArrowPen : DebuffArrowPen, curve);
                Arrow(context, arrow.Buff ? LoopBrush : ArrowBrush, arrow.P3, arrow.P2);
            }

            if (_gesture is { Kind: GestureKind.MoveNode, Node: { } moved } && _ghost is { } pointer && _placed.TryGetValue(moved, out var from))
                context.DrawLine(FightGraph.HoverPen, new Point(from.X, IconY(from)), pointer.At - _pan);
        }

        if (_ghost is { } ghost && DisplayIconCache.ResolveSkillIcon(ghost.Icon) is { } icon)
        {
            using (context.PushOpacity(0.6))
                context.DrawImage(icon, new Rect(ghost.At.X - 16, ghost.At.Y - 16, 32, 32));
        }
    }

    // A link from the parent's icon to the child's: an S-bend in the free space after the parent (RotationLayout's Bend,
    // which ends before the first mark on the parent's links), then straight along the child's row through its marks.
    private static void AddLink(StreamGeometryContext figures, PlacedNode parent, PlacedNode child)
    {
        var (from, y) = (new Point(parent.X + parent.Width / 2, IconY(parent)), IconY(child));
        var middle = from.X + parent.Bend / 2;
        figures.BeginFigure(from, false);
        figures.CubicBezierTo(new Point(middle, from.Y), new Point(middle, y), new Point(from.X + parent.Bend, y));
        figures.LineTo(new Point(child.X - child.Width / 2, y));
        figures.EndFigure(false);
    }

    // Where a link's label is centred, in world px: for a child on another row on the straight run after the S-bend where
    // that run has room for it (its width and 4 px each side), else midway between the parent's right edge and the child's
    // left edge. Where the child's band runs beside the parent's view, the label keeps 4 px right of the parent, as it
    // would hide the end of the parent's DPS or its skip counts: a branch's lower child stands half a row down, and a grown
    // parent's view reaches up into the band.
    private static double EdgeX(PlacedNode parent, PlacedNode child, double width)
    {
        var (from, to) = (parent.X + parent.Width / 2, child.X - child.Width / 2);
        var centre = child.Y != parent.Y && to - (from + parent.Bend) >= width + 8 ? (from + parent.Bend + to) / 2 : (from + to) / 2;
        return child.Top > parent.Top ? Math.Max(centre, from + 4 + width / 2) : centre;
    }

    // What stands before a node on its incoming link, the run its edge label keeps to: the last mark there, else its parent.
    // ponytail: every mark scanned for every node at every place (a pan's move too); fine for the dozens of marks a plane
    // has, a last mark per link kept with the layout if they ever run into the thousands.
    private PlacedNode Before(int id, int parentId) =>
        _edgeMarks.Where(mark => mark.ChildId == id && _placed.ContainsKey(mark.Id)).Select(mark => _placed[mark.Id]).Append(_placed[parentId])
            .MaxBy(static thing => thing.X);

    // A node's view in world px: its top, under the band of its slot that holds its edge label, and its bottom, the slot's
    // (a grown node's reach further, by half its growth each).
    private static double ViewTop(PlacedNode node) => node.Top + EdgeBand;

    private static double ViewBottom(PlacedNode node) => node.Bottom;

    // Where a node's icon (its Side: 32 px for a skill node, 20 for an Add or Remove node, more where it grew) has its centre
    // in world px, the lines' height, which growing keeps: under the view's 1 px border and 1 px padding (the window's
    // RotNode style).
    private static double IconY(PlacedNode node) => ViewTop(node) + 2 + node.Side / 2;

    // A mark's view top in world px: its icon centred on the height of the link it sits on, its edge's child's (a leaf's
    // mark after it: the leaf's), under its 1 px frame and 1 px gap.
    private double MarkTop(AuraMark mark) => IconY(_placed[mark.ChildId ?? mark.ParentId]) - RotationLayout.MarkSide / 2 - 2;

    // The dashed loop arc with its straight lead through the bands (none on the root's own loop), and a filled arrowhead
    // where it enters the root.
    private static void DrawArc(DrawingContext context, (Point P0, Point P1, Point P2, Point P3, bool Lead) arc)
    {
        var lead = new Vector(0, arc.Lead ? EdgeBand : 0);
        var curve = new StreamGeometry();
        using (var figure = curve.Open())
        {
            figure.BeginFigure(arc.P0 + lead, false);
            figure.LineTo(arc.P0);
            figure.CubicBezierTo(arc.P1, arc.P2, arc.P3);
            figure.LineTo(arc.P3 + lead);
            figure.EndFigure(false);
        }

        context.DrawGeometry(null, ArcPen, curve);
        Arrow(context, ArrowBrush, arc.P3 + lead, arc.Lead ? arc.P3 : arc.P2);
    }

    // The pressed mark's arrow to its source (the node whose cast or Add opened its window) in world px: from the top of the
    // mark's view up and over into the top of the source's view, the curve's middle 24 px above the higher of the two and of
    // the slots of the root's tree between them (the loop arc's control points), so it passes over the rows in between; a
    // buff's or a debuff's. Null while none is pressed or either isn't shown.
    private (Point P0, Point P1, Point P2, Point P3, bool Buff)? Pressed()
    {
        if (_pressed is not { } mark || !_marks.TryGetValue(mark, out var view) || !_placed.TryGetValue(view.Id, out var placed)
            || !_placed.TryGetValue(mark.SourceId, out var source))
            return null;

        var (from, to) = (new Point(placed.X, MarkTop(mark)), new Point(source.X, ViewTop(source)));
        var (left, right) = (Math.Min(from.X, to.X), Math.Max(from.X, to.X));
        var top = _placed.Where(pair => (pair.Key < 0 || _inRoot.Contains(pair.Key)) && pair.Value.X + pair.Value.Width / 2 >= left && pair.Value.X - pair.Value.Width / 2 <= right)
            .Select(static pair => pair.Value.Top).Append(Math.Min(from.Y, to.Y)).Min() - 24;
        var over = (8 * top - from.Y - to.Y) / 6;
        return (from, new Point(from.X, over), new Point(to.X, over), to, mark.Side == AuraSide.Owner);
    }

    // The pressed mark's arrow, where it leaves the mark, its curve's middle and its tip, in the plane's px (for the tests).
    internal (Point From, Point Middle, Point To)? SourceArrow() => Pressed() is { } arrow
        ? (arrow.P0 + _pan, new Point((arrow.P0.X + 3 * (arrow.P1.X + arrow.P2.X) + arrow.P3.X) / 8, (arrow.P0.Y + 3 * (arrow.P1.Y + arrow.P2.Y) + arrow.P3.Y) / 8) + _pan,
            arrow.P3 + _pan)
        : null;

    // Where world (0, 0) is on the plane (for the tests, which read LoopOf's and LegOf's world px).
    internal Vector Pan => _pan;

    // A node's back loop in world px, as laid out (RotationLayout): where its leg down from its node leaves the bottom of its
    // view right of the centre unless it slides (the leg itself is LegOf's), where it comes up into the bottom of its
    // target's view left of the centre, ArrowStep px further left for each loop into the target that runs shallower, and its
    // run's depth, its lane's under the lowest row it reaches; so no two loops share a leg or an arrowhead, and a self loop
    // is no other case.
    internal (Point From, Point To, double Low) LoopOf(int id)
    {
        var (node, loop) = (_placed[id], _loops[id]);
        var target = _placed[loop.To];
        return (new Point(node.X + node.Width / 4, ViewBottom(node)), new Point(target.X - target.Width / 4 - ArrowStep * loop.Rank, ViewBottom(target)), loop.Depth);
    }

    // A back loop's leg down from its node in world px, as last laid out (Leg): where it starts (From, or where it slid to on
    // its node's view bottom), each turn of its steps, and its last column at Low, where its run turns; one that steps around
    // nothing is [start, (start.X, Low)].
    internal Point[] LegOf(int id) => _legs[id];

    // A back loop's leg down from its node in world px: straight down from LoopOf's From to its run, but around each view
    // other than its node's that stands less than Hug px beside it on what is left of the drop. First it may slide along its
    // node's view bottom within the node's right half (loops come up left of a node's centre), never closer to its leg up
    // than the run's two corners and 2 px: to Hug px beside the first view in its way where that lies in the half (the side
    // nearer From where both do) and no other loop's leg runs within 2 px of it on the drop. A view in its way after that:
    // it comes down to 6 px above it (a node's: the middle of the band of its slot that holds its edge label, so in that
    // view's row and never in a gap between rows, where the runs and their labels are; never back up), steps to Hug px
    // beside it and goes on down there (a staircase). The side: left after a step left (left of a view the run turns away
    // from it, not under it), right again on the height of a step right (a step back there would fold the leg onto itself),
    // else the side nearer the leg (left where it is left of the view's centre). Left only where no other loop's leg is
    // within 1 px and the column keeps the run's two corners and 2 px to the leg up; else right, ArrowStep px further for
    // each other loop's leg already there on the rest of the drop (so no two share a column, and a deeper loop goes down
    // right of a shallower one, past its run's corner). views: by their tops.
    // ponytail: at most 8 steps, then straight down through what is left; every view scanned per step, fine for the few loops
    // and the few hundred views a plane has, the views by x if planes ever grow to thousands.
    private Point[] Leg(int id, List<(int Id, Rect Box)> views)
    {
        var ((from, to, low), node) = (LoopOf(id), _placed[id]);
        var (x, y) = (from.X, from.Y);
        var least = to.X + 2 * LoopCorner + 2;
        int InTheWay() => views.FindIndex(view => view.Id != id && view.Box.Left - Hug < x && x < view.Box.Right + Hug && view.Box.Top < low && view.Box.Bottom > y);
        bool Taken(double column, double within) => LegsThrough(id, y, low).Any(other => Math.Abs(other - column) < within);
        var first = InTheWay();
        if (first >= 0)
        {
            var box = views[first].Box;
            x = new[] { box.Left - Hug, box.Right + Hug }.Where(side => side >= Math.Max(node.X, least) && side <= node.X + node.Width / 2 - Hug)
                .OrderBy(side => Math.Abs(side - from.X)).Take(1).FirstOrDefault(side => !Taken(side, 2), x);
        }

        // The way of the last step: -1 left, 1 right, 0 none yet.
        var way = 0;
        List<Point> leg = [new(x, y)];
        for (var steps = 0; steps < 8; steps++)
        {
            var at = InTheWay();
            if (at < 0)
                break;

            var box = views[at].Box;
            var leftward = way < 0 || x < box.Center.X && (way == 0 || box.Top - EdgeBand / 2 > y);
            y = Math.Max(y, box.Top - EdgeBand / 2);
            leg.Add(new Point(x, y));
            var (left, right) = (box.Left - Hug, box.Right + Hug);
            while (Taken(right, 1))
                right += ArrowStep;
            (x, way) = leftward && left >= least && !Taken(left, 1) ? (left, -1) : (right, 1);
            leg.Add(new Point(x, y));
        }

        leg.Add(new Point(x, low));
        return [.. leg];
    }

    // Where a back loop's run breaks, in world px: the x of the other loops' legs that cross it between its corners (its leg
    // down's last column and its leg up).
    internal IEnumerable<double> JumpsOf(int id)
    {
        var (_, to, low) = LoopOf(id);
        return LegsThrough(id, low, low).Where(x => x - Jump > to.X + LoopCorner && x + Jump < _legs[id][^1].X - LoopCorner);
    }

    // The x of the other loops' legs that pass through a band of depths, in world px: each vertical piece of a leg down from
    // a node (a stepped one has one per column, each with its own top and bottom; while Layout works them out, those done)
    // and each leg up into a target.
    private IEnumerable<double> LegsThrough(int id, double top, double bottom) =>
        _loops.Keys.Where(other => other != id).SelectMany(other =>
        {
            var (_, to, low) = LoopOf(other);
            return (_legs.GetValueOrDefault(other) ?? []).Chunk(2).Append([to, new Point(to.X, low)]);
        }).Where(leg => leg[0].Y < bottom && leg[1].Y > top).Select(static leg => leg[0].X);

    // A back loop's label in world px at its lane's depth: next to where its run turns down into the leg to its node, the
    // leg's last column (centred on a run shorter than it), else slid left on its run past the other loops' legs there, else
    // right of that column, else left of its leg up (a leg that steps around a node comes down just beside it, where a self
    // loop's label hangs). A loop whose leg passed its last view on its right (its last step went right; with no step, its
    // slide) tries right of that column first, as left of it the label would hang under that view, where that view's own
    // loop label goes; but not where a view stands over that spot within 40 px (the lanes under a row) and none over the
    // first, as it would then hang under that one instead. The first that covers no other loop's leg (one hid where a leg
    // crosses the run, and an outgoing loop and one coming up then read as one), no slot and no label placed before it;
    // where none is free, the first tried. So no other loop's leg stands between a label and its run.
    // ponytail: every other loop's legs and every slot per label at every place (a pan's move too); fine for the few loops a
    // plane has, the legs and slots by x if loops ever run into the hundreds.
    private Rect LoopLabel(int id, Size size, List<Rect> taken)
    {
        var ((from, into, low), leg) = (LoopOf(id), _legs[id]);
        var corner = leg[^1].X;
        var legs = LegsThrough(id, low - size.Height / 2, low + size.Height / 2).ToList();
        var right = Math.Max((corner + into.X) / 2 + size.Width / 2, corner - LoopCorner - 2);
        var spots = legs.Where(x => x < right + Jump).OrderDescending().Select(x => x - Jump - 1).Where(edge => edge - size.Width >= into.X + LoopCorner).Prepend(right)
            .Select(edge => edge - size.Width).Append(corner + Jump + 1).Append(into.X - Jump - 1 - size.Width)
            .Select(left => new Rect(left, low - size.Height / 2, size.Width, size.Height)).ToList();
        bool Hangs(Rect spot) => _placed.Values.Any(thing => Slot(thing).Intersects(new Rect(spot.X, spot.Y - 40, spot.Width, 40)));
        if (corner > (leg.Length > 2 ? leg[^3].X : from.X) && (!Hangs(spots[^2]) || Hangs(spots[0])))
            spots.Insert(0, spots[^2]);
        return spots.FirstOrDefault(spot => !legs.Exists(x => x > spot.Left - Jump && x < spot.Right + Jump) && !taken.Exists(spot.Intersects)
            && !_placed.Values.Any(thing => Slot(thing).Intersects(spot)), spots[0]);
    }

    // A back loop dashed in blue with round corners: its leg down from its node through the turns of its steps (LegOf), its
    // run broken Jump px each side of the legs at jumps, and its leg up to a filled arrowhead into its target. A turn is as
    // round as the loop's corners, less where a piece next to it is shorter (half of it at most).
    private static void DrawLoop(DrawingContext context, Point[] leg, Point to, IEnumerable<double> jumps)
    {
        // The unit step from a point toward another on its row or column (none toward itself).
        static Vector Toward(Point a, Point b) => new(Math.Sign(b.X - a.X), Math.Sign(b.Y - a.Y));
        var (corner, low) = (leg[^1].X, leg[^1].Y);
        var line = new StreamGeometry();
        using (var figure = line.Open())
        {
            figure.BeginFigure(leg[0], false);
            for (var i = 1; i < leg.Length - 1; i++)
            {
                var (before, turn, after) = (leg[i - 1], leg[i], leg[i + 1]);
                var round = Math.Min(LoopCorner, Math.Min(Point.Distance(before, turn), Point.Distance(turn, after)) / 2);
                figure.LineTo(turn + Toward(turn, before) * round);
                figure.QuadraticBezierTo(turn, turn + Toward(turn, after) * round);
            }

            var bend = Math.Min(LoopCorner, (low - leg[^2].Y) / 2);
            figure.LineTo(new Point(corner, low - bend));
            figure.QuadraticBezierTo(new Point(corner, low), new Point(corner - bend, low));
            var at = corner - bend;
            foreach (var x in jumps.OrderDescending())
            {
                if (x + Jump < at)
                    figure.LineTo(new Point(x + Jump, low));
                if (x - Jump < at)
                {
                    figure.EndFigure(false);
                    figure.BeginFigure(new Point(at = x - Jump, low), false);
                }
            }

            figure.LineTo(new Point(to.X + LoopCorner, low));
            figure.QuadraticBezierTo(new Point(to.X, low), new Point(to.X, low - LoopCorner));
            figure.LineTo(to);
            figure.EndFigure(false);
        }

        context.DrawGeometry(null, LoopPen, line);
        Arrow(context, LoopBrush, to, new Point(to.X, low));
    }

    // A filled arrowhead, 7 px long, with its tip at tip, pointing away from from.
    private static void Arrow(DrawingContext context, IBrush brush, Point tip, Point from)
    {
        var (dx, dy) = (tip.X - from.X, tip.Y - from.Y);
        var length = Math.Sqrt(dx * dx + dy * dy);
        (dx, dy) = (dx / length, dy / length);
        var head = new StreamGeometry();
        using (var figure = head.Open())
        {
            figure.BeginFigure(tip, true);
            figure.LineTo(new Point(tip.X - 7 * dx - 3.5 * dy, tip.Y - 7 * dy + 3.5 * dx));
            figure.LineTo(new Point(tip.X - 7 * dx + 3.5 * dy, tip.Y - 7 * dy - 3.5 * dx));
            figure.EndFigure(true);
        }

        context.DrawGeometry(brush, null, head);
    }

    // The selected node's loop: how often each node of its path was left out of the passes it came up in, "6/9", in whole
    // visits (a 2-min loop reads "20/21"; the hover has the tenths), or as their share ("86.3%") where the settings say so
    // (RotationExplorerViewModel.SkipBadge); an icon too small for them grows (SizeOf).
    private Dictionary<int, string> Skips()
    {
        if (Explorer is not { SelectedId: { } id, IsModelled: true, Tree: { } tree } explorer || !_inRoot.Contains(id) || explorer.ResultOf(id) is not { } result)
            return [];

        var path = tree.Path(id);
        Dictionary<int, string> skips = [];
        for (var i = 0; i < Math.Min(path.Count, result.Steps.Length); i++)
        {
            if (RotationExplorerViewModel.SkipBadge(result.Steps[i], explorer.LeftOutAsPercent) is { } badge)
                skips[path[i].Id] = badge;
        }

        return skips;
    }

    // The node whose view is at a point of the plane (its edge label isn't the node, nor is a mark).
    private int? NodeAt(Point at)
    {
        var (x, y) = (at.X - _pan.X, at.Y - _pan.Y);
        foreach (var id in _views.Keys)
        {
            var node = _placed[id];
            if (Math.Abs(x - node.X) <= node.Width / 2 && y >= ViewTop(node) && y <= ViewBottom(node))
                return id;
        }

        return null;
    }

    // The edge label or back loop label at a point of the plane (its Tag is its node's view).
    private Border? LabelAt(Point at) =>
        _views.Values.SelectMany(static view => new[] { view.Edge, view.Loop }).FirstOrDefault(label => label.IsVisible && label.Bounds.Contains(at));

    // The mark whose view is at a point of the plane.
    private AuraMark? MarkAt(Point at) => _marks.Values.FirstOrDefault(view => view.IsVisible && view.Bounds.Contains(at))?.Mark;

    private Point Centre(int id) => new(_pan.X + _placed[id].X, _pan.Y + _placed[id].Y);

    // Time 0's x in world px: the root's centre (0 without a root).
    private double RootX() => Explorer?.Tree?.RootId is { } root && _placed.TryGetValue(root, out var node) ? node.X : 0;

    // The ruler and the 1-s grid only while every node of the root's tree stands within half a second of its time. Zoomed
    // out, the pushes that keep a node off its parent leave the time scale behind (a 26-cast opener at Fit), and a ruler
    // would then name the wrong times; the hover keeps each node's own.
    private bool TellsTheTime()
    {
        var zero = RootX();
        return _inRoot.All(id => !_placed.TryGetValue(id, out var node) || node.X - (zero + node.T * _scale) <= 500 * _scale);
    }

    // Every shown node's slot, every back loop's run from its leg up to its leg down's last column, down to its label's
    // bottom (6 px under its run) with 1 px to spare, and every back loop's label as placed (a self loop's sticks out of its
    // node's slot), in world px.
    private Rect Box() => _placed.Values.Select(Slot)
        .Concat(_loops.Keys.Select(id => (LoopOf(id).To, End: _legs[id][^1])).Select(static loop => new Rect(loop.To.X, loop.End.Y, loop.End.X - loop.To.X, RotationLayout.Lane / 2)))
        .Concat(_labels)
        .Aggregate(static (box, next) => box.Union(next));

    // A node's or a mark's slot in world px: a node's view and the band of its edge label above it (a mark's view is less).
    private static Rect Slot(PlacedNode node) => new(node.X - node.Width / 2, node.Top, node.Width, node.Bottom - node.Top);

    // The node under a drag: gold where it takes the drop, red where it can't.
    private void ShowDrop(int? on, bool refused)
    {
        if (_drop == (on, refused))
            return;

        _drop = (on, refused);
        foreach (var (id, view) in _views)
        {
            view.Classes.Set("dropTarget", id == on && !refused);
            view.Classes.Set("dropRefused", id == on && refused);
        }
    }

    // A drag over or given up: no ghost, no gold or red, the cursor and the hovers back.
    private void EndDrag()
    {
        _gesture = null;
        _ghost = null;
        ShowDrop(null, false);
        ClearValue(CursorProperty);
        Tips(true);
        _links.InvalidateVisual();
    }

    // The hovers stay shut while anything is dragged: ToolTip.ServiceEnabled inherits, so the window's covers the nodes and
    // the palette.
    private void Tips(bool on)
    {
        if (TopLevel.GetTopLevel(this) is not { } top)
            return;

        if (on)
            top.ClearValue(ToolTip.ServiceEnabledProperty);
        else
            ToolTip.SetServiceEnabled(top, false);
    }

    // A mark pressed: its arrow to its source shows (null: none).
    private void PressMark(AuraMark? mark)
    {
        if (_pressed == mark)
            return;

        _pressed = mark;
        _links.InvalidateVisual();
    }

    // Shift+Delete's first press: the node's branch red and the hint line asking for the second (null: disarmed).
    private void Arm(int? id)
    {
        if (_armed == id)
            return;

        _armed = id;
        if (Explorer is { } explorer)
        {
            explorer.HintText = id is { } armed && explorer.Tree is { } tree
                ? string.Format(CultureInfo.CurrentCulture, explorer.Localization["RotationExplorer_DeleteBranchArmed"], tree.Branch(armed).Count)
                : explorer.Localization["RotationExplorer_Hint"];
        }

        Rebuild();
    }

    // A skill node's delay from its parent's cast, typed under its edge label (0-60,000 ms); the root has none.
    private void EditDelay(int id)
    {
        if (Explorer?.Tree?.Find(id) is not { Kind: RotationNodeKind.Skill, ParentId: not null } node || !_views.TryGetValue(id, out var view))
            return;

        CardFlyout.EditText(view.Edge, node.DelayMs.ToString(CultureInfo.CurrentCulture), 6, text =>
        {
            if (int.TryParse(text, NumberStyles.Integer | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var ms))
                Explorer?.SetDelay(id, ms);
        }, minWidth: 60);
    }

    private void EditClosingDelay()
    {
        if (Explorer is { SelectedId: { } id } explorer)
            CardFlyout.EditText(_loopLabel, explorer.ClosingDelayOf(id).ToString(CultureInfo.CurrentCulture), 7, text => TypeClosingDelay(id, text), minWidth: 60);
    }

    // A skill node's back loop in a card under anchor (its label, else its view): back to which node of its path from the
    // root (a new loop starts on the node itself), how many times (1-99; what the stretch then runs) and the delay each time
    // back (0-60,000 ms; it follows the target's default until typed). Keep or Enter sets it, Remove takes it away, Esc or a
    // click elsewhere changes nothing. A ListBox, not a drop-down: no popup in the card.
    private void EditLoop(int id, Control? anchor = null)
    {
        if (Explorer is not { Tree: { } tree } explorer || tree.Find(id) is not { Kind: RotationNodeKind.Skill } node || !_views.TryGetValue(id, out var view))
            return;

        string Text(string key, params object?[] args) => string.Format(CultureInfo.CurrentCulture, explorer.Localization[key], args);
        TextBlock Label(string key) => new() { Text = explorer.Localization[key], VerticalAlignment = VerticalAlignment.Center };
        var path = tree.Path(id);
        var targets = new ListBox { Classes = { "RotLoopTargets" }, MaxHeight = 180 };
        foreach (var step in path)
        {
            targets.Items.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children =
                {
                    new SkillIcon { Width = 20, Height = 20, Stretch = Stretch.UniformToFill, AssetName = explorer.LookOf(step.Id).Icon },
                    new TextBlock { Text = step.Id == id ? explorer.Localization["RotationExplorer_LoopItself"] : explorer.NameOf(step.Id), VerticalAlignment = VerticalAlignment.Center },
                    new TextBlock { Classes = { "OverlayMutedText" }, Text = Text("RotationExplorer_LoopAt", _placed.GetValueOrDefault(step.Id).T / 1_000), VerticalAlignment = VerticalAlignment.Center },
                },
            });
        }

        targets.SelectedIndex = path.FindIndex(step => step.Id == (node.LoopToId ?? id));
        int Target() => path[Math.Max(0, targets.SelectedIndex)].Id;
        var count = new TextBox { Text = Math.Max(1, node.LoopCount).ToString(CultureInfo.CurrentCulture), MaxLength = 2, MinWidth = 40 };
        int Count() => int.TryParse(count.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var times) ? Math.Clamp(times, 1, 99) : 1;
        var shown = explorer.DefaultLoopDelay(id, Target());
        var delay = new TextBox { Text = (node.LoopDelayMs ?? shown).ToString(CultureInfo.CurrentCulture), MaxLength = 6, MinWidth = 60 };
        int? Ms() => int.TryParse(delay.Text, NumberStyles.Integer | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var ms) ? ms : null;
        var runs = new TextBlock { Classes = { "OverlayMutedText" }, TextWrapping = TextWrapping.Wrap, MaxWidth = 260 };
        void Runs() => runs.Text = Text("RotationExplorer_LoopRuns", explorer.NameOf(Target()), Count() + 1);
        Runs();
        count.TextChanged += (_, _) => Runs();
        targets.SelectionChanged += (_, _) =>
        {
            var fresh = explorer.DefaultLoopDelay(id, Target());
            if (Ms() == shown)
                delay.Text = fresh.ToString(CultureInfo.CurrentCulture);
            shown = fresh;
            Runs();
        };

        Button Step(string glyph, string tip, int by)
        {
            var button = new Button
            {
                Classes = { "FlyoutInlineButton" },
                Margin = default,
                Content = new Avalonia.Controls.Shapes.Path { Classes = { "Glyph", "GlyphSm" }, Data = this.FindResource(glyph) as Geometry },
            };
            ToolTip.SetTip(button, explorer.Localization[tip]);
            button.Click += (_, _) => count.Text = Math.Clamp(Count() + by, 1, 99).ToString(CultureInfo.CurrentCulture);
            return button;
        }

        var keep = new Button { Classes = { "SettingsUpdateButton" }, Content = explorer.Localization["RotationExplorer_LoopKeep"] };
        ToolTip.SetTip(keep, explorer.Localization["RotationExplorer_LoopKeepTip"]);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { keep } };
        var card = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                new TextBlock { Classes = { "SettingsRowLabel" }, Text = explorer.Localization["RotationExplorer_LoopTitle"] },
                new TextBlock { Classes = { "OverlayCaptionText" }, Text = explorer.Localization["RotationExplorer_LoopTo"] },
                targets,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 4,
                    Children = { Label("RotationExplorer_LoopTimes"), Step("minus", "RotationExplorer_LoopFewerTip", -1), count, Step("plus", "RotationExplorer_LoopMoreTip", 1) },
                },
                runs,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { Label("RotationExplorer_LoopDelay"), delay } },
                buttons,
            },
        };
        var flyout = CardFlyout.Create(card);
        // Shut first: a removed loop takes its label, the card's anchor, away.
        void Close(bool keeping)
        {
            flyout.Hide();
            if (keeping)
                explorer.SetLoop(id, Target(), Count(), Ms() is { } ms && ms != explorer.DefaultLoopDelay(id, Target()) ? ms : null);
        }

        keep.Click += (_, _) => Close(true);
        if (node.LoopToId is not null)
        {
            var remove = new Button { Classes = { "SettingsUpdateButton" }, Content = explorer.Localization["RotationExplorer_MenuLoopRemove"] };
            ToolTip.SetTip(remove, explorer.LoopTipOf(id));
            remove.Click += (_, _) =>
            {
                flyout.Hide();
                explorer.RemoveLoop(id);
            };
            buttons.Children.Add(remove);
        }

        card.AddHandler(KeyDownEvent, (_, args) =>
        {
            if (args.Key is not (Key.Enter or Key.Escape))
                return;

            args.Handled = true;
            Close(args.Key == Key.Enter);
        }, RoutingStrategies.Tunnel);
        flyout.Opened += (_, _) =>
        {
            targets.ScrollIntoView(targets.SelectedIndex);
            count.Focus();
            count.SelectAll();
        };
        flyout.ShowAt(anchor ?? view);
    }

    // The node's menu at the pointer; each entry only where it applies. Collapse, the durations and what a Remove node
    // ends come with step 1c.
    private void ShowMenu(int id)
    {
        if (Explorer is not { Tree: { } tree } explorer || tree.Find(id) is not { } node || !_views.TryGetValue(id, out var view))
            return;

        var menu = new MenuFlyout { FlyoutPresenterClasses = { "EncounterHistoryMenuFlyout" } };
        void Add(string key, Action act)
        {
            var item = new MenuItem { Header = explorer.Localization[key], Classes = { "FlyoutMenuItem", "FlyoutPanelRow" } };
            item.Click += (_, _) => act();
            menu.Items.Add(item);
        }

        if (node is { Kind: RotationNodeKind.Skill, ParentId: not null })
            Add("RotationExplorer_EditDelay", () => Dispatcher.UIThread.Post(() => EditDelay(id)));
        if (node.Kind == RotationNodeKind.Skill)
            Add(node.LoopToId is null ? "RotationExplorer_MenuLoopBack" : "RotationExplorer_MenuLoopEdit", () => Dispatcher.UIThread.Post(() => EditLoop(id)));
        if (node.LoopToId is not null)
            Add("RotationExplorer_MenuLoopRemove", () => explorer.RemoveLoop(id));
        if (node.ParentId is null && tree.RootId != id)
            Add("RotationExplorer_MakeRoot", () => explorer.MakeRoot(id));
        if (node.ParentId is not null)
            Add("RotationExplorer_Detach", () => explorer.Detach(id, _placed.GetValueOrDefault(id).X, _placed.GetValueOrDefault(id).Y));
        Add("RotationExplorer_Delete", () => explorer.Delete(id, _scale, _sizes, _edgeMarks));
        Add("RotationExplorer_DeleteBranch", () => explorer.DeleteBranch(id));
        menu.ShowAt(view, showAtPointer: true);
    }

    // A mark's menu at the pointer: Jump to source.
    private void ShowMenu(AuraMark mark)
    {
        if (Explorer is not { } explorer || !_marks.TryGetValue(mark, out var view))
            return;

        var item = new MenuItem { Header = explorer.Localization["RotationExplorer_MenuJumpToSource"], Classes = { "FlyoutMenuItem", "FlyoutPanelRow" } };
        item.Click += (_, _) => JumpTo(mark.SourceId);
        var menu = new MenuFlyout { FlyoutPresenterClasses = { "EncounterHistoryMenuFlyout" } };
        menu.Items.Add(item);
        menu.ShowAt(view, showAtPointer: true);
    }

    // Jump to source: the node selected as a click on it would, then the plane panned only as far as it takes to bring its
    // slot (its view with its edge label's band) into view under the ruler, not at all while it's in view; that pan, as any
    // of yours, ends a Fit.
    private void JumpTo(int id)
    {
        Explorer?.Select(id);
        if (!_placed.TryGetValue(id, out var node))
            return;

        static double Into(double from, double to, double min, double max) => from < min ? min - from : to > max ? max - to : 0;
        var by = new Vector(Into(_pan.X + node.X - node.Width / 2, _pan.X + node.X + node.Width / 2, 0, Bounds.Width),
            Into(_pan.Y + node.Top, _pan.Y + node.Bottom, RulerHeight, Bounds.Height));
        if (by == default)
            return;

        _pan += by;
        Fitted(null);
        Place();
    }

    private static void Show(TextBlock text, string? value)
    {
        text.Text = value;
        text.IsVisible = !string.IsNullOrEmpty(value);
    }

    // A node's size for the numbers it shows, at their usual font sizes: where its skip badge is wider than its kind's icon
    // (a skill node's 32 px, an Add or Remove node's 20), an icon as wide as the badge and 2 px, in whole px, and a box as
    // much wider than it as its kind's box is (8 px, 4); a box as wide as a value line wider than it and its 1 px borders.
    // Null at its kind's usual size.
    private static NodeSize? SizeOf(NodeView view, bool skill)
    {
        static double Measured(TextBlock text)
        {
            text.Measure(Size.Infinity);
            return text.DesiredSize.Width;
        }

        var (usual, box) = skill ? (RotationLayout.SkillSide, RotationLayout.SkillWidth) : (RotationLayout.MarkSide, RotationLayout.MarkWidth);
        var side = view.Skip.IsVisible && Measured(view.Skip) is var badge && badge > usual ? Math.Ceiling(badge + 2) : usual;
        var width = Math.Max(side + box - usual, Math.Ceiling(Math.Max(Measured(view.Dps), Measured(view.Damage))) + 2);
        return side == usual && width == box ? null : new NodeSize(width, side);
    }

    // A press under way: the pointer, where it began, the node it hit and how far from that node's centre, the pan then.
    private sealed record Gesture(GestureKind Kind, IPointer Pointer, Point Start, int? Node, Vector Grab, Vector PanAtStart);

    // One node: the icon (with the frame, the selected loop's skips, the luck dice and the "?"/"!" badge on its corners), the
    // loop DPS and the path damage, in its slot under the band; its delay from the parent is on Edge, its incoming link's
    // label, a child of the plane of its own placed in that band (its Tag is this view, as this view's is the node's id), and
    // its back loop's count and delay on Loop, likewise, under the views. Their looks come from classes: the window's
    // Border.RotNode…, Border.RotEdge… and Border.RotLoopBack… styles, which match the view because its style key is Border.
    private sealed class NodeView : Border
    {
        public readonly TextBlock Delay = new() { Classes = { "RotDelay" } };
        public readonly Border Edge;
        public readonly TextBlock LoopText = new() { Classes = { "RotDelay" } };
        public readonly Border Loop;
        public readonly SkillIcon Icon = new() { Stretch = Stretch.UniformToFill };
        public readonly TextBlock Skip = new() { Classes = { "RotSkip" }, IsVisible = false };
        public readonly Avalonia.Controls.Shapes.Path Luck = new() { Classes = { "Glyph", "RotLuck" }, Data = IconGeometries.Dice, IsVisible = false };
        public readonly TextBlock Badge = new() { Classes = { "RotBadge" }, IsVisible = false };
        public readonly TextBlock Dps = new() { Classes = { "RotDps" } };
        public readonly TextBlock Damage = new() { Classes = { "RotDamage" } };
        // The node's parent while Edge shows (a skill node with a parent): the link Edge is placed on.
        public int? ParentId;
        private readonly Panel _icon;

        public NodeView(int id)
        {
            Tag = id;
            ZIndex = 1;
            Classes.Add("RotNode");
            Edge = new Border { Classes = { "RotEdge" }, ZIndex = 1, IsVisible = false, Tag = this, Child = Delay };
            Loop = new Border { Classes = { "RotLoopBack" }, ZIndex = 1, IsVisible = false, Tag = this, Child = LoopText };
            _icon = new Panel { Children = { Icon, new Border { Classes = { "RotFrame" } }, Skip, Luck, Badge } };
            Child = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Children = { _icon, Dps, Damage } };
        }

        protected override Type StyleKeyOverride => typeof(Border);

        // As laid out: its box's width and its icon's side; a grown node's view is taller by its icon's growth.
        public void Resize(PlacedNode node)
        {
            (Width, Height) = (node.Width, RotationLayout.BoxHeight - EdgeBand + node.Grow);
            (_icon.Width, _icon.Height) = (node.Side, node.Side);
        }
    }

    // A buff or debuff mark (RotationMarks) on its link, no node: the icon of the node whose cast or Add opened the window in
    // a dashed frame, crossed out where the window ends, with a start sign where it starts; still on after the path's last
    // node, the time left under the icon. Its look comes from the window's Border.RotMark… styles (its style key is Border):
    // blue for a buff on you, red on red for a debuff on the target. Its Tag is its mark, Id its id in the last layout.
    private sealed class MarkView : Border
    {
        private static readonly Geometry Cross = Geometry.Parse("M19 1 1 19");
        public readonly SkillIcon Icon = new() { Stretch = Stretch.UniformToFill };
        public readonly TextBlock Left = new() { Classes = { "RotDelay" }, IsVisible = false };
        public int Id;

        public MarkView(AuraMark mark)
        {
            Tag = mark;
            ZIndex = 1;
            Classes.AddRange(["RotMark", mark.Side == AuraSide.Owner ? "buff" : "debuff", mark.Start ? "start" : "end"]);
            Avalonia.Controls.Shapes.Path sign = mark.Start
                ? new() { Classes = { "RotMarkStart" }, Data = IconGeometries.Play, Width = 9, Height = 9, Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }
                : new() { Classes = { "RotMarkCross" }, Data = Cross, StrokeThickness = 1.5, StrokeLineCap = PenLineCap.Round };
            var square = new Panel { Width = RotationLayout.MarkSide, Height = RotationLayout.MarkSide, Children = { Icon, sign } };
            Child = new Panel
            {
                Children =
                {
                    new Avalonia.Controls.Shapes.Rectangle { StrokeThickness = 1, StrokeDashArray = [2, 2], RadiusX = 2, RadiusY = 2 },
                    new StackPanel { Margin = new Thickness(2), Children = { square, Left } },
                },
            };
        }

        public AuraMark Mark => (AuraMark)Tag!;

        protected override Type StyleKeyOverride => typeof(Border);

        // As wide as the time left under its icon needs, 24 px at least: the width it's laid out with.
        public double Resize()
        {
            Left.Measure(Size.Infinity);
            return Width = Left.IsVisible ? Math.Max(RotationLayout.MarkWidth, Math.Ceiling(Left.DesiredSize.Width) + 4) : RotationLayout.MarkWidth;
        }
    }

    // Arranged by the plane over all of it (OnSizeChanged), drawn under the nodes; the mouse goes to the plane.
    private sealed class LinkLayer(RotationPlane plane) : Control
    {
        public override void Render(DrawingContext context)
        {
            // The whole layer stays dirty, as FightGraph.HoverLayer's.
            context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
            plane.DrawLinks(context);
        }
    }
}
