using Avalonia.Controls;
using Avalonia.Media;

namespace Cloris.Aion2Flow.Assets.Icons;

internal sealed class IconGeometries : ResourceDictionary
{
    private const string Bbox = "M0 0M24 24";
    internal static StreamGeometry Play { get; } = Geometry("M6 3l14 9-14 9V3z");
    internal static StreamGeometry Pencil { get; } = Geometry("M21.174 6.812a1 1 0 0 0-3.986-3.987L3.842 16.174a2 2 0 0 0-.5.83l-1.321 4.352a.5.5 0 0 0 .623.622l4.353-1.32a2 2 0 0 0 .83-.497zM15 5l4 4");
    internal static StreamGeometry Download { get; } = Geometry("M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4M7 10l5 5 5-5M12 15V3");
    internal static StreamGeometry Trash { get; } = Geometry("M3 6h18M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6M8 6V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2M10 11v6M14 11v6");
    // A frame's hand (FrameChrome.AttachHand), Lucide's hand: it takes clicks while the game has focus; crossed out like
    // the eye-off ("hand-off"), it lets the mouse through then.
    private const string HandData = "M18 11V6a2 2 0 0 0-2-2a2 2 0 0 0-2 2M14 10V4a2 2 0 0 0-2-2a2 2 0 0 0-2 2v2M10 10.5V6a2 2 0 0 0-2-2a2 2 0 0 0-2 2v8M18 8a2 2 0 1 1 4 0v6a8 8 0 0 1-8 8h-2c-2.8 0-4.5-.86-5.99-2.34l-3.6-3.6a2 2 0 0 1 2.83-2.82L7 15";
    internal static StreamGeometry Hand { get; } = Geometry(HandData);
    internal static StreamGeometry HandOff { get; } = Geometry(HandData + "M2 2l20 20");
    // A rotation explorer node that relies on luck (Lucide's dice-1), drawn at 10 px in its corner.
    internal static StreamGeometry Dice { get; } = Geometry("M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2zM12 12h.01");

