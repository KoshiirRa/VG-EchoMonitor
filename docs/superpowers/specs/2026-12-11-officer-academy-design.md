# Officer Academy Outpost — Design Specification

**Date:** 2026-12-11  
**Milestone:** Milestone 21 (`ROADMAP.md`)  
**Scope:** `mods/CustomOutposts/` (core framework + new `Academy/` subsystem + native UI) and `mods/EchoMonitor/` (Empire & Refining telemetry + Web UI visibility)  
**Status:** Approved (2026-12-11)

---

## 1. Intent & Why

In late-game Vanguard Galaxy, players hit four interlocking personnel bottlenecks:

1. **Hard caps:** Vanilla hardcodes the Officer Roster cap at `200` (`GamePlayer.IsOfficerRosterFull`) and the Ship Captain cap at `PersonalShips + 5` (`ShipCaptains.MaxCaptains`), throttling large multi-fleet empires.
2. **Stagnant bench:** Unassigned officers and reserve Ship Captains gain zero XP while sitting in reserve, making it painful to rotate new talent or build backup captains.
3. **Tedious station-hopping:** Finding high-rarity officers of a specific profession requires flying between NPC Personnel Centers and hoping for lucky refreshes.
4. **Locked builds & Ship Captain rarity wall:** Vanilla has `OfficerData.RerollSkills()` in code with no UI to use it, no way to retrain a Ship Captain's tree, and `PersonnelCenterTrainingPanel` explicitly excludes Ship Captains (`!officer.isShipCaptain`) from using Officer Upgrade Implants.

The **Officer Academy Outpost** is the second custom outpost type built on `mods/CustomOutposts/` (`CustomOutpostRegistry`). It serves as the dedicated Officer & Ship Captain counterpart to vanilla's Recruitment outpost—giving players a strategic empire building that expands personnel caps, trains benched personnel, scouts targeted officer candidates, and provides retraining and Ship Captain upgrade services, all manageable remotely from the native Station Window.

---

## 2. Goals, Non-Goals & Anti-Goals

### Goals
- Register `OfficerAcademyDefinition` (`Id = "academy"`, enum `101`, `VanillaSaveFallback = ConstructionYard`) on `CustomOutpostRegistry` with full T1–T5 progression.
- Expand both the Officer Roster cap and Ship Captain cap via active Academies, with strategic placement limits (max 1 per sector, configurable empire cap defaulting to 3).
- Provide manual, tier-scaled **Passive Bench Training** slots for unassigned officers and reserve Ship Captains with steady XP/min, configurable level cap relative to the Commander, and small credit tuition upkeep.
- Provide **Officer Headhunting** with tier-scaled candidate slots, periodic refreshes, Profession Focus unlocked at T2+, tier-improved rarity odds, and an optional paid "Scout Now" refresh with cooldown.
- Provide **Retraining & Ship Captain Services**: empire-wide Ship Captain promotion cost discount (highest active Academy), timed **Skill Retraining** (`OfficerData.RerollSkills`) and **Captain Tree Retraining** (`SetCaptainTree`) for unassigned personnel, and T4/T5 **Ship Captain Implant Upgrades** using vanilla Officer Upgrade Implants while preserving existing `captainNodes`.
- Deliver full remote management inside the native `StationOptionsWindow` via a sub-tabbed `OfficerAcademyOperationsSection`, plus read-only operational visibility in **EchoMonitor**'s Empire & Refining Web UI tab.
- Guarantee 100% vanilla save safety if the mod is uninstalled.

### Non-Goals
- Replacing or bypassing vanilla's Officer Upgrade Implant items (`OfficerUpgradeEnhanced` through `OfficerUpgradeLegendary`) for regular officers or Ship Captains.
- Adding active-duty fleet XP multipliers or ship combat buffs (that belongs to `FleetSkills` / Milestone 20).
- Adding Discord slash commands or interactive EchoMonitor Web UI controls for hiring/training (EchoMonitor integration in this milestone is read-only telemetry + Web UI display).
- Creating a separate full-screen modal window or injecting new tabs into the vanilla Officers side-menu.

### Anti-Goals (Failure Conditions)
- **Devaluing implants:** Allowing credits/materials to bypass vanilla Officer Upgrade Implants would undermine store hunting and `EchoEnhanced` Auto-Buy.
- **Outpost spam:** Uncapped T1 Academy spamming to trivially inflate caps must be prevented by per-sector and empire-wide caps.
- **Silent crew loss on uninstall or raid:** Losing an Academy (raid/dismantle) or uninstalling `CustomOutposts` must never delete officers, corrupt `captainNodes`, or fail `Enum.Parse<PlayerStationType>` on save load.
- **Double-dipping XP or mid-combat stat mutation:** Officers assigned to ships must not be enrollable in bench training or retraining jobs.

