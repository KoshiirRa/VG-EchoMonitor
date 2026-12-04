using System;
using System.Collections.Generic;
using Behaviour.Managers;
using Behaviour.Util;
using Behaviour.Weapons;
using LightJson;
using Source.Data.Persistable;
using Source.Galaxy;
using Source.Galaxy.POI;
using Source.Player;
using Source.SpaceShip;

namespace EchoEnhanced.CrossSystemAutopilot
{
    public sealed class CrossSystemPoiFinder
    {
        private readonly EchoEnhancedConfig _config;
        private readonly BepInEx.Configuration.ConfigFile _configFile;

        public string LastActivity { get; private set; } = "";
        public string LastTargetPoi { get; private set; } = "";
        public string LastTargetSystem { get; private set; } = "";
        public int LastTargetJumps { get; private set; }

        public CrossSystemPoiFinder(EchoEnhancedConfig config, BepInEx.Configuration.ConfigFile configFile = null)
        {
            _config = config;
            _configFile = configFile;
        }

        public JsonObject GetStatusObject()
        {
            return new JsonObject
            {
                { "enabled", _config.CrossSystemEnabled.Value },
                { "miningEnabled", _config.CrossSystemMiningEnabled.Value },
                { "salvageEnabled", _config.CrossSystemSalvageEnabled.Value },
                { "combatEnabled", _config.CrossSystemCombatEnabled.Value },
                { "maxJumps", _config.CrossSystemMaxJumps.Value },
                { "sameSectorOnly", _config.CrossSystemSameSectorOnly.Value },
                { "discoveredOnly", _config.CrossSystemDiscoveredOnly.Value },
                { "skipHostileSystems", _config.CrossSystemSkipHostileSystems.Value },
                { "minSystemLevel", _config.CrossSystemMinSystemLevel.Value },
                { "maxSystemLevel", _config.CrossSystemMaxSystemLevel.Value },
                { "maxLevelAboveCurrent", _config.CrossSystemMaxLevelAboveCurrent.Value },
                { "verboseLog", _config.CrossSystemVerboseLog.Value },
                { "lastActivity", LastActivity ?? "" },
                { "lastTargetPoi", LastTargetPoi ?? "" },
                { "lastTargetSystem", LastTargetSystem ?? "" },
                { "lastTargetJumps", LastTargetJumps }
            };
        }

