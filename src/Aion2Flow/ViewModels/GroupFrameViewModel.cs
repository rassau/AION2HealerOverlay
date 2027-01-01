using System.Collections.ObjectModel;
using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.Presentation;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Stores;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Audio;
using Cloris.Aion2Flow.Services.Settings;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Cloris.Aion2Flow.ViewModels;

// You and your party with HP as soon as it changes, the debuffs on them, your own auras (HoTs, buffs) and the buffs
// others put on them, with the time they have left; each kind can be turned off in the settings.
public sealed partial class GroupFrameViewModel(WinDivertCaptureService captureService, GameResourceService resources, LocalizationService localization, SettingsFlyoutViewModel settings,
    DigitalTwinService? digitalTwins = null) : ObservableObject
{
    private static readonly IBrush HighHpBrush = new ImmutableSolidColorBrush(Color.Parse("#6FD38A"));
    private static readonly IBrush MidHpBrush = new ImmutableSolidColorBrush(Color.Parse("#E6C65A"));
    private static readonly IBrush LowHpBrush = new ImmutableSolidColorBrush(Color.Parse("#F07C82"));
    internal static readonly IBrush ShieldBrush = new ImmutableSolidColorBrush(Color.Parse("#8CD8FF"));
    internal static readonly IBrush ShieldFadedBrush = new ImmutableSolidColorBrush(Color.Parse("#408CD8FF"));
    // The part of a shield with no HP under it.
    internal static readonly IBrush ShieldOverHpBrush = new ImmutableSolidColorBrush(Color.Parse("#A78BFA"));
    internal static readonly IBrush ShieldOverHpFadedBrush = new ImmutableSolidColorBrush(Color.Parse("#40A78BFA"));
    // A shield blinks for this long before its aura ends, faded every other 250 ms.
    private const long ShieldBlinkMilliseconds = 3_000;
    internal const double FadedOpacity = 0.25;
    // The distance beside the arrow: green, orange and red up to the marks in the settings, grey past the range.
    internal static readonly IBrush DistanceGreenBrush = HighHpBrush;
    internal static readonly IBrush DistanceOrangeBrush = new ImmutableSolidColorBrush(Color.Parse("#F5A03C"));
    internal static readonly IBrush DistanceRedBrush = LowHpBrush;
    internal static readonly IBrush DistanceOutOfRangeBrush = new ImmutableSolidColorBrush(Color.Parse("#9AA0A6"));
    // A bar of HP from before this map (GroupLeaves.MemberOf: another map's, a group row's) until this map sends theirs: the
    // frame's grey, as past the range. Not faded: a member just come into sight is past the range too, their row faded already.
    internal static readonly IBrush LastKnownHpBrush = DistanceOutOfRangeBrush;
    // A member's position also comes from 0x1C92, and while they're in sight it holds until they move or leave (yours: see
    // OwnHeading).
    private const long MemberPositionStaleMilliseconds = 30_000;
    // Longer than this left (or no duration at all) shows no timer and counts as a buff without duration.
    private const long NoTimerMilliseconds = 3_600_000;
    private readonly List<GroupFrameMember> _members = [];
    private readonly List<GroupFrameAura> _auras = [];
    private readonly List<GroupFrameShield> _shields = [];
    private readonly List<(double Part, bool Blinks)> _rowShields = [];
    // What's left of each of the member's shields, the oldest first, for the HP tool tip.
    private readonly List<long> _rowShieldAmounts = [];
    private readonly List<(int SkillId, long ExpiresAt, int CasterId)> _rowAuras = [];
    // Per skill and the caster's level of it (0: not known), with the caster's name when the level is known (the note
    // names them), see CreateIcon.
    private readonly Dictionary<(int SkillId, int Level, string? Caster), (string? IconAssetName, string Name, string? Effect, string? EffectNote, string? Specializations)> _skills = [];
    // A digital twin came in since the icons were made (DigitalTwinService.Version): they're made again, with the levels.
    private int _twinsVersion;
    // The language the texts in _skills are in: after a switch they're made again.
    private string _language = localization.CurrentLanguage;
    private bool _iconsStale;
    // Where you are and which way you're heading, for the arrows.
    private readonly OwnHeading _heading = new();
    // Which debuffs a heal can take off, for the violet frame, with what the settings kept of it.
    private readonly DebuffRemoval _removal = captureService.Scene.DebuffRemoval.Load(settings.GroupFrameDebuffsLearned);

    public ObservableCollection<GroupFrameMemberRow> Members { get; } = [];

    // The frame's own gear opens its part of these.
    public SettingsFlyoutViewModel Settings => settings;

    // A boss's last aimed attack or spell went at you.
    [ObservableProperty]
    public partial bool IsBossTargetingMe { get; set; }

    // The boss just turned to you: the alert sound, if it's on (and not again within the quiet time set for it).
    partial void OnIsBossTargetingMeChanged(bool value)
    {
        if (value && settings.GroupFrameAlertEnabled && settings.AlertSounds.TryAlert(Environment.TickCount64, settings.GroupFrameAlertQuietSeconds * 1_000L))
            settings.PlayAlertSound();
    }

    // The tutorial's demo fight at its end (TutorialDemoScene), shown instead of the game while the tour is at this frame.
    internal SceneLiveReadModel? DemoScene { get; set; }

    // rowsShown: false while the frame is minimized (FrameChrome), its rows unseen.
    public void ProcessUiFrame(bool rowsShown = true)
    {
        if (DemoScene is null && !captureService.IsDriverActive)
        {
            Members.Clear();
            IsBossTargetingMe = false;
            return;
        }

        UpdateMembers(rowsShown);
    }

    // A frame's work while capture runs (the tests call it without the driver).
    internal void UpdateMembers(bool rowsShown = true)
    {
        _removal.Learns = settings.GroupFrameLearnDebuffs;
        var now = (DemoScene ?? captureService.Scene).CopyGroupFrameTo(_members, _auras, _shields);
        if (_removal.TakeLearned() is { } learned)
            settings.GroupFrameDebuffsLearned = learned;
        var fadedNow = now / 250 % 2 == 1;
        if (digitalTwins is not null && digitalTwins.Version != _twinsVersion)
        {
            _twinsVersion = digitalTwins.Version;
            _iconsStale = true;
        }

        if (_language != localization.CurrentLanguage)
        {
            _language = localization.CurrentLanguage;
            _skills.Clear();
            _iconsStale = true;
        }

        var (me, guessed) = _heading.Locate(_members.Find(static member => member.IsLocalPlayer).EntityId, now, settings.SmoothPositionUpdates);
        IsBossTargetingMe = _members.Exists(static member => member.IsLocalPlayer && member.IsBossTarget);
        // ponytail: minimized, only what goes on unseen runs: the scene's read (it feeds the frame's tracker), the heading
        // (it sees only the newest own position) and the boss alert. The rows (and icons a twin made stale) catch up as
        // the frame shows again (FrameChrome's showing), before it's laid out or drawn.
        if (!rowsShown)
            return;

        if (!SameMembers())
        {
            Members.Clear();
            foreach (var member in _members)
                Members.Add(new GroupFrameMemberRow(member.EntityId));
        }

        for (var i = 0; i < _members.Count; i++)
        {
            var member = _members[i];
            var row = Members[i];
            UpdatePlacement(row, in member, me, guessed, now);
            row.Name = member.Nickname.Length > 0 ? member.Nickname + settings.PlayerNames.ServerTag(SettingsFlyoutViewModel.GroupFrameKey, member.ServerId, resources) : "?";
            row.Class = member.Class;
            row.IsDead = member.CurrentHp == 0;
            row.IsBossTarget = member.IsBossTarget;
            row.Deaths = settings.GroupFrameShowDeaths ? member.Deaths : 0;
            // What the capture knows of a member (GroupLeaves, b126): their HP as last known for a bar before this map sends
            // theirs, and their combat power and gear score. Not yours, nor the tour's demo fight's.
            var known = member.IsLocalPlayer || DemoScene is not null ? default : GroupLeaves.MemberOf(member.EntityId);
            // No HP from this map yet: the last known, in grey; never a 0, a "Dead" they may be no more (6 of 111 last
            // statuses before a new map were 0).
            var fromBefore = member.CurrentHp is null && known.Hp > 0 && known.MaxHp > 0;
            if ((fromBefore ? known.Hp : member.CurrentHp) is long hp)
            {
                var maxHp = Math.Max(1, Math.Max(hp, (fromBefore ? known.MaxHp : member.MaxHp) ?? hp));
                var ratio = hp / (double)maxHp;
                row.HpBar = new ProgressSegment(ratio, fromBefore ? LastKnownHpBrush : ratio > 0.6 ? HighHpBrush : ratio > 0.3 ? MidHpBrush : LowHpBrush);
                // Shields as parts of max HP over the HP bar, reading "5% + 75%".
                CollectShields(member.EntityId, hp > 0 ? maxHp : 0, now);
                var (segments, parts) = LayoutShields(ratio, _rowShields, settings.GroupFrameShieldOnRight, fadedNow);
                row.SetShields(segments, parts);
                // Rounded down, so a member who still misses some HP never reads 100%.
                row.HpText = hp == 0
                    ? localization["GroupFrame_Dead"]
                    : string.Create(CultureInfo.InvariantCulture, $"{(_rowShields.Count > 0 ? "+ " : "")}{Math.Max(1, (int)(ratio * 100))}%");
                row.HpToolTip = MemberToolTip(HpToolTip(hp, maxHp, _rowShieldAmounts, localization["GroupFrame_ShieldTip"], CultureInfo.CurrentCulture),
                    fromBefore ? localization["GroupFrame_HpFromBeforeTip"] : null, known.Power, known.Gear, localization["GroupFrame_PowerTip"], CultureInfo.CurrentCulture);
            }
            else
            {
                row.HpBar = null;
                row.SetShields([], []);
                // No HP of theirs came: the app's sign for it (Time alive's "–"), not an empty bar a healer reads as 0 %.
                row.HpText = "–";
                row.HpToolTip = MemberToolTip(null, null, known.Power, known.Gear, localization["GroupFrame_PowerTip"], CultureInfo.CurrentCulture);
            }

            // The violet frame marks who has a debuff a heal can take off (the user's wish, 31 Dec 2026: what a dungeon puts on
            // everyone kept it on all the time) or one no heal has been tried on yet, also when the debuffs' icons are turned off;
            // the icons show every debuff.
            row.HasDebuff = HasRemovableDebuff(member.EntityId);
            UpdateAuras(row.Debuffs, member.EntityId, GroupFrameAuraKind.Debuff, settings.GroupFrameShowDebuffs, now);
            UpdateAuras(row.MyAuras, member.EntityId, GroupFrameAuraKind.Mine, settings.GroupFrameShowMyBuffs, now);
            UpdateAuras(row.OtherAuras, member.EntityId, GroupFrameAuraKind.Other, settings.GroupFrameShowOtherBuffs, now);
        }

        _iconsStale = false;
    }

    // Plain loops here and below, as these run on every frame: LINQ and a lambda catching the loop's aura allocated on each.
    private bool SameMembers()
    {
        if (Members.Count != _members.Count)
            return false;

        for (var i = 0; i < _members.Count; i++)
        {
            if (Members[i].EntityId != _members[i].EntityId)
                return false;
        }

        return true;
    }

    // One icon per skill with the longest time left, in skill order so the icons don't jump around.
    private void UpdateAuras(ObservableCollection<GroupFrameAuraIcon> icons, int targetEntityId, GroupFrameAuraKind kind, bool show, long now)
    {
        _rowAuras.Clear();
        var hidePermanent = kind != GroupFrameAuraKind.Debuff && !settings.GroupFrameShowPermanentBuffs;
        var hideItems = kind != GroupFrameAuraKind.Debuff && !settings.GroupFrameShowItemBuffs;
        foreach (var aura in _auras)
        {
            if (!show || aura.TargetEntityId != targetEntityId || aura.Kind != kind || hideItems && aura.FromItem)
                continue;

            var expiresAt = aura.ExpiresAtMilliseconds ?? long.MaxValue;
            if (hidePermanent && expiresAt - now > NoTimerMilliseconds)
                continue;
            var index = RowAuraIndex(aura.SkillId);
            if (index < 0)
                _rowAuras.Add((aura.SkillId, expiresAt, aura.CasterEntityId));
            else if (expiresAt > _rowAuras[index].ExpiresAt)
                _rowAuras[index] = (aura.SkillId, expiresAt, aura.CasterEntityId);
        }

        _rowAuras.Sort(static (left, right) => left.SkillId.CompareTo(right.SkillId));
        if (_iconsStale || !SameIcons(icons))
        {
            icons.Clear();
            foreach (var (skillId, _, casterId) in _rowAuras)
                icons.Add(CreateIcon(skillId, kind, casterId));
        }

        for (var i = 0; i < icons.Count; i++)
            icons[i].RemainingText = FormatRemaining(_rowAuras[i].ExpiresAt - now);
    }

    private int RowAuraIndex(int skillId)
    {
        for (var i = 0; i < _rowAuras.Count; i++)
        {
            if (_rowAuras[i].SkillId == skillId)
                return i;
        }

        return -1;
    }

    private bool SameIcons(ObservableCollection<GroupFrameAuraIcon> icons)
    {
        if (icons.Count != _rowAuras.Count)
            return false;

        for (var i = 0; i < icons.Count; i++)
        {
            if (icons[i].SkillId != _rowAuras[i].SkillId || icons[i].CasterId != _rowAuras[i].CasterId)
                return false;
        }

        return true;
    }

    private GroupFrameAuraIcon CreateIcon(int skillId, GroupFrameAuraKind kind, int casterId)
    {
        var caster = _members.Find(member => member.EntityId == casterId);
        var level = CasterSkillLevel(digitalTwins, caster.ServerId, caster.Nickname, skillId);
        var key = (skillId, level ?? 0, level is null ? null : caster.Nickname);
        if (!_skills.TryGetValue(key, out var skill))
        {
            var name = resources.ResolveSkillName(skillId);
            if (string.IsNullOrWhiteSpace(name) || name == skillId.ToString(CultureInfo.InvariantCulture))
                name = string.Empty;
            var icon = resources.ResolveSkillIconAssetName(skillId) ?? resources.ResolveSkillIconAssetName(resources.ResolveBaseSkillIdForCode(skillId));
            var (effect, effectNote, specializations) = DescribeAura(skillId, localization, level, caster.Nickname, name, resources.ResolveSkillName(skillId / 10_000 * 10_000));
            _skills[key] = skill = (icon, name, effect, effectNote, specializations);
        }

        return new GroupFrameAuraIcon(
            skillId,
            skill.IconAssetName,
            skill.Name.Length > 0 ? skill.Name : localization["SkillMonitor_UnknownSkill"],
            skill.Name.Length > 0 ? skill.Name[..Math.Min(2, skill.Name.Length)] : "?",
            kind,
            skill.Effect,
            skill.EffectNote,
            skill.Specializations,
            casterId);
    }

    // A player's level of a skill from their digital twin, when it's been looked up (see DigitalTwin.SkillLevel).
    internal static int? CasterSkillLevel(DigitalTwinService? twins, int serverId, string? name, int skillId) =>
        twins is not null && serverId > 0 && !string.IsNullOrWhiteSpace(name) ? twins.Get(serverId, name).Twin?.SkillLevel(skillId) : null;

    // What hovering an aura shows below its name: what the skill does (its tooltip, the numbers at the caster's level of
    // it when their digital twin tells it, otherwise from skill level 1 to max), and the caster's specializations where
    // the aura's id names them (see SkillSpecializationCodes). Nothing for skills without a text, such as a boss's debuffs.
    // auraName and skillName: the aura's own name and its skill's; when they differ (Earth's Blessing from Earth
    // Punishment) the skill's text is about the skill, so it says whose effect it is and what of the text and the
    // specializations names it: the caster's picks where the id tells them (a stigma's number covers the ones below it).
    // levelNote: in place of the note on whose level the numbers are at; a skill without numbers per level keeps its range.
    internal static (string? Effect, string? EffectNote, string? Specializations) DescribeAura(int skillId, LocalizationService localization, int? level = null, string? casterName = null,
        string? auraName = null, string? skillName = null, string? levelNote = null)
    {
        if (SkillEffects.Get(skillId) is not { } effect)
            return (null, null, null);

        var culture = CultureInfo.CurrentCulture;
        if (auraName?.Trim() is { Length: > 0 } ownName && skillName?.Trim() is { Length: > 0 } fromName && !string.Equals(ownName, fromName, StringComparison.OrdinalIgnoreCase))
        {
            var tag = $"[{ownName}]";
            var ownerId = skillId / 10_000 * 10_000;
            var ownerPicks = (skillId % 10_000 / 10).ToString(CultureInfo.InvariantCulture).Select(static digit => digit - '0').Where(static pick => pick is >= 1 and <= 5).ToArray();
            var picked = ownerPicks.Length >= 2 || ownerPicks.Length == 1 && SkillSpecializations.Get(ownerId) is { IsStigma: true };
            var named = (picked
                    ? SkillSpecializations.EffectsOf(ownerId, ownerPicks)
                    : (SkillSpecializations.Get(ownerId)?.Specializations ?? []).Select(static (spec, index) => (Number: index + 1, spec.Effect)))
                .Where(spec => spec.Effect.Contains(tag, StringComparison.OrdinalIgnoreCase))
                .Select(spec => string.Format(culture, localization["GroupFrame_Specialization"], spec.Number, spec.Effect))
                .ToList();
            var said = string.Join(" ", SentenceBreak().Split(effect.Text).Where(sentence => sentence.Contains(tag, StringComparison.OrdinalIgnoreCase)));
            var from = string.Format(culture, localization["GroupFrame_EffectOf"], fromName);
            return (said.Length > 0 ? $"{from} {said}" : from,
                named.Count > 0 && !picked ? localization["GroupFrame_EffectPicksUnknown"] : null,
                named.Count > 0 ? string.Join(Environment.NewLine, named) : null);
        }

        var specializations = Cloris.Aion2Flow.SceneRuntime.Twins.SkillSpecializationCodes.TryDecode(skillId, out var baseId, out var picks)
            ? string.Join(Environment.NewLine, SkillSpecializations.EffectsOf(baseId, picks).Select(pick => string.Format(culture, localization["GroupFrame_Specialization"], pick.Number, pick.Effect)))
            : "";
        var atLevel = level is { } known ? effect.At(known) : null;
        var note = atLevel is not null
            ? levelNote ?? string.Format(culture, localization["GroupFrame_EffectLevel"], level, casterName)
            : string.Format(culture, localization["GroupFrame_EffectLevels"], effect.MaxLevel);
        return (atLevel ?? effect.Text, note, specializations.Length > 0 ? specializations : null);
    }

    [GeneratedRegex(@"(?<=[.!?])\s+")]
    private static partial Regex SentenceBreak();

    // A member's shields as parts of max HP, the oldest first, each blinking in its last 3 s; with the animation off, one
    // for all of them that doesn't blink.
    private void CollectShields(int entityId, long maxHp, long now)
    {
        _rowShields.Clear();
        _rowShieldAmounts.Clear();
        if (maxHp <= 0)
            return;

        var each = settings.GroupFrameShieldAnimation;
        foreach (var shield in _shields)
        {
            if (shield.TargetEntityId != entityId)
                continue;

            var part = shield.Remaining / (double)maxHp;
            _rowShieldAmounts.Add(shield.Remaining);
            if (!each && _rowShields.Count > 0)
                _rowShields[0] = (_rowShields[0].Part + part, false);
            else
                _rowShields.Add((part, each && shield.ExpiresAtMilliseconds - now <= ShieldBlinkMilliseconds));
        }
    }

    // The shields from the left or right end, the oldest outermost, violet where no HP is under them; a blinking one
    // is faded while fadedNow. The text: "15%", or with more than one "(15,5) 20%".
    internal static (BarSegment[] Segments, ShieldTextPart[] Text) LayoutShields(double hpRatio, IReadOnlyList<(double Part, bool Blinks)> shields, bool fromRight, bool fadedNow)
    {
        if (shields.Count == 0)
            return ([], []);

        var segments = new List<BarSegment>();
        var text = new List<ShieldTextPart>();
        var covered = 0d;
        var total = 0d;
        for (var i = 0; i < shields.Count; i++)
        {
            var (part, blinks) = shields[i];
            var faded = blinks && fadedNow;
            var length = Math.Min(part, 1 - covered);
            var (start, end) = fromRight ? (1 - covered - length, 1 - covered) : (covered, covered + length);
            covered += length;
            total += part;
            if (length > 0 && start < hpRatio)
                segments.Add(new BarSegment(start, Math.Min(end, hpRatio), faded ? ShieldFadedBrush : ShieldBrush));
            if (length > 0 && end > hpRatio)
                segments.Add(new BarSegment(Math.Max(start, hpRatio), end, faded ? ShieldOverHpFadedBrush : ShieldOverHpBrush));
            if (shields.Count > 1)
                text.Add(new ShieldTextPart(i == 0 ? "(" : ",", 1));
            text.Add(new ShieldTextPart(shields.Count > 1 ? Points(part) : Points(part) + "%", faded ? FadedOpacity : 1));
        }

        if (shields.Count > 1)
            text.Add(new ShieldTextPart(") " + Points(total) + "%", 1));
        return ([.. segments], [.. text]);
    }

    // The real numbers behind the bar, in the system's number format: "20.580 / 24.212 HP", and below it what's left of
    // each shield, the oldest first: "Shield: 5.000 + 3.200 = 8.200".
    internal static string HpToolTip(long hp, long maxHp, IReadOnlyList<long> shields, string shieldFormat, CultureInfo culture)
    {
        var text = string.Format(culture, "{0:N0} / {1:N0} HP", hp, maxHp);
        if (shields.Count == 0)
            return text;

        var amounts = string.Join(" + ", shields.Select(amount => amount.ToString("N0", culture)));
        if (shields.Count > 1)
            amounts += " = " + shields.Sum().ToString("N0", culture);
        return text + "\n" + string.Format(culture, shieldFormat, amounts);
    }

    // The bar's hover text: the HP and shields (HpToolTip), a note while that HP is from before this map, and their combat power
    // and gear score as their heartbeats send them (b126; 0 for none, as yours). Null when there's nothing to say. Plain
    // concatenation, as it runs on every frame.
    internal static string? MemberToolTip(string? hp, string? note, int combatPower, int gearScore, string powerFormat, CultureInfo culture)
    {
        var text = hp;
        if (note is not null)
            text = text is null ? note : text + "\n" + note;
        if (combatPower > 0 || gearScore > 0)
        {
            var power = string.Format(culture, powerFormat, combatPower, gearScore);
            text = text is null ? power : text + "\n" + power;
        }

        return text;
    }

    private static string Points(double part) =>
        Math.Max(1, (int)Math.Round(Math.Min(1, part) * 100)).ToString(CultureInfo.InvariantCulture);

    // Where a member is from you: the arrow (see OwnHeading.Point), the distance in whole metres coloured by the marks in the
    // settings, and dimmed past the range (the last mark). Yours comes from the auras you cast and the other frames that
    // say where you stand (OwnHeading): for 2 s after the last it's where you are, then for up to 10 s a guess, the arrow
    // and distance faded. Out of your sight without a position, they're farther than ~45 m: dimmed, as the game does.
    private void UpdatePlacement(GroupFrameMemberRow row, in GroupFrameMember member, Vector3? me, bool guessed, long now)
    {
        if (member.IsLocalPlayer || me is not { } mine || OwnHeading.Fresh(member.EntityId, now, MemberPositionStaleMilliseconds, holdInSight: true) is not { } theirs)
        {
            row.HasArrow = false;
            row.IsOutOfRange = !member.IsLocalPlayer && PlayerPositions.IsOutOfSight(member.EntityId);
            return;
        }

        var (meters, bearing, rise) = PlayerPositions.Between(mine, theirs);
        // Coloured by the number shown, so "25 m" stays green with green up to 25.
        var shown = (int)Math.Round(meters);
        row.HasArrow = true;
        row.IsPlacementGuessed = guessed;
        row.IsOutOfRange = shown > settings.GroupFrameRangeMeters;
        row.DistanceText = string.Create(CultureInfo.InvariantCulture, $"{shown} m");
        row.DistanceBrush = DistanceBrush(shown, settings.GroupFrameGreenMeters, settings.GroupFrameOrangeMeters, settings.GroupFrameRangeMeters);
        _heading.Point(row, meters, bearing, rise);
    }

    // Past the range first, so marks set out of order leave a colour out instead of painting an out-of-range member green.
    internal static IBrush DistanceBrush(int meters, int greenUpTo, int orangeUpTo, int range) =>
        meters > range ? DistanceOutOfRangeBrush
        : meters <= greenUpTo ? DistanceGreenBrush
        : meters <= orangeUpTo ? DistanceOrangeBrush
        : DistanceRedBrush;

    private bool HasRemovableDebuff(int entityId)
    {
        foreach (var aura in _auras)
        {
            if (aura.TargetEntityId == entityId && aura.Removable)
                return true;
        }

        return false;
    }

    // Every text an aura's timer can show, made once (it's set on every frame): 0-60 s and 1-60 min.
    private static readonly string[] RemainingSeconds = [.. Enumerable.Range(0, 61).Select(static seconds => seconds.ToString(CultureInfo.InvariantCulture))];
    private static readonly string[] RemainingMinutes = [.. Enumerable.Range(0, 61).Select(static minutes => minutes.ToString(CultureInfo.InvariantCulture) + "m")];

    internal static string FormatRemaining(long milliseconds) =>
        milliseconds > NoTimerMilliseconds
            ? string.Empty
            : milliseconds >= 60_000
                ? RemainingMinutes[milliseconds / 60_000]
                : RemainingSeconds[Math.Max(0, (milliseconds + 999) / 1_000)];
}