---

## 3. Constraints

1. **Vanilla-Safe Save Persistence:** Every Officer Academy persists `"stationType": "ConstructionYard"` (fallback) alongside `"customOutpostType": "academy"` and an inline `"academyData": { ... }` JSON object on `PlayerStation`. Vanilla ignores unknown JSON keys on load, and any upgraded `OfficerData` (`rarity`, `skillNodes`, `captainNodes`, `level`, `experience`) uses vanilla's own serialization format verbatim.
2. **Soft-Cap Grandfathering:** If an Academy is raided, dismantled, or destroyed and the player's current officer/captain count now exceeds the reduced cap, all existing personnel remain intact; the player simply cannot hire or promote new ones until back below the active cap.
3. **Raid Pause:** While an Academy is raided (`IsRaided(station)`), it contributes `0` to roster/captain caps, pauses passive bench training XP and tuition upkeep, pauses headhunting and retraining timers, and blocks starting new retraining/implant actions. Upgrading (`station.isUpgrading`) keeps the Academy active at its current tier until the upgrade completes (matching Depot Outpost).
4. **Implant Requirement:** Ship Captain rarity upgrades at T4/T5 consume the exact same vanilla implant items (`OfficerUpgradeEnhanced`, `OfficerUpgradeHighGrade`, `OfficerUpgradeExotic`, `OfficerUpgradeLegendary`) via `GamePlayer.current.ConsumeAvailableItems(item, 1)`.
5. **Unassigned Enforcement:** Only officers not assigned to any ship (`GamePlayer.current.GetOfficerShip(o) == null`) and reserve Ship Captains not seated on any ship (`ShipCaptains.IsInPool(GamePlayer.current, o)`) may be enrolled in bench training or retraining jobs. If an enrolled officer is assigned to a ship externally (e.g. from the Ship/Officers menu), the Academy automatically unenrolls them (and cancels any in-progress retraining job without losing the officer).
6. **Loose EchoMonitor Coupling:** `EchoMonitor` must not take a hard compile-time assembly dependency on `CustomOutposts`. `CustomOutposts` exposes a reflection-friendly static snapshot API that `EchoMonitor` discovers optionally at runtime (returning empty/null gracefully when `CustomOutposts` is not installed).

---

## 4. Approaches Considered

| Approach | Summary | Trade-offs |
| :--- | :--- | :--- |
| **A. Sub-Tabbed Native `StationOperationsSection` (Picked)** | Dedicated `OfficerAcademyOperationsSection : StationOperationsSection` under `StationOptionsWindow.operationsAnchor` with 4 compact sub-tabs (**Overview**, **Training**, **Headhunting**, **Retraining & Implants**), using native `FleetBarParts` / TMP / ScrollRect primitives. | Matches every other player outpost (remote access from Galaxy Map & Empire Outposts, zero new windows/hotkeys, per-Academy settings clearly scoped to that station). Slightly narrower width handled cleanly by sub-tabs and scroll views. |
| **B. Summary Card + Dedicated Modal `AcademyWindow`** | `StationOptionsWindow` shows a compact summary + "Open Academy" button launching a full-width multi-column popup window. | More horizontal space for browsing large benches side-by-side, but adds custom modal lifecycle, Escape-key/backdrop handling, and canvas layering complexity. |
| **C. Passive Outpost + Officers Side-Menu Injection** | Outpost window only shows cap/status; controls injected into vanilla `OfficersView` side-menu. | Centralizes officer management across all Academies, but makes per-Academy profession focus/slots awkward and couples tightly to `OfficersView` UI internals. |

**Decision:** Approach A was chosen by the user for native consistency with `CustomOutposts`, clean per-Academy scoping, and minimal UI fragility.

---

## 5. Detailed Design

### 5.1 Outpost Registration, Placement & Tiers

