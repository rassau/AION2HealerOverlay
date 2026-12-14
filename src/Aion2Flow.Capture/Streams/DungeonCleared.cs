namespace Cloris.Aion2Flow.Capture.Streams;

// The game's "dungeon cleared": 0x0244 with a body of exactly 00 00. In the recordings it came in 10 of 10 final-boss kills
// on dungeon maps (600013 twice, 600033, 600073 twice, Abyssal Forge: Ludra 600081 twice, 610052 twice, 620011), 3-12 s
// after the final boss's kill, never after an earlier boss and never on any other map; nightmare and tiered instances
// (200003, 9100xx) send none (13 Dec 2026). Only counted, for the player history (PlayerHistoryRecorder: a run is cleared
// when the count went up during it), and only as the stream brings it (PacketOpcodeDispatcher), as a slice the parser tries
// out could look like it. The frame goes on to the rest of the parser as before.
internal static class DungeonCleared
{
    private static long s_count;

    public static long Count => Interlocked.Read(ref s_count);

    // body: what follows the opcode.
    public static void Observe(byte opcode0, byte opcode1, ReadOnlySpan<byte> body)
    {
        if (opcode0 == 0x02 && opcode1 == 0x44 && body is [0, 0])
            Interlocked.Increment(ref s_count);
    }
}
