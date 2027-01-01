using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.SceneRuntime.Projection;
using Cloris.Aion2Flow.Tests.Support;

using static Cloris.Aion2Flow.Tests.Capture.TransportTestData;

namespace Cloris.Aion2Flow.Tests.Capture;

// What the game tells of a match in the Abyss Outland (Outland), on made-up messages of the recorded ones' layout. The store is
// the process's, so the class runs apart from the others that parse frames (CaptureStoresCollection).
[Collection(CaptureStoresCollection.Name)]
public sealed class OutlandTests
{
    private const long Now = 1_798_660_800_000;
    private const int You = 7;

    // From the waiting room, with the time it starts at, through its phases, the poison and your place to its end; gone on the
    // next map. Of the messages other maps have too, only this map's count, and only what the stream brings.
    [Fact]
    public void A_Match_Is_Told_From_Its_Waiting_Room_To_Its_End()
    {
        try
        {
            Outland.Clear();
            using var parser = Parser(new SceneLiveReadModel(), out _);
            Parse(BuildFrame(0x02, 0x40, Levels(1110, 2, 2, 2)));
            Parse(BuildFrame(0x00, 0x61, State(1110, 2)));
            Parse(BuildFrame(0x1c, 0x56, Change(5, pieces: 1, 0, 118_050_001)));
            Parse(BuildFrame(0x08, 0x8d, [21, .. new byte[15]]));
            Parse([0x00, .. BuildFrame(0x04, 0x65, Phase(1, Now, 20, players: 100)), .. PacketTransportCodec.Pattern]);
            Parse(MapArrivalTests.Announcement(1_010));
            Assert.Null(Outland.Match);

            Parse(MapArrivalTests.Announcement(190));
            Assert.Equal((new OutlandMatch(), 0), (Outland.Match, Outland.OwnLevel));
            Parse(BuildFrame(0x00, 0x60, [2, .. WorldBossTimesTests.Event(220101, state: 1, Now - 60_000), .. WorldBossTimesTests.Event(300002, state: 1, Now - 180_000)]));
            Parse(BuildFrame(0x00, 0x61, State(190, 1)));
            Assert.Equal(new OutlandMatch(Until: Now), Outland.Match);

            Parse(BuildFrame(0x04, 0x65, Phase(1, Now, 20, players: 100)));
            var match = new OutlandMatch(1, Now, Now + 20_000, Players: 100);
            Assert.Equal((match, 1), (Outland.Match, Outland.OwnLevel));
            Parse(BuildFrame(0x03, 0x65, [98, 0]));
            Parse(BuildFrame(0x08, 0x8d, [2, 0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]));
            Assert.Equal((match = match with { Left = 98 }, 2), (Outland.Match, Outland.OwnLevel));

            // The lower level in the poison's second stage, the middle one opening, the upper one closed.
            Parse(BuildFrame(0x01, 0x65, Phase(4, Now + 380_000, 180)));
            Parse(BuildFrame(0x02, 0x40, Levels(190, 3, 6, 5)));
            match = match with { Phase = 4, From = Now + 380_000, Until = Now + 560_000, Lower = 2 };
            Assert.Equal(match, Outland.Match);
            // Nothing the game never sent: a phase 7, a time that isn't one, a list that's cut off.
            Parse(BuildFrame(0x01, 0x65, Phase(7, Now, 20)));
            Parse(BuildFrame(0x01, 0x65, Phase(5, 20, 20)));
            Parse(BuildFrame(0x02, 0x40, Levels(190, 4, 4, 4)[..^2]));
            Assert.Equal(match, Outland.Match);

            // The poison on you, by its effect; not what it takes from others, nor another effect on you.
            Parse(Tick(target: 8, damage: 1_000, effect: 5_009_001));
            Parse(Tick(You, damage: 1_000, effect: 5_009_009));
            Assert.Equal(match, Outland.Match);
            Parse(Tick(You, damage: 1_346, effect: 5_009_001));
            Assert.Equal(match = match with { Hit = 1_346, HitAt = Now }, Outland.Match);

            Parse(BuildFrame(0x00, 0x65, [52, 0, 100, 0, .. new byte[12]]));
            Parse(BuildFrame(0x00, 0x61, State(190, 3)));
            Assert.Equal(match with { Place = 52, IsOver = true }, Outland.Match);
            // The next waiting room and its match start anew.
            Parse(MapArrivalTests.Announcement(190));
            Assert.Equal((new OutlandMatch(), 0), (Outland.Match, Outland.OwnLevel));
            Parse(BuildFrame(0x04, 0x65, Phase(1, Now, 20, players: 40)));
            Assert.Equal(new OutlandMatch(1, Now, Now + 20_000, Players: 40), Outland.Match);
            Parse(MapArrivalTests.Announcement(1_010));
            Assert.Null(Outland.Match);
            Assert.Equal(0, Outland.OwnLevel);
            // An overlay started in the middle of one knows it by the messages that come nowhere else, and its scene the map.
            var scene = new SceneLiveReadModel();
            using var late = Parser(scene, out _);
            ParseWith(late, BuildFrame(0x03, 0x65, [12, 0]));
            scene.Owner.Refresh();
            Assert.Equal((new OutlandMatch(Left: 12), 190u), (Outland.Match, scene.Owner.Boundary.CurrentMapId));

            void Parse(byte[] packet) => ParseWith(parser, packet);
            static void ParseWith(PacketFrameParser by, byte[] packet) => by.ParsePacketEntry(packet, new TcpConnection(1, 2, 3, 4), new PacketProcessingTimestamp(Now, 0), 1);
        }
        finally
        {
            Outland.Clear();
            WorldBossTimes.Clear();
        }
    }