- **Definition:** `OfficerAcademyDefinition : CustomOutpostDefinition` in `mods/CustomOutposts/Academy/`
  - `Id`: `"academy"`
  - `StationType`: `(PlayerStationType)101` (`OfficerAcademyService.StationType`)
  - `VanillaSaveFallback`: `PlayerStationType.ConstructionYard`
  - `DisplayName`: `"Officer Academy"`
  - `BuildTitle`: `"Officer Academy"`
  - `MaxPerSystem`: `1`
  - `GetPlacementRefusal(SystemMapData system)`:
    1. Reject if any completed or pending Officer Academy already exists in `system.sector` (`"Limit reached: at most 1 Officer Academy per sector."`).
    2. Reject if total completed + pending Officer Academies empire-wide >= `MaxAcademiesEmpireWide` (default `3`, configurable; `0` = unlimited).
  - **Storage:** Modest standard outpost storage (e.g. `25k / 50k / 75k / 100k / 150k m³` across T1–T5, configurable) — Academies are personnel facilities, not bulk depots.
  - **Status evaluation (`EvaluateStatus`):** `Raided` → `Upgrading` → `Working` (if any bench slot is training, retraining job active, or headhunting active) → `Idle`.
  - **On removal (`OnStationRemoved`):** Clean up `AcademyState` for `station.guid`, unenroll any bench trainees / cancel active retraining job cleanly (officers remain untouched in `GamePlayer.current.officers`), and refresh cap displays.

#### Default T1–T5 Progression Table (All Configurable in BepInEx Config)

| Tier | Officer Cap Bonus | Captain Cap Bonus | Bench Training Slots | Bench XP / Min | Headhunt Slots | Headhunt Focus | Captain Promo Discount | Retraining & Implants Unlocked |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :--- |
| **T1** | +25 | +1 | 2 | 40 | 2 | Any only | 10% | — |
| **T2** | +50 | +2 | 4 | 80 | 3 | Profession Focus | 20% | Officer Skill Retraining (`RerollSkills`) |
| **T3** | +75 | +3 | 6 | 140 | 4 | Profession Focus | 30% | + Captain Tree Retraining (`SetCaptainTree`) |
| **T4** | +100 | +4 | 8 | 220 | 5 | Profession Focus | 40% | + Ship Captain Implant Upgrade (up to Exotic) |
| **T5** | +150 | +6 | 12 | 340 | 6 | Profession Focus | 50% | + Ship Captain Implant Upgrade (up to Legendary) |

*(Note: T4 = Exotic cap / T5 = Legendary cap for Ship Captain Implant Upgrades is a builder-verified default proposal giving T5 a clear capstone unlock; configurable via `MinTierCaptainUpgradeExotic` / `MinTierCaptainUpgradeLegendary`.)*

---

### 5.2 Roster & Ship Captain Cap Expansion

- **Active Academy calculation (`OfficerAcademyService`):**
  - `GetEffectiveMaxOfficers(GamePlayer player)`: `200 + sum(OfficerCapBonus[st.tier])` across all owned, non-raided Officer Academies.
  - `GetEffectiveMaxCaptains(GamePlayer player)`: vanilla `ShipCaptains.MaxCaptains(player)` + `sum(CaptainCapBonus[st.tier])` across all owned, non-raided Officer Academies.
  - `GetBestCaptainPromoteDiscount()`: max `PromoteDiscount[st.tier]` across all owned, non-raided Officer Academies (0% if none).
- **Harmony Patches (`OfficerAcademyPatches.cs`):**
  - `GamePlayer.IsOfficerRosterFull` (getter postfix): `officers.Count >= OfficerAcademyService.GetEffectiveMaxOfficers(__instance)`.
  - `OfficerRosterLimit.CheckRoomOrNotify()` (prefix/postfix): display dynamic `GetEffectiveMaxOfficers(GamePlayer.current)` in `@OfficerRosterFull` notification instead of hardcoded `200f`.
  - `OfficerPanelBase.UpdateRosterCount()` (postfix): update `rosterCountLabel` text with dynamic effective cap instead of hardcoded `200f`.
  - `ShipCaptains.MaxCaptains(GamePlayer player)` (postfix): add active Academy captain cap bonus when `ShipCaptains.IsUnlocked(player)` is true.
  - `ShipCaptains.PromoteCost(OfficerData officer)` (postfix): apply `(1f - GetBestCaptainPromoteDiscount())` multiplier (floored to minimum 1 credit).

---

### 5.3 Passive Bench Training

