using System;
using Behaviour.Gameplay;
using EchoEnhanced.DroneLoadouts;
using HarmonyLib;

namespace EchoEnhanced.Patches
{
    public static class DroneLoadoutPatches
    {
        public static DroneLoadoutEngine Engine { get; set; }

        public static void Apply(Harmony harmony)
        {
            var idleActivity = AccessTools.Method(typeof(IdleManager), "IdleActivityInPoi");
            if (idleActivity != null)
            {
                harmony.Patch(
                    idleActivity,
                    prefix: new HarmonyMethod(typeof(DroneLoadoutPatches), nameof(IdleActivityInPoi_Prefix)));
                Plugin.Log.LogInfo("[DroneLoadouts] Hooked IdleManager.IdleActivityInPoi.");
            }
            else
            {
                Plugin.Log.LogWarning("[DroneLoadouts] Could not find IdleManager.IdleActivityInPoi to patch.");
            }

            var findActivity = AccessTools.Method(typeof(IdleManager), "FindActivityForEquipment");
            if (findActivity != null)
            {
                harmony.Patch(
                    findActivity,
                    prefix: new HarmonyMethod(typeof(DroneLoadoutPatches), nameof(FindActivityForEquipment_Prefix)));
                Plugin.Log.LogInfo("[DroneLoadouts] Hooked IdleManager.FindActivityForEquipment.");
            }
            else
            {
                Plugin.Log.LogWarning("[DroneLoadouts] Could not find IdleManager.FindActivityForEquipment to patch.");
            }

            var travelToMissionStation = AccessTools.Method(typeof(IdleManager), "TravelToMissionStation");
            if (travelToMissionStation != null)
            {
                harmony.Patch(
                    travelToMissionStation,
                    prefix: new HarmonyMethod(typeof(DroneLoadoutPatches), nameof(TravelToMissionStation_Prefix)));
                Plugin.Log.LogInfo("[DroneLoadouts] Hooked IdleManager.TravelToMissionStation.");
            }
            else
            {
                Plugin.Log.LogWarning("[DroneLoadouts] Could not find IdleManager.TravelToMissionStation to patch.");
            }

            var handleSalvageActivity = AccessTools.Method(typeof(IdleManager), "HandleSalvageActivity");
            if (handleSalvageActivity != null)
            {
                harmony.Patch(
                    handleSalvageActivity,
                    postfix: new HarmonyMethod(typeof(DroneLoadoutPatches), nameof(HandleSalvageActivity_Postfix)));
                Plugin.Log.LogInfo("[DroneLoadouts] Hooked IdleManager.HandleSalvageActivity.");
            }
            else
            {
                Plugin.Log.LogWarning("[DroneLoadouts] Could not find IdleManager.HandleSalvageActivity to patch.");
            }

            var tryMoveOnToNextMission = AccessTools.Method(typeof(IdleManager), "TryMoveOnToNextMission");
            if (tryMoveOnToNextMission != null)
            {
                harmony.Patch(
                    tryMoveOnToNextMission,
                    prefix: new HarmonyMethod(typeof(DroneLoadoutPatches), nameof(TryMoveOnToNextMission_Prefix)));
                Plugin.Log.LogInfo("[DroneLoadouts] Hooked IdleManager.TryMoveOnToNextMission.");
            }
            else
            {
                Plugin.Log.LogWarning("[DroneLoadouts] Could not find IdleManager.TryMoveOnToNextMission to patch.");
            }
        }

        private static bool TryMoveOnToNextMission_Prefix(ref bool __result)
        {
            try
            {
                if (Engine != null && Engine.ShouldHoldForPostMissionSalvage())
                {
                    Engine.EvaluateEchoAutoSwap();
                    __result = false;
                    return false;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"[DroneLoadouts] TryMoveOnToNextMission_Prefix error: {ex.Message}");
            }
            return true;
        }

        private static void HandleSalvageActivity_Postfix(ref bool __result)
        {
            if (__result) return;
            try
            {
                if (Engine != null && Engine.ShouldHoldForPostMissionSalvage())
                {
                    Engine.EvaluateEchoAutoSwap();
                    Engine.TargetClosestSalvageWreck();
                    __result = true;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"[DroneLoadouts] HandleSalvageActivity_Postfix error: {ex.Message}");
            }
        }

        private static bool TravelToMissionStation_Prefix(ref bool __result)
        {
            try
            {
                if (Engine != null && Engine.ShouldHoldForPostMissionSalvage())
                {
                    Engine.EvaluateEchoAutoSwap();
                    __result = false;
                    return false;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"[DroneLoadouts] TravelToMissionStation_Prefix error: {ex.Message}");
            }
            return true;
        }

        private static void IdleActivityInPoi_Prefix()
        {
            try
            {
                Engine?.EvaluateEchoAutoSwap();
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"[DroneLoadouts] IdleActivityInPoi_Prefix error: {ex.Message}");
            }
        }

        private static void FindActivityForEquipment_Prefix()
        {
            try
            {
                Engine?.RestoreBeforeFindActivity();
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"[DroneLoadouts] FindActivityForEquipment_Prefix error: {ex.Message}");
            }
        }
    }
}