        public string UpdateConfigJson(string body)
        {
            try
            {
                JsonValue parsed = JsonValue.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
                if (!parsed.IsJsonObject)
                {
                    return new JsonObject { { "ok", false }, { "error", "Expected JSON object." } }.ToString();
                }

                JsonObject obj = parsed.AsJsonObject;
                if (obj.ContainsKey("enabled") && obj["enabled"].IsBoolean)
                    _config.CrossSystemEnabled.Value = obj["enabled"].AsBoolean;
                if (obj.ContainsKey("miningEnabled") && obj["miningEnabled"].IsBoolean)
                    _config.CrossSystemMiningEnabled.Value = obj["miningEnabled"].AsBoolean;
                if (obj.ContainsKey("salvageEnabled") && obj["salvageEnabled"].IsBoolean)
                    _config.CrossSystemSalvageEnabled.Value = obj["salvageEnabled"].AsBoolean;
                if (obj.ContainsKey("combatEnabled") && obj["combatEnabled"].IsBoolean)
                    _config.CrossSystemCombatEnabled.Value = obj["combatEnabled"].AsBoolean;
                if (obj.ContainsKey("maxJumps") && obj["maxJumps"].IsNumber)
                    _config.CrossSystemMaxJumps.Value = Math.Max(0, Math.Min(20, obj["maxJumps"].AsInteger));
                if (obj.ContainsKey("sameSectorOnly") && obj["sameSectorOnly"].IsBoolean)
                    _config.CrossSystemSameSectorOnly.Value = obj["sameSectorOnly"].AsBoolean;
                if (obj.ContainsKey("discoveredOnly") && obj["discoveredOnly"].IsBoolean)
                    _config.CrossSystemDiscoveredOnly.Value = obj["discoveredOnly"].AsBoolean;
                if (obj.ContainsKey("skipHostileSystems") && obj["skipHostileSystems"].IsBoolean)
                    _config.CrossSystemSkipHostileSystems.Value = obj["skipHostileSystems"].AsBoolean;
                if (obj.ContainsKey("minSystemLevel") && obj["minSystemLevel"].IsNumber)
                    _config.CrossSystemMinSystemLevel.Value = Math.Max(0, obj["minSystemLevel"].AsInteger);
                if (obj.ContainsKey("maxSystemLevel") && obj["maxSystemLevel"].IsNumber)
                    _config.CrossSystemMaxSystemLevel.Value = Math.Max(0, obj["maxSystemLevel"].AsInteger);
                if (obj.ContainsKey("maxLevelAboveCurrent") && obj["maxLevelAboveCurrent"].IsNumber)
                    _config.CrossSystemMaxLevelAboveCurrent.Value = Math.Max(0, obj["maxLevelAboveCurrent"].AsInteger);
                if (obj.ContainsKey("verboseLog") && obj["verboseLog"].IsBoolean)
                    _config.CrossSystemVerboseLog.Value = obj["verboseLog"].AsBoolean;

                _configFile?.Save();

                return new JsonObject
                {
                    { "ok", true },
                    { "crossSystem", GetStatusObject() }
                }.ToString();
            }
            catch (Exception ex)
            {
                return new JsonObject { { "ok", false }, { "error", ex.Message } }.ToString();
            }
        }

        public bool IsEnabledForMining() =>
            _config != null
            && _config.Enabled.Value
            && _config.CrossSystemEnabled.Value
            && _config.CrossSystemMiningEnabled.Value
            && _config.CrossSystemMaxJumps.Value > 0
            && GamePlayer.current?.autopilotSettings != null
            && !GamePlayer.current.autopilotSettings.noTravel;

        public bool IsEnabledForSalvage() =>
            _config != null
            && _config.Enabled.Value
            && _config.CrossSystemEnabled.Value
            && _config.CrossSystemSalvageEnabled.Value
            && _config.CrossSystemMaxJumps.Value > 0
            && GamePlayer.current?.autopilotSettings != null
            && !GamePlayer.current.autopilotSettings.noTravel;

        public bool IsEnabledForCombat() =>
            _config != null
            && _config.Enabled.Value
            && _config.CrossSystemEnabled.Value
            && _config.CrossSystemCombatEnabled.Value
            && _config.CrossSystemMaxJumps.Value > 0
            && GamePlayer.current?.autopilotSettings != null
            && !GamePlayer.current.autopilotSettings.noTravel;

        public MapPointOfInterest FindMiningPoi(TargetLayer targetLayer)
        {
            if (!IsEnabledForMining())
            {
                return null;
            }

            foreach (var (system, jumps) in EnumerateCandidateSystems())
            {
                foreach (MapPointOfInterest item in system.allPointsOfInterest)
                {
                    if (item == null || item.hidden || !(item is Mining mining))
                    {
                        continue;
                    }

                    if (!Singleton<TravelManager>.Instance.CanWeTravel(item))
                    {
                        continue;
                    }

                    mining.InitializeAsteroids();
                    if (IsSuitableForMining(item, targetLayer))
                    {
                        LastActivity = "Mining";
                        LastTargetPoi = item.name;
                        LastTargetSystem = system.name;
                        LastTargetJumps = jumps;
                        Plugin.Log?.LogInfo(
                            $"[CrossSystem] Found Mining POI '{item.name}' in '{system.name}' (Lv.{system.level}, {jumps} jump{(jumps == 1 ? "" : "s")}, layer={targetLayer}).");
                        return item;
                    }
                }
            }

            if (_config.CrossSystemVerboseLog.Value)
            {
                Plugin.Log?.LogInfo($"[CrossSystem] No suitable Mining POI found within {_config.CrossSystemMaxJumps.Value} jumps (layer={targetLayer}).");
            }

            return null;
        }

