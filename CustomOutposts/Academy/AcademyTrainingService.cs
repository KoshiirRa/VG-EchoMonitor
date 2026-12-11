using System;
using System.Collections.Generic;
using Source.Galaxy.POI;
using Source.Personnel;
using Source.Player;
using Source.Util;
using UnityEngine;

namespace CustomOutposts.Academy;

/// <summary>
/// Passive bench training service for unassigned officers and reserve Ship Captains.
/// Grants autopilot-penalty-free XP up to CommanderLevel - TrainingLevelOffset with small credit tuition upkeep.
/// </summary>
public static class AcademyTrainingService
{
    /// <summary>
    /// Checked by Harmony prefix on <c>AbstractPersonnelData.ApplyAutopilotExperiencePenalty</c>
    /// so passive bench training is never halved when ECHO autopilot is enabled.
    /// </summary>
    internal static bool BypassAutopilotXpPenalty;

    public static int GetMaxTrainingLevel(GamePlayer player)
    {
        int cmdLevel = player?.commander?.level ?? 1;
        int offset = Plugin.AcademyConfig?.TrainingLevelOffset.Value ?? 0;
        return ClampLevel(cmdLevel - offset, 1, GameMath.maxLevel);
    }

    public static int ClampLevel(int level, int min, int max)
    {
        if (level < min) return min;
        if (level > max) return max;
        return level;
    }

    /// <summary>
    /// Pure helper: computes the maximum XP that can be granted to an officer at <paramref name="currentLevel"/>
    /// without pushing them past <paramref name="maxTrainLevel"/> (including multi-level jumps).
    /// </summary>
    public static float ComputeClampedBenchXp(
        int currentLevel,
        float currentExp,
        float maxExpForCurrentLevel,
        int maxTrainLevel,
        float rawXp,
        Func<int, float> maxExpForLevel = null)
    {
        if (rawXp <= 0f || currentLevel >= maxTrainLevel)
            return 0f;

        double remainingToCap = Math.Max(0.0, (double)maxExpForCurrentLevel - currentExp);
        var expLookup = maxExpForLevel ?? GameMath.GetMaxExperienceForLevel;
        for (int lvl = currentLevel + 1; lvl < maxTrainLevel; lvl++)
        {
            remainingToCap += Math.Max(0.0, expLookup(lvl));
            if (remainingToCap >= rawXp)
                return rawXp;
        }

        return (float)Math.Min(rawXp, remainingToCap);
    }

    public static bool IsEnrolledAnywhere(string officerGuid, out PlayerStation enrolledStation)
    {
        enrolledStation = null;
        if (string.IsNullOrEmpty(officerGuid)) return false;

        foreach (var st in OfficerAcademyService.GetAllOwnedAcademies())
        {
            if (OfficerAcademyService.TryGetState(st.guid, out var state) &&
                state.TrainingOfficerGuids.Contains(officerGuid))
            {
                enrolledStation = st;
                return true;
            }
        }
        return false;
    }

    public static bool IsEnrolledAnywhere(string officerGuid)
        => IsEnrolledAnywhere(officerGuid, out _);

    public static bool CanEnroll(PlayerStation academy, OfficerData officer, out string reason)
    {
        reason = null;
        var player = GamePlayer.current;
        if (player == null || academy == null || !OfficerAcademyService.IsAcademy(academy))
        {
            reason = "Invalid Academy.";
            return false;
        }
        if (OfficerAcademyService.IsRaided(academy))
        {
            reason = "Academy is under raid.";
            return false;
        }
        if (officer == null || string.IsNullOrEmpty(officer.guid))
        {
            reason = "Invalid officer.";
            return false;
        }

        var state = OfficerAcademyService.GetOrCreateState(academy);
        int maxSlots = Plugin.AcademyConfig.GetTrainingSlots(academy.tier);
        if (state.TrainingOfficerGuids.Count >= maxSlots)
        {
            reason = $"All {maxSlots} training slots are full.";
            return false;
        }
        if (!OfficerAcademyService.IsOfficerUnassigned(player, officer))
        {
            reason = "Officer must be unassigned (not on a ship).";
            return false;
        }
        if (IsEnrolledAnywhere(officer.guid))
        {
            reason = "Already enrolled in bench training.";
            return false;
        }
        if (IsInRetraining(officer.guid))
        {
            reason = "Currently in a retraining job.";
            return false;
        }

        return true;
    }

    public static bool Enroll(PlayerStation academy, OfficerData officer, out string error)
    {
        if (!CanEnroll(academy, officer, out error))
            return false;

        var state = OfficerAcademyService.GetOrCreateState(academy);
        state.TrainingOfficerGuids.Add(officer.guid);
        return true;
    }

    public static bool Unenroll(PlayerStation academy, string officerGuid)
    {
        if (academy == null || string.IsNullOrEmpty(officerGuid)) return false;
        var state = OfficerAcademyService.GetOrCreateState(academy);
        return state.TrainingOfficerGuids.Remove(officerGuid);
    }

