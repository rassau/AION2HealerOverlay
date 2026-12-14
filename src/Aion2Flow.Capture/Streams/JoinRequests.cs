using System.Buffers.Binary;
using Cloris.Aion2Flow.Protocol.Packets;

namespace Cloris.Aion2Flow.Capture.Streams;

// Join requests to your group finder listing, for the player recap frame (13 Dec 2026, a recording of 9 requests: 4 taken
// in, 4 declined or gone, 1 left to run out after 20 s).
// 0x0797, a request: [u32 listing][u64 character id: a 6-byte number, then a server as u16][u32 class][u32 level][u32 gear]
//   [u8 length][name][23 bytes: u16 their server, ..., the request's end as epoch ms, 19.9 s on in all 9]. Their server is
//   the one the party rows give (OriginServerId, so the player history's); the character id's was another for 3 of the 9,
//   in the same hundred, as in 16 of 130 party rows of the recordings (always the same pair per character).
// 0x0B97, an applicant taken into the listing: [u16][the same u64 character id][u8 length][name]...
// 0x0997, the game's answer to your accept or decline: 00 00, or 00 3C when the applicant had gone; it names no one.
// So a request is open until its applicant is taken in, an answer comes while it's the only one open, or 20 s are up.
// Only as the stream brings them (PacketOpcodeDispatcher); the frames go on as before.
internal sealed class JoinRequests
{
    // ponytail: the request's own end (its epoch ms) was always 19.9 s on; a constant spares comparing clocks.
    public const long LifetimeMs = 20_000;

    public static JoinRequests Live { get; } = new();

    private readonly Lock _gate = new();
    private readonly List<(long Id, int ServerId, string Name, long Until)> _open = [];
    private (int ServerId, string Name)[]? _shown = [];

    // body: what follows the opcode; now: Environment.TickCount64.
    public void Observe(byte opcode0, byte opcode1, ReadOnlySpan<byte> body, long now)
    {
        if (opcode1 != 0x97 || opcode0 is not (0x07 or 0x09 or 0x0b))
            return;

        lock (_gate)
        {
            var changed = _open.RemoveAll(request => request.Until <= now) > 0;
            if (opcode0 == 0x07 && TryReadRequest(body, out var id, out var serverId, out var name))
            {
                _open.RemoveAll(request => request.Id == id);
                _open.Add((id, serverId, name, now + LifetimeMs));
                changed = true;
            }
            else if (opcode0 == 0x0b && body.Length >= 10)
            {
                var taken = BinaryPrimitives.ReadInt64LittleEndian(body[2..]);
                changed |= _open.RemoveAll(request => request.Id == taken) > 0;
            }
            else if (opcode0 == 0x09 && body.Length == 2 && _open.Count == 1)
            {
                _open.Clear();
                changed = true;
            }

            if (changed)
                _shown = null;
        }
    }

    // The open requests' home server and name, oldest first; the same array while nothing changed.
    public (int ServerId, string Name)[] Open(long now)
    {
        lock (_gate)
        {
            if (_open.RemoveAll(request => request.Until <= now) > 0)
                _shown = null;
            return _shown ??= [.. _open.Select(static request => (request.ServerId, request.Name))];
        }
    }

    private static bool TryReadRequest(ReadOnlySpan<byte> body, out long id, out int serverId, out string name)
    {
        (id, serverId, name) = (0, 0, string.Empty);
        if (body.Length < 49 || body.Length != 48 + body[24])
            return false;

        id = BinaryPrimitives.ReadInt64LittleEndian(body[4..]);
        serverId = BinaryPrimitives.ReadUInt16LittleEndian(body[(25 + body[24])..]);
        return serverId is >= 1000 and <= 2999 && NicknameParserUtil.TryReadLengthPrefixedNickname(body, 24, out name, out _, out _);
    }
}
