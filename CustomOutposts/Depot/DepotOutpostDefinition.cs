using System.Collections.Generic;
using System.Linq;
using Behaviour.UI.Spacestation.Location.StationWindow;
using CustomOutposts.Core;
using Source.Galaxy.POI;
using Source.Spacestation;
using Source.UI.Tooltip;
using Source.Util;
using UnityEngine;

namespace CustomOutposts.Depot;

/// <summary>
/// Declarative definition for the Depot Outpost custom outpost type.
/// </summary>
public sealed class DepotOutpostDefinition : CustomOutpostDefinition
{
    private readonly DepotOutpostConfig _config;

    public DepotOutpostDefinition(DepotOutpostConfig config)
    {
        _config = config;
    }

    public override string Id => DepotOutpostService.TypeId;
    public override PlayerStationType StationType => DepotOutpostService.StationType;
    public override PlayerStationType VanillaSaveFallback => PlayerStationType.ConstructionYard;
    public override PlayerStationType IconFallbackType => PlayerStationType.Trading;
    public override string CustomIconKey => PoiIconKeys.SystemIcon;

    public override string DisplayName => "Depot";
    public override string BuildTitle => "Depot Outpost";
    public override string BuildDescription =>
        "An additional Supply Depot that integrates directly into your empire's Supply Network. " +
        "Outposts export to and pull materials from the nearest available depot with automatic spillover. " +
        "Upgrading increases storage capacity and, at Tier 4 and Tier 5, extends and transitively bridges your depot network into neighboring sectors.";

    public override Color AccentColor => ColorHelper.supplyDepot;
    public override string SignaturePart => StationCostCalculator.Bulkhead;
    public override int MaxPerSystem => _config.MaxDepotOutpostsPerSystem.Value;

    public override float? GetMaterialCapacityAtTier(int tier) => _config.GetStorageM3(tier);

    public override void AddTierChangeRows(List<StationTierChangeRow> rows, int currentTier, int nextTier)
    {
        float curCap = _config.GetStorageM3(currentTier);
        float nxtCap = _config.GetStorageM3(nextTier);
        if (!Mathf.Approximately(curCap, nxtCap))
        {
            rows.Add(new StationTierChangeRow
            {
                label = "Storage Capacity",
                now = Translation.Translate("@StationTierM3", GameMath.FormatNumber(curCap)),
                next = Translation.Translate("@StationTierM3", GameMath.FormatNumber(nxtCap))
            });
        }

        int curHops = _config.GetSectorHops(currentTier);
        int nxtHops = _config.GetSectorHops(nextTier);
        if (curHops != nxtHops)
        {
            rows.Add(new StationTierChangeRow
            {
                label = "Sector Network Reach",
                now = FormatHopReach(curHops),
                next = FormatHopReach(nxtHops)
            });
        }
    }

    public override void AddTooltipRows(PlayerStation station, TooltipCard card)
    {
        if (station == null || card == null) return;

        bool active = DepotOutpostService.IsActiveDepotOutpost(station);
        int hops = _config.GetSectorHops(station.tier);

        card.AddRow(
            "Depot Network",
            active ? "Active" : (station.useDepot ? "Paused" : "Disabled"),
            active ? ColorHelper.greenish : ColorHelper.boringGrey);

        card.AddRow("Sector Reach", FormatHopReach(hops), null);

        if (active && station.system?.sector != null)
        {
            var cluster = DepotNetworkGraph.GetConnectedSectorCluster(station.system.sector);
            if (cluster.Count > 1)
            {
                card.AddRow("Connected Sectors", GameMath.FormatNumber(cluster.Count), ColorHelper.mapFilterIconSupplyDepots);
            }
        }
    }

    public override PlayerStationState? EvaluateStatus(PlayerStation station)
    {
        if (DepotOutpostService.IsRaided(station))
            return PlayerStationState.Raided;
        if (station.isUpgrading)
            return PlayerStationState.Upgrading;
        if (station.materialStorage != null && station.materialStorage.capacity > 0f &&
            station.materialStorage.spaceUsed >= station.materialStorage.capacity * 0.999f)
            return PlayerStationState.StorageFull;
        return DepotOutpostService.IsActiveDepotOutpost(station)
            ? PlayerStationState.Working
            : PlayerStationState.Idle;
    }

    public override void OnStationRemoved(PlayerStation station)
    {
        DepotOutpostService.RedirectIncomingConvoys(station);
    }

    public static string FormatHopReach(int hops)
    {
        if (hops <= 0) return "Home Sector";
        return hops == 1 ? "+1 Neighbor Sector" : $"+{hops} Neighbor Sectors";
    }
}
