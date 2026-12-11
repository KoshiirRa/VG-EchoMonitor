using System;
using System.Collections.Generic;
using System.Globalization;
using BepInEx.Configuration;
using Source.Item;

namespace CustomOutposts.Academy;

/// <summary>
/// BepInEx configuration for the Officer Academy Outpost (T1-T5 progression, caps, training,
/// headhunting, retraining, and reserve Ship Captain implant upgrades).
/// </summary>
public sealed class OfficerAcademyConfig
{
    public static readonly int[] DefaultOfficerCapByTier = { 25, 50, 75, 100, 150 };
    public static readonly int[] DefaultCaptainCapByTier = { 1, 2, 3, 4, 6 };
    public static readonly int[] DefaultTrainingSlotsByTier = { 2, 4, 6, 8, 12 };
    public static readonly float[] DefaultTrainingXpPerMinByTier = { 40f, 80f, 140f, 220f, 340f };
    public static readonly int[] DefaultHeadhuntSlotsByTier = { 2, 3, 4, 5, 6 };
    public static readonly float[] DefaultPromoteDiscountByTier = { 0.10f, 0.20f, 0.30f, 0.40f, 0.50f };
    public static readonly long[] DefaultScoutNowCostByTier = { 5000L, 10000L, 20000L, 35000L, 50000L };
    public static readonly float[] DefaultStorageM3ByTier = { 25000f, 50000f, 75000f, 100000f, 150000f };

    public ConfigEntry<int> MaxAcademiesPerSector { get; }
    public ConfigEntry<int> MaxAcademiesEmpireWide { get; }

    public ConfigEntry<string> OfficerCapByTier { get; }
    public ConfigEntry<string> CaptainCapByTier { get; }
    public ConfigEntry<string> StorageM3ByTier { get; }

    public ConfigEntry<string> TrainingSlotsByTier { get; }
    public ConfigEntry<string> TrainingXpPerMinByTier { get; }
    public ConfigEntry<int> TrainingLevelOffset { get; }
    public ConfigEntry<float> TuitionCreditsPerMinPerTrainee { get; }
    public ConfigEntry<long> MinCreditReserveForTuition { get; }

    public ConfigEntry<string> HeadhuntSlotsByTier { get; }
    public ConfigEntry<float> HeadhuntRefreshSeconds { get; }
    public ConfigEntry<float> ScoutNowCooldownSeconds { get; }
    public ConfigEntry<string> ScoutNowCostByTier { get; }
    public ConfigEntry<string> RarityWeightsTier1 { get; }
    public ConfigEntry<string> RarityWeightsTier2 { get; }
    public ConfigEntry<string> RarityWeightsTier3 { get; }
    public ConfigEntry<string> RarityWeightsTier4 { get; }
    public ConfigEntry<string> RarityWeightsTier5 { get; }

    public ConfigEntry<string> PromoteDiscountByTier { get; }
    public ConfigEntry<float> SkillRetrainCostMultiplier { get; }
    public ConfigEntry<float> SkillRetrainDurationSeconds { get; }
    public ConfigEntry<float> CaptainRetrainCostMultiplier { get; }
    public ConfigEntry<float> CaptainRetrainDurationSeconds { get; }
    public ConfigEntry<int> MinTierCaptainUpgradeExotic { get; }
    public ConfigEntry<int> MinTierCaptainUpgradeLegendary { get; }