    public IconGeometries()
    {
        Add("rotate-cw", Geometry($"M21 12a9 9 0 1 1-9-9c2.52 0 4.93 1 6.74 2.74L21 8M21 3v5h-5"));
        Add("minus", Geometry("M5 12h14"));
        Add("plus", Geometry("M12 5v14M5 12h14"));
        Add("x", Geometry("M18 6 6 18M6 6l12 12"));
        Add("wifi", Geometry("M12 20h.01M2 8.82a15 15 0 0 1 20 0M5 12.859a10 10 0 0 1 14 0M8.5 16.429a5 5 0 0 1 7 0"));
        // The game's FPS beside the ping (Lucide's monitor).
        Add("monitor", Geometry("M4 3h16a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2zM8 21h8M12 17v4"));
        Add("radio", Geometry("M4.9 19.1C1 15.2 1 8.8 4.9 4.9M7.8 16.2c-2.3-2.3-2.3-6.1 0-8.4M16.2 7.8c2.3 2.3 2.3 6.1 0 8.4M19.1 4.9C23 8.8 23 15.1 19.1 19M14 12a2 2 0 1 1-4 0 2 2 0 0 1 4 0z"));
        Add("trash", Trash);
        Add("pencil", Pencil);
        // A scene's positions button (Lucide's move): only where the frames are.
        Add("move", Geometry("M12 2v20M15 19l-3 3-3-3M19 9l3 3-3 3M2 12h20M5 9l-3 3 3 3M9 5l3-3 3 3"));
        // The tutorial (Lucide's circle-help).
        Add("circle-help", Geometry("M12 22a10 10 0 1 0 0-20 10 10 0 0 0 0 20zM9.09 9a3 3 0 0 1 5.83 1c0 2-3 3-3 3M12 17h.01"));
        // A sack gathered at the top: the group frame's loot bag (the boss share its loot needs).
        Add("loot-bag", Geometry("M7.5 3h9l-2 3h-5zM9.5 6C6.5 8 4 11.5 4 15a6 6 0 0 0 6 6h4a6 6 0 0 0 6-6c0-3.5-2.5-7-5.5-9"));
        // A snapshot's note in the twin library (Lucide's notebook-pen).
        Add("notebook-pen", Geometry("M13.4 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-7.4M2 6h4M2 10h4M2 14h4M2 18h4M21.378 5.626a1 1 0 1 0-3.004-3.004l-5.01 5.012a2 2 0 0 0-.506.854l-.837 2.87a.5.5 0 0 0 .62.62l2.87-.837a2 2 0 0 0 .854-.506z"));
        Add("heart", Geometry("M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z"));
        Add("users", Geometry("M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2M13 7a4 4 0 1 1-8 0 4 4 0 0 1 8 0zM22 21v-2a4 4 0 0 0-3-3.87M16 3.13a4 4 0 0 1 0 7.75"));
        Add("history", Geometry("M3 12a9 9 0 1 0 9-9 9.75 9.75 0 0 0-6.74 2.74L3 8M3 3v5h5M12 7v5l4 2"));
        // A frame's eye (FrameChrome): open while it shows, shut while it's minimized.
        Add("eye", Geometry("M2.062 12.348a1 1 0 0 1 0-.696 10.75 10.75 0 0 1 19.876 0 1 1 0 0 1 0 .696 10.75 10.75 0 0 1-19.876 0M15 12a3 3 0 1 1-6 0 3 3 0 0 1 6 0z"));
        Add("eye-off", Geometry("M10.733 5.076a10.744 10.744 0 0 1 11.205 6.575 1 1 0 0 1 0 .696 10.747 10.747 0 0 1-1.444 2.49M14.084 14.158a3 3 0 0 1-4.242-4.242M17.479 17.499a10.75 10.75 0 0 1-15.417-5.151 1 1 0 0 1 0-.696 10.75 10.75 0 0 1 4.446-5.143M2 2l20 20"));
        // The meter's navigation: the group frame, the skill monitor, the fight graphs, the Hidden Cubes, the pet farming
        // frame (Lucide's paw-print), the map frame (Lucide's map; its Calibrate is Lucide's crosshair), the PvP death recap
        // (Lucide's tombstone), Players in sight (Lucide's radio, above: a dot between two pairs of arcs) and the MVP frame
        // (Lucide's trophy).
        Add("heart-pulse", Geometry("M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7ZM3.22 12H9.5l.5-1 2 4.5 2-7 1.5 3.5h5.27"));
        Add("timer", Geometry("M10 2h4M12 14l3-3M20 14a8 8 0 1 1-16 0 8 8 0 0 1 16 0z"));
        Add("chart-line", Geometry("M3 3v16a2 2 0 0 0 2 2h16M19 9l-5 5-4-4-3 3"));
        Add("box", Geometry("M21 8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73l7 4a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16ZM3.3 7 12 12l8.7-5M12 22V12"));
        Add("paw-print", Geometry("M13 4a2 2 0 1 1-4 0 2 2 0 0 1 4 0zM20 8a2 2 0 1 1-4 0 2 2 0 0 1 4 0zM22 16a2 2 0 1 1-4 0 2 2 0 0 1 4 0zM9 10a5 5 0 0 1 5 5v3.5a3.5 3.5 0 0 1-6.84 1.045Q6.52 17.48 4.46 16.84A3.5 3.5 0 0 1 5.5 10Z"));
        Add("map", Geometry("M3 6 9 3 15 6 21 3V18L15 21 9 18 3 21Z M9 3V18 M15 6V21"));
        Add("crosshair", Geometry("M12 2a10 10 0 1 0 0 20a10 10 0 1 0 0-20 M22 12h-4 M6 12H2 M12 6V2 M12 22v-4"));
        Add("tombstone", Geometry("M11 10h2M19 21V10a7 7 0 0 0-14 0v11M2 21h20M9 14h6"));
        Add("trophy", Geometry("M6 9H4.5a2.5 2.5 0 0 1 0-5H6M18 9h1.5a2.5 2.5 0 0 0 0-5H18M4 22h16M10 14.66V17c0 .55-.47.98-.97 1.21C7.85 18.75 7 20.24 7 22M14 14.66V17c0 .55.47.98.97 1.21C16.15 18.75 17 20.24 17 22M18 2H6v7a6 6 0 0 0 12 0V2Z"));
        // The player recap frame (Lucide's user-check) and the player history (Lucide's book-user), build 128.
        Add("user-check", Geometry("M16 11l2 2 4-4M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2M13 7a4 4 0 1 1-8 0 4 4 0 0 1 8 0z"));
        Add("book-user", Geometry("M15 13a3 3 0 1 0-6 0M4 19.5v-15A2.5 2.5 0 0 1 6.5 2H19a1 1 0 0 1 1 1v18a1 1 0 0 1-1 1H6.5a1 1 0 0 1 0-5H20M14 8a2 2 0 1 1-4 0 2 2 0 0 1 4 0z"));
        // The centre line (Lucide's separator-vertical), build 146.
        Add("separator-vertical", Geometry("M12 3v18M8 8l-4 4 4 4M16 16l4-4-4-4"));
        // The frame for Ludra's Trial (Lucide's grid-3x3), build 153.
        Add("grid-3x3", Geometry("M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2zM3 9h18M3 15h18M9 3v18M15 3v18"));
        // The frame "Next mechanic" (Lucide's list-ordered), build 154.
        Add("list-ordered", Geometry("M10 12h11M10 18h11M10 6h11M4 10h2M4 6h1v4M6 18H4c0-1 2-2 2-3s-1-1.5-2-1"));
        // The frame "World bosses" (Lucide's alarm-clock), build 159.
        Add("alarm-clock", Geometry("M20 13a8 8 0 1 1-16 0 8 8 0 0 1 16 0zM12 9v4l2 2M5 3 2 6M22 6l-3-3M6.38 18.7 4 21M17.64 18.67 20 21"));
        // The frames "Battle royale" (Lucide's swords) and "Leader board" (Lucide's crown), build 160.
        Add("swords", Geometry("M14.5 17.5 3 6V3h3l11.5 11.5M13 19l6-6M16 16l4 4M19 21l2-2M14.5 6.5 18 3h3v3l-3.5 3.5M5 14l4 4M7 17l-3 3M3 19l2 2"));
        Add("crown", Geometry("M11.562 3.266a.5.5 0 0 1 .876 0L15.39 8.87a1 1 0 0 0 1.516.294L21.183 5.5a.5.5 0 0 1 .798.519l-2.834 10.246a1 1 0 0 1-.956.734H5.81a1 1 0 0 1-.957-.734L2.02 6.02a.5.5 0 0 1 .798-.519l4.276 3.664a1 1 0 0 0 1.516-.294zM5 21h14"));
        // The rotation explorer (the meter's navigation): a shared opener, a root and one cast, then two branches, read left
        // to right like its plane.
        Add("rotation-tree", Geometry("M1 12a2 2 0 1 0 4 0a2 2 0 1 0-4 0zM8 12a2 2 0 1 0 4 0a2 2 0 1 0-4 0zM5 12h3M12 12C15.5 12 15.5 5 19 5M12 12C15.5 12 15.5 19 19 19M19 5a2 2 0 1 0 4 0a2 2 0 1 0-4 0zM19 19a2 2 0 1 0 4 0a2 2 0 1 0-4 0z"));
        Add("dice", Dice);
        // The rotation explorer's Export (the history's export glyph) and Import (Lucide's folder-open).
        Add("download", Download);
        Add("folder-open", Geometry("M6 14l1.5-2.9A2 2 0 0 1 9.24 10H20a2 2 0 0 1 1.94 2.5l-1.54 6a2 2 0 0 1-1.95 1.5H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h3.9a2 2 0 0 1 1.69.9l.81 1.2a2 2 0 0 0 1.67.9H18a2 2 0 0 1 2 2v2"));
        Add("globe", Geometry("M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20zM2 12h20M12 2a15.3 15.3 0 0 1 0 20M12 2a15.3 15.3 0 0 0 0 20"));
        Add("settings", Geometry("M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 0 1 0 2.83 2 2 0 0 1-2.83 0l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 0 1-2 2 2 2 0 0 1-2-2v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 0 1-2.83 0 2 2 0 0 1 0-2.83l.06-.06a1.65 1.65 0 0 0 .33-1.82 1.65 1.65 0 0 0-1.51-1H3a2 2 0 0 1-2-2 2 2 0 0 1 2-2h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 0 1 0-2.83 2 2 0 0 1 2.83 0l.06.06a1.65 1.65 0 0 0 1.82.33H9a1.65 1.65 0 0 0 1-1.51V3a2 2 0 0 1 2-2 2 2 0 0 1 2 2v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 0 1 2.83 0 2 2 0 0 1 0 2.83l-.06.06a1.65 1.65 0 0 0-.33 1.82V9a1.65 1.65 0 0 0 1.51 1H21a2 2 0 0 1 2 2 2 2 0 0 1-2 2h-.09a1.65 1.65 0 0 0-1.51 1zM15 12a3 3 0 1 1-6 0 3 3 0 0 1 6 0z"));
        Add("check", Geometry("M20 6 9 17l-5-5"));
        Add("play", Play);
        Add("pause", Geometry("M6 4h4v16H6zM14 4h4v16h-4z"));
        Add("square", Geometry("M5 5h14v14H5z"));
        Add("chevron-left", Geometry("M15 18l-6-6 6-6"));
        Add("chevron-right", Geometry("M9 18l6-6-6-6"));
        Add("chevron-down", Geometry("M6 9l6 6 6-6"));
        Add("chevron-up", Geometry("M18 15l-6-6-6 6"));
        Add("skip-back", Geometry("M19 20 9 12l10-8v16zM5 19V5"));
        Add("skip-forward", Geometry("M5 4l10 8-10 8V4zM19 5v14"));
    }

    private static StreamGeometry Geometry(string data) => StreamGeometry.Parse(Bbox + data);
}