- **State per Academy:** `List<string> TrainingOfficerGuids` (capped at `GetTrainingSlots(station.tier)`), plus accumulated fractional tuition/XP tick accumulator.
- **Eligibility:** Officer exists in `GamePlayer.current.officers`, is unassigned (`GetOfficerShip(o) == null` and if `isShipCaptain`, `ShipCaptains.IsInPool(player, o)`), is not currently in an active Retraining job, and is not already enrolled at another Academy.
- **Level Cap:** `maxTrainLevel = Mathf.Clamp(CommanderLevel - TrainingLevelOffset, 1, GameMath.maxLevel)` (default `TrainingLevelOffset = 0`, configurable so players can set e.g. `5` if they want benched crew to trail the Commander). Trainees at or above `maxTrainLevel` remain seated (marked "At Cap") and do not consume tuition.
- **Simulation Tick (`PlayerStation.UpdateJobs(float delta)` postfix):**
  - Skip if Academy is raided.
  - Prune any enrolled GUID whose officer was dismissed, assigned to a ship, or moved to retraining.
  - For each eligible trainee below `maxTrainLevel`:
    - Compute tuition for this tick (`TuitionCreditsPerMinutePerTrainee * (delta / 60f)`).
    - If `GamePlayer.current.credits - tuition < MinCreditReserveForTuition` (configurable, default `50000`), mark training status as `Paused (Low Credits)` and skip XP grant.
    - Otherwise deduct accrued whole credits and grant `xpPerMinute * (delta / 60f)` via `officer.GiveExperience(xp)` (note: handle `ApplyAutopilotExperiencePenalty` or call cleanly so bench XP isn't unexpectedly halved when ECHO autopilot is on—check `GiveExperience` during planning).
    - Clamp level gain so a trainee never exceeds `maxTrainLevel` from passive bench XP.
    - Notify UI cleanly on level-up (`CrewData.NotifyOfficerChanged()`).

---

### 5.4 Officer Headhunting / Talent Pipeline

- **State per Academy:**
  - `Profession HeadhuntFocus` (`Profession.None` = Any; at T2+, player can pick `Combat`, `Mining`, `Salvaging`, or `Engineering`).
  - `float NextHeadhuntRefreshSeconds` (countdown timer; default interval `900f` = 15 min, configurable).
  - `float ScoutNowCooldownSeconds` (countdown timer for manual paid refresh; default cooldown `180f` = 3 min, configurable).
  - `List<OfficerData> Candidates` (persisted via `OfficerData.ToJson()` / `OfficerData.FromJson()`).
- **Candidate Generation:**
  - Rolls `GetHeadhuntSlots(station.tier)` (`2 / 3 / 4 / 5 / 6`) candidates using `OfficerData.CreateRandomCrewMember(...)`.
  - **Level range:** Scaled to the Academy's star system level (matching vanilla `PersonnelCenter`: `40%–60%` of `station.system.level`, clamped `>= 1`).
  - **Profession:** If `station.tier >= 2` and `HeadhuntFocus != Profession.None`, 100% of rolled candidates match `HeadhuntFocus`; otherwise uniform across `OfficerData.HireableProfessions`.
  - **Rarity odds:** Tier-scaled weighted table (configurable), progressively improving High-Grade / Exotic / Legendary odds from T1 through T5 (e.g., T1 mirrors mid-tier NPC stations; T5 has a meaningful Exotic + rare Legendary chance without guaranteeing Legendaries every cycle).
  - **Deduplication:** Pass existing roster full names and callsigns to avoid duplicates.
- **Hiring & "Scout Now":**
  - Clicking **Hire** checks `!GamePlayer.current.IsOfficerRosterFull` (using expanded cap) and `GamePlayer.current.credits >= candidate.purchaseCost`, deducts credits, adds candidate to `GamePlayer.current.officers`, removes from `Candidates`, and fires `CrewData.NotifyOfficerChanged()`.
  - Clicking **Scout Now** (when `ScoutNowCooldownSeconds <= 0` and credits >= configurable cost scaling by tier) deducts credits, immediately regenerates `Candidates`, and starts the Scout Now cooldown (also resetting the passive refresh timer).

---

### 5.5 Retraining & Ship Captain Services

#### Timed Retraining Jobs (1 active job slot per Academy)
- **State per Academy:** Optional `ActiveRetrainingJob` (`OfficerGuid`, `JobKind` = `SkillReroll` | `CaptainTreeRetrain`, `TargetCaptainTree`, `TargetCaptainVariant`, `ElapsedSeconds`, `DurationSeconds`).
- **Skill Retraining (`SkillReroll`, unlocked at T2+):**
  - Target: any unassigned regular officer (not currently in bench training or another job).
  - Cost: credits scaled by officer rarity & level (configurable multiplier, e.g. `0.5× purchaseCost`) + configurable duration (e.g. `300s` = 5 min, reduced slightly at higher tiers).
  - On completion: calls `officer.RerollSkills(SeededRandom.Global)`, fires `CrewData.NotifyOfficerChanged()`, posts a notification, and clears the job.
- **Captain Tree Retraining (`CaptainTreeRetrain`, unlocked at T3+):**
  - Target: any reserve Ship Captain (`ShipCaptains.IsInPool(player, o)`).
  - Player chooses target `ShipCaptainTreeType` **and** `ShipCaptainVariant` (`Regular` or `Drones`), including the captain's current `(tree, variant)` to reroll nodes on the same build.
  - Cost: credits scaled by rarity & level (e.g. `0.75× purchaseCost`) + configurable duration (e.g. `450s` = 7.5 min).
  - On completion: updates `captainTree` and `captainVariant`, generates a genuinely fresh non-deterministic `captainNodes` roll via `SeededRandom.Global` matching `ShipCaptainRoll.ShapeFor(officer.rarity)` (writing directly to `officer.captainNodes` rather than relying on `ShipCaptainRoll.Roll`'s deterministic `(guid, tree, variant)` seed), fires `CrewData.NotifyOfficerChanged()`, posts a notification, and clears the job. Vanilla's `OfficerData.WriteCaptainFields()` serializes `captainNodes` verbatim, so the rerolled build is 100% vanilla save-compatible.
- **Cancellation:** Player can cancel an active job (no refund of credits to prevent cancel-scumming; officer is immediately freed). If the officer is assigned to a ship externally while a job is running, the job cancels safely.

#### Ship Captain Implant Upgrade (Instant, unlocked at T4/T5)
- Target: any **reserve** Ship Captain (`officer.isShipCaptain && ShipCaptains.IsInPool(player, officer)`) whose current rarity is below Legendary (T4 allows up to `Exotic`; T5 allows up to `Legendary`). Requiring reserve status matches bench training and retraining and prevents mid-combat ship stat mutation when accessed remotely.
- Cost: consumes **1×** of the matching vanilla Officer Upgrade Implant (`OfficerUpgradeEnhanced` / `OfficerUpgradeHighGrade` / `OfficerUpgradeExotic` / `OfficerUpgradeLegendary`) from player inventory via `GamePlayer.current.ConsumeAvailableItems(implant, 1)` — identical to vanilla `PersonnelCenterTrainingPanel`.
- **Node Preservation Mechanic:**
  - Read the captain's current `CaptainNodes` list (existing nodes).
  - Call `officer.UpgradeRarity(SeededRandom.Global)` (which increments `rarity` and adds regular skill slots).
  - Compare `ShipCaptainRoll.ShapeFor(oldRarity)` vs `ShipCaptainRoll.ShapeFor(newRarity)` and append only the delta nodes (newly unlocked profession/defense/special picks) onto `officer.captainNodes`, preserving every previously rolled node in place.
  - Because `OfficerData.WriteCaptainFields()` serializes `captainNodes` directly by identifier, the upgraded Ship Captain is 100% vanilla save-compatible.

---

### 5.6 Native Station Window UI (`OfficerAcademyOperationsSection`)

- Dedicated `OfficerAcademyOperationsSection : StationOperationsSection` attached in `StationOptionsWindow.Awake` alongside `CustomOutpostOperationsSection`, returning `AppliesTo(candidate) => OfficerAcademyService.IsAcademy(candidate)`.
- **Header Meta (`GetTitleMeta`):** e.g. `"+100 Officers · +4 Captains"` (or `"Raided"` when paused).
- **4 Compact Sub-Tabs:**
  1. **Overview:** Operational status (Active / Upgrading / Raided / Low Credits), this Academy's cap contribution + empire-wide totals (`Officers: X / Y`, `Captains: A / B`), active promotion discount %, and quick one-line summaries of Training slots filled, Headhunting timer, and Retraining job.
  2. **Training:** Lists current enrolled trainees (Name, Profession/Captain badge, Level + XP progress bar/%, "At Cap" or "Training", **Remove** button) + an inline **Enroll** picker showing eligible unassigned officers & reserve captains (sorted by lowest level or searchable/compact scrollable list) with live tuition/min readout.
  3. **Headhunting:** Profession Focus selector buttons (`Any`, `Combat`, `Mining`, `Salvaging`, `Engineering` — locked with T2 hint at T1), next refresh countdown + **Scout Now** button (showing credit cost or cooldown), and candidate cards (Name, Rarity color, Level, Profession, key skills/bonus, **Hire** button with `purchaseCost`).
  4. **Retraining & Implants:**
     - Active retraining job banner (officer name, job type, progress bar + ETA, Cancel button) OR picker to start **Skill Retraining** (T2+) / **Captain Tree Retraining** (T3+ with tree selector).
     - **Ship Captain Implant Upgrade** section (T4/T5): lists upgradeable Ship Captains, shows required vanilla implant name + current inventory count, and **Upgrade** button.
- **Visual Consistency:** Built with native `FleetBarParts`, `ColorHelper`, TMP text, and `ScrollRect` layouts matching Depot Outpost and vanilla `StationOptionsWindow`.
- **Build Popup & Tooltips:** `OfficerAcademyDefinition` provides `AddTierChangeRows` (Officer Cap, Captain Cap, Training Slots, Headhunt Slots, Promo Discount, Service Unlocks) and `AddTooltipRows` (Status, Cap Contribution, Training Slots Used, Active Job) for Galaxy Map & Empire Outposts tab tooltips.

---

### 5.7 Save Persistence (`CustomOutpostSavePatches`)

- Extend `CustomOutpostSavePatches` (or add a virtual hook `WriteCustomData(PlayerStation, JsonObject)` / `ReadCustomData(PlayerStation, JsonObject)` on `CustomOutpostDefinition`!) so `CustomOutpostRegistry` cleanly delegates per-type custom JSON payloads.
- `OfficerAcademyDefinition` writes `"academyData"` JSON object:
  ```json
  {
    "trainingGuids": ["guid-1", "guid-2"],
    "headhuntFocus": "Combat",
    "nextHeadhuntRefresh": 412.5,
    "scoutNowCooldown": 0.0,
    "candidates": [ /* OfficerData.ToJson() entries */ ],
    "retrainingJob": {
      "officerGuid": "guid-3",
      "kind": "SkillReroll",
      "targetTree": "Combat",
      "targetVariant": "Regular",
      "elapsed": 120.0,
      "duration": 300.0
    }
  }
  ```
- On `LoadFromJson`: restores `AcademyState` into `OfficerAcademyService`'s dictionary keyed by `station.guid`. Missing/corrupt fields default safely to empty state.

---

### 5.8 EchoMonitor Integration

- **Reflection Bridge in `CustomOutposts`:** Static `OfficerAcademyTelemetryBridge` exposing simple primitive/dictionary/JSON-friendly snapshot methods (active academy count, total bonus officer/captain caps, best promo discount, and per-station academy summary: `trainingUsed`, `trainingCapacity`, `headhuntFocus`, `candidateCount`, `nextHeadhuntSeconds`, `retrainingJobSummary`, `retrainingProgress`, `retrainingEtaSeconds`).
- **`EchoMonitor` (`TelemetryCollector.cs` & `Models.cs`):**
  - Reflectively reads `OfficerAcademyTelemetryBridge` if `CustomOutposts` is loaded.
  - Populates outpost status (`Working`/`Idle`/`Raided`/`Upgrading`) and active job summary (e.g. `"Training 4/8 · Retraining: <Name> (2m 10s)"` or `"Training 4/8 · Scout in 8m"`) on the outpost entry in the **Empire & Refining** tab, plus an empire-level summary chip for total Academy cap bonuses when ≥ 1 Academy exists.

---

### 5.9 What's Left to the Builder

- Choosing the exact `SignaturePart` (from `StationCostCalculator` vanilla parts, e.g., `"Signal Array"` or `"Conduit Cell"`), `AccentColor`, and `CustomIconKey` (from `PoiIconLibrary`).
- Tuning exact default numbers for rarity probability tables per tier, tuition credits/min, Scout Now credit cost, and retraining credit costs/durations (all exposed via BepInEx `OfficerAcademyConfig` so players can tune them).
- Checking whether `AbstractPersonnelData.GiveExperience` applies autopilot XP penalty (`ApplyAutopilotExperiencePenalty`) and ensuring bench training grants its intended full XP rate.
- Verifying exact `ShipCaptainRoll` node-delta appending logic so upgraded Ship Captains never get duplicate nodes and stay consistent with `ShipCaptainRoll.ShapeFor(newRarity)`.
- Exact EchoMonitor Web UI CSS/markup styling inside `mods/EchoMonitor/ui/`.
