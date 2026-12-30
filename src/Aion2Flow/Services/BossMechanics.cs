using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cloris.Aion2Flow.Services.Settings;

namespace Cloris.Aion2Flow.Services;

// What the bosses' casts are and in which order they come, for the frame "Next mechanic" (build 154, the user's wish of 28
// Dec 2026): Assets/boss-mechanics.json, made from their recorded fights and from names checked against them (with
// tools/boss-mechanics, outside the repository). The game names few of its bosses' casts, the others are all "Attack".
// A mechanic has the casts that open it, each a new one of it (its variants together: from the left, from the right), and
// its parts, the casts and hits that belong to one already under way. Its key is its lowest opening cast, the number the
// player sees too; a cast the file doesn't have is a mechanic of its own. The file's fights and those of this session
// (Remember) say what follows what.
// The file's names go by the user's rule (build 157, the same day): what the attack is, a colon, then what to do about it,
// which can be read alone; one without a colon has nothing to be done, or nobody knows what.
// The player's part of it is kept in the settings (build 156, the user's wish of the same day): names of their own, their
// ticks, whether the frame shows an attack, and the attacks met that the file doesn't have. Used on the UI thread only.
internal sealed partial class BossMechanics
{
    // One mechanic of a fight: when it goes off (ms) and the boss's HP then (in a fight of this session: as its cast began).
    public readonly record struct Step(int Key, long At, double HpPercent);

    // A fight of a boss (its NPC code).
    public sealed record Fight(int Boss, Step[] Steps);

    // A dungeon for the settings' list. Kind: "expedition", "transcendence" or "sanctuary", null for another place. Maps: its
    // maps' numbers; the first one has its name. Bosses: one version's code of each, in the order they're killed in.
    public sealed record Dungeon(string? Kind, uint[] Maps, int[] Bosses);

    // Shown: something to react to, not a plain swing; null for one the file doesn't have. LandsAfter: ms from the cast going
    // off to the moment that matters. CastTime: how long it's cast at least, 0 if at once or not known. Names: by language,
    // null where the game's own does.
    private sealed record Mechanic(bool? Shown, int LandsAfter, int CastTime, Dictionary<string, string>? Names);

    // The longest name of the player's own.
    public const int MaxNameLength = 40;

    // An attack the file doesn't have is worth showing at first with a cast time from this on, or with a name of its own.
    private const int LongCastMilliseconds = 1_000;
    // One of the many casts the game only calls "Attack", in every language (Eternal Ludra's swing at the tank).
    private const int Nameless = 1_803_050;

    private readonly GameResourceService _resources;
    private readonly SettingsService _settings;
    private readonly Dictionary<int, int> _opens = [], _parts = [];
    private readonly HashSet<int> _ends = [];
    private Dictionary<int, Mechanic> _mechanics = [];
    private readonly Dictionary<int, List<(Fight Fight, int Index)>> _places = [];
    // The bosses of the file's fights, each with the one whose version he is (normal, hard).
    private readonly Dictionary<int, int> _versions = [];
    // Each boss's attacks: the file's bosses, then those met.
    private OrderedDictionary<int, HashSet<int>> _attacks = [];