    // Each kill counts for who did it, also after they're out themselves (their damage over time goes on), none for the
    // poison's, and once if it comes twice; the same name on another server is someone else. The most kills first, of as many
    // those still in it.
    [Fact]
    public void The_Kill_Feed_Counts_Kills_And_Tells_Who_Is_Out()
    {
        try
        {
            Outland.Clear();
            Kill(("Abcd", 3, 2_304), ("Efgh", 6, 1_301));
            Kill(("Abcd", 3, 2_304), ("Efgh", 6, 1_301));
            Kill(("Efgh", 6, 1_301), ("Ijkl", 4, 2_304));
            Kill(("Mnop", 12, 2_305), ("Qrst", 9, 2_304));
            Kill(("Mnop", 12, 2_305), ("Ijkl", 8, 1_304));
            Kill(null, ("Abcd", 3, 2_304));
            Outland.Observe(0x02, 0x65, Player(("Qrst", 9, 2_304), level: 5));
            Outland.Observe(0x02, 0x65, new byte[8]);
            Assert.Equal(
            [
                new OutlandKiller("Mnop", 2_305, CharacterClass.Brawler, Level: 5, Kills: 2),
                new OutlandKiller("Abcd", 2_304, CharacterClass.Templar, Level: 5, Kills: 1, IsOut: true),
                new OutlandKiller("Efgh", 1_301, CharacterClass.Elementalist, Level: 5, Kills: 1, IsOut: true),
            ], Outland.Killers());
            Kill(("Qrst", 9, 2_304), ("Abcd", 2, 1_304));
            Kill(("Efgh", 5, 2_304), ("Qrst", 7, 1_304));
            Assert.Equal([("Mnop", 2_305), ("Efgh", 2_304), ("Abcd", 2_304), ("Efgh", 1_301), ("Qrst", 2_304)], Outland.Killers().Select(static one => (one.Name, one.ServerId)));

            Outland.Observe(0x04, 0x65, Phase(1, Now, 20, players: 100));
            Assert.Empty(Outland.Killers());
        }
        finally
        {
            Outland.Clear();
        }
    }

