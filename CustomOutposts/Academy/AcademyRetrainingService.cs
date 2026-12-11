using System;
using System.Collections.Generic;
using System.Linq;
using Behaviour.Crew;
using Behaviour.Item;
using Behaviour.UI.NotificationAlert;
using Behaviour.Util;
using HarmonyLib;
using Source.Galaxy.POI;
using Source.Item;
using Source.Personnel;
using Source.Player;
using Source.Util;

namespace CustomOutposts.Academy;

/// <summary>
/// Timed Officer Skill Retraining (T2+), non-deterministic Ship Captain Tree Retraining (T3+),
/// and reserve Ship Captain Implant Upgrades (T4 Exotic / T5 Legendary) preserving existing captainNodes.
/// </summary>
public static class AcademyRetrainingService
{
    private static readonly AccessTools.FieldRef<OfficerData, List<SkilltreeNode>> OfficerCaptainNodesField =
        AccessTools.FieldRefAccess<OfficerData, List<SkilltreeNode>>("captainNodes");

    private enum SlotKind
    {
        Profession,
        Defense,
        Drones,
    }

    private sealed class RollSlot
    {
        public SlotKind Kind;
        public bool Special;
    }

    private sealed class RollPools
    {
        public readonly Dictionary<SlotKind, List<SkilltreeNode>> ByKind = new();
        public readonly HashSet<SkilltreeNode> Taken = new();
        public ShipCaptainTreeDef Def;
    }

    public static bool IsInRetrainingAnywhere(string officerGuid)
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

    public static long GetSkillRetrainCost(OfficerData officer)
    {
        if (officer == null) return 0L;
        float mult = Math.Max(0f, Plugin.AcademyConfig?.SkillRetrainCostMultiplier.Value ?? 0.5f);
        return Math.Max(1L, (long)Math.Round(officer.purchaseCost * mult));
    }

    public static long GetCaptainRetrainCost(OfficerData captain)
    {
        if (captain == null) return 0L;
        float mult = Math.Max(0f, Plugin.AcademyConfig?.CaptainRetrainCostMultiplier.Value ?? 0.75f);
        return Math.Max(1L, (long)Math.Round(captain.purchaseCost * mult));
    }

    public static bool StartSkillRetraining(PlayerStation academy, OfficerData officer, out string error)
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
        if (academy.tier < 2)
        {
            error = "Skill Retraining unlocks at Tier 2.";
            return false;
        }

        var state = OfficerAcademyService.GetOrCreateState(academy);
        if (state.ActiveRetrainingJob != null)
        {
            error = "A retraining job is already running at this Academy.";
            return false;
        }
        if (officer == null || officer.isShipCaptain)
        {
            error = "Select an unassigned regular officer.";
            return false;
        }
        if (!OfficerAcademyService.IsOfficerUnassigned(player, officer))
        {
            error = "Officer must be unassigned (not on a ship).";
            return false;
        }
        if (AcademyTrainingService.IsEnrolledAnywhere(officer.guid))
        {
            error = "Remove officer from bench training first.";
            return false;
        }
        if (IsInRetrainingAnywhere(officer.guid))
        {
            error = "Officer is already retraining at another Academy.";
            return false;
        }

        long cost = GetSkillRetrainCost(officer);
        if (player.credits < cost)
        {
            error = $"Need {GameMath.FormatNumber(cost)} credits.";
            return false;
        }

