using System;
using Behaviour.Crew;
using CustomOutposts.Academy;
using LightJson;
using Source.Item;
using Source.Personnel;
using Xunit;

namespace CustomOutposts.Tests;

public sealed class AcademyLogicTests
{
    [Fact]
    public void ParseIntTier_HandlesValidClampedAndMalformedCsv()
    {
        var defaults = OfficerAcademyConfig.DefaultOfficerCapByTier;
        Assert.Equal(25, OfficerAcademyConfig.ParseIntTier("25,50,75,100,150", 1, defaults));
        Assert.Equal(150, OfficerAcademyConfig.ParseIntTier("25,50,75,100,150", 5, defaults));
        Assert.Equal(25, OfficerAcademyConfig.ParseIntTier("25,50,75,100,150", 0, defaults));
        Assert.Equal(150, OfficerAcademyConfig.ParseIntTier("25,50,75,100,150", 99, defaults));
        Assert.Equal(75, OfficerAcademyConfig.ParseIntTier("10,20,bad,40,50", 3, defaults));
        Assert.Equal(50, OfficerAcademyConfig.ParseIntTier("", 2, defaults));
    }

    [Fact]
    public void ComputeClampedBenchXp_ClampsAtMaxTrainLevelWithoutOvershoot()
    {
        // Already at cap -> 0 XP
        Assert.Equal(0f, AcademyTrainingService.ComputeClampedBenchXp(20, 100f, 1000f, 20, 500f));
        // Above cap -> 0 XP
        Assert.Equal(0f, AcademyTrainingService.ComputeClampedBenchXp(25, 0f, 1000f, 20, 500f));
        // 1 level below cap -> clamped to remaining XP for that level
        Assert.Equal(250f, AcademyTrainingService.ComputeClampedBenchXp(19, 750f, 1000f, 20, 500f));
        // Well below cap -> full raw XP granted when below remaining XP to cap
        Assert.Equal(500f, AcademyTrainingService.ComputeClampedBenchXp(10, 100f, 1000f, 20, 500f));
        // Multi-level overshoot guard: 3 levels below cap with huge rawXp must clamp to sum of remaining levels
        float clampedMulti = AcademyTrainingService.ComputeClampedBenchXp(
            17, 400f, 1000f, 20, 999999f, lvl => 1000f);
        Assert.Equal(2600f, clampedMulti);
        // Zero/negative raw XP -> 0
        Assert.Equal(0f, AcademyTrainingService.ComputeClampedBenchXp(10, 100f, 1000f, 20, -5f));
    }

    [Fact]
    public void SessionIsolation_SetLoadedStatePreservesCurrentSessionAndClearsOnSessionChange()
    {
        OfficerAcademyService.ClearAllStates();
        var sessionA = new object();
        var sessionB = new object();

        var loaded = new AcademyState { HeadhuntFocus = Profession.Combat };
        loaded.TrainingOfficerGuids.Add("off-99");

        OfficerAcademyService.SetLoadedStateForSession(sessionA, "station-a", loaded);
        // First gameplay tick for sessionA must NOT wipe states loaded during FromJson
        OfficerAcademyService.EnsureSessionToken(sessionA);
        Assert.True(OfficerAcademyService.TryGetState("station-a", out var afterTickA));
        Assert.Equal(Profession.Combat, afterTickA.HeadhuntFocus);
        Assert.Single(afterTickA.TrainingOfficerGuids);

        // Switching to sessionB must clear sessionA states
        OfficerAcademyService.EnsureSessionToken(sessionB);
        Assert.False(OfficerAcademyService.TryGetState("station-a", out _));
        OfficerAcademyService.ClearAllStates();
    }

    [Fact]
    public void AcademyState_JsonRoundTrip_PreservesFieldsAndDedupsGuids()
    {
        var state = new AcademyState
        {
            HeadhuntFocus = Profession.Mining,
            NextHeadhuntRefreshSeconds = 412.5f,
            ScoutNowCooldownSeconds = 45f,
            ActiveRetrainingJob = new RetrainingJobState
            {
                OfficerGuid = "off-42",
                Kind = RetrainingJobKind.CaptainTreeRetrain,
                TargetCaptainTree = ShipCaptainTreeType.Mining,
                TargetCaptainVariant = ShipCaptainVariant.Drones,
                ElapsedSeconds = 120f,
                DurationSeconds = 450f,
            },
        };
        state.TrainingOfficerGuids.Add("off-1");
        state.TrainingOfficerGuids.Add("off-2");

        var json = state.ToJson();
        // Inject a duplicate GUID into raw JSON to confirm dedup on load
        json["trainingGuids"].AsJsonArray.Add("off-1");

        var loaded = AcademyState.FromJson(json);
        Assert.Equal(2, loaded.TrainingOfficerGuids.Count);
        Assert.Equal("off-1", loaded.TrainingOfficerGuids[0]);
        Assert.Equal("off-2", loaded.TrainingOfficerGuids[1]);
        Assert.Equal(Profession.Mining, loaded.HeadhuntFocus);
        Assert.Equal(412.5f, loaded.NextHeadhuntRefreshSeconds, 1);
        Assert.Equal(45f, loaded.ScoutNowCooldownSeconds, 1);

        Assert.NotNull(loaded.ActiveRetrainingJob);
        Assert.Equal("off-42", loaded.ActiveRetrainingJob.OfficerGuid);
        Assert.Equal(RetrainingJobKind.CaptainTreeRetrain, loaded.ActiveRetrainingJob.Kind);
        Assert.Equal(ShipCaptainTreeType.Mining, loaded.ActiveRetrainingJob.TargetCaptainTree);
        Assert.Equal(ShipCaptainVariant.Drones, loaded.ActiveRetrainingJob.TargetCaptainVariant);
        Assert.Equal(120f, loaded.ActiveRetrainingJob.ElapsedSeconds, 1);
        Assert.Equal(450f, loaded.ActiveRetrainingJob.DurationSeconds, 1);
    }