    // The level a killer had with their last kill, or as they died; a higher one told since then in sight, as they gain it or come
    // back, never a lower one. Whoever is in sight has their kills. The same name on another server is someone else. A level the game
    // never has isn't shown.
    [Fact]
    public void A_Killer_In_Sight_Is_Known_By_Name_And_Server()
    {
        try
        {
            Outland.Clear();
            Outland.Entering(190);
            Sight(5, level: 2);
            Kill(("Abcd", 3, 2_304), ("Efgh", 6, 1_301), level: 3);
            Assert.Equal(3, Level());
            Kill(("Abcd", 3, 2_304), ("Ijkl", 6, 1_301), level: 5);
            Assert.Equal(5, Level());
            Outland.Observe(0x91, 0x8d, [5, 7, 0, 0, 0]);
            Assert.Equal(7, Level());
            Sight(6, level: 6);
            Sight(7, level: 12, server: 1_304);
            Assert.Equal(7, Level());
            Sight(6, level: 9);
            Assert.Equal(9, Level());
            Kill(("Mnop", 12, 2_305), ("Abcd", 3, 2_304), level: 11);
            Assert.Equal((11, 2, 0, 0), (Level(), Outland.KillsOf(6), Outland.KillsOf(7), Outland.KillsOf(8)));
            Kill(("Abcd", 3, 2_304), ("Qrst", 6, 1_301), level: 1_000);
            Assert.Equal((0, 3), (Level(), Outland.KillsOf(6)));

            static void Sight(int player, int level, long server = 2_304) =>
                Outland.Spawned(player, [.. Packet4536PcMetadataParserTests.GearBlock(server << 48 | 0x3_1234, [7, 21], level, gearScore: 4), 0], "Abcd");
            static int Level() => Outland.Killers().Single(static one => one.Name == "Abcd").Level;
        }
        finally
        {
            Outland.Clear();
        }
    }

    // As a player comes into sight: their level and the gear they wear, by its colours. While in sight: a level gained, a piece
    // that takes another's place, everything gone as they die. Of you, and of anyone never seen, only what adds up: from the
    // match's start on it does.
    [Fact]
    public void A_Player_Has_Their_Level_And_Gear()
    {
        try
        {
            Outland.Clear();
            using var parser = Parser(new SceneLiveReadModel(), out _);
            // A green weapon, a blue guard and a yellow helmet; nothing else (a heroic one, a consumable, Season 2's normal gear).
            byte[] spawn = [5, 0x07, 0x04, .. "Abcd"u8, 0x05, 0, 0, 0, 0x02, .. new byte[40],
                .. Packet4536PcMetadataParserTests.GearBlock(0x0900_0000_0003_1234, [7, 21, 33, 150], level: 6, gearScore: 4),
                .. Items(118_050_002, 118_140_001, 218_030_003, 218_120_001, 118_250_001, 118_050_012, 110_350_001), 0];
            Parse(BuildFrame(0x45, 0x36, spawn));
            Assert.False(Outland.TryGetFighter(5, out _));
            Parse(MapArrivalTests.Announcement(190));
            Parse(BuildFrame(0x45, 0x36, spawn));
            Assert.True(Outland.TryGetFighter(5, out var fighter));
            Assert.Equal((6, 1, 1, 1, 9), (fighter.Level, fighter.Green, fighter.Blue, fighter.Yellow, fighter.Points));
            Assert.Equal([5, 4, 3, 0, 0, 0], Enumerable.Range(0, 6).Select(fighter.Quality));
            Assert.Equal(("Abcd", 0x0900), fighter.Who);

            Parse(BuildFrame(0x91, 0x8d, [5, 7, 0, 0, 0]));
            Parse(BuildFrame(0x1c, 0x56, Change(5, pieces: 3, 118_050_002, 118_030_001)));
            Parse(BuildFrame(0x1c, 0x56, Change(5, pieces: 4, 0, 218_350_001)));
            Assert.Equal((7, 1, 1, 2, 13), Of(5));
            Parse(BuildFrame(0x1c, 0x56, [5, 1, 0, 0, 0, 2, .. Items(118_030_001, 0, 218_350_001, 0)]));
            Assert.Equal((7, 0, 0, 0, 0), Of(5));

            Parse(BuildFrame(0x04, 0x65, Phase(1, Now, 20, players: 100)));
            Parse(BuildFrame(0x1c, 0x56, Change(You, pieces: 1, 0, 118_050_001)));
            Parse(BuildFrame(0x1c, 0x56, Change(You, pieces: 2, 0, 218_240_001)));
            Assert.Equal((0, 1, 1, 0, 5), Of(You));
            Parse(BuildFrame(0x1c, 0x56, Change(9, pieces: 4, 0, 218_240_001)));
            Assert.False(Outland.TryGetFighter(9, out _));

            (int, int, int, int, int) Of(int player)
            {
                Assert.True(Outland.TryGetFighter(player, out var one));
                return (one.Level, one.Green, one.Blue, one.Yellow, one.Points);
            }

            void Parse(byte[] packet) => parser.ParsePacketEntry(packet, new TcpConnection(1, 2, 3, 4), new PacketProcessingTimestamp(Now, 0), 1);
        }
        finally
        {
            Outland.Clear();
        }
    }