// Not sealed: a line of Players in sight is one too (PlayerListRow), for its distance and arrow (OwnHeading.Point) and its
// class icon.
public partial class GroupFrameMemberRow(int entityId) : ObservableObject
{
    public int EntityId { get; } = entityId;

    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    // Their class (null: not known yet) and its icon, a sprite sheet (the icon over its alternate) whose top half shows.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ClassIcon))]
    public partial CharacterClass? Class { get; set; }

    public IImage? ClassIcon => DisplayIconCache.ResolveClassIcon(Class);

    [ObservableProperty]
    public partial ProgressSegment? HpBar { get; set; }

    [ObservableProperty]
    public partial string HpText { get; set; } = string.Empty;

    // Shown on hover: the HP and shield amounts the bar stands for, a note while that HP is from before this map, and their
    // combat power and gear score (null: nothing to show).
    [ObservableProperty]
    public partial string? HpToolTip { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<BarSegment> ShieldSegments { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<ShieldTextPart> ShieldParts { get; set; } = [];

    [ObservableProperty]
    public partial bool IsDead { get; set; }

    // A debuff a heal can take off, or one no heal has been tried on yet: violet frame.
    [ObservableProperty]
    public partial bool HasDebuff { get; set; }

    // A boss's last aimed attack or spell went at them: red frame.
    [ObservableProperty]
    public partial bool IsBossTarget { get; set; }

    // How often they died in the current boss fight, beside the name (0: none, or turned off).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDeaths))]
    public partial int Deaths { get; set; }

    public bool HasDeaths => Deaths > 0;

    [ObservableProperty]
    public partial bool HasArrow { get; set; }

    [ObservableProperty]
    public partial IBrush? ArrowBrush { get; set; }

    // Past the range in the settings (40 m unless changed); a Hidden Cube's line: out of the server's range for it.
    [ObservableProperty]
    public partial bool IsOutOfRange { get; set; }

    // "23 m" beside the arrow, while it shows.
    [ObservableProperty]
    public partial string DistanceText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial IBrush? DistanceBrush { get; set; }

    // Your own position is a few seconds old: the arrow and distance are a guess, shown faded.
    [ObservableProperty]
    public partial bool IsPlacementGuessed { get; set; }

    // The 3D arrow (Arrow3D): where they are from the way you're heading, degrees clockwise (NaN: not known yet), and how
    // steeply they are above (+) or below (-) you.
    [ObservableProperty]
    public partial double ArrowYaw { get; set; } = double.NaN;

    [ObservableProperty]
    public partial double ArrowPitch { get; set; }

    // Laid out every frame; only a change goes to the view.
    public void SetShields(BarSegment[] segments, ShieldTextPart[] parts)
    {
        if (!ShieldSegments.SequenceEqual(segments))
            ShieldSegments = segments;
        if (!ShieldParts.SequenceEqual(parts))
            ShieldParts = parts;
    }

    public ObservableCollection<GroupFrameAuraIcon> Debuffs { get; } = [];

    public ObservableCollection<GroupFrameAuraIcon> MyAuras { get; } = [];

    public ObservableCollection<GroupFrameAuraIcon> OtherAuras { get; } = [];
}

// A piece of the shield text, faded while its shield blinks.
public sealed record ShieldTextPart(string Text, double Opacity);

public sealed partial class GroupFrameAuraIcon(int skillId, string? iconAssetName, string toolTip, string fallbackText, GroupFrameAuraKind kind,
    string? effect = null, string? effectNote = null, string? specializations = null, int casterId = 0) : ObservableObject
{
    public int SkillId { get; } = skillId;

    // The player whose aura it is (whose level the numbers are for), 0 for an NPC's.
    public int CasterId { get; } = casterId;

    public string? IconAssetName { get; } = iconAssetName;

    // The name, and when hovered below it what the skill does, the caster's specializations and which skill levels the
    // numbers span (see GroupFrameViewModel.DescribeAura).
    public string ToolTip { get; } = toolTip;

    public string? Effect { get; } = effect;

    public string? EffectNote { get; } = effectNote;

    public string? Specializations { get; } = specializations;

    // The hover text, built only when shown (SkillTipTemplate).
    public SkillTip Tip { get; } = new(toolTip, effect, effectNote, specializations);

    // Shown where the game data has no icon.
    public string FallbackText { get; } = fallbackText;

    public bool IsDebuff { get; } = kind == GroupFrameAuraKind.Debuff;

    public bool IsOther { get; } = kind == GroupFrameAuraKind.Other;

    [ObservableProperty]
    public partial string RemainingText { get; set; } = string.Empty;
}
