using System;
using System.Collections.Generic;
using System.Reflection;
using Behaviour.Item;
using HarmonyLib;
using Source.Item;
using Source.Util;

namespace EchoMonitor.Patches
{
    public static class InventoryTriggerPatches
    {
        public const string SourceLoot = "loot";
        public const string SourceUnequip = "unequip";
        public const string SourceMissionReward = "mission_reward";

        [ThreadStatic]
        private static int _unequipDepth;

        [ThreadStatic]
        private static int _missionRewardDepth;

        private static readonly object _lock = new object();
        private static readonly Dictionary<string, string> _lastTriggerByModuleKey =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static void Apply(Harmony harmony)
        {
            MethodInfo addMethod = AccessTools.Method(
                typeof(Inventory),
                nameof(Inventory.Add),
                new[] { typeof(InventoryItemType), typeof(int), typeof(bool), typeof(bool) });

            if (addMethod != null)
            {
                harmony.Patch(
                    addMethod,
                    postfix: new HarmonyMethod(typeof(InventoryTriggerPatches), nameof(Inventory_Add_Postfix)));
            }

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
                if (targetType == null) return;

                MethodInfo method = AccessTools.Method(targetType, methodName);
                if (method == null) return;

                harmony.Patch(
                    method,
                    prefix: new HarmonyMethod(typeof(InventoryTriggerPatches), prefixName),
                    finalizer: new HarmonyMethod(typeof(InventoryTriggerPatches), finalizerName));
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[InventoryTriggerPatches] Failed to patch {typeName}.{methodName}: {ex.Message}");
            }
        }

        private static void Unequip_Prefix() => _unequipDepth++;

        private static Exception Unequip_Finalizer(Exception __exception)
        {
            if (_unequipDepth > 0) _unequipDepth--;
            return __exception;
        }

        private static void MissionReward_Prefix() => _missionRewardDepth++;

        private static Exception MissionReward_Finalizer(Exception __exception)
        {
            if (_missionRewardDepth > 0) _missionRewardDepth--;
            return __exception;
        }

        private static string GetCurrentTriggerSource()
        {
            if (_unequipDepth > 0) return SourceUnequip;
            if (_missionRewardDepth > 0) return SourceMissionReward;
            return SourceLoot;
        }

        private static string BuildKey(string name, string rarity, int itemLevel)
        {
            return (name ?? string.Empty).Trim() + "|" + (rarity ?? string.Empty).Trim() + "|" + itemLevel;
        }

        private static void Inventory_Add_Postfix(Inventory.InventoryItem __result)
        {
            if (__result == null || __result.item == null) return;
            try
            {
                var item = __result.item;
                string name = item.displayName;
                if (!string.IsNullOrEmpty(name) && name.StartsWith("@", StringComparison.Ordinal))
                {
                    try { name = Translation.TranslateOnly(name); } catch { }
                }
                string rarity = item.rarity.ToString();
                int ilvl = item.itemLevel;
                string key = BuildKey(name, rarity, ilvl);
                string source = GetCurrentTriggerSource();

                lock (_lock)
                {
                    _lastTriggerByModuleKey[key] = source;
                }
            }
            catch
            {
                // Non-fatal: leave default trigger source as loot
            }
        }

        public static string GetLastTriggerSource(string name, string rarity, int itemLevel)
        {
            string key = BuildKey(name, rarity, itemLevel);
            lock (_lock)
            {
                if (_lastTriggerByModuleKey.TryGetValue(key, out string src) && !string.IsNullOrEmpty(src))
                {
                    return src;
                }
            }
            return SourceLoot;
        }
    }
}
