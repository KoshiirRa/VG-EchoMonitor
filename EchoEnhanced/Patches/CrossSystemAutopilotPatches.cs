using System;
using System.Reflection;
using Behaviour.Gameplay;
using Behaviour.Weapons;
using EchoEnhanced.CrossSystemAutopilot;
using HarmonyLib;
using Source.Galaxy;

namespace EchoEnhanced.Patches
{
    public static class CrossSystemAutopilotPatches
    {
        public static CrossSystemPoiFinder Finder { get; set; }

        private static MethodInfo _travelToPoiMethod;

        public static void Apply(Harmony harmony)
        {
            _travelToPoiMethod = AccessTools.Method(
                typeof(IdleManager),
                "TravelToPoi",
                new[] { typeof(MapPointOfInterest), typeof(string), typeof(object[]) });

            if (_travelToPoiMethod == null)
            {
                Plugin.Log?.LogWarning("[CrossSystem] Could not locate IdleManager.TravelToPoi; Salvage/Combat cross-system travel will be skipped.");
            }

            MethodInfo findMining = AccessTools.Method(typeof(IdleManager), "FindSuitableMiningPoi", new[] { typeof(TargetLayer) });
            if (findMining != null)
            {
                harmony.Patch(
                    findMining,
                    postfix: new HarmonyMethod(typeof(CrossSystemAutopilotPatches), nameof(FindSuitableMiningPoi_Postfix)));
            }
            else
            {
                Plugin.Log?.LogWarning("[CrossSystem] Could not locate IdleManager.FindSuitableMiningPoi.");
            }

            MethodInfo findSalvage = AccessTools.Method(typeof(IdleManager), "FindSalvageActivity", new[] { typeof(TargetLayer) });
            if (findSalvage != null)
            {
                harmony.Patch(
                    findSalvage,
                    postfix: new HarmonyMethod(typeof(CrossSystemAutopilotPatches), nameof(FindSalvageActivity_Postfix)));
            }
            else
            {
                Plugin.Log?.LogWarning("[CrossSystem] Could not locate IdleManager.FindSalvageActivity.");
            }

            MethodInfo findCombat = AccessTools.Method(typeof(IdleManager), "FindCombatActivity", Type.EmptyTypes);
            if (findCombat != null)
            {
                harmony.Patch(
                    findCombat,
                    postfix: new HarmonyMethod(typeof(CrossSystemAutopilotPatches), nameof(FindCombatActivity_Postfix)));
            }
            else
            {
                Plugin.Log?.LogWarning("[CrossSystem] Could not locate IdleManager.FindCombatActivity.");
            }
        }

        private static void FindSuitableMiningPoi_Postfix(TargetLayer targetLayer, ref MapPointOfInterest __result)
        {
            if (__result != null || Finder == null)
            {
                return;
            }

            try
            {
                __result = Finder.FindMiningPoi(targetLayer);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[CrossSystem] Error in FindSuitableMiningPoi_Postfix: {ex}");
            }
        }

        private static void FindSalvageActivity_Postfix(IdleManager __instance, TargetLayer targetLayer, ref bool __result)
        {
            if (__result || Finder == null || _travelToPoiMethod == null)
            {
                return;
            }

            try
            {
                MapPointOfInterest poi = Finder.FindSalvagePoi(targetLayer);
                if (poi != null)
                {
                    object travelled = _travelToPoiMethod.Invoke(__instance, new object[] { poi, "@IdleGoToSalvage", new object[] { poi.name } });
                    __result = travelled is bool b && b;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[CrossSystem] Error in FindSalvageActivity_Postfix: {ex}");
            }
        }

        private static void FindCombatActivity_Postfix(IdleManager __instance, ref bool __result)
        {
            if (__result || Finder == null || _travelToPoiMethod == null)
            {
                return;
            }

            try
            {
                MapPointOfInterest poi = Finder.FindCombatPoi();
                if (poi != null)
                {
                    object travelled = _travelToPoiMethod.Invoke(__instance, new object[] { poi, "@IdleGoToCombat", new object[] { poi.name } });
                    __result = travelled is bool b && b;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[CrossSystem] Error in FindCombatActivity_Postfix: {ex}");
            }
        }
    }
}
