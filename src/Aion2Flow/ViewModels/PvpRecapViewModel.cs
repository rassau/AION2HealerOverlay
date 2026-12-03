using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Media;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Stores;
using Cloris.Aion2Flow.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Cloris.Aion2Flow.ViewModels;

// The PvP death recap frame: after the player's latest death (DeathRecap, read from the live scene at every frame tick for
// the damage counted as set) the players who took the most of their HP, as many as set, each with their share of the damage
// taken, their skills that did the most (as many as set) and the debuffs they put on the player; above them how long the
// player lasted from the first hit of those skills, below them all the damage counted. Shown from the death until the set
// time after the respawn, then nothing (the frame is its title line alone). The respawn is the recap's, else the first tick
// that reads the player's HP above 0 or finds the scene not collecting: a map change or a reset starts a scene that never
// saw the death (and has no recap), and what shows stays. A death without players shows nothing.
// ponytail: another damage counted reads the death anew from the scene that saw it; once that scene is gone (a map change, a
// reset) a change applies from the next death. Carry the death over to the next scene if that ever matters.
public sealed partial class PvpRecapViewModel(WinDivertCaptureService captureService, LocalizationService localization, SettingsFlyoutViewModel settings,
    GameResourceService resources, PlayerNameDisplayService names) : ObservableObject
{
    // The death shown, kept once its time is up so that it doesn't show again; when the player came back from it.
    private DeathRecap? _death;
    private long? _respawnedAt;
    // What the rows were built for, null while nothing shows.
    private Shown? _shown;

    public ObservableCollection<PvpRecapPlayerRow> Players { get; } = [];

    // "Died 4.8 s after the first of these attacks"; null while nothing shows.
    [ObservableProperty]
    public partial string? TimeToDeath { get; private set; }

    // "Damage taken: 10,000": every hit counted, players' and NPCs', the sum the shares are of; null while nothing shows.
    [ObservableProperty]
    public partial string? TotalDamage { get; private set; }

    // The frame's own gear opens its part of these.
    public SettingsFlyoutViewModel Settings => settings;

    // Also while folded: it's cheap, and the respawn and the time running out are seen when they happen.
    public void ProcessUiFrame()
    {
        var scene = captureService.Scene;
        Update(scene.ReadLatestDeathRecap(settings.PvpRecapWindowSeconds, out var hp), hp, captureService.CaptureNow.ToUnixTimeMilliseconds(),
            scene.Kind != SceneKind.Boss || scene.BossState == BossSceneState.Recording);
    }

    // recap and hp as the scene reads them (null: no death in this scene, the HP not known yet); now: the capture clock's,
    // which the recap's times are on (Unix ms); collecting: whether the scene journals the player's HP. With "Boss battles
    // only" it doesn't between pulls, so the respawn's HP isn't journaled when the pull ended while the player was dead (or
    // the respawn changed the map): not collecting starts the countdown as an HP above 0 does, or the recap would stay up
    // until the next pull.
    internal void Update(DeathRecap? recap, long? hp, long now, bool collecting = true)
    {
        // A recap of the death shown replaces it too: read for another damage counted, or with its respawn.
        if (recap is not null)
        {
            if (recap.DiedAtMilliseconds != _death?.DiedAtMilliseconds)
                _respawnedAt = null;
            _death = recap;
        }
        // The earlier of the recap's respawn and the one already taken: a pull resumed after the countdown ran out keeps its
        // tracker, whose first HP update then reads as a later respawn and would bring the recap back.
        if (_death is not null)
            _respawnedAt = (recap?.RespawnedAtMilliseconds, _respawnedAt) switch
            {
                ({ } back, { } taken) => Math.Min(back, taken),
                ({ } back, null) => back,
                (null, { } taken) => taken,
                _ => hp > 0 || !collecting ? now : null,
            };

        Shown? shown = _death is { Players.Count: > 0 } && (_respawnedAt is not { } respawned || now < respawned + settings.PvpRecapAfterRespawnSeconds * 1_000L)
            ? new Shown(_death.DiedAtMilliseconds, settings.PvpRecapWindowSeconds, settings.PvpRecapPlayers, settings.PvpRecapSkills, names.ShowPlayerNames,
                names.ShowShortServerName, localization.CurrentLanguage)
            : null;
        if (shown == _shown)
            return;

        _shown = shown;
        Players.Clear();
        TimeToDeath = null;
        TotalDamage = null;
        if (shown is not null)
            Build(_death!);
    }

    private void Build(DeathRecap death)
    {
        var culture = CultureInfo.CurrentCulture;
        var first = death.DiedAtMilliseconds;
        var ordinals = new Dictionary<CharacterClass, int>();
        foreach (var player in death.Players.Take(settings.PvpRecapPlayers))
        {
            var name = NameOf(player, ordinals);
            List<PvpRecapLine> lines = [];
            foreach (var skill in player.Skills.Take(settings.PvpRecapSkills))
            {
                lines.Add(Line(skill.SkillCode, skill.Damage.ToString("N0", culture), null, name, skill.FirstAtMilliseconds));
                first = Math.Min(first, skill.FirstAtMilliseconds);
            }

            // Its level as the game sent it with the debuff (1: none). Not in the time: a debuff still on from before the
            // window (put on before a heal to full HP) counts too, and would stretch the time to before the window.
            foreach (var debuff in player.Debuffs)
                lines.Add(Line(debuff.SkillCode, null, debuff.Level > 1 ? debuff.Level : null, name, debuff.FirstAtMilliseconds));

            var share = death.TotalDamage > 0 ? (long)Math.Round(100d * player.Damage / death.TotalDamage, MidpointRounding.AwayFromZero) : 0;
            Players.Add(new PvpRecapPlayerRow(name, player.Class, string.Create(culture, $"{share}%"), lines));
        }

        TimeToDeath = string.Format(culture, localization["PvpRecap_TimeToDeath"], ((death.DiedAtMilliseconds - first) / 1_000d).ToString("0.0", culture));
        TotalDamage = string.Format(culture, localization["DamageTaken_Footer"], death.TotalDamage.ToString("N0", culture));
    }

    // As the meter names players: by name, with the server where it shows that ("Show player names"); else, like one whose
    // name never came, by class and number in the recap's order ("Ranger 1", "Ranger 2").
    private string NameOf(DeathRecapPlayer player, Dictionary<CharacterClass, int> ordinals)
    {
        if (names.ShowPlayerNames && player.Nickname.Length > 0)
            return names.ShowShortServerName && resources.ResolveShortServerName(player.OriginServerId) is { Length: > 0 } server
                ? $"{player.Nickname}[{server}]"
                : player.Nickname;

        var characterClass = player.Class ?? CharacterClass.None;
        ordinals[characterClass] = ordinals.GetValueOrDefault(characterClass) + 1;
        return names.FormatAnonymousName(player.Class, ordinals[characterClass]);
    }

    // A skill's line or a debuff's (no amount) by the caster's skill, as the group frame shows an aura: its icon (its base
    // skill's where it has none), its name, and on hover what it does, a debuff's at the level it came with.
    private PvpRecapLine Line(int skillCode, string? amount, int? level, string caster, long at)
    {
        var name = resources.ResolveSkillName(skillCode);
        var known = !string.IsNullOrWhiteSpace(name) && name != skillCode.ToString(CultureInfo.InvariantCulture);
        if (!known)
            name = localization["SkillMonitor_UnknownSkill"];
        var icon = resources.ResolveSkillIconAssetName(skillCode) ?? resources.ResolveSkillIconAssetName(resources.ResolveBaseSkillIdForCode(skillCode));
        var tip = level is { } seen
            ? SkillTip.ForSeen(skillCode, name, localization, seen, caster, DateTimeOffset.FromUnixTimeMilliseconds(at))
            : SkillTip.For(skillCode, name, resources.ResolveSkillName(skillCode / 10_000 * 10_000), localization);
        return new PvpRecapLine(name, icon, known ? name[..Math.Min(2, name.Length)] : "?", amount, tip);
    }

    // The death shown, the damage counted (another reads the death anew), how many players and skills each, and how names
    // read.
    private readonly record struct Shown(long DiedAtMilliseconds, int WindowSeconds, int Players, int Skills, bool PlayerNames, bool ServerNames, string Language);
}

// A player in the recap: their class's icon (a sprite sheet: the window shows its top half), name, share of the damage the
// player took ("62%") and lines: their skills, then their debuffs.
public sealed record PvpRecapPlayerRow(string Name, CharacterClass? Class, string Share, IReadOnlyList<PvpRecapLine> Lines)
{
    public IImage? ClassIcon => DisplayIconCache.ResolveClassIcon(Class);
}

// A skill with the damage it did ("10,379"), or a debuff (no amount); FallbackText where the game data has no icon.
public sealed record PvpRecapLine(string Name, string? IconAssetName, string FallbackText, string? Amount, SkillTip Tip)
{
    public bool IsDebuff => Amount is null;
}