    public BossMechanics(Stream json, GameResourceService resources, SettingsService settings)
    {
        (_resources, _settings) = (resources, settings);
        using var document = JsonDocument.Parse(json);
        foreach (var entry in document.RootElement.GetProperty("mechanics").EnumerateArray())
        {
            var opens = Numbers(entry, "opens");
            var parts = Numbers(entry, "parts");
            var key = opens.Length > 0 ? opens.Min() : parts.Min();
            foreach (var skill in opens)
                _opens.Add(skill, key);
            foreach (var skill in parts)
                _parts.Add(skill, key);
            _ends.UnionWith(Numbers(entry, "ends"));
            _mechanics.Add(key, new Mechanic(entry.TryGetProperty("show", out var show) && show.GetBoolean(), Milliseconds("hit"), Milliseconds("cast"),
                entry.TryGetProperty("name", out var name) ? name.EnumerateObject().ToDictionary(static text => text.Name, static text => text.Value.GetString() ?? "") : null));

            int Milliseconds(string seconds) => entry.TryGetProperty(seconds, out var value) ? (int)Math.Round(value.GetDouble() * 1_000) : 0;
        }

        foreach (var fight in document.RootElement.GetProperty("fights").EnumerateArray())
        {
            // Three numbers a step: the mechanic's key less the fight's base, tenths of a second since the step before, HP in %.
            var skills = fight.GetProperty("base").GetInt32();
            var numbers = Numbers(fight, "casts");
            var steps = new Step[numbers.Length / 3];
            for (var (i, at) = (0, 0L); i < steps.Length; i++)
                steps[i] = new Step(skills + numbers[3 * i], at += numbers[3 * i + 1] * 100, numbers[3 * i + 2]);
            var boss = fight.GetProperty("boss").GetInt32();
            _versions[boss] = fight.TryGetProperty("of", out var of) ? of.GetInt32() : boss;
            Remember(boss, steps);
            foreach (var step in steps)
                Learn(boss, step.Key, 0);
        }

        // Attacks none of these fights has, always broken off or never seen: the file says whose they are.
        foreach (var entry in document.RootElement.GetProperty("mechanics").EnumerateArray())
        {
            foreach (var boss in Numbers(entry, "bosses"))
                Learn(boss, Numbers(entry, "opens").Min(), 0);
        }

        Dungeons = document.RootElement.TryGetProperty("dungeons", out var dungeons)
            ? [.. dungeons.EnumerateArray().Select(static dungeon => new Dungeon(dungeon.TryGetProperty("kind", out var kind) ? kind.GetString() : null,
                [.. Numbers(dungeon, "maps").Select(static map => (uint)map)], Numbers(dungeon, "bosses")))]
            : [];

        // Not one that belongs to another attack in the file by now.
        foreach (var met in settings.Current.BossesMet)
        {
            foreach (var (skill, castTime) in met.Attacks)
            {
                if (OpenedBy(skill) is { } key)
                    Learn(met.Boss, key, castTime);
            }
        }

        // An attack that belongs to another one in the file by now takes the player's name and tick for it along, unless that
        // one has its own.
        if (settings.Current.BossAttackNames.Keys.Concat(settings.Current.BossAttacksShown.Keys).Any(IsMoved))
        {
            settings.Update(kept =>
            {
                Move(kept.BossAttackNames);
                Move(kept.BossAttacksShown);
            });
        }

        bool IsMoved(int skill) => OpenedBy(skill) is { } key && key != skill;

        void Move<T>(Dictionary<int, T> own)
        {
            foreach (var skill in own.Keys.Where(IsMoved).Order().ToArray())
            {
                own.TryAdd(OpenedBy(skill)!.Value, own[skill]);
                own.Remove(skill);
            }
        }

        static int[] Numbers(JsonElement entry, string list) => entry.TryGetProperty(list, out var numbers) ? [.. numbers.EnumerateArray().Select(static number => number.GetInt32())] : [];
    }

    public static BossMechanics Load(GameResourceService resources, SettingsService settings) => new(typeof(BossMechanics).Assembly.GetManifestResourceStream("boss-mechanics.json")
        ?? throw new InvalidOperationException("boss-mechanics.json is missing from the program."), resources, settings);

    // The names, the ticks or the known attacks changed; Version counts that.
    public event EventHandler? Changed;

    public int Version { get; private set; }

    // Where these are kept, and what the boss review was last set to.
    public SettingsService Settings => _settings;

    // The casts that open a mechanic, whoever casts them (BossCasts.Listen).
    public IReadOnlySet<int> Openers => _opens.Keys.ToHashSet();

    // The mechanic this cast opens; null: it's part of one under way.
    public int? OpenedBy(int skill) => _parts.ContainsKey(skill) ? null : _opens.GetValueOrDefault(skill, skill);

    // Whether this cast ends the one of its kind that still runs, before it lands: Rahu's bomb, once its carrier has died or
    // the next one comes (one that nobody took is lost without a word from the server).
    public bool Ends(int skill) => _ends.Contains(skill);