    public OfficerAcademyConfig(ConfigFile config)
    {
        MaxAcademiesPerSector = config.Bind("OfficerAcademy.Placement", "MaxPerSector", 1,
            "Maximum number of Officer Academies allowed per sector (0 = no per-sector cap beyond 1 per system).");
        MaxAcademiesEmpireWide = config.Bind("OfficerAcademy.Placement", "MaxEmpireWide", 3,
            "Maximum number of Officer Academies allowed across your entire empire (0 = unlimited).");

        OfficerCapByTier = config.Bind("OfficerAcademy.Caps", "OfficerCapByTier", "25,50,75,100,150",
            "Comma-separated Officer Roster cap bonus per active Officer Academy for Tiers 1-5.");
        CaptainCapByTier = config.Bind("OfficerAcademy.Caps", "CaptainCapByTier", "1,2,3,4,6",
            "Comma-separated Ship Captain cap bonus per active Officer Academy for Tiers 1-5.");
        StorageM3ByTier = config.Bind("OfficerAcademy.Storage", "StorageM3ByTier", "25000,50000,75000,100000,150000",
            "Comma-separated material storage capacity (m³) for Tiers 1-5.");

        TrainingSlotsByTier = config.Bind("OfficerAcademy.Training", "TrainingSlotsByTier", "2,4,6,8,12",
            "Comma-separated bench training slots per Officer Academy for Tiers 1-5.");
        TrainingXpPerMinByTier = config.Bind("OfficerAcademy.Training", "TrainingXpPerMinByTier", "40,80,140,220,340",
            "Comma-separated passive XP per minute granted to each eligible bench trainee for Tiers 1-5.");
        TrainingLevelOffset = config.Bind("OfficerAcademy.Training", "TrainingLevelOffset", 0,
            "Maximum bench training level is CommanderLevel minus this offset (0 = train up to Commander's level; 5 = Commander - 5).");
        TuitionCreditsPerMinPerTrainee = config.Bind("OfficerAcademy.Training", "TuitionCreditsPerMinPerTrainee", 120f,
            "Credits per minute charged per actively training bench officer (0 = free).");
        MinCreditReserveForTuition = config.Bind("OfficerAcademy.Training", "MinCreditReserveForTuition", 50000L,
            "Passive bench training pauses if player credits would drop below this reserve.");

        HeadhuntSlotsByTier = config.Bind("OfficerAcademy.Headhunting", "HeadhuntSlotsByTier", "2,3,4,5,6",
            "Comma-separated scouted candidate slots per Officer Academy for Tiers 1-5.");
        HeadhuntRefreshSeconds = config.Bind("OfficerAcademy.Headhunting", "HeadhuntRefreshSeconds", 900f,
            "Seconds between automatic headhunting candidate refreshes (default 900 = 15 minutes).");
        ScoutNowCooldownSeconds = config.Bind("OfficerAcademy.Headhunting", "ScoutNowCooldownSeconds", 180f,
            "Cooldown in seconds after using the paid Scout Now refresh (default 180 = 3 minutes).");
        ScoutNowCostByTier = config.Bind("OfficerAcademy.Headhunting", "ScoutNowCostByTier", "5000,10000,20000,35000,50000",
            "Comma-separated credit cost to trigger an immediate Scout Now refresh for Tiers 1-5.");
        RarityWeightsTier1 = config.Bind("OfficerAcademy.Headhunting", "RarityWeightsTier1", "55,35,9,1,0",
            "Tier 1 headhunting rarity weights (Standard,Enhanced,HighGrade,Exotic,Legendary).");
        RarityWeightsTier2 = config.Bind("OfficerAcademy.Headhunting", "RarityWeightsTier2", "35,42,18,4.5,0.5",
            "Tier 2 headhunting rarity weights (Standard,Enhanced,HighGrade,Exotic,Legendary).");
        RarityWeightsTier3 = config.Bind("OfficerAcademy.Headhunting", "RarityWeightsTier3", "18,38,30,12,2",
            "Tier 3 headhunting rarity weights (Standard,Enhanced,HighGrade,Exotic,Legendary).");
        RarityWeightsTier4 = config.Bind("OfficerAcademy.Headhunting", "RarityWeightsTier4", "6,26,38,24,6",
            "Tier 4 headhunting rarity weights (Standard,Enhanced,HighGrade,Exotic,Legendary).");
        RarityWeightsTier5 = config.Bind("OfficerAcademy.Headhunting", "RarityWeightsTier5", "0,16,36,34,14",
            "Tier 5 headhunting rarity weights (Standard,Enhanced,HighGrade,Exotic,Legendary).");

        PromoteDiscountByTier = config.Bind("OfficerAcademy.Services", "PromoteDiscountByTier", "0.10,0.20,0.30,0.40,0.50",
            "Comma-separated Ship Captain promotion cost discount (0.0-0.9) for Tiers 1-5. Highest active Academy applies empire-wide.");
        SkillRetrainCostMultiplier = config.Bind("OfficerAcademy.Services", "SkillRetrainCostMultiplier", 0.5f,
            "Credit cost multiplier relative to officer purchaseCost for Officer Skill Retraining (T2+).");
        SkillRetrainDurationSeconds = config.Bind("OfficerAcademy.Services", "SkillRetrainDurationSeconds", 300f,
            "Duration in seconds for an Officer Skill Retraining job (default 300 = 5 minutes).");
        CaptainRetrainCostMultiplier = config.Bind("OfficerAcademy.Services", "CaptainRetrainCostMultiplier", 0.75f,
            "Credit cost multiplier relative to captain purchaseCost for Ship Captain Tree Retraining (T3+).");
        CaptainRetrainDurationSeconds = config.Bind("OfficerAcademy.Services", "CaptainRetrainDurationSeconds", 450f,
            "Duration in seconds for a Ship Captain Tree Retraining job (default 450 = 7.5 minutes).");
        MinTierCaptainUpgradeExotic = config.Bind("OfficerAcademy.Services", "MinTierCaptainUpgradeExotic", 4,
            "Minimum Officer Academy tier required to apply vanilla implants to reserve Ship Captains up to Exotic rarity.");
        MinTierCaptainUpgradeLegendary = config.Bind("OfficerAcademy.Services", "MinTierCaptainUpgradeLegendary", 5,
            "Minimum Officer Academy tier required to apply vanilla implants to reserve Ship Captains up to Legendary rarity.");
    }

