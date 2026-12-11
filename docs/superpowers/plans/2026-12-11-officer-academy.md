# Officer Academy Outpost Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implement the Officer Academy Outpost (`PlayerStationType` 101) inside `mods/CustomOutposts/` with cap expansion, passive bench training, officer headhunting, timed retraining + reserve Ship Captain implant upgrades, native `StationOptionsWindow` sub-tabbed UI, and read-only EchoMonitor **Empire & Refining** Web UI visibility.

**Architecture:** Extend `CustomOutpostDefinition` with virtual JSON persistence hooks (`WriteCustomData`/`ReadCustomData`) so per-station `AcademyState` serializes cleanly under `"academyData"` alongside `"customOutpostType": "academy"` and vanilla `"stationType": "ConstructionYard"`. Split domain logic into focused services under `mods/CustomOutposts/Academy/` (service/caps, training, headhunting, retraining/implants, telemetry bridge), wire Harmony patches in `OfficerAcademyPatches.cs`, render a 4-subtab `OfficerAcademyOperationsSection` inside `StationOptionsWindow.operationsAnchor`, and expose a reflection-friendly snapshot bridge that `EchoMonitor` reads without a compile-time dependency.

**Tech Stack:** C# / `.NET Standard 2.1`, BepInEx 5, HarmonyX (`HarmonyLib`), Unity 6 (`6000.4.7f1`) UI / TextMeshPro, `LightJson`, EchoMonitor embedded HTTP/HTML/JS UI, builds offloaded to `dev-vm` (`marty@10.42.42.54`, `/home/marty/projects/vanguard-galaxy/`).

**Spec:** `docs/superpowers/specs/2026-12-11-officer-academy-design.md`

## Global Constraints

- **Vanilla-safe save persistence:** Every Officer Academy writes `"stationType": "ConstructionYard"`, `"customOutpostType": "academy"`, and `"academyData": { ... }` inside `PlayerStation.DataToJson`; uninstalling the mod must never break `Enum.Parse<PlayerStationType>` or corrupt `OfficerData` (`rarity`, `skillNodes`, `captainNodes`, `level`, `experience`).
- **Read-only Steam directory:** Never modify files in `c:\Program Files (x86)\Steam\steamapps\common\Vanguard Galaxy` during implementation unless explicitly asked to deploy.
- **Implant preservation:** Ship Captain rarity upgrades (T4 up to `Exotic`, T5 up to `Legendary`) MUST consume 1× vanilla implant (`OfficerUpgradeEnhanced`, `OfficerUpgradeHighGrade`, `OfficerUpgradeExotic`, `OfficerUpgradeLegendary`) via `GamePlayer.current.ConsumeAvailableItems`.
- **Unassigned / reserve enforcement:** Bench training, retraining jobs, and Ship Captain implant upgrades require unassigned regular officers (`GetOfficerShip(o) == null`) or reserve Ship Captains (`ShipCaptains.IsInPool(player, o)`). External ship assignment auto-unenrolls / auto-cancels safely.
- **Raid pause & soft-cap grandfathering:** Raided Academies contribute `0` caps, pause training/tuition/headhunting/retraining, and block new jobs/upgrades. Losing or raiding an Academy never deletes officers or captains.
- **Loose EchoMonitor coupling:** `EchoMonitor` must NOT add a project/DLL reference to `CustomOutposts`; discover `OfficerAcademyTelemetryBridge` reflectively at runtime.
- **Build offloading & LF line endings:** Enforce LF (`\n`) on all new/edited files; sync to `dev-vm` and build with `dotnet build -c Release -p:GameManagedDir=/home/marty/projects/vanguard-galaxy/Managed`.

## Review Focus

1. **Autopilot XP penalty during bench training:** `AbstractPersonnelData.GiveExperience(float exp)` halves XP when `GamePlayer.current.autoPlay` is active; bench training MUST bypass `ApplyAutopilotExperiencePenalty` and clamp XP at `maxTrainLevel` so ECHO autopilot does not silently halve bench XP or overshoot the cap.
2. **External ship assignment while enrolled or retraining:** If the player assigns an enrolled trainee or retraining officer to a ship from the vanilla Ship/Officers menu, the next tick (and UI refresh) MUST auto-unenroll or cancel the job without deleting the officer or corrupting ship stats.
3. **Deterministic `ShipCaptainRoll.Roll` seed trap:** Vanilla `ShipCaptainRoll.Roll` seeds deterministically from `(officer.guid, tree, variant)`. Captain Tree Retraining MUST roll non-deterministically via `SeededRandom.Global` and write directly to the private `captainNodes` field so same-tree or repeated retrains produce genuinely fresh builds.
4. **Ship Captain implant upgrade node preservation & duplicates:** Appending delta slots for `ShipCaptainRoll.ShapeFor(newRarity)` MUST seed `pools.taken` with existing `captainNodes` (preventing duplicate nodes), handle `Regular` vs. `Drones` pools, and top up ranks to `ShipCaptainTree.TreeRanks(newRarity)`.
5. **Save-reload state isolation & stale GUIDs:** Loading a different save (or reloading the same save) MUST clear or replace stale `AcademyState` entries in memory, and `ReadCustomData` MUST tolerate missing/null/malformed `"academyData"` fields and dead officer GUIDs without throwing.

---

## File Structure

