using System.Globalization;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Services;

public sealed class PlayerNameDisplayService : IDisposable
{
    public const string LocalPlayerMarker = "⭐";

    private readonly LocalizationService _localization;
    private bool _showPlayerNames;
    private PlayerSelfMarkerDisplayMode _selfMarkerDisplayMode;
    private bool _showShortServerName;
    private IReadOnlyDictionary<string, AggroColumnMode> _serverNamesByFrame;
    private int _homeServerId;
    private bool _showLegionName;
    private bool _tintPlayerNamesByFaction;

    public PlayerNameDisplayService(SettingsService settingsService, LocalizationService localization)
    {
        _localization = localization;
        var settings = settingsService.Current;
        _showPlayerNames = settings.ShowPlayerNames;
        _selfMarkerDisplayMode = settings.PlayerSelfMarkerDisplayMode;
        _showShortServerName = settings.ShowPlayerShortServerName;
        _serverNamesByFrame = settings.ServerNamesByFrame;
        _homeServerId = settings.LocalPlayerServerId ?? 0;
        _showLegionName = settings.ShowPlayerLegionName;
        _tintPlayerNamesByFaction = settings.TintPlayerNamesByFaction;
        _localization.LanguageChanged += OnLanguageChanged;
    }

    public event EventHandler? DisplayChanged;

    public bool ShowPlayerNames
    {
        get => _showPlayerNames;
        set => SetAndNotify(ref _showPlayerNames, value);
    }

    public PlayerSelfMarkerDisplayMode SelfMarkerDisplayMode
    {
        get => _selfMarkerDisplayMode;
        set => SetAndNotify(ref _selfMarkerDisplayMode, value);
    }

    public bool ShowShortServerName
    {
        get => _showShortServerName;
        set => SetAndNotify(ref _showShortServerName, value);
    }

    // The frames that go their own way there, by key (see AppSettings.ServerNamesByFrame).
    public IReadOnlyDictionary<string, AggroColumnMode> ServerNamesByFrame
    {
        get => _serverNamesByFrame;
        set => SetAndNotify(ref _serverNamesByFrame, value);
    }

    // The server of your character as the game last named it, 0 while it never did: its players' names go without one.
    public int HomeServerId
    {
        get => _homeServerId;
        set => SetAndNotify(ref _homeServerId, value);
    }

    public bool ShowLegionName
    {
        get => _showLegionName;
        set => SetAndNotify(ref _showLegionName, value);
    }

    public bool TintPlayerNamesByFaction
    {
        get => _tintPlayerNamesByFaction;
        set => SetAndNotify(ref _tintPlayerNamesByFaction, value);
    }

    public bool ShowsServerNames(string frame) => ServerNamesByFrame.GetValueOrDefault(frame) switch
    {
        AggroColumnMode.Show => true,
        AggroColumnMode.Hide => false,
        _ => ShowShortServerName,
    };

    // "[SIE]", behind a player's name in that frame; empty for one of your own server or while the frame shows none.
    public string ServerTag(string frame, int serverId, GameResourceService resources) =>
        serverId > 0 && serverId != HomeServerId && ShowsServerNames(frame) && resources.ResolveShortServerName(serverId) is { Length: > 0 } server
            ? $"[{server}]"
            : string.Empty;

    // frame: whose setting for the servers counts (the meter's for the details, the boss review and the playback too).
    public string FormatPcName(SceneDisplayContext? context, int entityId, string frame = SettingsFlyoutViewModel.MeterKey)
    {
        if (entityId <= 0)
        {
            return string.Empty;
        }

        var showPlayerNames = ShowPlayerNames;
        var name = showPlayerNames
            ? FormatKnownName(context, entityId, frame)
            : FormatAnonymousName(context?.ResolvePcClass(entityId), context?.ResolvePcAnonymousOrdinal(entityId) ?? 1);

        return ShouldShowLocalPlayerMarker(context?.IsLocalPlayer(entityId) == true, showPlayerNames)
            ? LocalPlayerMarker + name
            : name;
    }

    public string FormatAnonymousName(CharacterClass? characterClass, int ordinal)
    {
        var normalizedOrdinal = Math.Max(1, ordinal);
        var label = characterClass is null or CharacterClass.None
            ? _localization["PlayerName_AnonymousPlayer"]
            : _localization[$"CharacterClass_{characterClass.Value}"];
        if (string.IsNullOrWhiteSpace(label))
        {
            label = _localization["PlayerName_AnonymousPlayer"];
        }

        return string.Create(CultureInfo.InvariantCulture, $"{label} {normalizedOrdinal}");
    }

    public void Dispose()
    {
        _localization.LanguageChanged -= OnLanguageChanged;
    }

    private string FormatKnownName(SceneDisplayContext? context, int entityId, string frame)
    {
        var name = context?.ResolvePcName(entityId) ?? entityId.ToString(CultureInfo.InvariantCulture);
        if (context is null || !context.TryResolvePcMetadata(entityId, out var metadata))
        {
            return name;
        }

        name += ServerTag(frame, metadata.OriginServerId ?? 0, context.Resources);
        if (ShowLegionName && metadata.HasLegionName)
        {
            name += $"<{metadata.LegionName}>";
        }

        return name;
    }

    private bool ShouldShowLocalPlayerMarker(bool isLocalPlayer, bool showPlayerNames)
        => isLocalPlayer && SelfMarkerDisplayMode switch
        {
            PlayerSelfMarkerDisplayMode.WhenNamesHidden => !showPlayerNames,
            PlayerSelfMarkerDisplayMode.Always => true,
            _ => false
        };

    private void SetAndNotify<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        DisplayChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        DisplayChanged?.Invoke(this, EventArgs.Empty);
    }
}
