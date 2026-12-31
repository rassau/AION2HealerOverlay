namespace Cloris.Aion2Flow.SceneRuntime.Stores;

// Which debuffs a heal can take off a player, for the group frame's violet frame (build 162, the user's wish, 31 Dec 2026).
// Neither the game's data nor the message that puts a debuff on tells it, but the one that ends an effect does (0x2C38, result
// 11): who took it off, with which skill. So it's learned from the healers' skills (GroupFrameTracker), per effect: the id an
// effect opens with (0x2A38's first), as one skill can put on debuffs of both kinds.
// - A debuff such a skill took off can be taken off, whatever was learned before.
// - One still there after such a skill landed can't: with Radiant Recovery and Recuperation, which only take one or two stacks
//   (each stack is an effect of its own), if the skill took nothing off at all; with Absolution, which takes them all from
//   level 10 on, in any case.
// Of 8,215 debuffs found still there in 181 recordings and histories, 2 were of a kind that had been taken off elsewhere.
public sealed class DebuffRemoval
{
    // One cast's messages come up to 50 ms apart; 120, 300 and 600 ms gave the same.
    internal const long JudgeAfterMilliseconds = 300;

    private readonly Dictionary<uint, bool> _known = [];
    private readonly Dictionary<uint, bool> _learned = [];
    private bool _unsaved;

    public DebuffRemoval()
    {
        foreach (var effect in TakenOff)
            _known.Add(effect, true);
        foreach (var effect in Stayed)
            _known.Add(effect, false);
    }

    // Whether it goes on learning (the user's switch); what it knows counts either way.
    public bool Learns { get; set; }

    // Whether a heal can take this effect off, null while nobody has seen one try: it then turns the violet frame on as well.
    public bool? IsRemovable(uint effect) => _known.TryGetValue(effect, out var removable) ? removable : null;

    // What the settings kept of it.
    public DebuffRemoval Load(Dictionary<uint, bool> learned)
    {
        var unsaved = _unsaved;
        foreach (var (effect, removable) in learned)
            Learn(effect, removable);
        _unsaved = unsaved;
        return this;
    }

    // For the settings, once there's something new: all it learned beyond the lists below.
    public Dictionary<uint, bool>? TakeLearned()
    {
        if (!_unsaved)
            return null;

        _unsaved = false;
        return new(_learned);
    }

    internal void Learn(uint effect, bool removable)
    {
        if (effect == 0 || _known.TryGetValue(effect, out var known) && (known || !removable))
            return;

        _known[effect] = _learned[effect] = removable;
        _unsaved = true;
    }

    // Radiant Recovery, Recuperation and Absolution: they take debuffs off whomever they land on. A skill's code without its last
    // four digits, which are its specializations.
    internal static bool TakesOff(int skill) => skill / 10_000 is 1712 or 1812 or 1729;

    // Absolution from level 10 on, where its code has its second specialization.
    internal static bool TakesAll(int skill) => skill / 10_000 == 1729 && skill % 10_000 >= 20;

    // With the healers' other skills that were seen taking debuffs off (Healing Light, Benevolence, Salvation, Healing Touch). Not the
    // skills by which a player only frees themselves (Defiance and its like): they take off debuffs that no heal does.
    internal static bool IsHealers(uint skill) => skill / 10_000 is 1712 or 1812 or 1729 or 1710 or 1716 or 1727 or 1817;

    // What it starts with, learned by the same rule from those recordings (up to 31 Dec 2026): taken off by a heal, and never by one.
    private static ReadOnlySpan<uint> TakenOff =>
    [
        5003131, 12000001, 12000002, 12000011, 12000021, 12000101, 12000121, 12000141, 12000151, 12000161, 12000171, 12000172,
        12000173, 12000175, 12000301, 12000311, 12000321, 12000331, 12000332, 12000341, 12000342, 12000361, 12000461, 12000473,
        12000474, 12000521, 12000540, 12000550, 12000580, 12187051, 12187301, 12196201, 12206101, 12396801, 12402801, 12402802,
        15044301, 15044311, 15044711, 16010502, 16021201, 16045601, 16051103, 16059602, 18025501, 18036204, 18036604, 18036701,
        18037901, 18040702, 18045104, 18047000, 18058305, 19103502, 30010151, 30010161, 30011091, 30011101, 30011161, 100000041,
        100000042, 100000061, 100000111, 100000121, 100000201, 100000301, 100000701, 100000801, 100000802, 100000901, 100001301, 110800101,
        113900201, 113900401, 120900201, 120900202, 120900211, 120900232, 121200201, 121300202, 124100001, 137300071, 137800071, 140500001,
        140500002, 140600001, 140600201, 140600401, 141700301, 150400371, 150500301, 150600261, 150600281, 150600291, 150900001, 151300201,
        151500001, 152000121, 152000421, 152800031, 152800431, 153200201, 153200301, 153200401, 157100071, 157100072, 157500071, 160011091,
        160011131, 161400001, 161400003, 161400005, 161400007, 161500005, 162600001, 163000008, 163300001, 163300201, 170700001, 170700401,
        170701301, 170701401, 170701501, 170702301, 170702401, 170702501, 170703401, 170704501, 170713501, 170723401, 170723501, 170724501,
        170734501, 170800001, 170800101, 170800201, 170801201, 170801401, 170802301, 170802401, 170802501, 170803401, 170803501, 170804501,
        170812501, 170823501, 170824501, 170834501, 173000001, 173000401, 174000001, 174000401, 177600011, 180500401, 180800401, 180900102,
        181300002, 183300301, 187800011,
    ];

    private static ReadOnlySpan<uint> Stayed =>
    [
        30003, 30005, 30071, 5003031, 5003032, 5009000, 5009013, 10000099, 12000064, 12000071, 12000471, 12000476,
        12000478, 12000532, 12183201, 12187001, 12396505, 12402301, 12402302, 12402304, 12402701, 16008101, 16008401, 16009201,
        16010501, 16033501, 16042603, 16043308, 16043701, 16043811, 16043821, 16044811, 16045201, 16047201, 16047702, 16053712,
        16053714, 16056701, 16060900, 16063724, 16068702, 16068705, 16069501, 16069603, 16069604, 16070302, 18005541, 18005602,
        18014001, 18014501, 18014901, 18015001, 18015601, 18015602, 18015921, 18016922, 18017001, 18017002, 18017003, 18017004,
        18017101, 18017102, 18017103, 18017851, 18018601, 18019402, 18019421, 18020001, 18020003, 18020004, 18020008, 18021301,
        18021302, 18021305, 18022801, 18023105, 18025002, 18025401, 18025902, 18025904, 18026101, 18026201, 18027101, 18030131,
        18032013, 18032014, 18034003, 18034004, 18034005, 18034007, 18034009, 18034011, 18034013, 18034104, 18034105, 18034502,
        18034503, 18035402, 18035761, 18036004, 18036011, 18036012, 18037102, 18037201, 18037204, 18041001, 18042111, 18042901,
        18042911, 18043302, 18044003, 18044203, 18044204, 18044207, 18045551, 18045553, 18045557, 18045558, 18045559, 18045911,
        18048901, 18057053, 18057301, 18058001, 18058061, 18058242, 18058265, 18058501, 18064953, 19007002, 19103505, 19105322,
        19991102, 19991103, 100000311, 100000321, 100000322, 111000071, 113900071, 113900072, 130000011, 132200003, 163000002, 181200101,
    ];
}