    [Fact]
    public void AcademyState_FromJson_HandlesEmptyNullAndMalformedInputSafely()
    {
        var empty = AcademyState.FromJson(JsonValue.Null);
        Assert.Empty(empty.TrainingOfficerGuids);
        Assert.Null(empty.ActiveRetrainingJob);

        var malformed = new JsonObject
        {
            ["trainingGuids"] = "not-an-array",
            ["headhuntFocus"] = "InvalidProfessionName",
            ["nextHeadhuntRefresh"] = -999,
            ["retrainingJob"] = new JsonObject { ["officerGuid"] = "" },
        };
        var parsed = AcademyState.FromJson(malformed);
        Assert.Empty(parsed.TrainingOfficerGuids);
        Assert.Equal(Profession.None, parsed.HeadhuntFocus);
        Assert.Equal(0f, parsed.NextHeadhuntRefreshSeconds);
        Assert.Null(parsed.ActiveRetrainingJob);
    }

    [Fact]
    public void ImplantProgression_MapsEveryNonLegendaryRarityCorrectly()
    {
        Assert.Equal("OfficerUpgradeEnhanced", AcademyRetrainingService.GetImplantIdentifier(Rarity.Standard));
        Assert.Equal("OfficerUpgradeHighGrade", AcademyRetrainingService.GetImplantIdentifier(Rarity.Enhanced));
        Assert.Equal("OfficerUpgradeExotic", AcademyRetrainingService.GetImplantIdentifier(Rarity.HighGrade));
        Assert.Equal("OfficerUpgradeLegendary", AcademyRetrainingService.GetImplantIdentifier(Rarity.Exotic));
        Assert.Null(AcademyRetrainingService.GetImplantIdentifier(Rarity.Legendary));

        Assert.Equal(Rarity.Enhanced, AcademyRetrainingService.GetNextRarity(Rarity.Standard));
        Assert.Equal(Rarity.Legendary, AcademyRetrainingService.GetNextRarity(Rarity.Exotic));
    }

    [Fact]
    public void RarityWeights_ZeroLegendaryAndIncreaseExoticOddsAcrossTiers()
    {
        float prevExotic = 0f;
        for (int tier = 1; tier <= 5; tier++)
        {
            var weights = OfficerAcademyConfig.GetRarityWeights(tier);
            Assert.False(weights.ContainsKey(Rarity.Legendary));
            Assert.True(weights.TryGetValue(Rarity.Exotic, out float exotic) && exotic > prevExotic);
            prevExotic = exotic;
        }
        Assert.False(OfficerAcademyConfig.GetRarityWeights(5).ContainsKey(Rarity.Standard));
    }

    [Fact]
    public void FormatSeconds_FormatsSecondsMinutesAndHours()
    {
        Assert.Equal("0s", OfficerAcademyService.FormatSeconds(0f));
        Assert.Equal("45s", OfficerAcademyService.FormatSeconds(44.2f));
        Assert.Equal("2m 05s", OfficerAcademyService.FormatSeconds(125f));
        Assert.Equal("1h 30m", OfficerAcademyService.FormatSeconds(5400f));
    }

    [Fact]
    public void ParseRarityWeights_ParsesValidCsvAndFallsBackOnInvalid()
    {
        var fallback = OfficerAcademyConfig.GetRarityWeights(3);
        var custom = OfficerAcademyConfig.ParseRarityWeights("0,10,20,30,40", fallback);
        Assert.False(custom.ContainsKey(Rarity.Standard));
        Assert.Equal(40f, custom[Rarity.Legendary]);

        // Malformed or all-zero falls back cleanly
        Assert.Same(fallback, OfficerAcademyConfig.ParseRarityWeights("bad,data", fallback));
        Assert.Same(fallback, OfficerAcademyConfig.ParseRarityWeights("0,0,0,0,0", fallback));
        Assert.Same(fallback, OfficerAcademyConfig.ParseRarityWeights("-1,10,10,10,10", fallback));
    }

    [Fact]
    public void SafeNonNegativeFloat_GuardsExtremeAndNegativeValues()
    {
        Assert.Equal(0f, AcademyState.SafeNonNegativeFloat(new JsonValue(-50.0), 10f));
        Assert.Equal(10f, AcademyState.SafeNonNegativeFloat(new JsonValue(double.MaxValue), 10f));
        Assert.Equal(10f, AcademyState.SafeNonNegativeFloat(JsonValue.Null, 10f));
        Assert.Equal(42.5f, AcademyState.SafeNonNegativeFloat(new JsonValue(42.5), 10f));
    }
}