    // The mechanic a cast or a hit belongs to.
    public int KeyOf(int skill) => _parts.TryGetValue(skill, out var key) ? key : _opens.GetValueOrDefault(skill, skill);

    // Whether two are one thing to the player: the same one, or two of one name (Ludra's crosses: his cast, his helpers'),
    // whatever the player called them.
    public bool AreAlike(int a, int b) => a == b || EnglishName(a) is { } name && name == EnglishName(b);

    private string? EnglishName(int key) => _mechanics.TryGetValue(key, out var mechanic) ? mechanic.Names?.GetValueOrDefault("en") : null;

    // Whether the frame shows it: by the player's own tick, else by the file; one the file doesn't have by its cast or name.
    public bool IsShown(int key) => _settings.Current.BossAttacksShown.TryGetValue(key, out var own) ? own
        : _mechanics.TryGetValue(key, out var mechanic) && (mechanic.Shown ?? (mechanic.CastTime >= LongCastMilliseconds || HasGameName(key)));

    // Whether the file doesn't show it at first: a plain swing, or one it doesn't have.
    public bool IsPlain(int key) => !_mechanics.TryGetValue(key, out var mechanic) || mechanic.Shown != true;

    public int LandsAfter(int key) => _mechanics.TryGetValue(key, out var mechanic) ? mechanic.LandsAfter : 0;

    public int CastTime(int key) => _mechanics.TryGetValue(key, out var mechanic) ? mechanic.CastTime : 0;

    // The player's own name for it, else its first one.
    public string Name(int key) => _settings.Current.BossAttackNames.GetValueOrDefault(key) ?? FirstName(key);

    // What to do about it: what comes after the colon in the player's own name or the file's, "jump twice" of "Stomp: jump
    // twice"; the whole name where there's no such thing, as in the game's own: "Beschwörung: Giftzone" doesn't tell it.
    public string ToDo(int key) =>
        (_settings.Current.BossAttackNames.GetValueOrDefault(key) ?? NameInFile(key)) is { } name && AfterColon().Match(name) is { Success: true } match
            ? match.Groups[1].Value : Name(key);

    // With or without a space after it, but not a time's ("Wipe at 4:30", "4：30") nor a smiley's ("Wipe :(").
    [GeneratedRegex(@"(?:[:：](?=\s)|(?<=[^\s\d])[:：]|(?<=\d)[:：](?!\d))\s*(\S.*)")]
    private static partial Regex AfterColon();

    // The file's name, else the game's. One without a name, or that the game only calls "Attack", goes by its number too:
    // "Attack 1606140".
    public string FirstName(int key) =>
        NameInFile(key) ?? (HasGameName(key) ? _resources.ResolveSkillName(key) : $"{_resources.ResolveSkillName(Nameless)} {key}");

    // In the overlay's language (the file has "de", and "zh-TW"), English where it has none in it.
    private string? NameInFile(int key) => _mechanics.TryGetValue(key, out var mechanic) && mechanic.Names is { } names
        ? names.GetValueOrDefault(_resources.CurrentLanguage) ?? names.GetValueOrDefault(_resources.CurrentLanguage[..2]) ?? names.GetValueOrDefault("en") : null;

    private bool HasGameName(int key) =>
        _resources.ResolveSkillName(key) is var name && !name.All(char.IsAsciiDigit) && name != _resources.ResolveSkillName(Nameless);

    // A fight to tell the next one by: one of the file's, or one just fought.
    public void Remember(int boss, Step[] steps)
    {
        var fight = new Fight(boss, steps);
        for (var i = 0; i < steps.Length - 1; i++)
        {
            if (!_places.TryGetValue(steps[i].Key, out var places))
                _places[steps[i].Key] = places = [];
            places.Add((fight, i));
        }
    }

    // Whether a fight of boss `of` says anything about this one: his own, or another version's of him. Not another boss's who
    // shares a cast with him (Ketu's beam wall is Ludra's too). A boss the file doesn't have may be a version of any.
    public bool TellsOf(int of, int boss) => of == boss || !_versions.TryGetValue(boss, out var version) || _versions.GetValueOrDefault(of) == version;