| File | Responsibility |
| :--- | :--- |
| `mods/CustomOutposts/Core/CustomOutpostDefinition.cs` | Add virtual `WriteCustomData` / `ReadCustomData` hooks. |
| `mods/CustomOutposts/Patches/CustomOutpostSavePatches.cs` | Invoke `WriteCustomData` / `ReadCustomData` in `DataToJson` / `LoadFromJson`. |
| `mods/CustomOutposts/Academy/OfficerAcademyConfig.cs` | BepInEx config entries for all T1–T5 Officer Academy tables, caps, costs, intervals, and reserves. |
| `mods/CustomOutposts/Academy/AcademyState.cs` | Per-station runtime state (`TrainingOfficerGuids`, headhunting fields, `RetrainingJobState`) + JSON serialization. |
| `mods/CustomOutposts/Academy/OfficerAcademyService.cs` | Station state registry, active/raided checks, empire-wide cap & promo-discount aggregation, sector/empire placement counts, save/cleanup lifecycle. |
| `mods/CustomOutposts/Academy/OfficerAcademyDefinition.cs` | `CustomOutpostDefinition` for enum `101` (`"academy"`), placement refusals, tier preview rows, tooltips, status, and save hooks. |
| `mods/CustomOutposts/Academy/AcademyTrainingService.cs` | Passive bench training enrollment, cross-Academy exclusivity, level clamping, tuition upkeep & credit reserve pause, autopilot-free XP grant. |
| `mods/CustomOutposts/Academy/AcademyHeadhuntService.cs` | Periodic candidate scouting, Profession Focus (T2+), tier-scaled rarity rolls, `HireCandidate`, paid `ScoutNow` with cooldown. |
| `mods/CustomOutposts/Academy/AcademyRetrainingService.cs` | Timed `SkillReroll` (T2+) & non-deterministic `CaptainTreeRetrain` (T3+), cancellation, and T4/T5 reserve Ship Captain implant upgrades preserving existing `captainNodes`. |
| `mods/CustomOutposts/Academy/OfficerAcademyTelemetryBridge.cs` | Static reflection-friendly snapshot API consumed optionally by `EchoMonitor`. |
| `mods/CustomOutposts/Patches/OfficerAcademyPatches.cs` | Harmony patches for officer/captain caps, roster UI text, promote cost discount, `PlayerStation.UpdateJobs` tick, and autopilot XP penalty bypass. |
| `mods/CustomOutposts/UI/OfficerAcademyOperationsSection.cs` | Native 4-subtab `StationOperationsSection` (**Overview**, **Training**, **Headhunting**, **Retraining & Implants**). |
| `mods/CustomOutposts/Patches/CustomOutpostUiPatches.cs` | Attach `OfficerAcademyOperationsSection` in `StationOptionsWindow.Awake` and add Academy summary to `StationRateText.Build`. |
| `mods/CustomOutposts/Plugin.cs` | Instantiate `OfficerAcademyConfig` + `OfficerAcademyDefinition` and register in `CustomOutpostRegistry`. |
| `mods/EchoMonitor/Models.cs` | Add `AcademySummaryInfo` on `EmpireStatus` (optional empire-level cap/discount summary). |
| `mods/EchoMonitor/TelemetryCollector.cs` | Detect `stationType == 101`, reflectively read `OfficerAcademyTelemetryBridge`, populate outpost jobs and `EmpireStatus.AcademySummary`. |
| `mods/EchoMonitor/ui/app.js` & `mods/EchoMonitor/ui/index.html` | Render empire-level Officer Academy cap summary chip in **Empire & Refining** tab when ≥ 1 Academy exists. |

---

### Task 1: Framework Custom JSON Hooks, Academy Config & State Model

**Files:**
- Modify: `mods/CustomOutposts/Core/CustomOutpostDefinition.cs:105-126`
- Modify: `mods/CustomOutposts/Patches/CustomOutpostSavePatches.cs:18-47`
- Create: `mods/CustomOutposts/Academy/OfficerAcademyConfig.cs`
- Create: `mods/CustomOutposts/Academy/AcademyState.cs`

**Interfaces:**
- Consumes: `CustomOutpostDefinition`, `CustomOutpostRegistry`, `LightJson.JsonObject`, `Source.Personnel.OfficerData` (`ToJson`, `FromJson`), `Behaviour.Crew.Profession`, `Source.Personnel.ShipCaptainTreeType`, `Source.Personnel.ShipCaptainVariant`.
- Produces:
  - `CustomOutpostDefinition.WriteCustomData(PlayerStation station, JsonObject data)` (virtual)
  - `CustomOutpostDefinition.ReadCustomData(PlayerStation station, JsonObject data)` (virtual)
  - `OfficerAcademyConfig` with tier lookup methods: `GetOfficerCapBonus(int tier)`, `GetCaptainCapBonus(int tier)`, `GetTrainingSlots(int tier)`, `GetTrainingXpPerMin(int tier)`, `GetHeadhuntSlots(int tier)`, `GetPromoteDiscount(int tier)`, `GetStorageM3(int tier)`, `GetScoutNowCost(int tier)`, `GetRarityWeights(int tier)`
  - `AcademyState` + `RetrainingJobState` + `RetrainingJobKind` (`SkillReroll`, `CaptainTreeRetrain`) with `ToJson()` / `FromJson(JsonValue)`.

- [ ] **Step 1: Add `WriteCustomData` and `ReadCustomData` virtual hooks to `CustomOutpostDefinition.cs` and wire into `CustomOutpostSavePatches.cs`**
  - Add `using LightJson;` to `CustomOutpostDefinition.cs` and define:
    - `public virtual void WriteCustomData(PlayerStation station, JsonObject data) { }`
    - `public virtual void ReadCustomData(PlayerStation station, JsonObject data) { }`
  - In `CustomOutpostSavePatches.PlayerStation_DataToJson_Postfix`, call `def.WriteCustomData(__instance, data);` after setting `SaveJsonKey`.
  - In `CustomOutpostSavePatches.PlayerStation_LoadFromJson_Postfix`, call `def.ReadCustomData(__instance, data);` after restoring `__instance.stationType`.

