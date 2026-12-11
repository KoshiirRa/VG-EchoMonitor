using System;
using System.Collections.Generic;
using System.Linq;
using Behavior.UI.GalaxyMap;
using Behaviour.Crew;
using Behaviour.UI.Shared;
using Behaviour.UI.Spacestation.Location.StationWindow;
using CustomOutposts.Academy;
using Source.Galaxy.POI;
using Source.Item;
using Source.Personnel;
using Source.Player;
using Source.Util;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CustomOutposts.UI;

/// <summary>
/// Native sub-tabbed operations section hosted inside <c>StationOptionsWindow.operationsAnchor</c>
/// for Officer Academy outposts (Overview, Training, Headhunting, Retraining &amp; Implants).
/// </summary>
public sealed class OfficerAcademyOperationsSection : StationOperationsSection
{
    private enum AcademyTab
    {
        Overview = 0,
        Training = 1,
        Headhunting = 2,
        Retraining = 3,
    }

    private static readonly Color TabActiveBg = new(0.20f, 0.36f, 0.52f, 0.95f);
    private static readonly Color TabIdleBg = new(0.11f, 0.14f, 0.19f, 0.85f);
    private static readonly Color RowBg = new(0.09f, 0.12f, 0.16f, 0.78f);
    private static readonly Color BtnPrimaryBg = new(0.17f, 0.34f, 0.48f, 0.95f);
    private static readonly Color BtnDangerBg = new(0.45f, 0.16f, 0.16f, 0.95f);
    private static readonly Color BtnDisabledBg = new(0.16f, 0.17f, 0.20f, 0.65f);

    private AcademyTab _activeTab = AcademyTab.Overview;
    private ShipCaptainTreeType _selectedCaptainTree = ShipCaptainTreeType.Combat;
    private ShipCaptainVariant _selectedCaptainVariant = ShipCaptainVariant.Regular;
    private int _trainingEligiblePage;
    private int _skillRetrainPage;
    private int _captainRetrainPage;
    private int _implantUpgradePage;

    private bool _built;
    private RectTransform _tabBarRoot;
    private RectTransform _searchBarRoot;
    private TMP_InputField _trainingSearchField;
    private string _trainingSearchText = string.Empty;
    private RectTransform _contentRoot;
    private TMP_Text _feedbackLine;
    private readonly Dictionary<AcademyTab, Image> _tabButtonImages = new();
    private string _feedbackText = string.Empty;
    private Color _feedbackColor = ColorHelper.greenish;
    private string _lastStationGuid = string.Empty;

    // Live-updated labels (refreshed in-place without destroying buttons/inputs every second)
    private TMP_Text _liveHeadhuntTimerText;
    private Button _liveScoutNowButton;
    private Image _liveScoutNowImage;
    private TMP_Text _liveScoutNowLabel;
    private TMP_Text _liveRetrainingText;
    private string _lastStateSignature = string.Empty;
    private float _liveTickAccumulator;

    public override bool AppliesTo(PlayerStation candidate)
        => OfficerAcademyService.IsAcademy(candidate);

    public override string GetTitle(PlayerStation candidate)
        => "Officer Academy Operations";

    public override string GetTitleMeta(PlayerStation candidate)
    {
        if (candidate == null || !OfficerAcademyService.IsAcademy(candidate))
            return null;
        if (OfficerAcademyService.IsRaided(candidate))
            return "Raided";

        var cfg = Plugin.AcademyConfig;
        int offCap = cfg.GetOfficerCapBonus(candidate.tier);
        int capCap = cfg.GetCaptainCapBonus(candidate.tier);
        return $"+{offCap} Officers | +{capCap} Captains";
    }

    private void EnsureUi()
    {
        if (_built) return;
        _built = true;

        var rect = transform as RectTransform ?? gameObject.AddComponent<RectTransform>();
        var vlg = gameObject.GetComponent<VerticalLayoutGroup>() ?? gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 6f;
        vlg.padding = new RectOffset(4, 4, 4, 4);
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        // Sub-tab bar
        _tabBarRoot = CreateHorizontalContainer(rect, "AcademyTabBar", 4f, 26f);
        AddTabButton(AcademyTab.Overview, "Overview");
        AddTabButton(AcademyTab.Training, "Training");
        AddTabButton(AcademyTab.Headhunting, "Headhunting");
        AddTabButton(AcademyTab.Retraining, "Retraining");

        // Inline feedback banner
        _feedbackLine = FleetBarParts.AddLine(rect, "", 12f, ColorHelper.greenish, (TextAlignmentOptions)4097);
        _feedbackLine.textWrappingMode = TextWrappingModes.Normal;
        _feedbackLine.gameObject.SetActive(false);

        // Persistent Training roster search bar (outside _contentRoot so typing never loses focus)
        _searchBarRoot = CreateHorizontalContainer(rect, "AcademyTrainingSearchBar", 4f, 26f);
        _trainingSearchField = UiSearchField.Build(_searchBarRoot, "Search roster (name, profession, rarity, captain, level)...", 12f);
        UiSearchField.AddRightClickClear(_trainingSearchField);
        var searchLe = _trainingSearchField.gameObject.GetComponent<LayoutElement>() ?? _trainingSearchField.gameObject.AddComponent<LayoutElement>();
        searchLe.flexibleWidth = 1f;
        searchLe.minWidth = 0f;
        searchLe.minHeight = 24f;
        _trainingSearchField.onValueChanged.AddListener(val =>
        {
            _trainingSearchText = val ?? string.Empty;
            _trainingEligiblePage = 0;
            if (_activeTab == AcademyTab.Training && station != null)
            {
                RebuildActiveTabContent();
            }
        });
        _searchBarRoot.gameObject.SetActive(false);

        // Dynamic tab body
        var contentGo = new GameObject("AcademyTabContent", typeof(RectTransform));
        contentGo.transform.SetParent(rect, worldPositionStays: false);
        _contentRoot = (RectTransform)contentGo.transform;
        var contentVlg = contentGo.AddComponent<VerticalLayoutGroup>();
        contentVlg.spacing = 5f;
        contentVlg.childControlWidth = true;
        contentVlg.childControlHeight = true;
        contentVlg.childForceExpandWidth = true;
        contentVlg.childForceExpandHeight = false;
    }