    public int GetOfficerCapBonus(int tier) => Math.Max(0, ParseIntTier(OfficerCapByTier.Value, tier, DefaultOfficerCapByTier));
    public int GetCaptainCapBonus(int tier) => Math.Max(0, ParseIntTier(CaptainCapByTier.Value, tier, DefaultCaptainCapByTier));
    public int GetTrainingSlots(int tier) => Math.Max(1, ParseIntTier(TrainingSlotsByTier.Value, tier, DefaultTrainingSlotsByTier));
    public float GetTrainingXpPerMin(int tier) => Math.Max(1f, ParseFloatTier(TrainingXpPerMinByTier.Value, tier, DefaultTrainingXpPerMinByTier));
    public int GetHeadhuntSlots(int tier) => Math.Max(1, ParseIntTier(HeadhuntSlotsByTier.Value, tier, DefaultHeadhuntSlotsByTier));
    public float GetPromoteDiscount(int tier) => ClampFloat(ParseFloatTier(PromoteDiscountByTier.Value, tier, DefaultPromoteDiscountByTier), 0f, 0.9f);
    public long GetScoutNowCost(int tier) => Math.Max(0L, ParseLongTier(ScoutNowCostByTier.Value, tier, DefaultScoutNowCostByTier));
    public float GetStorageM3(int tier) => Math.Max(5000f, ParseFloatTier(StorageM3ByTier.Value, tier, DefaultStorageM3ByTier));

    public Dictionary<Rarity, float> GetConfiguredRarityWeights(int tier)
    {
        int clamped = ClampTier(tier);
        string csv = clamped switch
        {
            1 => RarityWeightsTier1.Value,
            2 => RarityWeightsTier2.Value,
            3 => RarityWeightsTier3.Value,
            4 => RarityWeightsTier4.Value,
            _ => RarityWeightsTier5.Value,
        };
        return ParseRarityWeights(csv, GetRarityWeights(clamped));
    }

    public static Dictionary<Rarity, float> ParseRarityWeights(string csv, Dictionary<Rarity, float> fallback)
    {
        if (string.IsNullOrWhiteSpace(csv)) return fallback;
        var parts = csv.Split(',');
        if (parts.Length < 5) return fallback;

        Rarity[] rarities = { Rarity.Standard, Rarity.Enhanced, Rarity.HighGrade, Rarity.Exotic, Rarity.Legendary };
        var result = new Dictionary<Rarity, float>();
        float total = 0f;
        for (int i = 0; i < 5; i++)
        {
            if (!float.TryParse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float w) ||
                float.IsNaN(w) || float.IsInfinity(w) || w < 0f)
            {
                return fallback;
            }
            if (w > 0f)
            {
                result[rarities[i]] = w;
                total += w;
            }
        }
        return total > 0f ? result : fallback;
    }

    public static Dictionary<Rarity, float> GetRarityWeights(int tier)
    {
        int clamped = ClampTier(tier);
        return clamped switch
        {
            1 => new Dictionary<Rarity, float>
            {
                { Rarity.Standard, 55f },
                { Rarity.Enhanced, 35f },
                { Rarity.HighGrade, 9f },
                { Rarity.Exotic, 1f },
            },
            2 => new Dictionary<Rarity, float>
            {
                { Rarity.Standard, 35f },
                { Rarity.Enhanced, 42f },
                { Rarity.HighGrade, 18f },
                { Rarity.Exotic, 4.5f },
                { Rarity.Legendary, 0.5f },
            },
            3 => new Dictionary<Rarity, float>
            {
                { Rarity.Standard, 18f },
                { Rarity.Enhanced, 38f },
                { Rarity.HighGrade, 30f },
                { Rarity.Exotic, 12f },
                { Rarity.Legendary, 2f },
            },
            4 => new Dictionary<Rarity, float>
            {
                { Rarity.Standard, 6f },
                { Rarity.Enhanced, 26f },
                { Rarity.HighGrade, 38f },
                { Rarity.Exotic, 24f },
                { Rarity.Legendary, 6f },
            },
            _ => new Dictionary<Rarity, float>
            {
                { Rarity.Enhanced, 16f },
                { Rarity.HighGrade, 36f },
                { Rarity.Exotic, 34f },
                { Rarity.Legendary, 14f },
            },
        };
    }

    public static int ClampTier(int tier) => tier < 1 ? 1 : (tier > 5 ? 5 : tier);

    public static int ParseIntTier(string csv, int tier, int[] defaults)
    {
        int idx = ClampTier(tier) - 1;
        if (string.IsNullOrWhiteSpace(csv)) return defaults[idx];
        var parts = csv.Split(',');
        if (idx < parts.Length && int.TryParse(parts[idx].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int val))
            return val;
        return defaults[idx];
    }

    public static float ParseFloatTier(string csv, int tier, float[] defaults)
    {
        int idx = ClampTier(tier) - 1;
        if (string.IsNullOrWhiteSpace(csv)) return defaults[idx];
        var parts = csv.Split(',');
        if (idx < parts.Length && float.TryParse(parts[idx].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float val))
            return val;
        return defaults[idx];
    }

    public static long ParseLongTier(string csv, int tier, long[] defaults)
    {
        int idx = ClampTier(tier) - 1;
        if (string.IsNullOrWhiteSpace(csv)) return defaults[idx];
        var parts = csv.Split(',');
        if (idx < parts.Length && long.TryParse(parts[idx].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long val))
            return val;
        return defaults[idx];
    }

    private static float ClampFloat(float value, float min, float max)
    {
        if (value < min) return min;
        if (value > max) return max;
        return value;
    }
}