        public MapPointOfInterest FindSalvagePoi(TargetLayer targetLayer)
        {
            if (!IsEnabledForSalvage())
            {
                return null;
            }

            foreach (var (system, jumps) in EnumerateCandidateSystems())
            {
                foreach (MapPointOfInterest item in system.allPointsOfInterest)
                {
                    if (item == null || item.hidden || !(item is Salvage))
                    {
                        continue;
                    }

                    if (!Singleton<TravelManager>.Instance.CanWeTravel(item))
                    {
                        continue;
                    }

                    if (IsSuitableForSalvage(item, targetLayer))
                    {
                        LastActivity = "Salvage";
                        LastTargetPoi = item.name;
                        LastTargetSystem = system.name;
                        LastTargetJumps = jumps;
                        Plugin.Log?.LogInfo(
                            $"[CrossSystem] Found Salvage POI '{item.name}' in '{system.name}' (Lv.{system.level}, {jumps} jump{(jumps == 1 ? "" : "s")}, layer={targetLayer}).");
                        return item;
                    }
                }
            }

            if (_config.CrossSystemVerboseLog.Value)
            {
                Plugin.Log?.LogInfo($"[CrossSystem] No suitable Salvage POI found within {_config.CrossSystemMaxJumps.Value} jumps (layer={targetLayer}).");
            }

            return null;
        }

        public MapPointOfInterest FindCombatPoi()
        {
            if (!IsEnabledForCombat())
            {
                return null;
            }

            foreach (var (system, jumps) in EnumerateCandidateSystems())
            {
                foreach (MapPointOfInterest item in system.allPointsOfInterest)
                {
                    if (item == null || item.hidden || !(item is Combat))
                    {
                        continue;
                    }

                    if (!Singleton<TravelManager>.Instance.CanWeTravel(item))
                    {
                        continue;
                    }

                    if (IsSuitableForCombat(item))
                    {
                        LastActivity = "Combat";
                        LastTargetPoi = item.name;
                        LastTargetSystem = system.name;
                        LastTargetJumps = jumps;
                        Plugin.Log?.LogInfo(
                            $"[CrossSystem] Found Combat POI '{item.name}' in '{system.name}' (Lv.{system.level}, {jumps} jump{(jumps == 1 ? "" : "s")}).");
                        return item;
                    }
                }
            }

            if (_config.CrossSystemVerboseLog.Value)
            {
                Plugin.Log?.LogInfo($"[CrossSystem] No suitable Combat POI found within {_config.CrossSystemMaxJumps.Value} jumps.");
            }

            return null;
        }

        private IEnumerable<(SystemMapData system, int jumps)> EnumerateCandidateSystems()
        {
            SystemMapData start = SystemMapData.current;
            if (start == null)
            {
                yield break;
            }

            int maxJumps = _config.CrossSystemMaxJumps.Value;
            if (maxJumps <= 0)
            {
                yield break;
            }

            var visited = new HashSet<SystemMapData> { start };
            var queue = new Queue<(SystemMapData system, int depth)>();
            queue.Enqueue((start, 0));

            while (queue.Count > 0)
            {
                var (current, depth) = queue.Dequeue();

                if (depth > 0 && PassesSystemFilters(start, current))
                {
                    yield return (current, depth);
                }

                if (depth >= maxJumps)
                {
                    continue;
                }

                foreach (JumpGate gate in current.GetJumpGateList())
                {
                    if (gate == null || !gate.canUseJumpGate || gate.targetSystem == null)
                    {
                        continue;
                    }

                    if (visited.Add(gate.targetSystem))
                    {
                        queue.Enqueue((gate.targetSystem, depth + 1));
                    }
                }
            }
        }