    protected override void Refresh()
    {
        if (station == null || !OfficerAcademyService.IsAcademy(station))
            return;

        if (!string.Equals(_lastStationGuid, station.guid, StringComparison.Ordinal))
        {
            _lastStationGuid = station.guid ?? string.Empty;
            _feedbackText = string.Empty;
            _trainingSearchText = string.Empty;
            if (_trainingSearchField != null)
                _trainingSearchField.SetTextWithoutNotify(string.Empty);
            _trainingEligiblePage = 0;
            _skillRetrainPage = 0;
            _captainRetrainPage = 0;
            _implantUpgradePage = 0;
        }

        EnsureUi();
        UpdateTabButtonColors();
        UpdateSearchBarVisibility();
        UpdateFeedbackLine();
        RebuildActiveTabContent();
    }

    public override void RefreshLive()
    {
        if (station == null || !OfficerAcademyService.IsAcademy(station))
            return;

        _liveTickAccumulator += Time.unscaledDeltaTime;
        if (_liveTickAccumulator < 1f) return;
        _liveTickAccumulator = 0f;

        // Only rebuild the whole hierarchy if structural state changed (prevents destroying buttons mid-click!)
        string sig = BuildStateSignature();
        if (!string.Equals(sig, _lastStateSignature, StringComparison.Ordinal))
        {
            RebuildActiveTabContent();
            return;
        }

        // Otherwise update countdown/progress text in-place
        if (_activeTab == AcademyTab.Overview)
        {
            RebuildActiveTabContent();
        }
        else if (_activeTab == AcademyTab.Headhunting)
        {
            UpdateHeadhuntingLiveLabels();
        }
        else if (_activeTab == AcademyTab.Retraining)
        {
            UpdateRetrainingLiveLabel();
        }
    }

    private void SelectTab(AcademyTab tab)
    {
        _activeTab = tab;
        _feedbackText = string.Empty;
        UpdateTabButtonColors();
        UpdateSearchBarVisibility();
        UpdateFeedbackLine();
        RebuildActiveTabContent();
    }

    private void UpdateSearchBarVisibility()
    {
        if (_searchBarRoot != null)
        {
            _searchBarRoot.gameObject.SetActive(_activeTab == AcademyTab.Training);
        }
    }

    private string BuildStateSignature()
    {
        if (station == null) return string.Empty;
        var state = OfficerAcademyService.GetOrCreateState(station);
        string firstCand = state.Candidates.Count > 0 && state.Candidates[0] != null ? state.Candidates[0].guid : "";
        string retrainGuid = state.ActiveRetrainingJob != null ? state.ActiveRetrainingJob.OfficerGuid : "";
        return $"{station.guid}|{station.tier}|{station.isUpgrading}|{OfficerAcademyService.IsRaided(station)}|{state.TrainingOfficerGuids.Count}|{state.TrainingPausedLowCredits}|{state.Candidates.Count}|{firstCand}|{retrainGuid}";
    }

    private void UpdateHeadhuntingLiveLabels()
    {
        if (station == null) return;
        var cfg = Plugin.AcademyConfig;
        var state = OfficerAcademyService.GetOrCreateState(station);
        bool raided = OfficerAcademyService.IsRaided(station);

        if (_liveHeadhuntTimerText != null)
        {
            _liveHeadhuntTimerText.text = $"Next Auto-Scout: {OfficerAcademyService.FormatSeconds(state.NextHeadhuntRefreshSeconds)} ({state.Candidates.Count}/{cfg.GetHeadhuntSlots(station.tier)} slots)";
        }
        if (_liveScoutNowButton != null && _liveScoutNowLabel != null && _liveScoutNowImage != null)
        {
            long scoutCost = cfg.GetScoutNowCost(station.tier);
            bool canScout = !raided && state.ScoutNowCooldownSeconds <= 0f;
            _liveScoutNowButton.interactable = canScout;
            _liveScoutNowImage.color = canScout ? BtnPrimaryBg : BtnDisabledBg;
            _liveScoutNowLabel.color = canScout ? ColorHelper.offWhite : ColorHelper.boringGrey;
            _liveScoutNowLabel.text = state.ScoutNowCooldownSeconds > 0f
                ? $"Cooldown ({OfficerAcademyService.FormatSeconds(state.ScoutNowCooldownSeconds)})"
                : $"Scout Now ({GameMath.FormatNumber(scoutCost)} cr)";
        }
    }