- [ ] **Step 2: Implement `OfficerAcademyConfig` in `mods/CustomOutposts/Academy/OfficerAcademyConfig.cs`**
  - Bind BepInEx `ConfigFile` entries under section `"OfficerAcademy"` matching the exact spec defaults:
    - `MaxAcademiesPerSector = 1`, `MaxAcademiesEmpireWide = 3` (`0` = unlimited)
    - `OfficerCapByTier = "25,50,75,100,150"`, `CaptainCapByTier = "1,2,3,4,6"`
    - `TrainingSlotsByTier = "2,4,6,8,12"`, `TrainingXpPerMinByTier = "40,80,140,220,340"`
    - `TrainingLevelOffset = 0`, `TuitionCreditsPerMinPerTrainee = 120`, `MinCreditReserveForTuition = 50000`
    - `HeadhuntSlotsByTier = "2,3,4,5,6"`, `HeadhuntRefreshSeconds = 900f`, `ScoutNowCooldownSeconds = 180f`, `ScoutNowCostByTier = "5000,10000,20000,35000,50000"`
    - `PromoteDiscountByTier = "0.10,0.20,0.30,0.40,0.50"`
    - `SkillRetrainCostMultiplier = 0.5f`, `SkillRetrainDurationSeconds = 300f`
    - `CaptainRetrainCostMultiplier = 0.75f`, `CaptainRetrainDurationSeconds = 450f`
    - `MinTierCaptainUpgradeExotic = 4`, `MinTierCaptainUpgradeLegendary = 5`
    - `StorageM3ByTier = "25000,50000,75000,100000,150000"`
  - Parse CSV tier strings defensively (clamp tier `1..5`, fall back to defaults on malformed user config).