    // In the Outland everyone is on their own: also those of your side, server and race are enemies, as they aren't elsewhere.
    [Theory]
    [InlineData(1_010u, false)]
    [InlineData(190u, true)]
    public void Everyone_There_Is_An_Enemy(uint map, bool enemy)
    {
        try
        {
            var scene = new SceneLiveReadModel();
            using var parser = Parser(scene, out var sink);
            foreach (var frame in (byte[][])[MapArrivalTests.Announcement(map), MapArrivalTests.Arrival()])
                parser.ParsePacketEntry(frame, new TcpConnection(1, 2, 3, 4), new PacketProcessingTimestamp(Now, 0), 1);
            var source = new PacketObservationSource(Now + 10, 1, 0, 0, 10, default);
            sink.AppendNickname(in source, You, "Abcd", isLocalPlayer: true, originServerId: 2_304, side: 2);
            sink.AppendNickname(in source, 5, "Efgh", characterClass: CharacterClass.Ranger, originServerId: 2_304, side: 2);
            sink.CompleteFlush(1);
            var players = new List<SightPlayer>();
            scene.CopySightPlayersTo([5], 0, players, out _);
            Assert.Equal((true, enemy), (Assert.Single(players).Known, players[0].IsEnemy));
        }
        finally
        {
            Outland.Clear();
        }
    }

    private static PacketFrameParser Parser(SceneLiveReadModel scene, out IRuntimeObservationSink sink)
    {
        sink = SceneSinkFactory.CreateForLive(scene)();
        return new PacketFrameParser(sink, null, null, new PacketPlayerGroupState { LocalPlayerId = You });
    }

    // [2 bytes][u8 phase][u64 from][u64 until], and as a match begins [u16][u16 players].
    internal static byte[] Phase(byte phase, long from, int seconds, ushort? players = null) =>
        [1, 1, phase, .. BitConverter.GetBytes(from), .. BitConverter.GetBytes(from + seconds * 1_000L), .. players is { } all ? [0, 0, .. BitConverter.GetBytes(all)] : Array.Empty<byte>()];

    // [u32 map][u8 count], then of the lower, the middle and the upper level [u32 level][u8 state][u64 since], and a byte.
    internal static byte[] Levels(uint map, params byte[] states) =>
        [.. BitConverter.GetBytes(map), (byte)states.Length, .. states.SelectMany(static (state, at) => (byte[])[(byte)(at + 1), 0, 0, 0, state, .. BitConverter.GetBytes(Now)]), 0];

    // [u32 map][u8 state][u64 from][u64 until].
    internal static byte[] State(uint map, byte state) => [.. BitConverter.GetBytes(map), state, .. BitConverter.GetBytes(Now), .. new byte[8]];

    // A kill in the feed: the killer (null: the poison), then who they killed, both at that level.
    internal static void Kill((string, byte, ushort)? killer, (string, byte, ushort) victim, int level = 5) =>
        Outland.Observe(0x02, 0x65, [.. killer is { } by ? Player(by, level) : new byte[8], .. Player(victim, level)]);

    // [u8 length][name][u8 class][u32 level][u16 server].
    private static byte[] Player((string Name, byte Class, ushort Server) one, int level) =>
        [(byte)one.Name.Length, .. System.Text.Encoding.ASCII.GetBytes(one.Name), one.Class, .. BitConverter.GetBytes(level), .. BitConverter.GetBytes(one.Server)];

    // [varint player][u32 1 + pieces][u8 changes][u8 slot][u32 the old piece or 0][some bytes][u32 the new one][some bytes].
    internal static byte[] Change(byte player, int pieces, uint old, uint piece) =>
        [player, .. BitConverter.GetBytes(pieces + 1), 1, 0x10, .. Items(old), 1, 2, 3, .. Items(piece), 0, 0];

    private static byte[] Items(params uint[] items) => [.. items.SelectMany(BitConverter.GetBytes)];

    // A tick of an effect: [varint target][varint mode][varint source][varint][u32][varint damage][u32 effect].
    private static byte[] Tick(byte target, int damage, uint effect) =>
        BuildFrame(0x05, 0x38, [target, 2, 9, 1, 0, 0, 0, 0, .. PacketPlayerGroupParserTests.VarInts(damage), .. Items(effect)]);
}
