using System;
using System.Collections.Generic;
using LightJson;
using Source.Galaxy.Trade;

namespace EchoEnhanced.GlobalDepots
{
    public enum GlobalDepotSourceScope
    {
        OutsideDestinationNetwork = 0,
        NpcStationsOnly = 1,
        SpecificSources = 2,
        AllUsableStations = 3
    }

    public sealed class GlobalDepotRule
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 10);
        public string Name { get; set; } = "New Global Depot Rule";
        public bool Enabled { get; set; } = true;

        public string DestinationStationGuid { get; set; } = string.Empty;
        public string DestinationStationName { get; set; } = string.Empty;

        public GlobalDepotSourceScope SourceScope { get; set; } = GlobalDepotSourceScope.OutsideDestinationNetwork;
        public List<string> SourceSectorGuids { get; set; } = new List<string>();
        public List<string> SourceStationGuids { get; set; } = new List<string>();
        public List<string> ExcludedStationGuids { get; set; } = new List<string>();

        public List<string> ItemIds { get; set; } = new List<string>();
        public List<string> Groups { get; set; } = new List<string>();
        public List<string> ExcludedItemIds { get; set; } = new List<string>();
        public List<string> ExcludedGroups { get; set; } = new List<string>();

        public int IntervalMinutes { get; set; } = 60;
        public int MinItemCount { get; set; } = 1;
        public float MinVolumeM3 { get; set; } = 0f;
        public int ReserveAtSource { get; set; } = 0;
        public float DestMaxFillPct { get; set; } = 85f;
        public int DestTargetCap { get; set; } = 0;
        public int MaxJumps { get; set; } = 0;
        public float MaxFeePerRoute { get; set; } = 0f;
        public bool FastTransit { get; set; } = false;

        // Runtime scheduling state (not persisted to JSON)
        public DateTime LastRunUtc { get; set; } = DateTime.MinValue;
        public DateTime NextRunUtc { get; set; } = DateTime.MinValue;
        public int LastDispatchedRoutes { get; set; }
        public int LastDispatchedItems { get; set; }
        public long LastTotalFee { get; set; }
        public string LastSummary { get; set; } = string.Empty;

        public List<CargoMaterialGroup> ParseGroups(List<string> raw)
        {
            var result = new List<CargoMaterialGroup>();
            if (raw == null) return result;
            foreach (var s in raw)
            {
                if (!string.IsNullOrWhiteSpace(s) && Enum.TryParse<CargoMaterialGroup>(s.Trim(), true, out var g))
                {
                    if (!result.Contains(g)) result.Add(g);
                }
            }
            return result;
        }

        public JsonObject ToJson(bool includeRuntime = false)
        {
            var obj = new JsonObject
            {
                { "id", Id ?? string.Empty },
                { "name", Name ?? string.Empty },
                { "enabled", Enabled },
                { "destinationStationGuid", DestinationStationGuid ?? string.Empty },
                { "destinationStationName", DestinationStationName ?? string.Empty },
                { "sourceScope", SourceScope.ToString() },
                { "sourceSectorGuids", ToJsonArray(SourceSectorGuids) },
                { "sourceStationGuids", ToJsonArray(SourceStationGuids) },
                { "excludedStationGuids", ToJsonArray(ExcludedStationGuids) },
                { "itemIds", ToJsonArray(ItemIds) },
                { "groups", ToJsonArray(Groups) },
                { "excludedItemIds", ToJsonArray(ExcludedItemIds) },
                { "excludedGroups", ToJsonArray(ExcludedGroups) },
                { "intervalMinutes", IntervalMinutes },
                { "minItemCount", MinItemCount },
                { "minVolumeM3", Math.Round(MinVolumeM3, 2) },
                { "reserveAtSource", ReserveAtSource },
                { "destMaxFillPct", Math.Round(DestMaxFillPct, 1) },
                { "destTargetCap", DestTargetCap },
                { "maxJumps", MaxJumps },
                { "maxFeePerRoute", Math.Round(MaxFeePerRoute, 0) },
                { "fastTransit", FastTransit }
            };

            if (includeRuntime)
            {
                obj.Add("lastRunUtc", LastRunUtc == DateTime.MinValue ? string.Empty : LastRunUtc.ToString("o"));
                obj.Add("nextRunUtc", NextRunUtc == DateTime.MinValue ? string.Empty : NextRunUtc.ToString("o"));
                obj.Add("lastDispatchedRoutes", LastDispatchedRoutes);
                obj.Add("lastDispatchedItems", LastDispatchedItems);
                obj.Add("lastTotalFee", LastTotalFee);
                obj.Add("lastSummary", LastSummary ?? string.Empty);
            }

            return obj;
        }

        public static GlobalDepotRule FromJson(JsonValue val)
        {
            if (!val.IsJsonObject) return null;
            var obj = val.AsJsonObject;

            var rule = new GlobalDepotRule
            {
                Id = ReadStr(obj, "id", Guid.NewGuid().ToString("N").Substring(0, 10)),
                Name = ReadStr(obj, "name", "Unnamed Rule"),
                Enabled = !obj["enabled"].IsBoolean || obj["enabled"].AsBoolean,
                DestinationStationGuid = ReadStr(obj, "destinationStationGuid", string.Empty),
                DestinationStationName = ReadStr(obj, "destinationStationName", string.Empty),
                SourceSectorGuids = ReadStrList(obj["sourceSectorGuids"]),
                SourceStationGuids = ReadStrList(obj["sourceStationGuids"]),
                ExcludedStationGuids = ReadStrList(obj["excludedStationGuids"]),
                ItemIds = ReadStrList(obj["itemIds"]),
                Groups = ReadStrList(obj["groups"]),
                ExcludedItemIds = ReadStrList(obj["excludedItemIds"]),
                ExcludedGroups = ReadStrList(obj["excludedGroups"]),
                IntervalMinutes = ClampInterval(ReadInt(obj, "intervalMinutes", 60)),
                MinItemCount = Math.Max(0, ReadInt(obj, "minItemCount", 1)),
                MinVolumeM3 = Math.Max(0f, ReadFloat(obj, "minVolumeM3", 0f)),
                ReserveAtSource = Math.Max(0, ReadInt(obj, "reserveAtSource", 0)),
                DestMaxFillPct = ClampPct(ReadFloat(obj, "destMaxFillPct", 85f)),
                DestTargetCap = Math.Max(0, ReadInt(obj, "destTargetCap", 0)),
                MaxJumps = Math.Max(0, Math.Min(200, ReadInt(obj, "maxJumps", 0))),
                MaxFeePerRoute = Math.Max(0f, ReadFloat(obj, "maxFeePerRoute", 0f)),
                FastTransit = obj["fastTransit"].IsBoolean && obj["fastTransit"].AsBoolean
            };

            string scopeStr = ReadStr(obj, "sourceScope", GlobalDepotSourceScope.OutsideDestinationNetwork.ToString());
            if (Enum.TryParse<GlobalDepotSourceScope>(scopeStr, true, out var scope))
            {
                rule.SourceScope = scope;
            }

            if (string.IsNullOrWhiteSpace(rule.Id))
            {
                rule.Id = Guid.NewGuid().ToString("N").Substring(0, 10);
            }

            return rule;
        }

        private static int ClampInterval(int minutes)
        {
            if (minutes <= 0) return 0; // Manual only
            return Math.Max(5, Math.Min(10080, minutes));
        }

        private static float ClampPct(float pct)
        {
            if (pct <= 0f) return 85f;
            return Math.Max(1f, Math.Min(100f, pct));
        }

        private static string ReadStr(JsonObject obj, string key, string fallback)
        {
            return obj[key].IsString ? obj[key].AsString.Trim() : fallback;
        }

        private static int ReadInt(JsonObject obj, string key, int fallback)
        {
            if (obj[key].IsInteger) return obj[key].AsInteger;
            if (obj[key].IsNumber) return (int)Math.Round(obj[key].AsNumber);
            return fallback;
        }

        private static float ReadFloat(JsonObject obj, string key, float fallback)
        {
            if (obj[key].IsNumber) return (float)obj[key].AsNumber;
            return fallback;
        }

        private static List<string> ReadStrList(JsonValue val)
        {
            var list = new List<string>();
            if (!val.IsJsonArray) return list;
            foreach (var item in val.AsJsonArray)
            {
                if (item.IsString)
                {
                    string s = item.AsString.Trim();
                    if (!string.IsNullOrEmpty(s) && !list.Contains(s))
                    {
                        list.Add(s);
                    }
                }
            }
            return list;
        }

        private static JsonArray ToJsonArray(List<string> list)
        {
            var arr = new JsonArray();
            if (list == null) return arr;
            foreach (var s in list)
            {
                if (!string.IsNullOrEmpty(s)) arr.Add(s);
            }
            return arr;
        }
    }
}
