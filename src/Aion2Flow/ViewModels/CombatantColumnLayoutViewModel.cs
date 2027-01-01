using Cloris.Aion2Flow.Presentation;

namespace Cloris.Aion2Flow.ViewModels;

public sealed class CombatantColumnLayoutViewModel(UiFrameBatchService frameBatchService) : FrameBatchedObservableObject(frameBatchService)
{
    public bool ShowDamagePerSecondColumn
    {
        get;
        private set => SetFrameProperty(ref field, value);
    } = true;

    public bool ShowDamageColumn
    {
        get;
        private set => SetFrameProperty(ref field, value);
    } = true;

    public bool ShowHealingPerSecondColumn
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    public bool ShowHealingColumn
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    public bool ShowDamageTakenColumn
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    public bool ShowUnhealedHealthColumn
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    // With it the bottom bar's Rec.* too, while Bottom bar was never picked in the settings (FooterPartyColumns).
    public bool ShowRecoveryTimeColumn
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    public bool ShowAggroColumn
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    public bool ShowStaggerColumn
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    public bool ShowKillsColumn
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    public bool ShowLastHitsColumn
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    public bool ShowCreditedColumn
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    public bool ShowDeathsColumn
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    // Each player's deaths beside their name, in every row of the meter (SettingsFlyoutViewModel.MeterShowDeaths).
    public bool ShowDeathsBesideName
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = true;

    public bool ShowTimeAliveColumn
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    public bool ShowDamagePerSecondAliveColumn
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    public bool ShowCombatPowerColumn
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    public bool ShowGearScoreColumn
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    // While any row of the table has a party's number, kept while the table is empty (MainViewModel.ResolvePartyGroups):
    // the box's room before every row's class icon, so the icons stay in line, and its room in the meter's width.
    public bool ShowPartyNumbers
    {
        get;
        set
        {
            if (SetFrameProperty(ref field, value))
                ApplyWidth();
        }
    }

    public bool ShowBossShareColumn
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    // The metric columns left to right (SettingsFlyoutViewModel.MeterColumnOrder): each cell and head of the meter's tables
    // takes its column from it (MainWindow.ColumnOf).
    public CombatantSortMetric[] Order
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = Enum.GetValues<CombatantSortMetric>();

    // Your own values in the bottom bar (the user's wish, 21 Dec 2026): the ones the settings put there
    // (SettingsFlyoutViewModel.FooterColumnsShown), the boss share only while its column could show (a boss bar is up). Each
    // cell takes its place from Order (MainWindow.InFooter, ColumnOf). A new array only when they change.
    public CombatantSortMetric[] FooterColumns
    {
        get;
        private set => SetFrameProperty(ref field, value);
    } = [];

    // The bar's Taken*, UHS* and Rec.*, you and your party's (SettingsFlyoutViewModel.FooterPartyColumnsShown), each right
    // after your own value in its column's place (MainWindow.InFooter). A new array only when they change.
    public CombatantSortMetric[] FooterPartyColumns
    {
        get;
        private set => SetFrameProperty(ref field, value);
    } = [];

    // While the bar shows a value of either list: its cells' row, hidden otherwise so the bar keeps no gap for it.
    public bool ShowsFooterColumns
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    // The solo meter's columns shown (SettingsFlyoutViewModel.SoloColumnsShown, the user's wish of 21 Dec 2026): each skill
    // cell and head shows while its column is in it (MainWindow.InSkills). A new array only when they change.
    public SkillColumn[] SkillColumns
    {
        get;
        private set => SetFrameProperty(ref field, value);
    } = [];

    // While any table shows your skills (MainViewModel.RefreshSkills): the meter is as wide as their columns make it too.
    public bool ShowsSkillTables
    {
        get;
        set
        {
            if (SetFrameProperty(ref field, value))
                ApplyWidth();
        }
    }

    public bool ShowTotalDamagePerSecond
    {
        get;
        private set => SetFrameProperty(ref field, value);
    } = true;

    public bool UseCompactMainMetrics
    {
        get;
        private set => SetFrameProperty(ref field, value);
    } = true;