    // Where a mechanic stands in the remembered fights, but for their last one, which nothing follows.
    public IReadOnlyList<(Fight Fight, int Index)> Places(int key) => _places.TryGetValue(key, out var places) ? places : [];

    // --- For the settings' list (BossAttacksViewModel)

    public IReadOnlyList<Dungeon> Dungeons { get; }

    // The bosses with known attacks: the file's, then those met, in the order met.
    public IReadOnlyCollection<int> Bosses => _attacks.Keys;

    public IReadOnlySet<int> AttacksOf(int boss) => _attacks.TryGetValue(boss, out var attacks) ? attacks : [];

    // The map a boss was met on, 0 if that isn't known (the file's bosses are in Dungeons).
    public uint MapOf(int boss) => _settings.Current.BossesMet.Find(met => met.Boss == boss)?.Map ?? 0;

    // An attack seen in a fight of this boss (0: his code isn't known) on this map (0: nor is that), cast for castTime ms (0:
    // at once, or its beginning wasn't seen). A new one is kept in the settings, for good, with him. A plain one that the file
    // has makes no new boss by itself: Durvati's Poison Fluid does nothing else, and the game's data calls it a boss too.
    public void Meet(int boss, uint map, int key, int castTime)
    {
        if (!_attacks.ContainsKey(boss) && _mechanics.TryGetValue(key, out var mechanic) && mechanic.Shown == false)
            return;

        if (!Learn(boss, key, castTime) && (map == 0 || !_settings.Current.BossesMet.Exists(met => met.Boss == boss && met.Map == 0)))
            return;

        if (boss != 0)
            _settings.Update(settings => Keep(settings, boss, map, key, castTime));
        Tell();
    }

    // Ticks attacks or unticks them; null: back to what they were at first.
    public void Show(IEnumerable<int> keys, bool? shown)
    {
        _settings.Update(settings =>
        {
            foreach (var key in keys)
            {
                if (shown is { } own)
                    settings.BossAttacksShown[key] = own;
                else
                    settings.BossAttacksShown.Remove(key);
            }
        });
        Tell();
    }

    // Gives attacks a name of the player's own; an empty one, or their first one, takes it away again.
    public void Rename(IEnumerable<int> keys, string? name)
    {
        _settings.Update(settings =>
        {
            foreach (var key in keys)
                SetName(settings, key, Clean(name));
        });
        Tell();
    }

    // To pass on: each boss with an attack the player named, ticked or unticked, with all his attacks as they are now, his
    // versions' too. One changed only at attacks that another boss has as well: just those, as it may have been the other one
    // the player meant.
    public BossAttacksFile Export()
    {
        var (names, shown) = (_settings.Current.BossAttackNames, _settings.Current.BossAttacksShown);
        var file = new BossAttacksFile { Format = BossAttacksFile.FormatName, Version = 1 };
        var bosses = _attacks.GroupBy(boss => _resources.ResolveNpcName(boss.Key)).ToArray();
        foreach (var boss in bosses)
        {
            var changed = boss.SelectMany(static version => version.Value).Where(key => names.ContainsKey(key) || shown.ContainsKey(key)).ToHashSet();
            var whole = changed.Any(key => bosses.Count(other => other.Any(version => version.Value.Contains(key))) == 1);
            foreach (var (code, attacks) in boss)
            {
                var keys = attacks.Where(key => whole || changed.Contains(key)).Order().ToArray();
                if (keys.Length == 0)
                    continue;

                file.Bosses.Add(new BossAttacksFile.Boss
                {
                    Code = code,
                    Name = boss.Key,
                    Map = MapOf(code),
                    Attacks = [.. keys.Select(key => new BossAttacksFile.Attack
                    {
                        Id = key, Name = names.GetValueOrDefault(key), Show = IsShown(key), Cast = _mechanics.TryGetValue(key, out var mechanic) && mechanic.Shown is null ? mechanic.CastTime : 0
                    })]
                });
            }
        }

        return file;
    }