        private bool PassesSystemFilters(SystemMapData origin, SystemMapData candidate)
        {
            if (candidate == null || candidate.pocketSystem)
            {
                return false;
            }

            if (_config.CrossSystemSameSectorOnly.Value && origin.sector != null && candidate.sector != origin.sector)
            {
                if (_config.CrossSystemVerboseLog.Value)
                {
                    Plugin.Log?.LogInfo($"[CrossSystem] Skipping '{candidate.name}': different sector.");
                }
                return false;
            }

            if (_config.CrossSystemDiscoveredOnly.Value && !candidate.isDiscovered)
            {
                if (_config.CrossSystemVerboseLog.Value)
                {
                    Plugin.Log?.LogInfo($"[CrossSystem] Skipping '{candidate.name}': undiscovered.");
                }
                return false;
            }

            if (_config.CrossSystemSkipHostileSystems.Value && candidate.faction != null && candidate.faction.IsEnemy(Faction.player))
            {
                if (_config.CrossSystemVerboseLog.Value)
                {
                    Plugin.Log?.LogInfo($"[CrossSystem] Skipping '{candidate.name}': hostile faction '{candidate.faction.name}'.");
                }
                return false;
            }

            int minLevel = _config.CrossSystemMinSystemLevel.Value;
            if (minLevel > 0 && candidate.level < minLevel)
            {
                if (_config.CrossSystemVerboseLog.Value)
                {
                    Plugin.Log?.LogInfo($"[CrossSystem] Skipping '{candidate.name}': Lv.{candidate.level} < MinSystemLevel {minLevel}.");
                }
                return false;
            }

            int maxLevel = _config.CrossSystemMaxSystemLevel.Value;
            if (maxLevel > 0 && candidate.level > maxLevel)
            {
                if (_config.CrossSystemVerboseLog.Value)
                {
                    Plugin.Log?.LogInfo($"[CrossSystem] Skipping '{candidate.name}': Lv.{candidate.level} > MaxSystemLevel {maxLevel}.");
                }
                return false;
            }

            int maxAbove = _config.CrossSystemMaxLevelAboveCurrent.Value;
            if (maxAbove > 0 && candidate.level > origin.level + maxAbove)
            {
                if (_config.CrossSystemVerboseLog.Value)
                {
                    Plugin.Log?.LogInfo($"[CrossSystem] Skipping '{candidate.name}': Lv.{candidate.level} > origin Lv.{origin.level} + {maxAbove}.");
                }
                return false;
            }

            return true;
        }

        private static bool IsSuitableForMining(MapPointOfInterest poi, TargetLayer targetLayer)
        {
            foreach (PersistableData persistable in poi.GetPersistables())
            {
                if (persistable is AsteroidData asteroidData)
                {
                    if (targetLayer == TargetLayer.Surface && asteroidData.surfaceAmount > 0)
                    {
                        return true;
                    }

                    if (targetLayer == TargetLayer.Core && asteroidData.innerCoreAmount > 0)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool IsSuitableForSalvage(MapPointOfInterest poi, TargetLayer targetLayer)
        {
            foreach (PersistableData persistable in poi.GetPersistables())
            {
                if (persistable is SalvageData salvageData &&
                    (salvageData.HasItems()
                     || (salvageData.HasScrap() && targetLayer == TargetLayer.Surface)
                     || (salvageData.HasStructuralContent() && targetLayer == TargetLayer.Core)))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsSuitableForCombat(MapPointOfInterest poi)
        {
            foreach (var unit in poi.GetUnits())
            {
                if (!(unit is SpaceShipData shipData && shipData.isBoardable) && unit.IsPlayerEnemy())
                {
                    return true;
                }
            }

            return false;
        }
    }
}
