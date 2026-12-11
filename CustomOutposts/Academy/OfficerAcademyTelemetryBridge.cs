using System;
using System.Collections.Generic;
using Behaviour.Crew;
using Source.Personnel;
using Source.Player;
using Source.Util;
using UnityEngine;

namespace CustomOutposts.Academy;

/// <summary>
/// Reflection-friendly static telemetry bridge consumed optionally by EchoMonitor
/// without requiring a compile-time dependency on CustomOutposts.
/// </summary>
public static class OfficerAcademyTelemetryBridge
{
    public static Dictionary<string, object> GetEmpireSummary()
    {
        var active = OfficerAcademyService.GetActiveAcademies();
        var cfg = Plugin.AcademyConfig;
        int trainingUsed = 0;
        int trainingCap = 0;

        if (cfg != null)
        {
            for (int i = 0; i < active.Count; i++)
            {
                var st = active[i];
                trainingCap += cfg.GetTrainingSlots(st.tier);
                if (OfficerAcademyService.TryGetState(st.guid, out var state) && state != null)
                    trainingUsed += state.TrainingOfficerGuids.Count;
            }
        }

        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["activeAcademies"] = active.Count,
            ["totalOfficerCapBonus"] = OfficerAcademyService.GetTotalOfficerCapBonus(),
            ["totalCaptainCapBonus"] = OfficerAcademyService.GetTotalCaptainCapBonus(),
            ["bestPromoteDiscountPct"] = Mathf.RoundToInt(OfficerAcademyService.GetBestCaptainPromoteDiscount() * 100f),
            ["totalTrainingUsed"] = trainingUsed,
            ["totalTrainingCapacity"] = trainingCap,
        };
    }

    public static Dictionary<string, object> GetStationSummary(string stationGuid)
    {
        if (string.IsNullOrEmpty(stationGuid)) return null;
        var academies = OfficerAcademyService.GetAllOwnedAcademies();
        Source.Galaxy.POI.PlayerStation station = null;
        for (int i = 0; i < academies.Count; i++)
        {
            if (string.Equals(academies[i].guid, stationGuid, StringComparison.Ordinal))
            {
                station = academies[i];
                break;
            }
        }
        if (station == null) return null;

        var cfg = Plugin.AcademyConfig;
        var state = OfficerAcademyService.GetOrCreateState(station);
        var player = GamePlayer.current;
        if (player != null)
        {
            AcademyTrainingService.PruneState(player, state);
            AcademyRetrainingService.PruneState(player, state);
        }

        int maxTrainLv = AcademyTrainingService.GetMaxTrainingLevel(player);
        var trainees = new List<Dictionary<string, object>>();
        if (player != null)
        {
            for (int i = 0; i < state.TrainingOfficerGuids.Count; i++)
            {
                var off = OfficerAcademyService.FindOfficerByGuid(player, state.TrainingOfficerGuids[i]);
                if (off == null) continue;
                bool atCap = off.level >= maxTrainLv || off.IsMaxLevel();
                double xpPct = atCap
                    ? 100.0
                    : Math.Round(off.experience * 100.0 / Math.Max(1f, off.maxExperience), 1);
                trainees.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = off.GetFullName(),
                    ["role"] = off.isShipCaptain ? "Captain" : off.profession.GetDisplayName(),
                    ["rarity"] = off.rarity.ToString(),
                    ["level"] = off.level,
                    ["maxLevel"] = maxTrainLv,
                    ["xpPct"] = xpPct,
                    ["atCap"] = atCap,
                });
            }
        }

        var result = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["active"] = OfficerAcademyService.IsActiveAcademy(station),
            ["officerCapBonus"] = cfg?.GetOfficerCapBonus(station.tier) ?? 0,
            ["captainCapBonus"] = cfg?.GetCaptainCapBonus(station.tier) ?? 0,
            ["trainingUsed"] = state.TrainingOfficerGuids.Count,
            ["trainingCapacity"] = cfg?.GetTrainingSlots(station.tier) ?? 0,
            ["trainingPausedLowCredits"] = state.TrainingPausedLowCredits,
            ["trainees"] = trainees,
            ["headhuntFocus"] = station.tier >= 2 && state.HeadhuntFocus != Profession.None
                ? state.HeadhuntFocus.GetDisplayName()
                : "Any",
            ["candidateCount"] = state.Candidates.Count,
            ["headhuntCapacity"] = cfg?.GetHeadhuntSlots(station.tier) ?? 0,
            ["nextHeadhuntSeconds"] = (double)state.NextHeadhuntRefreshSeconds,
            ["headhuntRefreshSeconds"] = (double)(cfg?.HeadhuntRefreshSeconds.Value ?? 900f),
            ["hasRetrainingJob"] = state.ActiveRetrainingJob != null,
        };

        if (state.ActiveRetrainingJob != null)
        {
            var job = state.ActiveRetrainingJob;
            var officer = OfficerAcademyService.FindOfficerByGuid(player, job.OfficerGuid);
            result["retrainingOfficerName"] = officer != null ? officer.GetFullName() : "Officer";
            result["retrainingKind"] = job.Kind == RetrainingJobKind.CaptainTreeRetrain
                ? $"Captain Retrain ({job.TargetCaptainTree}/{job.TargetCaptainVariant})"
                : "Skill Retraining";
            result["retrainingProgressPct"] = Math.Round(job.Progress01 * 100.0, 1);
            result["retrainingEtaSeconds"] = (double)job.RemainingSeconds;
        }

        return result;
    }
}