- [ ] **Step 3: Implement `AcademyState` in `mods/CustomOutposts/Academy/AcademyState.cs`**
  - Fields: `List<string> TrainingOfficerGuids`, `float TuitionCreditAccumulator`, `bool TrainingPausedLowCredits`, `Profession HeadhuntFocus`, `float NextHeadhuntRefreshSeconds`, `float ScoutNowCooldownSeconds`, `List<OfficerData> Candidates`, `RetrainingJobState ActiveRetrainingJob`.
  - `ToJson()` writes `"trainingGuids"`, `"headhuntFocus"`, `"nextHeadhuntRefresh"`, `"scoutNowCooldown"`, `"candidates"` (via `OfficerData.ToJson()`), and `"retrainingJob"` (when non-null).
  - `FromJson(JsonValue json)` safely parses missing/null/malformed fields without throwing and skips null candidate entries (covers Review Focus #5).

- [ ] **Step 4: Sync to `dev-vm` and build `CustomOutposts`**
  - Run: `scp` / `rsync` to `/home/marty/projects/vanguard-galaxy/mods/CustomOutposts` and `ssh marty@10.42.42.54 "cd /home/marty/projects/vanguard-galaxy/mods/CustomOutposts && dotnet build -c Release -p:GameManagedDir=/home/marty/projects/vanguard-galaxy/Managed"`
  - Expected: `Build succeeded. 0 Error(s)`.

---

### Task 2: Academy Service Core, Outpost Definition & Cap/Promotion Patches

**Files:**
- Create: `mods/CustomOutposts/Academy/OfficerAcademyService.cs`
- Create: `mods/CustomOutposts/Academy/OfficerAcademyDefinition.cs`
- Create: `mods/CustomOutposts/Patches/OfficerAcademyPatches.cs`
- Modify: `mods/CustomOutposts/Plugin.cs:10-35`

**Interfaces:**
- Consumes: `OfficerAcademyConfig`, `AcademyState`, `CustomOutpostDefinition`, `CustomOutpostRegistry`, `DepotOutpostService.IsRaided(PlayerStation)` (or shared `IsRaided` helper).
- Produces:
  - `OfficerAcademyService.TypeId = "academy"`, `OfficerAcademyService.StationType = (PlayerStationType)101`
  - `OfficerAcademyService.IsAcademy(PlayerStation)`, `IsActiveAcademy(PlayerStation)`, `GetOrCreateState(PlayerStation)`, `RemoveState(string stationGuid)`, `ClearAllStates()`
  - `OfficerAcademyService.GetEffectiveMaxOfficers(GamePlayer)`, `GetEffectiveMaxCaptains(GamePlayer)`, `GetBestCaptainPromoteDiscount()`, `CountAcademiesInSector(SectorMapData)`, `CountAcademiesEmpireWide()`
  - `OfficerAcademyDefinition` registered in `Plugin.Awake()`.

- [ ] **Step 1: Implement `OfficerAcademyService.cs`**
  - Maintain `Dictionary<string, AcademyState> StatesByStationGuid` (keyed by `station.guid`).
  - `IsActiveAcademy(PlayerStation st)`: `st != null && st.stationType == StationType && !IsRaided(st)`.
  - `GetEffectiveMaxOfficers(GamePlayer player)`: `200 + sum(Plugin.AcademyConfig.GetOfficerCapBonus(st.tier))` for all active owned Academies.
  - `GetEffectiveMaxCaptains(GamePlayer player)`: returns `ShipCaptains.IsUnlocked(player) ? baseMax + sum(Plugin.AcademyConfig.GetCaptainCapBonus(st.tier)) : 0` (helper `GetCaptainCapBonus()` used by Harmony postfix).
  - `GetBestCaptainPromoteDiscount()`: max `Plugin.AcademyConfig.GetPromoteDiscount(st.tier)` across active owned Academies (`0f` if none).
  - `CountAcademiesInSector(SectorMapData sector)` and `CountAcademiesEmpireWide()` count both `PlayerStation.GetAllOwned()` and `GamePlayer.current?.pendingStationConstructions`.
  - Hook `GamePlayer` load / new-game transition (or clear states when `PlayerStation.LoadFromJson` detects a new `GamePlayer` instance) so stale state from a previous save never leaks across save loads (covers Review Focus #5).

- [ ] **Step 2: Implement `OfficerAcademyDefinition.cs`**
  - `Id => "academy"`, `StationType => (PlayerStationType)101`, `VanillaSaveFallback => PlayerStationType.ConstructionYard`, `IconFallbackType => PlayerStationType.Recruitment`, `SignaturePart => "Computing Unit"`, `DisplayName => "Officer Academy"`, `BuildTitle => "Officer Academy"`, `AccentColor => new Color(0.45f, 0.78f, 1f, 1f)` (or `ColorHelper.lightBlue` if available).
  - `GetPlacementRefusal(SystemMapData system)`: enforce `MaxAcademiesPerSector` (default 1) and `MaxAcademiesEmpireWide` (default 3, 0 = unlimited).
  - `AddTierChangeRows`: show Officer Cap Bonus, Captain Cap Bonus, Bench Training Slots, Headhunt Slots, Captain Promo Discount, and Tier Service Unlock summary.
  - `AddTooltipRows`: show Status, Cap Contribution (`+X Officers / +Y Captains`), Bench Training (`used/max`), and Active Retraining Job if any.
  - `EvaluateStatus`: `Raided` → `Upgrading` → `Working` (if training count > 0, active retraining job, or headhunting timer active) → `Idle`.
  - `WriteCustomData` / `ReadCustomData`: serialize/deserialize `"academyData"` via `OfficerAcademyService`.
  - `OnStationRemoved`: call `OfficerAcademyService.RemoveState(station.guid)`.

- [ ] **Step 3: Implement `OfficerAcademyPatches.cs` (Caps, Roster UI, Promo Discount & Save Reset)**
  - `[HarmonyPatch(typeof(GamePlayer), nameof(GamePlayer.IsOfficerRosterFull), MethodType.Getter)]` postfix: `__result = __instance.officers.Count >= OfficerAcademyService.GetEffectiveMaxOfficers(__instance);`
  - `[HarmonyPatch(typeof(OfficerRosterLimit), nameof(OfficerRosterLimit.CheckRoomOrNotify))]` prefix: if `GamePlayer.current.IsOfficerRosterFull`, show `@OfficerRosterFull` with `GameMath.FormatNumber(OfficerAcademyService.GetEffectiveMaxOfficers(GamePlayer.current))` and return `false`.
  - `[HarmonyPatch(typeof(OfficerPanelBase), "UpdateRosterCount")]` postfix: update `rosterCountLabel.text` with dynamic effective max and `rosterCountLabel.color`.
  - `[HarmonyPatch(typeof(ShipCaptains), nameof(ShipCaptains.MaxCaptains))]` postfix: if `__result > 0`, add `OfficerAcademyService.GetTotalCaptainCapBonus()`.
  - `[HarmonyPatch(typeof(ShipCaptains), nameof(ShipCaptains.PromoteCost))]` postfix: apply `Math.Max(1L, (long)Math.Round(__result * (1f - OfficerAcademyService.GetBestCaptainPromoteDiscount())))`.
  - `[HarmonyPatch(typeof(PlayerStation), "UpdateJobs")]` postfix: when `OfficerAcademyService.IsAcademy(__instance)`, dispatch to training/headhunting/retraining tick helpers (no-op stubs wired in Tasks 3–5).

- [ ] **Step 4: Register `OfficerAcademyDefinition` in `Plugin.cs` and verify build on `dev-vm`**
  - Add `internal static OfficerAcademyConfig AcademyConfig` and `internal static OfficerAcademyDefinition AcademyDefinition` to `Plugin.cs` and call `CustomOutpostRegistry.Register(AcademyDefinition);`.
  - Build on `dev-vm`: `Expected: Build succeeded. 0 Error(s)`.

---

### Task 3: Passive Bench Training Engine

**Files:**
- Create: `mods/CustomOutposts/Academy/AcademyTrainingService.cs`
- Modify: `mods/CustomOutposts/Patches/OfficerAcademyPatches.cs`

**Interfaces:**
- Consumes: `OfficerAcademyService`, `OfficerAcademyConfig`, `AcademyState`, `GamePlayer.current`, `ShipCaptains.IsInPool`, `AbstractPersonnelData.GiveExperience`.
- Produces:
  - `AcademyTrainingService.GetMaxTrainingLevel(GamePlayer player) -> int`
  - `AcademyTrainingService.CanEnroll(PlayerStation academy, OfficerData officer, out string reason) -> bool`
  - `AcademyTrainingService.Enroll(PlayerStation academy, OfficerData officer, out string error) -> bool`
  - `AcademyTrainingService.Unenroll(PlayerStation academy, string officerGuid) -> bool`
  - `AcademyTrainingService.GetEligibleOfficers(PlayerStation academy) -> List<OfficerData>`
  - `AcademyTrainingService.IsEnrolledAnywhere(string officerGuid) -> bool`
  - `AcademyTrainingService.Tick(PlayerStation academy, float delta)`
  - `internal static bool BypassAutopilotXpPenalty` (used by Harmony prefix on `AbstractPersonnelData.ApplyAutopilotExperiencePenalty`).

- [ ] **Step 1: Implement `AcademyTrainingService.cs`**
  - `GetMaxTrainingLevel(GamePlayer player)`: `Mathf.Clamp((player?.commander?.level ?? 1) - Plugin.AcademyConfig.TrainingLevelOffset.Value, 1, GameMath.maxLevel)`.
  - `CanEnroll`: checks active (not raided), slot capacity `< GetTrainingSlots(academy.tier)`, officer not null, officer unassigned (`player.GetOfficerShip(o) == null` and if `o.isShipCaptain`, `ShipCaptains.IsInPool(player, o)`), not enrolled at any Academy, and not currently in any Academy's `ActiveRetrainingJob`.
  - `Tick(PlayerStation academy, float delta)`:
    - Return immediately if `delta <= 0f` or `!OfficerAcademyService.IsActiveAcademy(academy)`.
    - Prune any GUID in `state.TrainingOfficerGuids` whose officer is missing, assigned to a ship, or in an active retraining job (covers Review Focus #2).
    - Identify trainees with `officer.level < maxTrainLevel`. If none, clear `state.TrainingPausedLowCredits` and return.
    - Compute tuition `Plugin.AcademyConfig.TuitionCreditsPerMinPerTrainee.Value * activeTrainees.Count * (delta / 60f)`.
    - Check credit reserve: if `player.credits - tuition < Plugin.AcademyConfig.MinCreditReserveForTuition.Value`, set `state.TrainingPausedLowCredits = true` and return.
    - Otherwise deduct whole credits from `TuitionCreditAccumulator`, clear `TrainingPausedLowCredits`, and grant `xp = Plugin.AcademyConfig.GetTrainingXpPerMin(academy.tier) * (delta / 60f)` to each active trainee inside a `try { BypassAutopilotXpPenalty = true; ... } finally { BypassAutopilotXpPenalty = false; }` block, clamping XP so the trainee never exceeds `maxTrainLevel` (covers Review Focus #1).
    - Call `CrewData.NotifyOfficerChanged()` once if any trainee leveled up.

- [ ] **Step 2: Wire `AcademyTrainingService.Tick` and `ApplyAutopilotExperiencePenalty` bypass in `OfficerAcademyPatches.cs`**
  - Add `[HarmonyPatch(typeof(AbstractPersonnelData), "ApplyAutopilotExperiencePenalty")]` prefix: if `AcademyTrainingService.BypassAutopilotXpPenalty`, set `__result = exp; return false;`.
  - Call `AcademyTrainingService.Tick(__instance, delta)` in `PlayerStation_UpdateJobs_Postfix`.

- [ ] **Step 3: Build `CustomOutposts` on `dev-vm`**
  - Expected: `Build succeeded. 0 Error(s)`.

---

### Task 4: Officer Headhunting / Talent Pipeline

**Files:**
- Create: `mods/CustomOutposts/Academy/AcademyHeadhuntService.cs`
- Modify: `mods/CustomOutposts/Patches/OfficerAcademyPatches.cs`

**Interfaces:**
- Consumes: `OfficerAcademyService`, `OfficerAcademyConfig`, `AcademyState`, `OfficerData.CreateRandomCrewMember`, `GamePlayer.current`.
- Produces:
  - `AcademyHeadhuntService.Tick(PlayerStation academy, float delta)`
  - `AcademyHeadhuntService.SetFocus(PlayerStation academy, Profession focus) -> bool` (requires `tier >= 2` for non-`None`)
  - `AcademyHeadhuntService.ScoutNow(PlayerStation academy, out string error) -> bool`
  - `AcademyHeadhuntService.HireCandidate(PlayerStation academy, string candidateGuid, out string error) -> bool`
  - `AcademyHeadhuntService.RegenerateCandidates(PlayerStation academy, AcademyState state)`

- [ ] **Step 1: Implement `AcademyHeadhuntService.cs`**
  - `Tick(PlayerStation academy, float delta)`:
    - Skip if `!OfficerAcademyService.IsActiveAcademy(academy)`.
    - Decrement `state.ScoutNowCooldownSeconds` toward `0f`.
    - If `state.Candidates.Count == 0 && state.NextHeadhuntRefreshSeconds <= 0f`, roll initial pool and reset `NextHeadhuntRefreshSeconds = Plugin.AcademyConfig.HeadhuntRefreshSeconds.Value`.
    - Otherwise decrement `state.NextHeadhuntRefreshSeconds`; when `<= 0f`, call `RegenerateCandidates` and reset timer.
  - `RegenerateCandidates`:
    - Roll `Plugin.AcademyConfig.GetHeadhuntSlots(academy.tier)` (`2/3/4/5/6`) candidates using `OfficerData.CreateRandomCrewMember(SeededRandom.Global, rarity, startLevel, profession, academy.system?.faction?.identifier, usedCallsigns, usedFullNames)`.
    - `startLevel`: `40%–60%` of `academy.system?.level ?? 1` (clamped `>= 1`), matching vanilla `PersonnelCenter`.
    - `profession`: if `academy.tier >= 2 && state.HeadhuntFocus != Profession.None`, use `state.HeadhuntFocus`; else uniform pick from `OfficerData.HireableProfessions`.
    - `rarity`: weighted pick from `Plugin.AcademyConfig.GetRarityWeights(academy.tier)` (T1: mostly Standard/Enhanced + small HighGrade; scaling up to T5: Enhanced/HighGrade/Exotic + rare Legendary).
  - `ScoutNow`: checks active academy, `ScoutNowCooldownSeconds <= 0f`, and `player.credits >= cost`; deducts cost, calls `RegenerateCandidates`, sets `ScoutNowCooldownSeconds = Plugin.AcademyConfig.ScoutNowCooldownSeconds.Value`, resets `NextHeadhuntRefreshSeconds`.
  - `HireCandidate`: checks `!player.IsOfficerRosterFull`, `player.credits >= candidate.purchaseCost`, deducts credits, adds candidate to `player.officers`, removes from `state.Candidates`, calls `CrewData.NotifyOfficerChanged()`.

- [ ] **Step 2: Wire `AcademyHeadhuntService.Tick` in `OfficerAcademyPatches.cs` and build on `dev-vm`**
  - Expected: `Build succeeded. 0 Error(s)`.

---

### Task 5: Retraining Jobs & Reserve Ship Captain Implant Upgrades

**Files:**
- Create: `mods/CustomOutposts/Academy/AcademyRetrainingService.cs`
- Modify: `mods/CustomOutposts/Patches/OfficerAcademyPatches.cs`

**Interfaces:**
- Consumes: `OfficerAcademyService`, `OfficerAcademyConfig`, `AcademyState`, `AcademyTrainingService.IsEnrolledAnywhere`, `OfficerData` (`RerollSkills`, `UpgradeRarity`, `captainNodes`), `ShipCaptains.IsInPool`, `ShipCaptainRoll`, `ShipCaptainTree`, `InventoryItemType.TryGet`.
- Produces:
  - `AcademyRetrainingService.GetSkillRetrainCost(OfficerData) -> long`
  - `AcademyRetrainingService.GetCaptainRetrainCost(OfficerData) -> long`
  - `AcademyRetrainingService.StartSkillRetraining(PlayerStation academy, OfficerData officer, out string error) -> bool`
  - `AcademyRetrainingService.StartCaptainTreeRetraining(PlayerStation academy, OfficerData captain, ShipCaptainTreeType targetTree, ShipCaptainVariant targetVariant, out string error) -> bool`
  - `AcademyRetrainingService.CancelRetraining(PlayerStation academy) -> bool`
  - `AcademyRetrainingService.Tick(PlayerStation academy, float delta)`
  - `AcademyRetrainingService.CanUpgradeCaptainWithImplant(PlayerStation academy, OfficerData captain, out InventoryItemType implant, out int ownedCount, out string reason) -> bool`
  - `AcademyRetrainingService.UpgradeCaptainWithImplant(PlayerStation academy, OfficerData captain, out string error) -> bool`
  - `AcademyRetrainingService.IsInRetrainingAnywhere(string officerGuid) -> bool`

- [ ] **Step 1: Implement timed `SkillReroll` and non-deterministic `CaptainTreeRetrain` in `AcademyRetrainingService.cs`**
  - `StartSkillRetraining`: requires active academy, `tier >= 2`, no active job, `!officer.isShipCaptain`, unassigned, not in bench training, sufficient credits. Deducts credits, creates `RetrainingJobState` with `Kind = SkillReroll`.
  - `StartCaptainTreeRetraining`: requires active academy, `tier >= 3`, no active job, `officer.isShipCaptain && ShipCaptains.IsInPool(player, officer)`, not in bench training, sufficient credits. Allows any `(targetTree, targetVariant)` including the captain's current `(tree, variant)`. Deducts credits, creates `RetrainingJobState` with `Kind = CaptainTreeRetrain`.
  - `Tick`: skips if raided or no active job. If target officer is missing or no longer unassigned/in-pool, cancels job cleanly (covers Review Focus #2). Otherwise advances `ElapsedSeconds += delta`; on completion:
    - `SkillReroll`: calls `officer.RerollSkills(SeededRandom.Global)`.
    - `CaptainTreeRetrain`: sets `officer.captainTree = job.TargetCaptainTree; officer.captainVariant = job.TargetCaptainVariant;` and invokes `RollCaptainNodesNonDeterministic(officer.rarity, job.TargetCaptainTree, job.TargetCaptainVariant, SeededRandom.Global)` writing directly into `OfficerData`'s private `captainNodes` field via `AccessTools.FieldRefAccess` (covers Review Focus #3).
    - Fires `CrewData.NotifyOfficerChanged()`, posts a notification, and clears `state.ActiveRetrainingJob`.
  - `CancelRetraining`: clears `state.ActiveRetrainingJob` (no credit refund).

- [ ] **Step 2: Implement `UpgradeCaptainWithImplant` with `captainNodes` delta preservation**
  - Implant map matching vanilla `PersonnelCenterTrainingPanel`: `Standard -> OfficerUpgradeEnhanced`, `Enhanced -> OfficerUpgradeHighGrade`, `HighGrade -> OfficerUpgradeExotic`, `Exotic -> OfficerUpgradeLegendary`.
  - Tier gate: target rarity `<= Exotic` requires `tier >= MinTierCaptainUpgradeExotic` (default 4); target rarity `== Legendary` requires `tier >= MinTierCaptainUpgradeLegendary` (default 5).
  - Target must satisfy `captain.isShipCaptain && ShipCaptains.IsInPool(player, captain)` (reserve-only) and not be in an active retraining job.
  - Consume 1× implant via `GamePlayer.current.ConsumeAvailableItems(implant, 1)`.
  - Preserve existing nodes: snapshot `var existing = new List<SkilltreeNode>(captain.CaptainNodes);` and `Rarity oldRarity = captain.rarity;`. Call `captain.UpgradeRarity(SeededRandom.Global);`.
  - Compute delta slots between `ShipCaptainRoll.ShapeFor(oldRarity)` and `ShipCaptainRoll.ShapeFor(captain.rarity)`, build pools for `(captain.captainTree, captain.rarity)` with all `existing` nodes pre-added to `taken` (preventing duplicates), pick delta profession/defense/drone/special slots, run rank top-up up to `ShipCaptainTree.TreeRanks(captain.rarity)`, append new nodes to `existing`, and write `existing` into `captain`'s private `captainNodes` field (covers Review Focus #4).
  - Fire `CrewData.NotifyOfficerChanged()` and post a rarity-colored notification.

- [ ] **Step 3: Wire `AcademyRetrainingService.Tick` in `OfficerAcademyPatches.cs` and build on `dev-vm`**
  - Expected: `Build succeeded. 0 Error(s)`.

---

### Task 6: Native Station Window UI (`OfficerAcademyOperationsSection`)

**Files:**
- Create: `mods/CustomOutposts/UI/OfficerAcademyOperationsSection.cs`
- Modify: `mods/CustomOutposts/Patches/CustomOutpostUiPatches.cs:80-125`

**Interfaces:**
- Consumes: `OfficerAcademyService`, `AcademyTrainingService`, `AcademyHeadhuntService`, `AcademyRetrainingService`, `FleetBarParts`, `ColorHelper`, `StationOperationsSection`.
- Produces: `OfficerAcademyOperationsSection : StationOperationsSection` with 4 sub-tabs (**Overview**, **Training**, **Headhunting**, **Retraining & Implants**).

- [ ] **Step 1: Implement `OfficerAcademyOperationsSection.cs`**
  - `AppliesTo(PlayerStation candidate)` returns `OfficerAcademyService.IsAcademy(candidate)`.
  - `GetTitle(PlayerStation)` returns `"Officer Academy Operations"`.
  - `GetTitleMeta(PlayerStation)` returns `"Raided"` when raided, else `"+{offCap} Officers · +{capCap} Captains"`.
  - Sub-tab bar at top (`Overview` | `Training` | `Headhunting` | `Retraining`), switching active content container and preserving selected tab while open.
  - **Overview tab:** Status line (Active / Upgrading / Raided / Low Credits), this Academy's caps + empire totals (`Officers: X / Y`, `Captains: A / B`), active empire Captain promotion discount %, and one-line summaries of Training slots, Headhunting countdown, and Retraining job.
  - **Training tab:** Tuition/min + level cap readout (`Max Lv {maxTrainLevel}`), list of currently enrolled trainees (Name, Captain/Profession tag, `Lv X (Y%)` or `At Cap`, **Remove** button), and scrollable inline picker of eligible unassigned officers/captains (sorted lowest level first, **Enroll** button).
  - **Headhunting tab:** Profession Focus toggle buttons (`Any`, `Combat`, `Mining`, `Salvaging`, `Engineering` — disabled with `"Unlocks at T2"` hint at T1), refresh countdown + **Scout Now** button (credit cost or cooldown timer), and candidate rows (Rarity-colored name, Profession, Level, primary bonus/skills summary, **Hire** button with `purchaseCost`).
  - **Retraining & Implants tab:**
    - Active retraining job progress card (Officer name, Job type, progress % + ETA, **Cancel** button) OR start controls:
      - Officer Skill Retraining (T2+): picker of eligible unassigned officers + **Start Skill Retrain** (`cost`, `duration`).
      - Captain Tree Retraining (T3+): picker of reserve Ship Captains + `ShipCaptainTreeType` selector + `Regular`/`Drones` variant toggle + **Start Captain Retrain** (`cost`, `duration`).
    - Ship Captain Implant Upgrades (T4/T5): list of reserve Ship Captains below Legendary with required implant name, owned count, tier lock hint if needed, and **Upgrade** button.
  - Periodic lightweight UI refresh (e.g. every `0.5s` in `Update()` while visible) so timers, XP percentages, and retraining progress stay live without rebuilding the hierarchy every frame unnecessarily.

- [ ] **Step 2: Attach `OfficerAcademyOperationsSection` and `StationRateText` in `CustomOutpostUiPatches.cs`**
  - In `StationOptionsWindow_Awake_Prefix`: also attach `OfficerAcademyOperationsSection` (inactive) under `anchor` if not already present.
  - In `StationRateText_Build_Prefix`: handle `OfficerAcademyService.IsAcademy(station)` returning `new StationRate("Academy Caps", $"+{off} Off · +{cap} Cap", hint)` (where `hint` shows `"Raided"` or `"Training X/Y"`).

- [ ] **Step 3: Build `CustomOutposts` on `dev-vm`**
  - Expected: `Build succeeded. 0 Error(s)`.

---

### Task 7: EchoMonitor Telemetry Bridge & Empire Web UI Integration

**Files:**
- Create: `mods/CustomOutposts/Academy/OfficerAcademyTelemetryBridge.cs`
- Modify: `mods/EchoMonitor/Models.cs` (add `AcademySummaryInfo` on `EmpireStatus`)
- Modify: `mods/EchoMonitor/TelemetryCollector.cs:280-366`
- Modify: `mods/EchoMonitor/ui/index.html` & `mods/EchoMonitor/ui/app.js`

**Interfaces:**
- Consumes: `OfficerAcademyService`, `AcademyTrainingService`, `AcademyHeadhuntService`, `AcademyRetrainingService`.
- Produces:
  - `CustomOutposts.Academy.OfficerAcademyTelemetryBridge` static methods returning primitive tuples/dictionaries (`GetEmpireSummary()`, `GetStationSummary(string stationGuid)`).
  - `EchoMonitor.EmpireStatus.AcademySummary` (`ActiveAcademies`, `TotalOfficerCapBonus`, `TotalCaptainCapBonus`, `BestPromoteDiscountPct`, `TotalTrainingUsed`, `TotalTrainingCapacity`).
  - Outpost `Jobs` entries for Officer Academies (`"Bench Training"`, `"Headhunting"`, `"Retraining"`).

- [ ] **Step 1: Implement `OfficerAcademyTelemetryBridge.cs` in `CustomOutposts`**
  - Public static class `CustomOutposts.Academy.OfficerAcademyTelemetryBridge` with reflection-friendly primitive return methods:
    - `public static Dictionary<string, object> GetEmpireSummary()`
    - `public static Dictionary<string, object> GetStationSummary(string stationGuid)` (returns `trainingUsed`, `trainingCapacity`, `trainingPausedLowCredits`, `headhuntFocus`, `candidateCount`, `nextHeadhuntSeconds`, `retrainingOfficerName`, `retrainingKind`, `retrainingProgress`, `retrainingEtaSeconds`, `officerCapBonus`, `captainCapBonus`).

- [ ] **Step 2: Wire reflective bridge into `EchoMonitor/Models.cs` and `EchoMonitor/TelemetryCollector.cs`**
  - Cache `MethodInfo` lookups for `CustomOutposts.Academy.OfficerAcademyTelemetryBridge` once (failing silently to `null` if `CustomOutposts` is not loaded).
  - In `TelemetryCollector.CollectEmpireStatus`:
    - Recognize `bool isCustomAcademyOutpost = (int)st.stationType == 101;` and fallback `stationTypeName = "Officer Academy"`.
    - For Academy outposts, populate `jobs` with live Bench Training (`"{used}/{cap} Trainees"`), Headhunting (`"{count} Candidates · Scout in {eta}"`), and active Retraining job (with `ProgressPct` and `EtaSeconds`) from `GetStationSummary(st.guid)`.
    - Populate `status.AcademySummary` from `GetEmpireSummary()` when `ActiveAcademies > 0`.

- [ ] **Step 3: Add Academy summary chip to EchoMonitor Web UI (`mods/EchoMonitor/ui/`)**
  - In the **Empire & Refining** tab header/summary bar, render a compact Officer Academy badge when `empire.AcademySummary && empire.AcademySummary.ActiveAcademies > 0` showing active academies, total `+Officers / +Captains` cap bonuses, `Training X/Y`, and best Captain promo discount %. (Individual Academy outposts and their jobs automatically appear in the existing Outposts list via `OutpostStorageInfo.Jobs`!)

- [ ] **Step 4: Build both `CustomOutposts` and `EchoMonitor` on `dev-vm`**
  - Run `dotnet build -c Release -p:GameManagedDir=/home/marty/projects/vanguard-galaxy/Managed` for both projects.
  - Expected: `Build succeeded. 0 Error(s)` for both `CustomOutposts.dll` and `EchoMonitor.dll`.

---

### Task 8: Unit Tests for Pure Logic, Artifacts & Roadmap Update

**Files:**
- Create: `mods/CustomOutposts.Tests/CustomOutposts.Tests.csproj` (or lightweight xUnit/NUnit test project on `dev-vm` referencing pure Academy helpers)
- Create: `mods/CustomOutposts.Tests/AcademyLogicTests.cs`
- Modify: `mods/CustomOutposts/README.md`
- Modify: `ROADMAP.md:86-97`

**Interfaces:**
- Verifies pure-logic invariants from Review Focus: CSV tier parsing & clamping, effective officer/captain cap & soft-cap math, best promo discount selection, bench XP level-clamp math, tuition credit-reserve gating, `AcademyState` JSON round-trip with missing/null/malformed fields, and candidate rarity weight distribution.

- [ ] **Step 1: Add unit tests for Academy pure logic & JSON resilience**
  - Write tests asserting:
    - `OfficerAcademyConfig` tier parsing with defaults and malformed CSV fallback.
    - `AcademyState.FromJson` handles empty object, missing keys, and null `retrainingJob` without throwing, and round-trips `TrainingOfficerGuids`, `HeadhuntFocus`, timers, and `RetrainingJobState`.
    - Bench XP clamp helper never pushes level above `maxTrainLevel` and pauses when `credits - tuition < reserve`.
    - Cap aggregation ignores raided Academies and sums active T1–T5 bonuses linearly; best promo discount picks max tier rather than summing.

- [ ] **Step 2: Run tests and full Release builds on `dev-vm`**
  - Run: `ssh marty@10.42.42.54 "cd /home/marty/projects/vanguard-galaxy/mods && dotnet test CustomOutposts.Tests/CustomOutposts.Tests.csproj && dotnet build CustomOutposts/CustomOutposts.csproj -c Release -p:GameManagedDir=/home/marty/projects/vanguard-galaxy/Managed && dotnet build EchoMonitor/EchoMonitor.csproj -c Release -p:GameManagedDir=/home/marty/projects/vanguard-galaxy/Managed"`
  - Expected: All tests PASS; both Release DLLs build with `0 Error(s)`.

- [ ] **Step 3: Copy built DLLs to `exports/builds/` and update `mods/CustomOutposts/README.md` & `ROADMAP.md`**
  - Copy `CustomOutposts.dll` and `EchoMonitor.dll` to `exports/builds/` (do NOT touch Steam folder unless user explicitly requests deployment).
  - Document Officer Academy in `mods/CustomOutposts/README.md` and mark Milestone 21 complete in `ROADMAP.md`.

---

## Self-Review Checklist (Completed)
- **Spec coverage:** Every section of `2026-12-11-officer-academy-design.md` (5.1–5.8) maps directly to Tasks 1–8.
- **Type consistency:** `OfficerAcademyService.StationType = (PlayerStationType)101`, `AcademyState`, `RetrainingJobState`, `OfficerAcademyTelemetryBridge`, and `OfficerAcademyOperationsSection` use identical names and signatures across all tasks.
- **Review Focus:** All 5 failure modes (autopilot XP penalty, external ship assignment, deterministic `ShipCaptainRoll` seed, captain implant node preservation/dedup, save-reload state isolation) are pinned to explicit steps in Tasks 1, 2, 3, 5, and 8.