    // Overlay width at 100% UI scale: the original 300 fits the names next to two metric columns, and every further
    // column brings its own room instead of squeezing the names; never narrower than its title line needs (TitleWidth) or
    // its bottom bar (FooterWidth). With a width set with the grip (GripWidth) that one, wider or narrower than the columns
    // make it, but never narrower than LeastWidth. What's for the texts follows their size (AppFont), worked out anew as the
    // meter sets GripWidth.
    public double OverlayWidth
    {
        get;
        private set => SetFrameProperty(ref field, value);
    } = BaseOverlayWidth;

    // What the meter's title line needs at 100% UI scale, its buttons and 40 for the map's name (where it drags and
    // folds), as the meter measures it (MainWindow); 0 until then.
    public double TitleWidth
    {
        get;
        set
        {
            field = value;
            ApplyWidth();
        }
    }

    // What the meter's bottom bar needs at 100% UI scale, its status, ping and values (FooterColumns, FooterPartyColumns)
    // up to the grip, as the meter measures it (MainWindow.MeasureFooter); 0 until then.
    public double FooterWidth
    {
        get;
        set
        {
            field = value;
            ApplyWidth();
        }
    }

    // The width set with the meter's grip at 100% UI scale (SettingsFlyoutViewModel.MeterWidth at the text size, or as
    // it's dragged); 0: automatic.
    public double GripWidth
    {
        get;
        set
        {
            field = value;
            ApplyWidth();
        }
    }

    // The shown metric columns as wide as the meter laid them out at 100% UI scale (their shared sizes, which the
    // values, the heads and the language make; MainWindow measures them while a width is set); 0 until then.
    public double MetricColumnsWidth
    {
        get;
        set
        {
            field = value;
            ApplyWidth();
        }
    }

    // The narrowest a width set with the grip makes the meter: its title line, its bottom bar, or the shown columns beside
    // the least room for the names, so nothing overlaps or is cut off on the right; never under the width it starts with,
    // also with the title line short of the buttons of the features switched off (build 138).
    public double LeastWidth => Math.Max(Math.Max(AppFont.Fitted(BaseOverlayWidth, Gaps), FooterWidth), Math.Max(TitleWidth, MetricColumnsWidth + LeastNameRoom));

    // The width with the two columns shown at first.
    private const double BaseOverlayWidth = 334;

    // What of the meter's width its margins and the gaps between its columns take, which stay with any text size.
    internal const double Gaps = 40;

    // The least room for the names in the main table's rows, whose class icon is the largest: their margins (5 a side),
    // the icon (36) and the gap after it (4), and 40 for the name, a few letters that scroll (MarqueeTextPresenter), with
    // the party number's box (18) while it shows. Past boss fights' rows sit 8 further in, but their icon is 20.
    private double LeastNameRoom => 5 + 4 + 5 + AppFont.Fitted(36 + 40 + (ShowPartyNumbers ? 18 : 0));

    private double _columnsWidth = BaseOverlayWidth;
    private double _skillColumnsWidth = BaseOverlayWidth;
    private bool _bossShareColumnEnabled = true;
    private bool _hasBossFocus;
    private CombatantSortMetric[] _footerColumnsShown = [];

    public void SetFooterColumns(CombatantSortMetric[] shown, CombatantSortMetric[] party)
    {
        _footerColumnsShown = shown;
        if (!party.SequenceEqual(FooterPartyColumns))
            FooterPartyColumns = party;
        ApplyFooterColumns();
    }

    public void SetSkillColumns(SkillColumn[] shown)
    {
        if (!shown.SequenceEqual(SkillColumns))
            SkillColumns = shown;
        // ponytail: a flat allowance per column as the players' (not compact); the details' long headings (Perfect Weapon
        // Parry) take more: measure the heads if one gets cut.
        _skillColumnsWidth = BaseOverlayWidth + Math.Max(0, shown.Length - 2) * 56;
        ApplyWidth();
    }

    private void ApplyFooterColumns()
    {
        var columns = _hasBossFocus || Array.IndexOf(_footerColumnsShown, CombatantSortMetric.BossShare) < 0
            ? _footerColumnsShown
            : Array.FindAll(_footerColumnsShown, static column => column != CombatantSortMetric.BossShare);
        if (!columns.SequenceEqual(FooterColumns))
            FooterColumns = columns;
        ShowsFooterColumns = FooterColumns.Length + FooterPartyColumns.Length > 0;
    }

