using CustomOutposts.Core;
using HarmonyLib;
using LightJson;
using Source.Galaxy.POI;
using Source.Spacestation;

namespace CustomOutposts.Patches;

/// <summary>
/// Vanilla-safe JSON persistence for custom outpost types.
/// Writes a valid vanilla fallback (e.g. ConstructionYard) into "stationType" alongside
/// "customOutpostType": "&lt;id&gt;" so uninstalling the mod never breaks Enum.Parse on load
/// and preserves stored materials intact.
/// </summary>
[HarmonyPatch]
internal static class CustomOutpostSavePatches
{
    [HarmonyPatch(typeof(PlayerStation), nameof(PlayerStation.DataToJson))]
    [HarmonyPostfix]
    private static void PlayerStation_DataToJson_Postfix(PlayerStation __instance, JsonObject data)
    {
        if (__instance == null || data == null) return;
        if (CustomOutpostRegistry.TryGet(__instance.stationType, out var def))
        {
            data["stationType"] = def.VanillaSaveFallback.ToString();
            data[CustomOutpostRegistry.SaveJsonKey] = def.Id;
            def.WriteCustomData(__instance, data);
        }
    }

    [HarmonyPatch(typeof(PlayerStation), nameof(PlayerStation.LoadFromJson))]
    [HarmonyPostfix]
    private static void PlayerStation_LoadFromJson_Postfix(PlayerStation __instance, JsonObject data)
    {
        if (__instance == null || data == null) return;
        if (!data.ContainsKey(CustomOutpostRegistry.SaveJsonKey)) return;

        string id = data[CustomOutpostRegistry.SaveJsonKey].AsString;
        if (CustomOutpostRegistry.TryGetById(id, out var def))
        {
            __instance.stationType = def.StationType;
            def.ReadCustomData(__instance, data);
        }
        else
        {
            Plugin.Log?.LogWarning($"Unknown customOutpostType '{id}' on station '{__instance.name}'; keeping fallback '{__instance.stationType}'.");
        }
    }

    [HarmonyPatch(typeof(PendingStationConstruction), nameof(PendingStationConstruction.ToJson))]
    [HarmonyPostfix]
    private static void PendingStationConstruction_ToJson_Postfix(PendingStationConstruction __instance, ref JsonValue __result)
    {
        if (__instance == null || !__result.IsJsonObject) return;
        if (CustomOutpostRegistry.TryGet(__instance.stationType, out var def))
        {
            JsonObject obj = __result.AsJsonObject;
            obj["stationType"] = def.VanillaSaveFallback.ToString();
            obj[CustomOutpostRegistry.SaveJsonKey] = def.Id;
        }
    }

    [HarmonyPatch(typeof(PendingStationConstruction), nameof(PendingStationConstruction.FromJson))]
    [HarmonyPostfix]
    private static void PendingStationConstruction_FromJson_Postfix(JsonValue json, ref PendingStationConstruction __result)
    {
        if (__result == null || !json.IsJsonObject) return;
        if (!json[CustomOutpostRegistry.SaveJsonKey].IsString) return;

        string id = json[CustomOutpostRegistry.SaveJsonKey].AsString;
        if (CustomOutpostRegistry.TryGetById(id, out var def))
        {
            __result.stationType = def.StationType;
        }
    }
}
