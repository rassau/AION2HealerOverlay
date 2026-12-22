namespace Cloris.Aion2Flow.Capture.Streams;

// The game's "dungeon cleared": 0x0044 with any body, or 0x0244 with a body of exactly 00 00. In all 74 recordings (to
// 16 Dec 2026) 0x0044 came at 16 of 16 final-boss clears on dungeon maps, 0.0-0.2 s after the final boss's HP 0, and never
// anywhere else: not at an earlier boss, not on another map. 0x0244 came at 14 of the 16, 3-12 s after the kill: the game
// skipped it twice on 16 Dec 2026 (Season 2), which left a cleared run not cleared (b135). The body of 0x0044 isn't
// checked: its first bytes, 04 00 in all 16, may be the group's member count, which a smaller group could send otherwise.
// Nightmare and tiered instances (200003, 9100xx) send neither. Counted for the player history (PlayerHistoryRecorder: a
// run is cleared when the count went up during it), and journaled for the scene (StateCodes.DungeonCleared: the time of
// "All fights" ends at its last hit from then on, b139), only as the stream brings it (PacketOpcodeDispatcher), as a
// slice the parser tries out could look like it. The frame goes on to the rest of the parser as before.
// ponytail: a clear that brings both frames counts twice. Harmless: the recorder ends a run at the first rise and opens a
// new one only at a map change or a new copy of the map (36 s or more after a kill in the recordings), so the second rise
// finds no run. A scene takes a clear only once it had a hit (SceneProjectionState.NoteClear), so the 0x0244 of a map
// left within seconds of the kill ends no time on the next one, unless you fought there already. Count a clear once (no
// rise within 15 s of the last) if a run ever opens between the two.
internal static class DungeonCleared
{
    private static long s_count;

    public static long Count => Interlocked.Read(ref s_count);

    // body: what follows the opcode. Whether it counted.
    public static bool Observe(byte opcode0, byte opcode1, ReadOnlySpan<byte> body)
    {
        var cleared = opcode1 == 0x44 && (opcode0 == 0x00 || (opcode0 == 0x02 && body is [0, 0]));
        if (cleared)
            Interlocked.Increment(ref s_count);
        return cleared;
    }
}