    private void UpdateRetrainingLiveLabel()
    {
        if (station == null || _liveRetrainingText == null) return;
        var state = OfficerAcademyService.GetOrCreateState(station);
        var job = state.ActiveRetrainingJob;
        if (job == null) return;
        var target = OfficerAcademyService.FindOfficerByGuid(GamePlayer.current, job.OfficerGuid);
        string targetName = target != null ? target.GetFullName() : "Officer";
        string kind = job.Kind == RetrainingJobKind.CaptainTreeRetrain
            ? $"Captain Retrain -> {job.TargetCaptainTree} ({job.TargetCaptainVariant})"
            : "Officer Skill Reroll";
        _liveRetrainingText.text = $"{targetName} - {kind} | {Mathf.RoundToInt(job.Progress01 * 100f)}% ({OfficerAcademyService.FormatSeconds(job.RemainingSeconds)} left)";
    }

    private void SetFeedback(string message, bool isError)
    {
        _feedbackText = message ?? string.Empty;
        _feedbackColor = isError ? ColorHelper.red90 : ColorHelper.greenish;
        UpdateFeedbackLine();
    }

    private void UpdateFeedbackLine()
    {
        if (_feedbackLine == null) return;
        bool hasText = !string.IsNullOrEmpty(_feedbackText);
        _feedbackLine.gameObject.SetActive(hasText);
        if (hasText)
        {
            _feedbackLine.text = _feedbackText;
            _feedbackLine.color = _feedbackColor;
        }
    }

    private void UpdateTabButtonColors()
    {
        foreach (var kv in _tabButtonImages)
        {
            if (kv.Value != null)
                kv.Value.color = kv.Key == _activeTab ? TabActiveBg : TabIdleBg;
        }
    }

