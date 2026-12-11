using BepInEx.Configuration;
using UnityEngine;

namespace CustomOutposts.Core;

public sealed class DepotOutpostConfig
{
    public ConfigEntry<float> Tier1StorageM3 { get; }
    public ConfigEntry<float> Tier2StorageM3 { get; }
    public ConfigEntry<float> Tier3StorageM3 { get; }
    public ConfigEntry<float> Tier4StorageM3 { get; }
    public ConfigEntry<float> Tier5StorageM3 { get; }

    public ConfigEntry<int> Tier1SectorHops { get; }
    public ConfigEntry<int> Tier2SectorHops { get; }
    public ConfigEntry<int> Tier3SectorHops { get; }
    public ConfigEntry<int> Tier4SectorHops { get; }
    public ConfigEntry<int> Tier5SectorHops { get; }

    public ConfigEntry<bool> EnableTransitiveBridging { get; }
    public ConfigEntry<int> MaxDepotOutpostsPerSystem { get; }

    public DepotOutpostConfig(ConfigFile config)
    {
        Tier1StorageM3 = config.Bind("DepotOutpost.Storage", "Tier1CapacityM3", 500000f,
            "Material storage capacity (m³) of a Tier 1 Depot Outpost.");
        Tier2StorageM3 = config.Bind("DepotOutpost.Storage", "Tier2CapacityM3", 1000000f,
            "Material storage capacity (m³) of a Tier 2 Depot Outpost.");
        Tier3StorageM3 = config.Bind("DepotOutpost.Storage", "Tier3CapacityM3", 1500000f,
            "Material storage capacity (m³) of a Tier 3 Depot Outpost.");
        Tier4StorageM3 = config.Bind("DepotOutpost.Storage", "Tier4CapacityM3", 2000000f,
            "Material storage capacity (m³) of a Tier 4 Depot Outpost.");
        Tier5StorageM3 = config.Bind("DepotOutpost.Storage", "Tier5CapacityM3", 3000000f,
            "Material storage capacity (m³) of a Tier 5 Depot Outpost.");

        Tier1SectorHops = config.Bind("DepotOutpost.Network", "Tier1SectorHops", 0,
            "Neighboring sector hop reach at Tier 1 (0 = home sector only).");
        Tier2SectorHops = config.Bind("DepotOutpost.Network", "Tier2SectorHops", 0,
            "Neighboring sector hop reach at Tier 2 (0 = home sector only).");
        Tier3SectorHops = config.Bind("DepotOutpost.Network", "Tier3SectorHops", 0,
            "Neighboring sector hop reach at Tier 3 (0 = home sector only).");
        Tier4SectorHops = config.Bind("DepotOutpost.Network", "Tier4SectorHops", 1,
            "Neighboring sector hop reach at Tier 4 (1 = home sector + adjacent sectors).");
        Tier5SectorHops = config.Bind("DepotOutpost.Network", "Tier5SectorHops", 2,
            "Neighboring sector hop reach at Tier 5 (2 = up to 2 sector hops away).");

        EnableTransitiveBridging = config.Bind("DepotOutpost.Network", "EnableTransitiveBridging", true,
            "When true, overlapping T4/T5 Depot Outpost sector reaches chain transitively into a single connected regional/galaxy supply network.");
        MaxDepotOutpostsPerSystem = config.Bind("DepotOutpost.Placement", "MaxPerSystem", 1,
            "Maximum number of Depot Outposts allowed in a single star system (still respects vanilla 2-outpost-per-system cap).");
    }

    public float GetStorageM3(int tier)
    {
        return Mathf.Clamp(tier, 1, 5) switch
        {
            1 => Mathf.Max(50000f, Tier1StorageM3.Value),
            2 => Mathf.Max(50000f, Tier2StorageM3.Value),
            3 => Mathf.Max(50000f, Tier3StorageM3.Value),
            4 => Mathf.Max(50000f, Tier4StorageM3.Value),
            _ => Mathf.Max(50000f, Tier5StorageM3.Value),
        };
    }

    public int GetSectorHops(int tier)
    {
        return Mathf.Clamp(tier, 1, 5) switch
        {
            1 => Mathf.Max(0, Tier1SectorHops.Value),
            2 => Mathf.Max(0, Tier2SectorHops.Value),
            3 => Mathf.Max(0, Tier3SectorHops.Value),
            4 => Mathf.Max(0, Tier4SectorHops.Value),
            _ => Mathf.Max(0, Tier5SectorHops.Value),
        };
    }
}
