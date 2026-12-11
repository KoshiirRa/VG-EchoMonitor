using System;
using System.Collections.Generic;
using System.Linq;
using Behaviour.Crew;
using Behaviour.UI.NotificationAlert;
using Behaviour.Util;
using Source.Galaxy.POI;
using Source.Item;
using Source.Personnel;
using Source.Player;
using Source.Util;
using UnityEngine;

namespace CustomOutposts.Academy;

/// <summary>
/// Officer Headhunting / Talent Pipeline service:
/// periodically scouts hireable officer candidates at each Officer Academy,
/// with Profession Focus unlocked at T2+, tier-improved rarity odds, and paid Scout Now with cooldown.
/// </summary>
public static class AcademyHeadhuntService
{
    public static readonly Profession[] FocusOptions =
    {
        Profession.None,
        Profession.Combat,
        Profession.Mining,
        Profession.Salvaging,
        Profession.Engineering,
    };

    public static void Tick(PlayerStation academy, float delta)
    {
        if (delta <= 0f || !OfficerAcademyService.IsActiveAcademy(academy))
            return;

        var cfg = Plugin.AcademyConfig;
        if (cfg == null) return;

        var state = OfficerAcademyService.GetOrCreateState(academy);
        if (state.ScoutNowCooldownSeconds > 0f)
        {
            state.ScoutNowCooldownSeconds = Math.Max(0f, state.ScoutNowCooldownSeconds - delta);
        }

        float interval = Math.Max(30f, cfg.HeadhuntRefreshSeconds.Value);
        if (state.Candidates.Count == 0 && state.NextHeadhuntRefreshSeconds <= 0f)
        {
            RegenerateCandidates(academy, state);
            state.NextHeadhuntRefreshSeconds = interval;
            return;
        }

        state.NextHeadhuntRefreshSeconds -= delta;
        if (state.NextHeadhuntRefreshSeconds <= 0f)
        {
            RegenerateCandidates(academy, state);
            state.NextHeadhuntRefreshSeconds = interval;
        }
    }

    public static bool SetFocus(PlayerStation academy, Profession focus)
    {
        if (academy == null || !OfficerAcademyService.IsAcademy(academy)) return false;
        if (focus != Profession.None && academy.tier < 2) return false;

        var state = OfficerAcademyService.GetOrCreateState(academy);
        state.HeadhuntFocus = focus;
        return true;
    }

    public static bool ScoutNow(PlayerStation academy, out string error)
    {
        error = null;
        var player = GamePlayer.current;
        var cfg = Plugin.AcademyConfig;
        if (player == null || cfg == null || !OfficerAcademyService.IsAcademy(academy))
        {
            error = "Invalid Academy.";
            return false;
        }
        if (OfficerAcademyService.IsRaided(academy))
        {
            error = "Academy is under raid.";
            return false;
        }

        var state = OfficerAcademyService.GetOrCreateState(academy);
        if (state.ScoutNowCooldownSeconds > 0f)
        {
            error = $"Scout Now on cooldown ({OfficerAcademyService.FormatSeconds(state.ScoutNowCooldownSeconds)}).";
            return false;
        }

        long cost = cfg.GetScoutNowCost(academy.tier);
        if (player.credits < cost)
        {
            error = $"Need {GameMath.FormatNumber(cost)} credits.";
            return false;
        }

        if (cost > 0L)
        {
            player.RemoveCredits(cost, "OfficerAcademyScout");
        }

        RegenerateCandidates(academy, state);
        state.ScoutNowCooldownSeconds = Math.Max(0f, cfg.ScoutNowCooldownSeconds.Value);
        state.NextHeadhuntRefreshSeconds = Math.Max(30f, cfg.HeadhuntRefreshSeconds.Value);
        return true;
    }