    private void RebuildActiveTabContent()
    {
        if (_contentRoot == null || station == null) return;

        _liveHeadhuntTimerText = null;
        _liveScoutNowButton = null;
        _liveScoutNowImage = null;
        _liveScoutNowLabel = null;
        _liveRetrainingText = null;
        _lastStateSignature = BuildStateSignature();

        for (int i = _contentRoot.childCount - 1; i >= 0; i--)
        {
            var child = _contentRoot.GetChild(i);
            child.SetParent(null, false);
            Destroy(child.gameObject);
        }

        switch (_activeTab)
        {
            case AcademyTab.Overview:
                BuildOverviewTab();
                break;
            case AcademyTab.Training:
                BuildTrainingTab();
                break;
            case AcademyTab.Headhunting:
                BuildHeadhuntingTab();
                break;
            case AcademyTab.Retraining:
                BuildRetrainingTab();
                break;
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(_contentRoot);
    }

    // =========================================================================
    // Tab 1: Overview
    // =========================================================================

    private void BuildOverviewTab()
    {
        var player = GamePlayer.current;
        var cfg = Plugin.AcademyConfig;
        var state = OfficerAcademyService.GetOrCreateState(station);
        bool raided = OfficerAcademyService.IsRaided(station);

        if (raided)
        {
            AddWrappedLine(_contentRoot, "Status: Paused (Under Raid) - caps, training, scouting, and retraining are halted.", 13f, ColorHelper.red90);
        }
        else if (station.isUpgrading)
        {
            AddWrappedLine(_contentRoot, $"Status: Active at Tier {station.tier} (Upgrading to Tier {station.tier + 1})", 13f, ColorHelper.greenish);
        }
        else if (state.TrainingPausedLowCredits)
        {
            AddWrappedLine(_contentRoot, "Status: Active - Bench training paused (credits below tuition reserve).", 13f, ColorHelper.orange75);
        }
        else
        {
            AddWrappedLine(_contentRoot, $"Status: Operational (Tier {station.tier} Officer Academy)", 13f, ColorHelper.greenish);
        }

        int offHere = raided ? 0 : cfg.GetOfficerCapBonus(station.tier);
        int capHere = raided ? 0 : cfg.GetCaptainCapBonus(station.tier);
        int curOff = player?.officers?.Count ?? 0;
        int maxOff = OfficerAcademyService.GetEffectiveMaxOfficers(player);
        int curCap = player != null ? ShipCaptains.Captains(player).Count : 0;
        int maxCap = player != null ? ShipCaptains.MaxCaptains(player) : 0;

        AddWrappedLine(_contentRoot, $"This Academy: +{offHere} Officers, +{capHere} Captains", 12.5f, ColorHelper.offWhite);
        AddWrappedLine(_contentRoot, $"Empire Roster: {curOff}/{maxOff} Officers | {curCap}/{maxCap} Ship Captains", 12.5f, ColorHelper.offWhite);

        int bestDisc = Mathf.RoundToInt(OfficerAcademyService.GetBestCaptainPromoteDiscount() * 100f);
        AddWrappedLine(_contentRoot, $"Empire Captain Promotion Discount: {bestDisc}% (highest active Academy)", 12f, ColorHelper.poiTooltipMuted);

        int maxSlots = cfg.GetTrainingSlots(station.tier);
        int maxTrainLv = AcademyTrainingService.GetMaxTrainingLevel(player);
        AddWrappedLine(_contentRoot, $"Bench Training: {state.TrainingOfficerGuids.Count}/{maxSlots} slots | {cfg.GetTrainingXpPerMin(station.tier):0} XP/min (cap Lv {maxTrainLv})", 12f, ColorHelper.poiTooltipMuted);

        string focusLabel = station.tier >= 2
            ? (state.HeadhuntFocus == Profession.None ? "Any" : state.HeadhuntFocus.GetDisplayName())
            : "Any (Focus unlocks T2)";
        AddWrappedLine(_contentRoot, $"Headhunting: {state.Candidates.Count}/{cfg.GetHeadhuntSlots(station.tier)} candidates | Focus: {focusLabel} | Next scout: {OfficerAcademyService.FormatSeconds(state.NextHeadhuntRefreshSeconds)}", 12f, ColorHelper.poiTooltipMuted);

        if (state.ActiveRetrainingJob != null)
        {
            var target = OfficerAcademyService.FindOfficerByGuid(player, state.ActiveRetrainingJob.OfficerGuid);
            string targetName = target != null ? target.GetFullName() : "Officer";
            string kind = state.ActiveRetrainingJob.Kind == RetrainingJobKind.CaptainTreeRetrain ? "Captain Tree" : "Skill Reroll";
            AddWrappedLine(_contentRoot, $"Active Retraining: {targetName} ({kind}) - {Mathf.RoundToInt(state.ActiveRetrainingJob.Progress01 * 100f)}% ({OfficerAcademyService.FormatSeconds(state.ActiveRetrainingJob.RemainingSeconds)} left)", 12f, ColorHelper.greenish);
        }
        else
        {
            AddWrappedLine(_contentRoot, "Active Retraining: None", 12f, ColorHelper.poiTooltipMuted);
        }
    }

    // =========================================================================
    // Tab 2: Passive Bench Training
    // =========================================================================

    private void BuildTrainingTab()
    {
        var player = GamePlayer.current;
        var cfg = Plugin.AcademyConfig;
        var state = OfficerAcademyService.GetOrCreateState(station);
        int maxSlots = cfg.GetTrainingSlots(station.tier);
        int maxTrainLv = AcademyTrainingService.GetMaxTrainingLevel(player);
        var enrolled = AcademyTrainingService.GetEnrolledOfficers(station);

        AddWrappedLine(_contentRoot,
            $"Bench Slots: {enrolled.Count}/{maxSlots} | {cfg.GetTrainingXpPerMin(station.tier):0} XP/min | Cap: Lv {maxTrainLv} | Tuition: {cfg.TuitionCreditsPerMinPerTrainee.Value:0}/min",
            12f, ColorHelper.offWhite);

        if (state.TrainingPausedLowCredits)
        {
            AddWrappedLine(_contentRoot, $"Paused: credits below tuition reserve ({GameMath.FormatNumber(cfg.MinCreditReserveForTuition.Value)}).", 12f, ColorHelper.orange75);
        }

        if (enrolled.Count == 0)
        {
            AddWrappedLine(_contentRoot, "No officers enrolled. Enroll unassigned officers or reserve Ship Captains below.", 12f, ColorHelper.poiTooltipMuted);
        }
        else
        {
            foreach (var officer in enrolled)
            {
                string tag = officer.isShipCaptain ? "Captain" : officer.profession.GetDisplayName();
                bool atCap = officer.level >= maxTrainLv || officer.IsMaxLevel();
                string progress = atCap
                    ? $"Lv {officer.level} (At Cap)"
                    : $"Lv {officer.level} ({Mathf.RoundToInt(officer.experience / Math.Max(1f, officer.maxExperience) * 100f)}%)";
                string label = $"{officer.GetFullName()} [{tag}] - {progress}";
                string guid = officer.guid;
                AddActionRow(_contentRoot, label, officer.rarity.GetColor(), "Remove", BtnDangerBg, true, () =>
                {
                    AcademyTrainingService.Unenroll(station, guid);
                    SetFeedback($"Removed {officer.GetFullName()} from bench training.", false);
                    RebuildActiveTabContent();
                });
            }
        }

        if (enrolled.Count < maxSlots && !OfficerAcademyService.IsRaided(station))
        {
            var eligible = AcademyTrainingService.GetEligibleOfficers(station);
            string filter = _trainingSearchText?.Trim();
            if (!string.IsNullOrEmpty(filter))
            {
                eligible = eligible.Where(o => OfficerSearch.Matches(o, filter)).ToList();
            }

            string header = string.IsNullOrEmpty(filter)
                ? $"Eligible Unassigned Personnel ({eligible.Count}, lowest level first):"
                : $"Matching Unassigned Personnel ({eligible.Count} match \"{filter}\"):";
            AddWrappedLine(_contentRoot, header, 12f, ColorHelper.offWhite);

            if (eligible.Count == 0)
            {
                AddWrappedLine(_contentRoot,
                    string.IsNullOrEmpty(filter)
                        ? "No eligible unassigned officers or reserve captains available."
                        : "No unassigned officers match your search.",
                    11.5f, ColorHelper.poiTooltipMuted);
            }
            else
            {
                const int pageSize = 6;
                var pageItems = SlicePage(eligible, ref _trainingEligiblePage, pageSize, out int totalPages);
                foreach (var cand in pageItems)
                {
                    string tag = cand.isShipCaptain ? "Captain" : cand.profession.GetDisplayName();
                    string label = $"{cand.GetFullName()} [{tag}] | Lv {cand.level}";
                    var captured = cand;
                    AddActionRow(_contentRoot, label, cand.rarity.GetColor(), "Enroll", BtnPrimaryBg, true, () =>
                    {
                        if (AcademyTrainingService.Enroll(station, captured, out string err))
                            SetFeedback($"Enrolled {captured.GetFullName()} in bench training.", false);
                        else
                            SetFeedback(err, true);
                        RebuildActiveTabContent();
                    });
                }
                if (totalPages > 1)
                {
                    AddPagerRow(_contentRoot, _trainingEligiblePage, totalPages, eligible.Count, p =>
                    {
                        _trainingEligiblePage = p;
                        RebuildActiveTabContent();
                    });
                }
            }
        }
    }

    // =========================================================================
    // Tab 3: Officer Headhunting
    // =========================================================================

    private void BuildHeadhuntingTab()
    {
        var cfg = Plugin.AcademyConfig;
        var state = OfficerAcademyService.GetOrCreateState(station);
        bool raided = OfficerAcademyService.IsRaided(station);

        // Profession Focus row
        AddWrappedLine(_contentRoot,
            station.tier >= 2 ? "Profession Focus:" : "Profession Focus (unlocks at Tier 2):",
            12f, ColorHelper.offWhite);

        var focusBar = CreateHorizontalContainer(_contentRoot, "FocusBar", 4f, 24f);
        foreach (var prof in AcademyHeadhuntService.FocusOptions)
        {
            string label = prof == Profession.None ? "Any" : prof.GetDisplayName();
            bool selected = state.HeadhuntFocus == prof;
            bool enabled = !raided && (prof == Profession.None || station.tier >= 2);
            var capturedProf = prof;
            AddButton(focusBar, label, selected ? TabActiveBg : (enabled ? TabIdleBg : BtnDisabledBg), enabled, () =>
            {
                AcademyHeadhuntService.SetFocus(station, capturedProf);
                SetFeedback($"Headhunting focus set to {label}.", false);
                RebuildActiveTabContent();
            });
        }

        // Refresh timer + Scout Now
        long scoutCost = cfg.GetScoutNowCost(station.tier);
        bool canScout = !raided && state.ScoutNowCooldownSeconds <= 0f;
        string scoutBtnText = state.ScoutNowCooldownSeconds > 0f
            ? $"Cooldown ({OfficerAcademyService.FormatSeconds(state.ScoutNowCooldownSeconds)})"
            : $"Scout Now ({GameMath.FormatNumber(scoutCost)} cr)";

        var scoutRow = AddActionRow(
            _contentRoot,
            $"Next Auto-Scout: {OfficerAcademyService.FormatSeconds(state.NextHeadhuntRefreshSeconds)} ({state.Candidates.Count}/{cfg.GetHeadhuntSlots(station.tier)} slots)",
            ColorHelper.poiTooltipMuted,
            scoutBtnText,
            canScout ? BtnPrimaryBg : BtnDisabledBg,
            canScout,
            () =>
            {
                if (AcademyHeadhuntService.ScoutNow(station, out string err))
                    SetFeedback("Scouted a fresh batch of officer candidates.", false);
                else
                    SetFeedback(err, true);
                RebuildActiveTabContent();
            });
        _liveHeadhuntTimerText = scoutRow.label;
        _liveScoutNowButton = scoutRow.button;
        _liveScoutNowImage = scoutRow.button.GetComponent<Image>();
        _liveScoutNowLabel = scoutRow.button.GetComponentInChildren<TMP_Text>();

        if (state.Candidates.Count == 0)
        {
            AddWrappedLine(_contentRoot, "No candidates waiting. Wait for next scout or click Scout Now.", 12f, ColorHelper.poiTooltipMuted);
            return;
        }

        for (int i = 0; i < state.Candidates.Count; i++)
        {
            var cand = state.Candidates[i];
            if (cand == null) continue;
            string label = $"{cand.GetFullName()} | {cand.rarity.GetDisplayName()} {cand.profession.GetDisplayName()} | Lv {cand.level}";
            string btnLabel = $"Hire ({GameMath.FormatNumber(cand.purchaseCost)} cr)";
            string guid = cand.guid;
            AddActionRow(_contentRoot, label, cand.rarity.GetColor(), btnLabel, !raided ? BtnPrimaryBg : BtnDisabledBg, !raided, () =>
            {
                if (AcademyHeadhuntService.HireCandidate(station, guid, out string err))
                    SetFeedback($"Hired {cand.GetFullName()}.", false);
                else
                    SetFeedback(err, true);
                RebuildActiveTabContent();
            });
        }
    }

    // =========================================================================
    // Tab 4: Retraining & Ship Captain Implants
    // =========================================================================

    private void BuildRetrainingTab()
    {
        var player = GamePlayer.current;
        var state = OfficerAcademyService.GetOrCreateState(station);
        bool raided = OfficerAcademyService.IsRaided(station);

        // 1. Active Retraining Job or Start Controls
        if (state.ActiveRetrainingJob != null)
        {
            var job = state.ActiveRetrainingJob;
            var target = OfficerAcademyService.FindOfficerByGuid(player, job.OfficerGuid);
            string targetName = target != null ? target.GetFullName() : "Officer";
            string kind = job.Kind == RetrainingJobKind.CaptainTreeRetrain
                ? $"Captain Retrain -> {job.TargetCaptainTree} ({job.TargetCaptainVariant})"
                : "Officer Skill Reroll";
            string status = $"{targetName} - {kind} | {Mathf.RoundToInt(job.Progress01 * 100f)}% ({OfficerAcademyService.FormatSeconds(job.RemainingSeconds)} left)";
            var retrainRow = AddActionRow(_contentRoot, status, ColorHelper.greenish, "Cancel", BtnDangerBg, true, () =>
            {
                AcademyRetrainingService.CancelRetraining(station);
                SetFeedback("Retraining job cancelled.", false);
                RebuildActiveTabContent();
            });
            _liveRetrainingText = retrainRow.label;
        }
        else
        {
            // Skill Retraining (T2+)
            AddWrappedLine(_contentRoot,
                station.tier >= 2 ? "Officer Skill Retraining (T2+ - unassigned officers):" : "Officer Skill Retraining (unlocks at Tier 2)",
                12f, ColorHelper.offWhite);

            if (station.tier >= 2 && !raided && player?.officers != null)
            {
                var regularEligible = player.officers
                    .Where(o => o != null && !o.isShipCaptain
                        && OfficerAcademyService.IsOfficerUnassigned(player, o)
                        && !AcademyTrainingService.IsEnrolledAnywhere(o.guid)
                        && !AcademyRetrainingService.IsInRetrainingAnywhere(o.guid))
                    .OrderByDescending(o => o.rarity)
                    .ThenByDescending(o => o.level)
                    .ToList();

                if (regularEligible.Count == 0)
                {
                    AddWrappedLine(_contentRoot, "No unassigned non-training regular officers available.", 11.5f, ColorHelper.poiTooltipMuted);
                }
                else
                {
                    var pageItems = SlicePage(regularEligible, ref _skillRetrainPage, 5, out int totalPages);
                    foreach (var off in pageItems)
                    {
                        long cost = AcademyRetrainingService.GetSkillRetrainCost(off);
                        string label = $"{off.GetFullName()} | {off.profession.GetDisplayName()} Lv {off.level}";
                        var captured = off;
                        AddActionRow(_contentRoot, label, off.rarity.GetColor(), $"Reroll ({GameMath.FormatNumber(cost)} cr)", BtnPrimaryBg, true, () =>
                        {
                            if (AcademyRetrainingService.StartSkillRetraining(station, captured, out string err))
                                SetFeedback($"Started Skill Retraining for {captured.GetFullName()}.", false);
                            else
                                SetFeedback(err, true);
                            RebuildActiveTabContent();
                        });
                    }
                    if (totalPages > 1)
                    {
                        AddPagerRow(_contentRoot, _skillRetrainPage, totalPages, regularEligible.Count, p =>
                        {
                            _skillRetrainPage = p;
                            RebuildActiveTabContent();
                        });
                    }
                }
            }

            // Captain Tree Retraining (T3+)
            AddWrappedLine(_contentRoot,
                station.tier >= 3 ? "Captain Tree Retraining (T3+ - fresh random roll, reserve captains):" : "Captain Tree Retraining (unlocks at Tier 3)",
                12f, ColorHelper.offWhite);

            if (station.tier >= 3 && !raided && player?.officers != null)
            {
                var treeBar = CreateHorizontalContainer(_contentRoot, "CaptainTreeBar", 4f, 22f);
                foreach (ShipCaptainTreeType tree in Enum.GetValues(typeof(ShipCaptainTreeType)))
                {
                    var capturedTree = tree;
                    AddButton(treeBar, tree.ToString(), _selectedCaptainTree == tree ? TabActiveBg : TabIdleBg, true, () =>
                    {
                        _selectedCaptainTree = capturedTree;
                        RebuildActiveTabContent();
                    });
                }

                var varBar = CreateHorizontalContainer(_contentRoot, "CaptainVariantBar", 4f, 22f);
                foreach (ShipCaptainVariant variant in Enum.GetValues(typeof(ShipCaptainVariant)))
                {
                    var capturedVar = variant;
                    AddButton(varBar, variant.ToString(), _selectedCaptainVariant == variant ? TabActiveBg : TabIdleBg, true, () =>
                    {
                        _selectedCaptainVariant = capturedVar;
                        RebuildActiveTabContent();
                    });
                }

                var capEligible = player.officers
                    .Where(o => o != null && OfficerAcademyService.IsReserveCaptain(player, o)
                        && !AcademyTrainingService.IsEnrolledAnywhere(o.guid)
                        && !AcademyRetrainingService.IsInRetrainingAnywhere(o.guid))
                    .OrderByDescending(o => o.rarity)
                    .ThenByDescending(o => o.level)
                    .ToList();

                if (capEligible.Count == 0)
                {
                    AddWrappedLine(_contentRoot, "No reserve (pool) Ship Captains available.", 11.5f, ColorHelper.poiTooltipMuted);
                }
                else
                {
                    var pageItems = SlicePage(capEligible, ref _captainRetrainPage, 5, out int totalPages);
                    foreach (var cap in pageItems)
                    {
                        long cost = AcademyRetrainingService.GetCaptainRetrainCost(cap);
                        string label = $"{cap.GetFullName()} | {cap.captainTree}/{cap.captainVariant} Lv {cap.level}";
                        var captured = cap;
                        AddActionRow(_contentRoot, label, cap.rarity.GetColor(), $"Retrain ({GameMath.FormatNumber(cost)} cr)", BtnPrimaryBg, true, () =>
                        {
                            if (AcademyRetrainingService.StartCaptainTreeRetraining(station, captured, _selectedCaptainTree, _selectedCaptainVariant, out string err))
                                SetFeedback($"Started Captain Retraining for {captured.GetFullName()} -> {_selectedCaptainTree}/{_selectedCaptainVariant}.", false);
                            else
                                SetFeedback(err, true);
                            RebuildActiveTabContent();
                        });
                    }
                    if (totalPages > 1)
                    {
                        AddPagerRow(_contentRoot, _captainRetrainPage, totalPages, capEligible.Count, p =>
                        {
                            _captainRetrainPage = p;
                            RebuildActiveTabContent();
                        });
                    }
                }
            }
        }

        // 2. Reserve Ship Captain Implant Upgrades (T4 Exotic / T5 Legendary)
        AddWrappedLine(_contentRoot,
            station.tier >= 4
                ? "Ship Captain Implant Upgrades (T4: up to Exotic | T5: Legendary - reserve captains):"
                : "Ship Captain Implant Upgrades (unlocks at Tier 4/5)",
            12f, ColorHelper.offWhite);

        if (station.tier >= 4 && !raided && player?.officers != null)
        {
            var upgradeable = player.officers
                .Where(o => o != null && OfficerAcademyService.IsReserveCaptain(player, o) && o.rarity != Rarity.Legendary)
                .OrderByDescending(o => o.rarity)
                .ThenByDescending(o => o.level)
                .ToList();

            if (upgradeable.Count == 0)
            {
                AddWrappedLine(_contentRoot, "No non-Legendary reserve Ship Captains in pool.", 11.5f, ColorHelper.poiTooltipMuted);
            }
            else
            {
                var pageItems = SlicePage(upgradeable, ref _implantUpgradePage, 5, out int totalPages);
                foreach (var cap in pageItems)
                {
                    bool canUpgrade = AcademyRetrainingService.CanUpgradeCaptainWithImplant(
                        station, cap, out var implant, out int owned, out string reason);
                    var nextRarity = AcademyRetrainingService.GetNextRarity(cap.rarity);
                    string implantInfo = implant != null ? $"{Translation.Translate(implant.displayName)} ({owned})" : reason;
                    string label = $"{cap.GetFullName()} ({cap.rarity.GetDisplayName()} -> {nextRarity.GetDisplayName()}) | {implantInfo}";
                    var captured = cap;
                    AddActionRow(_contentRoot, label, cap.rarity.GetColor(), canUpgrade ? "Upgrade" : "Locked", canUpgrade ? BtnPrimaryBg : BtnDisabledBg, canUpgrade, () =>
                    {
                        if (AcademyRetrainingService.UpgradeCaptainWithImplant(station, captured, out string err))
                            SetFeedback($"Upgraded {captured.GetFullName()} to {captured.rarity.GetDisplayName()}!", false);
                        else
                            SetFeedback(err, true);
                        RebuildActiveTabContent();
                    });
                }
                if (totalPages > 1)
                {
                    AddPagerRow(_contentRoot, _implantUpgradePage, totalPages, upgradeable.Count, p =>
                    {
                        _implantUpgradePage = p;
                        RebuildActiveTabContent();
                    });
                }
            }
        }
    }

    // =========================================================================
    // Native UI Helpers
    // =========================================================================

    private void AddTabButton(AcademyTab tab, string label)
    {
        var btn = AddButton(_tabBarRoot, label, tab == _activeTab ? TabActiveBg : TabIdleBg, true, () => SelectTab(tab));
        _tabButtonImages[tab] = btn.GetComponent<Image>();
    }

    private static RectTransform CreateHorizontalContainer(RectTransform parent, string name, float spacing, float minHeight)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, worldPositionStays: false);
        var hlg = go.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = spacing;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;
        var le = go.AddComponent<LayoutElement>();
        le.minHeight = minHeight;
        le.preferredHeight = minHeight;
        return (RectTransform)go.transform;
    }

    private static TMP_Text AddWrappedLine(RectTransform parent, string text, float fontSize, Color color)
    {
        var line = FleetBarParts.AddLine(parent, text, fontSize, color, (TextAlignmentOptions)4097);
        line.textWrappingMode = TextWrappingModes.Normal;
        return line;
    }

    private static Button AddButton(RectTransform parent, string text, Color bgColor, bool interactable, Action onClick)
    {
        var go = new GameObject("Btn_" + text, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, worldPositionStays: false);

        var img = go.GetComponent<Image>();
        img.color = bgColor;

        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        btn.interactable = interactable;
        if (onClick != null)
        {
            btn.onClick.AddListener(() => onClick());
        }

        var label = FleetBarParts.AddLine((RectTransform)go.transform, text, 11.5f, interactable ? ColorHelper.offWhite : ColorHelper.boringGrey, TextAlignmentOptions.Center);
        label.raycastTarget = false;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.enableAutoSizing = true;
        label.fontSizeMin = 8.5f;
        label.fontSizeMax = 11.5f;
        var labelRt = (RectTransform)label.transform;
        labelRt.anchorMin = Vector2.zero;
        labelRt.anchorMax = Vector2.one;
        labelRt.offsetMin = new Vector2(4f, 1f);
        labelRt.offsetMax = new Vector2(-4f, -1f);

        return btn;
    }

    private static (TMP_Text label, Button button) AddActionRow(
        RectTransform parent,
        string leftText,
        Color leftColor,
        string buttonText,
        Color buttonBg,
        bool buttonInteractable,
        Action onClick)
    {
        var rowGo = new GameObject("AcademyRow", typeof(RectTransform), typeof(Image));
        rowGo.transform.SetParent(parent, worldPositionStays: false);
        rowGo.GetComponent<Image>().color = RowBg;

        var hlg = rowGo.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 6f;
        hlg.padding = new RectOffset(6, 6, 3, 3);
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        var rowLe = rowGo.AddComponent<LayoutElement>();
        rowLe.minHeight = 28f;

        var text = FleetBarParts.AddLine((RectTransform)rowGo.transform, leftText, 11.5f, leftColor, (TextAlignmentOptions)4097);
        text.textWrappingMode = TextWrappingModes.Normal;
        text.raycastTarget = false;
        var textLe = text.gameObject.GetComponent<LayoutElement>() ?? text.gameObject.AddComponent<LayoutElement>();
        textLe.minWidth = 0f;
        textLe.preferredWidth = 0f;
        textLe.flexibleWidth = 1f;

        var btn = AddButton((RectTransform)rowGo.transform, buttonText, buttonBg, buttonInteractable, onClick);
        var btnLe = btn.gameObject.GetComponent<LayoutElement>() ?? btn.gameObject.AddComponent<LayoutElement>();
        btnLe.minWidth = 135f;
        btnLe.preferredWidth = 160f;
        btnLe.flexibleWidth = 0f;
        btnLe.minHeight = 24f;
        btnLe.preferredHeight = 24f;

        return (text, btn);
    }

    private static List<T> SlicePage<T>(List<T> items, ref int pageIndex, int pageSize, out int totalPages)
    {
        totalPages = Math.Max(1, (items.Count + pageSize - 1) / pageSize);
        if (pageIndex < 0) pageIndex = 0;
        if (pageIndex >= totalPages) pageIndex = totalPages - 1;
        return items.Skip(pageIndex * pageSize).Take(pageSize).ToList();
    }

    private static void AddPagerRow(RectTransform parent, int currentPage, int totalPages, int totalItems, Action<int> onPageChanged)
    {
        var bar = CreateHorizontalContainer(parent, "PagerBar", 6f, 22f);
        AddButton(bar, "< Prev", currentPage > 0 ? TabIdleBg : BtnDisabledBg, currentPage > 0, () => onPageChanged(currentPage - 1));
        FleetBarParts.AddLine(bar, $"Page {currentPage + 1}/{totalPages} ({totalItems})", 11f, ColorHelper.poiTooltipMuted, TextAlignmentOptions.Center);
        AddButton(bar, "Next >", currentPage + 1 < totalPages ? TabIdleBg : BtnDisabledBg, currentPage + 1 < totalPages, () => onPageChanged(currentPage + 1));
    }
}
