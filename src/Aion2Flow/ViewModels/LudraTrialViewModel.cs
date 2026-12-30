using System.Numerics;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Controls;

namespace Cloris.Aion2Flow.ViewModels;

// Ludra's Trial as its frame shows it: the safe square's column and row (0-5, from the floor's north-west corner), where you
// stand, in squares from that corner (0-6 each way, on the edge when you're off the floor; null: not known), whether
// that's a guess (OwnHeading: 2-10 s old), and whether the safe square protects you now (NpcSight.SquareUnderYou).
internal readonly record struct LudraTrial(int Column, int Row, Vector2? You, bool Guessed, bool Protected = false);

// What the frame for Ludra's Trial shows (build 153, the user's wish, 28 Dec 2026; LudraTrialWindow, drawn by
// LudraTrialView), read at each step of its window's clock: something only while the safe square's NPC is in sight
// (MapViewModel.SafeSquare has what the trial is), so never a made-up square.
internal sealed class LudraTrialViewModel(WinDivertCaptureService captureService, SettingsFlyoutViewModel settings)
{
    // A square's side in cm, as the positions are.
    private const float Side = MapView.SquareMeters * 100;
    // How long a square counts. A trial is over after some 20 s, so one in sight for longer left unseen (the game closed in
    // the middle of a trial); it would stand for a trial until the next map, or put the next trial's floor off.
    private const long LostAfterMilliseconds = 60_000;
    private readonly OwnHeading _heading = new();
    private readonly List<NpcSight.Npc> _npcs = [];
    // The middle of the floor's north-west square: the smallest x and y of all the squares seen since this trial began. At its
    // end they leave sight one by one, and by those still there alone the floor would jump.
    private Vector2? _corner;

    // Null: no trial.
    public LudraTrial? Shown { get; private set; }

    public void ProcessUiFrame()
    {
        // The capture clock's, which stamps the positions.
        if (captureService.IsDriverActive)
            ProcessUiFrame(captureService.CaptureNow.ToUnixTimeMilliseconds(), captureService.Scene.Owner.MetadataRegistry.LocalPlayerEntityId);
        else
            (Shown, _corner) = (null, null);
    }

    // now: the capture clock's; self: your entity.
    internal void ProcessUiFrame(long now, int self)
    {
        Read(MapViewModel.SafeSquare);
        if (_npcs.Count == 0)
        {
            (Shown, _corner) = (null, null);
            return;
        }

        // The newest, should an old one's leaving ever have got lost: a wrong one kills.
        var safeSquare = _npcs.MaxBy(static npc => npc.AtMilliseconds);
        var safe = Flat(safeSquare.Position);
        var corner = Vector2.Min(_corner ?? safe, safe);
        Read(MapViewModel.Squares);
        foreach (var npc in _npcs)
            corner = Vector2.Min(corner, Flat(npc.Position));
        _corner = corner;

        // Half a square from the corner square's middle to the floor's own corner.
        var (me, guessed) = _heading.Locate(self, now, settings.SmoothPositionUpdates);
        Shown = new LudraTrial(Index(safe.X - corner.X), Index(safe.Y - corner.Y),
            me is { } at ? Vector2.Clamp((Flat(at) - corner) / Side + new Vector2(0.5f), Vector2.Zero, new Vector2(6)) : null, guessed,
            NpcSight.SquareUnderYou(now) == safeSquare.EntityId);

        void Read(HashSet<int> codes)
        {
            NpcSight.CopyAlive(codes, _npcs);
            _npcs.RemoveAll(npc => now - npc.AtMilliseconds > LostAfterMilliseconds);
        }

        // x points east, y south (PlayerPositions); the height doesn't matter here.
        static Vector2 Flat(Vector3 at) => new(at.X, at.Y);

        static int Index(float centimetres) => Math.Clamp((int)MathF.Round(centimetres / Side), 0, 5);
    }
}
