using System;
using System.Reflection;
using Behaviour.Item;
using EchoEnhanced.AutoFavorite;
using EchoEnhanced.AutoSell;
using HarmonyLib;
using Source.Item;

namespace EchoEnhanced.Patches
{
    public static class InventoryPatches
    {
        public static AutoFavoriteEngine AutoFavorite { get; set; }
        public static AutoSellEngine AutoSell { get; set; }
        public static EchoEnhanced.AspectExtraction.AspectExtractionEngine Aspects { get; set; }

        [ThreadStatic]
        private static int _unequipDepth;

        [ThreadStatic]
        private static int _missionRewardDepth;

        public static void Apply(Harmony harmony)
        {
            MethodInfo addMethod = AccessTools.Method(
                typeof(Inventory),
                nameof(Inventory.Add),
                new[] { typeof(InventoryItemType), typeof(int), typeof(bool), typeof(bool) });

            if (addMethod == null)
            {
                Plugin.Log?.LogError("[InventoryPatches] Could not locate Inventory.Add(InventoryItemType, int, bool, bool).");
                return;
            }

            harmony.Patch(
                addMethod,
                postfix: new HarmonyMethod(typeof(InventoryPatches), nameof(Inventory_Add_Postfix)));

            Plugin.Log?.LogInfo("[InventoryPatches] Patched Inventory.Add for Auto-Favorite and Auto-Sell.");

            PatchContextMethod(
                harmony,
                "Behaviour.UI.Spacestation.Location.PersonalHangar",
                "ReplaceTurret",
                nameof(Unequip_Prefix),
                nameof(Unequip_Finalizer));

            PatchContextMethod(
                harmony,
                "Behaviour.UI.Spacestation.Location.PersonalHangar",
                "InstallModule",
                nameof(Unequip_Prefix),
                nameof(Unequip_Finalizer));

            PatchContextMethod(
                harmony,
                "Behaviour.UI.Spacestation.Location.PersonalHangar",
                "InstallBooster",
                nameof(Unequip_Prefix),
                nameof(Unequip_Finalizer));

            PatchContextMethod(
                harmony,
                "Source.MissionSystem.Mission",
                "ClaimRewards",
                nameof(MissionReward_Prefix),
                nameof(MissionReward_Finalizer));

            PatchContextMethod(
                harmony,
                "Source.MissionSystem.Rewards.Item",
                "OnComplete",
                nameof(MissionReward_Prefix),
                nameof(MissionReward_Finalizer));
        }

        private static void PatchContextMethod(
            Harmony harmony,
            string typeName,
            string methodName,
            string prefixName,
            string finalizerName)
        {
            try
            {
                Type targetType = AccessTools.TypeByName(typeName);
                if (targetType == null)
                {
                    Plugin.Log?.LogWarning($"[InventoryPatches] Could not locate type {typeName} for Auto-Sell trigger tracking.");
                    return;
                }

                MethodInfo method = AccessTools.Method(targetType, methodName);
                if (method == null)
                {
                    Plugin.Log?.LogWarning($"[InventoryPatches] Could not locate {typeName}.{methodName} for Auto-Sell trigger tracking.");
                    return;
                }

                harmony.Patch(
                    method,
                    prefix: new HarmonyMethod(typeof(InventoryPatches), prefixName),
                    finalizer: new HarmonyMethod(typeof(InventoryPatches), finalizerName));
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[InventoryPatches] Failed to patch {typeName}.{methodName}: {ex.Message}");
            }
        }

        private static void Unequip_Prefix()
        {
            _unequipDepth++;
        }

        private static Exception Unequip_Finalizer(Exception __exception)
        {
            if (_unequipDepth > 0) _unequipDepth--;
            return __exception;
        }

        private static void MissionReward_Prefix()
        {
            _missionRewardDepth++;
        }

        private static Exception MissionReward_Finalizer(Exception __exception)
        {
            if (_missionRewardDepth > 0) _missionRewardDepth--;
            return __exception;
        }

        private static AutoSellTriggerSource GetCurrentTriggerSource()
        {
            if (_unequipDepth > 0) return AutoSellTriggerSource.Unequip;
            if (_missionRewardDepth > 0) return AutoSellTriggerSource.MissionReward;
            return AutoSellTriggerSource.Loot;
        }

        private static void Inventory_Add_Postfix(Inventory __instance, Inventory.InventoryItem __result)
        {
            if (__result == null) return;

            Inventory targetInv = __result.inventory ?? __instance;

            if (Aspects != null)
            {
                try
                {
                    Aspects.NoteInventoryAdd(targetInv, __result.item);
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"[InventoryPatches] Aspect tracking error in Inventory.Add postfix: {ex}");
                }
            }

            if (AutoFavorite != null)
            {
                try
                {
                    AutoFavorite.EvaluateAndApply(targetInv, __result);
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"[InventoryPatches] Auto-Favorite error in Inventory.Add postfix: {ex}");
                }
            }

            if (AutoSell != null && !__result.favourite)
            {
                try
                {
                    AutoSell.EnqueueCandidate(targetInv, __result, GetCurrentTriggerSource());
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"[InventoryPatches] Auto-Sell enqueue error in Inventory.Add postfix: {ex}");
                }
            }
        }
    }
}