    public static bool HireCandidate(PlayerStation academy, string candidateGuid, out string error)
    {
        error = null;
        var player = GamePlayer.current;
        if (player == null || !OfficerAcademyService.IsAcademy(academy))
        {
            error = "Invalid Academy.";
            return false;
        }
        if (OfficerAcademyService.IsRaided(academy))
        {
            error = "Academy is under raid.";
            return false;
        }
        if (player.IsOfficerRosterFull)
        {
            int max = OfficerAcademyService.GetEffectiveMaxOfficers(player);
            error = $"Officer roster is full ({player.officers.Count}/{max}).";
            return false;
        }

        var state = OfficerAcademyService.GetOrCreateState(academy);
        int idx = state.Candidates.FindIndex(c => c != null && string.Equals(c.guid, candidateGuid, StringComparison.Ordinal));
        if (idx < 0)
        {
            error = "Candidate is no longer available.";
            Plugin.Log?.LogInfo($"[OfficerAcademy] HireCandidate failed: {error} (guid={candidateGuid})");
            return false;
        }

        var candidate = state.Candidates[idx];
        long cost = candidate.purchaseCost;
        if (player.credits < cost)
        {
            error = $"Need {GameMath.FormatNumber(cost)} credits.";
            Plugin.Log?.LogInfo($"[OfficerAcademy] HireCandidate failed: {error} (have={player.credits})");
            return false;
        }

        player.RemoveCredits(cost, "OfficerAcademyHire");
        player.officers.Add(candidate);
        state.Candidates.RemoveAt(idx);
        CrewData.NotifyOfficerChanged();
        Plugin.Log?.LogInfo($"[OfficerAcademy] Hired {candidate.GetFullName()} ({candidate.rarity} {candidate.profession} Lv {candidate.level}) for {cost} cr.");

        Singleton<NotificationManager>.Instance?
            .CreateNotification($"Hired {candidate.GetFullName()} ({candidate.rarity.GetDisplayName()} {candidate.profession.GetDisplayName()})")
            .WithColor(candidate.rarity.GetColor())
            .Show();

        return true;
    }

    public static void RegenerateCandidates(PlayerStation academy, AcademyState state)
    {
        if (academy == null || state == null) return;
        var cfg = Plugin.AcademyConfig;
        if (cfg == null) return;

        state.Candidates.Clear();
        int count = cfg.GetHeadhuntSlots(academy.tier);
        int sysLevel = Math.Max(1, academy.system?.level ?? 1);
        int minLevel = Math.Max(1, sysLevel * 2 / 5);
        int maxLevel = Math.Max(minLevel + 1, sysLevel * 3 / 5);
        string factionId = academy.system?.faction?.identifier;

        var usedCallsigns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var usedFullNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var existingOfficers = GamePlayer.current?.officers;
        if (existingOfficers != null)
        {
            for (int i = 0; i < existingOfficers.Count; i++)
            {
                var o = existingOfficers[i];
                if (o == null) continue;
                if (!string.IsNullOrEmpty(o.callsign)) usedCallsigns.Add(o.callsign);
                usedFullNames.Add(o.GetFullName());
            }
        }

        var rarityWeights = cfg.GetConfiguredRarityWeights(academy.tier);
        var rng = SeededRandom.Global;
        Profession activeFocus = academy.tier >= 2 ? state.HeadhuntFocus : Profession.None;

        for (int i = 0; i < count; i++)
        {
            Rarity rarity = rng.Choose(rarityWeights);
            int startLevel = rng.RandomRange(minLevel, maxLevel + 1);
            Profession profession = activeFocus != Profession.None
                ? activeFocus
                : OfficerData.HireableProfessions[rng.RandomRange(0, OfficerData.HireableProfessions.Length)];

            var officer = OfficerData.CreateRandomCrewMember(
                rng,
                rarity,
                startLevel,
                profession,
                factionId,
                usedCallsigns,
                usedFullNames);

            if (officer != null)
            {
                if (!string.IsNullOrEmpty(officer.callsign)) usedCallsigns.Add(officer.callsign);
                usedFullNames.Add(officer.GetFullName());
                state.Candidates.Add(officer);
            }
        }
    }
}