    // Takes in another player's names and, with ticks, what the file shows and what not. What it doesn't have stays as it is;
    // its attacks that aren't known here join their boss. What it returns takes all of that back.
    public Action Import(BossAttacksFile file, bool ticks)
    {
        // It works on copies, as each change of the settings does.
        var (before, attacks, mechanics) = (_settings.Current, _attacks, _mechanics);
        _attacks = new(attacks.Select(static boss => KeyValuePair.Create(boss.Key, boss.Value.ToHashSet())));
        _mechanics = new(mechanics);
        _settings.Update(settings =>
        {
            foreach (var boss in file.Bosses)
            {
                var given = boss.Attacks.Select(attack => OpenedBy(attack.Id)).ToHashSet();
                // From the highest number down, so of an attack's variants its own number has the last word.
                foreach (var attack in boss.Attacks.OrderByDescending(static attack => attack.Id))
                {
                    if (OpenedBy(attack.Id) is not { } key)
                        continue;

                    if (Learn(boss.Code, key, attack.Cast))
                        Keep(settings, boss.Code, boss.Map, key, attack.Cast);
                    // Also for those that are one thing with it to the player, where the file has only this one.
                    foreach (var one in AttacksOf(boss.Code).Where(other => other == key || AreAlike(other, key) && !given.Contains(other)))
                    {
                        if (attack.Name is not null)
                            SetName(settings, one, attack.Name);
                        if (ticks && attack.Show is { } shown)
                            settings.BossAttacksShown[one] = shown;
                    }
                }
            }
        });
        Tell();
        return () =>
        {
            _settings.Update(settings =>
            {
                settings.BossAttackNames = new(before.BossAttackNames);
                settings.BossAttacksShown = new(before.BossAttacksShown);
                settings.BossesMet = [.. before.BossesMet];
            });
            (_attacks, _mechanics) = (attacks, mechanics);
            Tell();
        };
    }

    // A name as typed or from another player's file: on one line, without characters nobody sees (they could turn the text
    // round), and not too long. Null if nothing is left.
    internal static string? Clean(string? name)
    {
        var words = string.Concat((name ?? "").Select(static c => char.IsWhiteSpace(c) ? ' ' : c).Where(static c => char.GetUnicodeCategory(c) is not (UnicodeCategory.Control or UnicodeCategory.Format)))
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var clean = string.Join(' ', words);
        if (clean.Length > MaxNameLength)
            clean = clean[..MaxNameLength];
        // Nor half of a character made of two, cut here or by the box it was typed in.
        clean = (clean.Length > 0 && char.IsHighSurrogate(clean[^1]) ? clean[..^1] : clean).TrimEnd();
        return clean.Length > 0 ? clean : null;
    }

    private void SetName(AppSettings settings, int key, string? name)
    {
        if (name is null || name == FirstName(key))
            settings.BossAttackNames.Remove(key);
        else
            settings.BossAttackNames[key] = name;
    }

    // Whether that was new: an attack this boss (0: not known who) wasn't known for, or that one the file doesn't have is cast
    // for a second and more, as the first time only its end may have been seen.
    private bool Learn(int boss, int key, int castTime)
    {
        var isNew = boss != 0 && (_attacks.TryGetValue(boss, out var attacks) ? attacks : _attacks[boss] = []).Add(key);
        if (_mechanics.TryGetValue(key, out var mechanic) && !(mechanic is { Shown: null, CastTime: < LongCastMilliseconds } && castTime >= LongCastMilliseconds))
            return isNew;

        _mechanics[key] = new Mechanic(null, 0, castTime, null);
        return true;
    }

    private static void Keep(AppSettings settings, int boss, uint map, int key, int castTime)
    {
        var index = settings.BossesMet.FindIndex(met => met.Boss == boss);
        var before = index >= 0 ? settings.BossesMet[index] : new BossMet { Boss = boss };
        var met = before with
        {
            Map = before.Map != 0 ? before.Map : map,
            Attacks = new(before.Attacks) { [key] = Math.Max(before.Attacks.GetValueOrDefault(key), castTime) }
        };
        if (index >= 0)
            settings.BossesMet[index] = met;
        else
            settings.BossesMet.Add(met);
    }

    private void Tell()
    {
        Version++;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