        player.RemoveCredits(cost, "OfficerAcademyRetrain");
        state.ActiveRetrainingJob = new RetrainingJobState
        {
            OfficerGuid = officer.guid,
            Kind = RetrainingJobKind.SkillReroll,
            ElapsedSeconds = 0f,
            DurationSeconds = Math.Max(10f, cfg.SkillRetrainDurationSeconds.Value),
        };
        return true;
    }

    public static bool StartCaptainTreeRetraining(
        PlayerStation academy,
        OfficerData captain,
        ShipCaptainTreeType targetTree,
        ShipCaptainVariant targetVariant,
        out string error)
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
        if (academy.tier < 3)
        {
            error = "Captain Tree Retraining unlocks at Tier 3.";
            return false;
        }

        var state = OfficerAcademyService.GetOrCreateState(academy);
        if (state.ActiveRetrainingJob != null)
        {
            error = "A retraining job is already running at this Academy.";
            return false;
        }
        if (captain == null || !OfficerAcademyService.IsReserveCaptain(player, captain))
        {
            error = "Select a reserve Ship Captain (unassigned / in pool).";
            return false;
        }
        if (AcademyTrainingService.IsEnrolledAnywhere(captain.guid))
        {
            error = "Remove captain from bench training first.";
            return false;
        }
        if (IsInRetrainingAnywhere(captain.guid))
        {
            error = "Captain is already retraining at another Academy.";
            return false;
        }

        long cost = GetCaptainRetrainCost(captain);
        if (player.credits < cost)
        {
            error = $"Need {GameMath.FormatNumber(cost)} credits.";
            return false;
        }

        player.RemoveCredits(cost, "OfficerAcademyCaptainRetrain");
        state.ActiveRetrainingJob = new RetrainingJobState
        {
            OfficerGuid = captain.guid,
            Kind = RetrainingJobKind.CaptainTreeRetrain,
            TargetCaptainTree = targetTree,
            TargetCaptainVariant = targetVariant,
            ElapsedSeconds = 0f,
            DurationSeconds = Math.Max(10f, cfg.CaptainRetrainDurationSeconds.Value),
        };
        return true;
    }

    public static bool CancelRetraining(PlayerStation academy)
    {
        if (academy == null || !OfficerAcademyService.IsAcademy(academy)) return false;
        var state = OfficerAcademyService.GetOrCreateState(academy);
        if (state.ActiveRetrainingJob == null) return false;

        state.ActiveRetrainingJob = null;
        return true;
    }

    internal static void PruneState(GamePlayer player, AcademyState state)
    {
        if (player == null || state?.ActiveRetrainingJob == null) return;
        var job = state.ActiveRetrainingJob;
        var officer = OfficerAcademyService.FindOfficerByGuid(player, job.OfficerGuid);
        bool roleMismatch = officer != null && (
            (job.Kind == RetrainingJobKind.SkillReroll && officer.isShipCaptain) ||
            (job.Kind == RetrainingJobKind.CaptainTreeRetrain && !officer.isShipCaptain));
        if (officer == null || !OfficerAcademyService.IsOfficerUnassigned(player, officer) || roleMismatch)
        {
            state.ActiveRetrainingJob = null;
        }
    }

    public static void Tick(PlayerStation academy, float delta)
    {
        if (delta <= 0f || !OfficerAcademyService.IsActiveAcademy(academy))
            return;

        var player = GamePlayer.current;
        if (player == null) return;

        var state = OfficerAcademyService.GetOrCreateState(academy);
        PruneState(player, state);
        var job = state.ActiveRetrainingJob;
        if (job == null) return;

        var officer = OfficerAcademyService.FindOfficerByGuid(player, job.OfficerGuid);
        if (officer == null) return;

        job.ElapsedSeconds += delta;
        if (job.ElapsedSeconds < job.DurationSeconds)
            return;

        // Complete job
        if (job.Kind == RetrainingJobKind.SkillReroll && !officer.isShipCaptain)
        {
            officer.RerollSkills(SeededRandom.Global);
            CrewData.NotifyOfficerChanged();
            Singleton<NotificationManager>.Instance?
                .CreateNotification($"Skill Retraining complete: {officer.GetFullName()}")
                .WithColor(ColorHelper.greenish)
                .Show();
        }
        else if (job.Kind == RetrainingJobKind.CaptainTreeRetrain && officer.isShipCaptain)
        {
            officer.captainTree = job.TargetCaptainTree;
            officer.captainVariant = job.TargetCaptainVariant;
            var freshNodes = RollCaptainNodesFresh(officer.rarity, job.TargetCaptainTree, job.TargetCaptainVariant, SeededRandom.Global);
            OfficerCaptainNodesField(officer) = freshNodes;
            CrewData.NotifyOfficerChanged();
            Singleton<NotificationManager>.Instance?
                .CreateNotification($"Captain Retraining complete: {officer.GetFullName()} ({job.TargetCaptainTree} / {job.TargetCaptainVariant})")
                .WithColor(ColorHelper.greenish)
                .Show();
        }

        state.ActiveRetrainingJob = null;
    }

    public static string GetImplantIdentifier(Rarity currentRarity)
    {
        return currentRarity switch
        {
            Rarity.Standard => "OfficerUpgradeEnhanced",
            Rarity.Enhanced => "OfficerUpgradeHighGrade",
            Rarity.HighGrade => "OfficerUpgradeExotic",
            Rarity.Exotic => "OfficerUpgradeLegendary",
            _ => null,
        };
    }

    public static Rarity GetNextRarity(Rarity currentRarity)
    {
        return currentRarity switch
        {
            Rarity.Standard => Rarity.Enhanced,
            Rarity.Enhanced => Rarity.HighGrade,
            Rarity.HighGrade => Rarity.Exotic,
            Rarity.Exotic => Rarity.Legendary,
            _ => Rarity.Legendary,
        };
    }

    public static bool CanUpgradeCaptainWithImplant(
        PlayerStation academy,
        OfficerData captain,
        out InventoryItemType implant,
        out int ownedCount,
        out string reason)
    {
        implant = null;
        ownedCount = 0;
        reason = null;

        var player = GamePlayer.current;
        var cfg = Plugin.AcademyConfig;
        if (player == null || cfg == null || !OfficerAcademyService.IsAcademy(academy))
        {
            reason = "Invalid Academy.";
            return false;
        }
        if (OfficerAcademyService.IsRaided(academy))
        {
            reason = "Academy is under raid.";
            return false;
        }
        if (captain == null || !captain.isShipCaptain)
        {
            reason = "Target is not a Ship Captain.";
            return false;
        }
        if (!OfficerAcademyService.IsReserveCaptain(player, captain))
        {
            reason = "Ship Captain must be in reserve (unassigned).";
            return false;
        }
        if (IsInRetrainingAnywhere(captain.guid))
        {
            reason = "Captain is currently retraining.";
            return false;
        }
        if (captain.rarity == Rarity.Legendary)
        {
            reason = "Already Legendary rarity.";
            return false;
        }

        Rarity targetRarity = GetNextRarity(captain.rarity);
        int requiredTier = targetRarity == Rarity.Legendary
            ? cfg.MinTierCaptainUpgradeLegendary.Value
            : cfg.MinTierCaptainUpgradeExotic.Value;

        if (academy.tier < requiredTier)
        {
            reason = $"Requires Tier {requiredTier} Officer Academy.";
            return false;
        }

        string implantId = GetImplantIdentifier(captain.rarity);
        if (string.IsNullOrEmpty(implantId) || !InventoryItemType.TryGet(implantId, out implant) || implant == null)
        {
            reason = "Implant item not found.";
            return false;
        }

        ownedCount = player.CountAvailableItems(implant);
        if (ownedCount <= 0)
        {
            reason = $"Missing {Translation.Translate(implant.displayName)}.";
            return false;
        }

        return true;
    }

    public static bool UpgradeCaptainWithImplant(PlayerStation academy, OfficerData captain, out string error)
    {
        if (!CanUpgradeCaptainWithImplant(academy, captain, out var implant, out _, out error))
            return false;

        var player = GamePlayer.current;
        if (!player.ConsumeAvailableItems(implant, 1))
        {
            error = $"Missing {Translation.Translate(implant.displayName)}.";
            return false;
        }

        Rarity oldRarity = captain.rarity;
        var existingNodes = new List<SkilltreeNode>(captain.CaptainNodes);

        if (!captain.UpgradeRarity(SeededRandom.Global))
        {
            error = "Rarity upgrade failed.";
            return false;
        }

        var updatedNodes = AppendCaptainNodesForUpgrade(
            existingNodes,
            oldRarity,
            captain.rarity,
            captain.captainTree,
            captain.captainVariant,
            SeededRandom.Global);
        OfficerCaptainNodesField(captain) = updatedNodes;

        CrewData.NotifyOfficerChanged();
        Singleton<NotificationManager>.Instance?
            .CreateNotification($"Ship Captain {captain.GetFullName()} promoted to {captain.rarity.GetDisplayName()}!")
            .WithColor(captain.rarity.GetColor())
            .WithCustomTime(4f)
            .Show();

        return true;
    }

    /// <summary>
    /// Fresh non-deterministic captain tree roll matching vanilla ShipCaptainRoll.Roll structure
    /// without relying on the deterministic (guid, tree, variant) seed.
    /// </summary>
    private static List<SkilltreeNode> RollCaptainNodesFresh(
        Rarity rarity,
        ShipCaptainTreeType tree,
        ShipCaptainVariant variant,
        SeededRandom random)
    {
        var def = ShipCaptainTreeDef.Get(tree);
        var shared = ShipCaptainPoolsDef.Get();
        var shape = ShipCaptainRoll.ShapeFor(rarity);
        var pools = BuildPools(def, shared, shape, rarity);

        var result = new List<SkilltreeNode>();
        AddFixed(result, def.PowerNode, pools);
        if (variant == ShipCaptainVariant.Drones)
        {
            AddFixed(result, shared.DroneFixedNode, pools);
        }

        var slots = BuildSlots(shape, variant, random);
        var picks = new List<SkilltreeNode>();
        foreach (var slot in slots)
        {
            var picked = PickFor(slot, pools, random);
            if (picked != null) picks.Add(picked);
        }

        TopUp(picks, RankTotal(result), ShipCaptainTree.TreeRanks(rarity), variant, pools, random);
        result.AddRange(SpendOrder(picks));
        return result;
    }

    /// <summary>
    /// Preserves all <paramref name="existingNodes"/> and appends only the newly unlocked delta slots
    /// and rank top-up for upgrading from <paramref name="oldRarity"/> to <paramref name="newRarity"/>.
    /// </summary>
    private static List<SkilltreeNode> AppendCaptainNodesForUpgrade(
        List<SkilltreeNode> existingNodes,
        Rarity oldRarity,
        Rarity newRarity,
        ShipCaptainTreeType tree,
        ShipCaptainVariant variant,
        SeededRandom random)
    {
        var result = new List<SkilltreeNode>(existingNodes);
        var def = ShipCaptainTreeDef.Get(tree);
        var shared = ShipCaptainPoolsDef.Get();
        var oldShape = ShipCaptainRoll.ShapeFor(oldRarity);
        var newShape = ShipCaptainRoll.ShapeFor(newRarity);
        var pools = BuildPools(def, shared, newShape, newRarity);

        for (int i = 0; i < result.Count; i++)
        {
            if (result[i] != null) pools.Taken.Add(result[i]);
        }

        int deltaProf = Math.Max(0, newShape.professionPicks - oldShape.professionPicks);
        int deltaDef = Math.Max(0, newShape.defensePicks - oldShape.defensePicks);
        int deltaSpec = Math.Max(0, newShape.specials - oldShape.specials);

        var deltaSlots = new List<RollSlot>();
        AddSlots(deltaSlots, SlotKind.Profession, deltaProf);
        AddSlots(deltaSlots, SlotKind.Defense, deltaDef);
        random.Shuffle(deltaSlots);

        if (variant == ShipCaptainVariant.Drones && deltaSlots.Count > 0)
        {
            int droneSlots = Math.Max(1, deltaSlots.Count / 2);
            for (int i = 0; i < droneSlots && i < deltaSlots.Count; i++)
            {
                deltaSlots[i].Kind = SlotKind.Drones;
            }
            random.Shuffle(deltaSlots);
        }

        for (int i = 0; i < deltaSpec && i < deltaSlots.Count; i++)
        {
            deltaSlots[i].Special = true;
        }

        var newPicks = new List<SkilltreeNode>();
        foreach (var slot in deltaSlots)
        {
            var picked = PickFor(slot, pools, random);
            if (picked != null) newPicks.Add(picked);
        }

        TopUp(newPicks, RankTotal(result), ShipCaptainTree.TreeRanks(newRarity), variant, pools, random);
        result.AddRange(SpendOrder(newPicks));
        return result;
    }

    private static RollPools BuildPools(ShipCaptainTreeDef def, ShipCaptainPoolsDef shared, ShipCaptainRoll.Shape shape, Rarity rarity)
    {
        var legendaryOnly = new HashSet<string>(shared.legendaryOnlyIds);
        var pools = new RollPools { Def = def };

        bool Allowed(SkilltreeNode node)
        {
            if (node == null || !ShipCaptainNodes.IsSupported(node) || node.tier > shape.maxTier)
                return false;
            return rarity == Rarity.Legendary || !legendaryOnly.Contains(node.identifier);
        }

        pools.ByKind[SlotKind.Profession] = def.Pool.Where(Allowed).ToList();
        pools.ByKind[SlotKind.Defense] = shared.DefensePool.Where(Allowed).ToList();
        pools.ByKind[SlotKind.Drones] = shared.DronePool.Where(Allowed).ToList();
        return pools;
    }

    private static void AddFixed(List<SkilltreeNode> fixedNodes, SkilltreeNode node, RollPools pools)
    {
        if (node != null)
        {
            fixedNodes.Add(node);
            pools.Taken.Add(node);
        }
    }

    private static List<RollSlot> BuildSlots(ShipCaptainRoll.Shape shape, ShipCaptainVariant variant, SeededRandom random)
    {
        var list = new List<RollSlot>();
        AddSlots(list, SlotKind.Profession, shape.professionPicks);
        AddSlots(list, SlotKind.Defense, shape.defensePicks);
        random.Shuffle(list);
        if (variant == ShipCaptainVariant.Drones && list.Count > 0)
        {
            list.RemoveAt(0);
            for (int i = 0; i < list.Count / 2; i++)
            {
                list[i].Kind = SlotKind.Drones;
            }
        }
        random.Shuffle(list);
        for (int j = 0; j < shape.specials && j < list.Count; j++)
        {
            list[j].Special = true;
        }
        return list;
    }

    private static void AddSlots(List<RollSlot> slots, SlotKind kind, int count)
    {
        for (int i = 0; i < count; i++)
        {
            slots.Add(new RollSlot { Kind = kind });
        }
    }

    private static SkilltreeNode PickFor(RollSlot slot, RollPools pools, SeededRandom random)
    {
        var picked = Choose(pools, slot.Kind, random, slot.Special)
            ?? Choose(pools, slot.Kind, random, null)
            ?? Choose(pools, SlotKind.Profession, random, null)
            ?? Choose(pools, SlotKind.Defense, random, null);
        if (picked != null) pools.Taken.Add(picked);
        return picked;
    }

    private static SkilltreeNode Choose(RollPools pools, SlotKind kind, SeededRandom random, bool? special)
    {
        var list = pools.ByKind[kind].FindAll(node =>
            !pools.Taken.Contains(node) && (!special.HasValue || ShipCaptainRoll.IsSpecial(node) == special.Value));
        if (list.Count == 0) return null;

        float total = 0f;
        for (int i = 0; i < list.Count; i++)
            total += pools.Def.IsFavoured(list[i]) ? ShipCaptainRoll.mainStatWeight : 1f;

        float roll = random.RandomFloat() * total;
        for (int i = 0; i < list.Count; i++)
        {
            roll -= pools.Def.IsFavoured(list[i]) ? ShipCaptainRoll.mainStatWeight : 1f;
            if (roll < 0f) return list[i];
        }
        return list[list.Count - 1];
    }

    private static void TopUp(List<SkilltreeNode> picks, int existingRanks, int treeRanks, ShipCaptainVariant variant, RollPools pools, SeededRandom random)
    {
        int ranks = existingRanks + RankTotal(picks);
        while (ranks < treeRanks)
        {
            var kind = (variant == ShipCaptainVariant.Drones && random.RandomBool())
                ? SlotKind.Drones
                : (random.RandomBool() ? SlotKind.Profession : SlotKind.Defense);
            var picked = PickFor(new RollSlot { Kind = kind }, pools, random);
            if (picked == null) break;
            picks.Add(picked);
            ranks += picked.maxSkillPoints;
        }
    }

    private static int RankTotal(IEnumerable<SkilltreeNode> nodes)
        => nodes.Sum(n => n != null ? n.maxSkillPoints : 0);

    private static IEnumerable<SkilltreeNode> SpendOrder(List<SkilltreeNode> picks)
    {
        return picks
            .Select((node, index) => (node, index))
            .OrderBy(e => ShipCaptainRoll.IsSpecial(e.node) ? 1 : 0)
            .ThenBy(e => e.node.tier)
            .ThenBy(e => e.index)
            .Select(e => e.node);
    }
}