    public static List<OfficerData> GetEnrolledOfficers(PlayerStation academy)
    {
        var result = new List<OfficerData>();
        var player = GamePlayer.current;
        if (player == null || academy == null) return result;

        var state = OfficerAcademyService.GetOrCreateState(academy);
        PruneState(player, state);

        for (int i = 0; i < state.TrainingOfficerGuids.Count; i++)
        {
            var o = OfficerAcademyService.FindOfficerByGuid(player, state.TrainingOfficerGuids[i]);
            if (o != null) result.Add(o);
        }
        return result;
    }

    public static List<OfficerData> GetEligibleOfficers(PlayerStation academy)
    {
        var result = new List<OfficerData>();
        var player = GamePlayer.current;
        if (player?.officers == null || academy == null) return result;

        for (int i = 0; i < player.officers.Count; i++)
        {
            var o = player.officers[i];
            if (o == null || string.IsNullOrEmpty(o.guid)) continue;
            if (!OfficerAcademyService.IsOfficerUnassigned(player, o)) continue;
            if (IsEnrolledAnywhere(o.guid)) continue;
            if (IsInRetraining(o.guid)) continue;
            result.Add(o);
        }

        result.Sort((a, b) =>
        {
            int cmp = a.level.CompareTo(b.level);
            if (cmp != 0) return cmp;
            return string.Compare(a.GetFullName(), b.GetFullName(), StringComparison.OrdinalIgnoreCase);
        });
        return result;
    }

    public static void Tick(PlayerStation academy, float delta)
    {
        if (delta <= 0f || !OfficerAcademyService.IsActiveAcademy(academy))
            return;

        var player = GamePlayer.current;
        var cfg = Plugin.AcademyConfig;
        if (player == null || cfg == null) return;

        var state = OfficerAcademyService.GetOrCreateState(academy);
        PruneState(player, state);

        if (state.TrainingOfficerGuids.Count == 0)
        {
            state.TrainingPausedLowCredits = false;
            return;
        }

        int maxTrainLevel = GetMaxTrainingLevel(player);
        var activeTrainees = new List<OfficerData>();
        for (int i = 0; i < state.TrainingOfficerGuids.Count; i++)
        {
            var officer = OfficerAcademyService.FindOfficerByGuid(player, state.TrainingOfficerGuids[i]);
            if (officer != null && officer.level < maxTrainLevel && !officer.IsMaxLevel())
            {
                activeTrainees.Add(officer);
            }
        }

        if (activeTrainees.Count == 0)
        {
            state.TrainingPausedLowCredits = false;
            return;
        }

        float minutes = delta / 60f;
        float tuitionPerMin = Math.Max(0f, cfg.TuitionCreditsPerMinPerTrainee.Value);
        float tickTuition = tuitionPerMin * activeTrainees.Count * minutes;
        long reserve = Math.Max(0L, cfg.MinCreditReserveForTuition.Value);

        if (tickTuition > 0f && player.credits - (long)Math.Ceiling(tickTuition) < reserve)
        {
            state.TrainingPausedLowCredits = true;
            return;
        }

        state.TrainingPausedLowCredits = false;

        if (tickTuition > 0f)
        {
            state.TuitionCreditAccumulator += tickTuition;
            int wholeCredits = (int)Math.Floor(state.TuitionCreditAccumulator);
            if (wholeCredits > 0)
            {
                state.TuitionCreditAccumulator -= wholeCredits;
                player.RemoveCredits(wholeCredits, "OfficerAcademyTuition");
            }
        }

        float rawXp = cfg.GetTrainingXpPerMin(academy.tier) * minutes;
        bool anyLevelUp = false;

        BypassAutopilotXpPenalty = true;
        try
        {
            for (int i = 0; i < activeTrainees.Count; i++)
            {
                var officer = activeTrainees[i];
                int prevLevel = officer.level;
                float grant = ComputeClampedBenchXp(
                    officer.level,
                    officer.experience,
                    officer.maxExperience,
                    maxTrainLevel,
                    rawXp);

                if (grant > 0f)
                {
                    officer.GiveExperience(grant);
                    if (officer.level > prevLevel)
                    {
                        anyLevelUp = true;
                    }
                }
            }
        }
        finally
        {
            BypassAutopilotXpPenalty = false;
        }

        if (anyLevelUp)
        {
            CrewData.NotifyOfficerChanged();
        }
    }

    internal static void PruneState(GamePlayer player, AcademyState state)
    {
        if (player == null || state == null) return;
        for (int i = state.TrainingOfficerGuids.Count - 1; i >= 0; i--)
        {
            string guid = state.TrainingOfficerGuids[i];
            var officer = OfficerAcademyService.FindOfficerByGuid(player, guid);
            if (officer == null ||
                !OfficerAcademyService.IsOfficerUnassigned(player, officer) ||
                IsInRetraining(guid))
            {
                state.TrainingOfficerGuids.RemoveAt(i);
            }
        }
    }

    private static bool IsInRetraining(string officerGuid)
    {
        if (string.IsNullOrEmpty(officerGuid)) return false;
        foreach (var st in OfficerAcademyService.GetAllOwnedAcademies())
        {
            if (OfficerAcademyService.TryGetState(st.guid, out var state) &&
                state.ActiveRetrainingJob != null &&
                string.Equals(state.ActiveRetrainingJob.OfficerGuid, officerGuid, StringComparison.Ordinal))
            {
                return true;
            }
        }
        return false;
    }
}