    public void ApplyMetricDisplaySettings(bool showDamagePerSecondColumn, bool showDamageColumn, bool showHealingPerSecondColumn, bool showHealingColumn, bool showDamageTakenColumn, bool showUnhealedHealthColumn, bool showRecoveryTimeColumn, bool showAggroColumn, bool showStaggerColumn, bool showKillsColumn, bool showLastHitsColumn, bool showCreditedColumn, bool showDeathsColumn, bool showTimeAliveColumn, bool showDamagePerSecondAliveColumn, bool showCombatPowerColumn, bool showGearScoreColumn, bool showBossShareColumn, bool showTotalDamagePerSecond, bool useCompactMainMetrics)
    {
        _bossShareColumnEnabled = showBossShareColumn;
        ShowBossShareColumn = showBossShareColumn && _hasBossFocus;
        ShowDamagePerSecondColumn = showDamagePerSecondColumn;
        ShowDamageColumn = showDamageColumn;
        ShowHealingPerSecondColumn = showHealingPerSecondColumn;
        ShowHealingColumn = showHealingColumn;
        ShowDamageTakenColumn = showDamageTakenColumn;
        ShowUnhealedHealthColumn = showUnhealedHealthColumn;
        ShowRecoveryTimeColumn = showRecoveryTimeColumn;
        ShowAggroColumn = showAggroColumn;
        ShowStaggerColumn = showStaggerColumn;
        ShowKillsColumn = showKillsColumn;
        ShowLastHitsColumn = showLastHitsColumn;
        ShowCreditedColumn = showCreditedColumn;
        ShowDeathsColumn = showDeathsColumn;
        ShowTimeAliveColumn = showTimeAliveColumn;
        ShowDamagePerSecondAliveColumn = showDamagePerSecondAliveColumn;
        ShowCombatPowerColumn = showCombatPowerColumn;
        ShowGearScoreColumn = showGearScoreColumn;
        ShowTotalDamagePerSecond = showTotalDamagePerSecond;
        UseCompactMainMetrics = useCompactMainMetrics;
        // Time alive with its share ("80 s (40%)") takes two columns' room.
        var visibleColumns = (showDamagePerSecondColumn ? 1 : 0) + (showDamageColumn ? 1 : 0) + (showHealingPerSecondColumn ? 1 : 0) +
                             (showHealingColumn ? 1 : 0) + (showDamageTakenColumn ? 1 : 0) + (showUnhealedHealthColumn ? 1 : 0) + (showRecoveryTimeColumn ? 1 : 0) +
                             (showAggroColumn ? 1 : 0) + (showStaggerColumn ? 1 : 0) + (showKillsColumn ? 1 : 0) + (showLastHitsColumn ? 1 : 0) + (showCreditedColumn ? 1 : 0) +
                             (showDeathsColumn ? 1 : 0) + (showTimeAliveColumn ? 2 : 0) + (showDamagePerSecondAliveColumn ? 1 : 0) + (showCombatPowerColumn ? 1 : 0) +
                             (showGearScoreColumn ? 1 : 0);
        // ponytail: a fixed allowance per column ("785k" vs "1,571,765"); measure the values if one ever gets clipped.
        _columnsWidth = BaseOverlayWidth + Math.Max(0, visibleColumns - 2) * (useCompactMainMetrics ? 40 : 56);
        ApplyWidth();
    }

    // As set with the grip, never narrower than the least; otherwise as the columns make it, the party number's box bringing
    // its own room as every further column does, the skill tables' columns while one shows, never narrower than the title
    // line or the bottom bar.
    private void ApplyWidth() =>
        OverlayWidth = GripWidth > 0 ? Math.Max(GripWidth, LeastWidth)
            : Math.Max(Math.Max(AppFont.Fitted(Math.Max(_columnsWidth + (ShowPartyNumbers ? 18 : 0), ShowsSkillTables ? _skillColumnsWidth : 0), Gaps), TitleWidth), FooterWidth);

    // The boss column shows while a boss bar is up, unless it's turned off in the settings; the bar's boss share while one is up.
    public void SetBossShareColumnVisibility(bool hasBossFocus)
    {
        _hasBossFocus = hasBossFocus;
        ShowBossShareColumn = _bossShareColumnEnabled && hasBossFocus;
        ApplyFooterColumns();
    }
}
