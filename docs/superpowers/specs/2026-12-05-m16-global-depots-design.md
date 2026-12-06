# Milestone 16: Artificial "Global Depots" (Automated Resource Consolidation)

**Branch:** `feat/m16-global-depots` (branched from `feat/milestone-14-discord-bot-settings-tab`)
**Components:** `EchoEnhanced` (core engine + config + HTTP extension API), `EchoMonitor` (Web UI Global Depots sub-tab), `EchoMonitorBot` (batched `enhanced_alert` handler for `kind: "globaldepot"`).

## 1. Intent & Problem Solved

Vanilla Vanguard Galaxy's `SupplyNetwork` only transfers materials between player outposts and their **own** sector's `ConquestStation` Supply Depot. Vanilla `GatherMaterials` only pulls *all* unfiltered materials from NPC stations into the Home Station or Capital Hub as a manual action.

When ECHO operates in high-level NPC-held sectors (e.g., Mire Verge) where conquering a system is not viable, gathered materials (such as Strange Dust) accumulate across NPC stations and cannot automatically flow to the outpost or sector depot that needs them (e.g., Orun Waystation) without manually creating routes from every station ECHO might dock at.

Global Depots solves this by scanning galaxy-wide `SpaceStation.materialStorage` inventories on a schedule (or on demand) and dispatching self-cleaning vanilla one-off `CargoRoute`s from eligible source stations to configured destination stations.

## 2. Approaches Considered

1. **EchoEnhanced Scheduler + Self-Cleaning One-Off `CargoRoute`s (Chosen):**
   - `GlobalDepotsEngine` runs each enabled rule on its configured interval (e.g., every 60 minutes) and dispatches vanilla player `CargoRoute`s (`isRepeating = false`, `keepWhenDone = false`) only from source stations currently holding qualifying stock.
   - Trade-off: Keeps the in-game Empire Routes UI clean (no hundreds of idle `NothingToShip` routes) and works with dynamic ECHO docking patterns; requires EchoEnhanced to be running to trigger future sweeps (in-flight routes still finish natively in vanilla).
2. **Persistent Native Repeating `CargoRoute`s (Rejected):**
   - Creates permanent repeating routes from every visited station. Clutters the Empire Routes UI with idle routes and requires constant route-reconciliation when ECHO visits new stations.
3. **Manual One-Off Sweeps Only (Rejected):**
   - Solves ad-hoc consolidation but does not support hands-free recurring automation.

## 3. Core Architecture

### 3.1 Data Model (`EchoEnhanced/GlobalDepots/GlobalDepotRule.cs`)

Stored as hot-reloading JSON at `<BepInExConfigDir>/global_depot_rules.json` (same pattern as `auto_favorite_rules.json` / `auto_buy_rules.json`).

Each `GlobalDepotRule` contains:
- `id` (string), `name` (string), `enabled` (bool)
- **Destination:** `destinationStationGuid` (string), `destinationStationName` (cached display string for UI clarity)
- **Source Scope:** `sourceScope` enum:
  - `OutsideDestinationNetwork` **(default)**: All usable (`PlayerRoutes.IsUsableEndpoint`) NPC stations galaxy-wide PLUS other sectors' Supply Depots (`ConquestStation` depots) and `homeStation`, excluding stations in the destination's own sector Supply Network and excluding other `PlayerStation` outposts.
  - `NpcStationsOnly`: Only non-player usable NPC stations (never Supply Depots, Home Station, or Player Outposts).
  - `SpecificSources`: Only stations matching `sourceSectorGuids` and/or `sourceStationGuids` (still requiring `PlayerRoutes.IsUsableEndpoint`).
  - `AllUsableStations`: All usable stations except destination itself; when pulling from a `PlayerStation` outpost, respects vanilla `SupplyExport.GetKeepAmount(outpost, item)` in addition to `reserveAtSource`.
- **Optional Source Filters:** `sourceSectorGuids` (list), `sourceStationGuids` (list), `excludedStationGuids` (list)
- **Material Selection (maps 1:1 to vanilla `CargoRouteRule` / `MaterialSelection`):**
  - `itemIds` (`List<string>`, e.g., `["StrangeDust"]`)
  - `groups` (`List<string>` matching `CargoMaterialGroup`: `Raw`, `Refined`, `ForgedGoods`, `StationParts`, `TradeGoods`)
  - `excludedItemIds` (`List<string>`)
  - `excludedGroups` (`List<string>`)
  - Empty `itemIds` + empty `groups` = all shippable materials (`CargoRunEntry.CanShip`).
- **Schedule:** `intervalMinutes` (int, default `60`, min `5`; `0` = manual only)
- **Safeguards & Batching:**
  - `minItemCount` (int, default `1` — min total matching units at a source station to trigger dispatch; `0` disables count gate)
  - `minVolumeM3` (float, default `0` — min total matching m³ at a source station; if both `minItemCount > 0` and `minVolumeM3 > 0`, meeting either threshold qualifies)
  - `reserveAtSource` (int, default `0` — units of each matching item to leave behind at each source station)
  - `destMaxFillPct` (float, default `85` — max fill % for finite-capacity destinations like `PlayerStation` / `ConquestStation` depots; ignored for unlimited NPC stations; counts current stock + all in-flight incoming `CargoRoute`s + routes dispatched earlier in the same sweep)
  - `destTargetCap` (int, default `0` = unlimited — optional per-item cap at destination including current stock + in-flight incoming)
  - `maxJumps` (int, default `0` = vanilla max `200`)
  - `maxFeePerRoute` (float, default `0` = unlimited)
  - `fastTransit` (bool, default `false`)

### 3.2 Global Config (`EchoEnhancedConfig.cs`)

New `[GlobalDepots]` BepInEx config entries:
- `GlobalDepotsEnabled` (bool, default `false`)
- `GlobalDepotsDryRun` (bool, default `true`)
- `GlobalDepotsMinCreditReserve` (int, default `100000`)
- `GlobalDepotsDiscordAlert` (bool, default `false`)
- `GlobalDepotsVerboseLog` (bool, default `false`)

### 3.3 Engine (`EchoEnhanced/GlobalDepots/GlobalDepotsEngine.cs`)

- Runs on Unity main thread via `Plugin.Update()` (lightweight 5-second cadence check against each rule's `nextRunUtc`).
- Prerequisites before any live dispatch: `GamePlayer.current != null`, `GalaxyMapData.current != null`, `GamePlayer.current.routes != null`, `CommandTabUnlocks.AreTradeRoutesUnlocked()`.
- **Deduplication:** Before shipping from `source` to `destination`, checks `StationTrade.GetPlayerRoutes()` for any active (`activeRun != null` or `enabled`) route from the same `source` to the same `destination` whose rules overlap the candidate items. Skips already-covered items to avoid double-shipping while a convoy is collecting or in transit.
- **Convoy & Capacity Calculation:**
  - Uses `GalaxyMapData.current.GetJumpDistance(src.system, dst.system, maxJumpsOr200)` (`< 0` => unreachable, skip).
  - Computes shippable per-item counts respecting `reserveAtSource`, `SupplyExport.GetKeepAmount` (when source is `PlayerStation`), `destTargetCap`, remaining destination free m³ up to `destMaxFillPct` (subtracting existing incoming runs + already-planned dispatches in this sweep), and `CargoRoute.MaxConvoyM3` (`62,100 m³` per route).
  - Estimates fee and transit time using a scratch `CargoRoute` (`PreviewFee()`, `PreviewTransitTime()`), enforcing `maxFeePerRoute` and `remainingCredits - fee >= MinCreditReserve`.
  - When live (`!DryRun`): calls `GamePlayer.current.routes.AddRoute(src, dst, jumps)`, adds explicit per-item `CargoRouteRule(CargoKind.Material, [itemId], RuleMode.FixedAmount, amount)` entries to guarantee exact capacity/cap enforcement, sets `isFastTransit`, `isRepeating = false`, `keepWhenDone = false`, `Rename($"GD: {rule.Name}")`.
  - Tracks in-memory ring buffer of recent dispatch/dry-run events (up to 100 entries) and broadcasts batched `enhanced_alert` (`kind: "globaldepot"`) via `EchoMonitor.Plugin.BroadcastSseEvent` when `GlobalDepotsDiscordAlert` is enabled and live dispatches occur.
- **Preview & Ad-Hoc Sweep:**
  - `PreviewRuleJson(body)` evaluates any saved or unsaved rule against live galaxy storage without creating routes, returning every matching source station, jump count, item breakdown, volume m³, estimated fee, ETA, and skip reasons.
  - `RunOneOffSweepJson(body)` executes an ad-hoc rule payload immediately (respecting `DryRun` unless explicitly confirmed live).

### 3.4 HTTP Extension Endpoints (`EchoEnhanced/Plugin.cs`)

- `GET /api/enhanced/globaldepots/rules` — list rules + per-rule last/next run stats
- `POST /api/enhanced/globaldepots/rules` — save/update rules list
- `POST /api/enhanced/globaldepots/config` — update global `[GlobalDepots]` config
- `GET /api/enhanced/globaldepots/catalog` — live stations (grouped: Player Outposts, Sector Depots, Home Station, Visited NPC Stations with sector/system/fill info), sectors, shippable materials (with localized names, categories, groups, m³), and `CargoMaterialGroup`s
- `POST /api/enhanced/globaldepots/preview` — dry-run preview of a rule or ad-hoc sweep
- `POST /api/enhanced/globaldepots/run` — run one rule (`{ "ruleId": "..." }`), all enabled rules (`{ "all": true }`), or an ad-hoc one-off sweep (`{ "rule": { ... } }`)
- `GET /api/enhanced/globaldepots/log` — recent dispatch history
- Plus `globalDepots` summary included in `GET /api/enhanced/status`.

### 3.5 Web UI (`EchoMonitor/ui/index.html`) & Discord (`EchoMonitorBot`)

- **ECHO Enhanced -> Global Depots sub-tab (`data-subtab="globaldepots"`):**
  - Top config bar: Enabled, Dry Run, Min Credit Reserve, Discord Alert toggle, `Sweep All Now` button, and Trade Routes unlock status indicator.
  - Rules table: Rule name, Destination, Source Scope, Material summary, Interval + Next Run countdown, Status, and `Preview` / `Run Now` / `Edit` / `Delete` actions.
  - Visual Rule Editor + Quick One-Off Sweep mode: grouped destination picker, source scope + optional sector/station multi-select, searchable material & group/exclusion picker, batching & safeguard inputs, and live **Preview Matches** table showing source stations, items, m³, jumps, transit time, and estimated credits.
  - Dispatch Activity Log table (Time, Rule, Source -> Destination, Items, Volume, Jumps, Fee, Action/DryRun).
- **Discord Bot tab (`EchoMonitor/ui/index.html`) & `EchoMonitorBot/Program.cs`:**
  - Add Global Depots alert toggle alongside Auto-Sell / Auto-Buy alert toggles, and render `kind: "globaldepot"` batched embeds in `EchoMonitorBot`.

## 4. Verification Plan

- Build `EchoMonitor`, `EchoEnhanced`, and `EchoMonitorBot` cleanly on `dev-vm` (`dotnet build` / `dotnet publish`).
- Update `ROADMAP.md` and deploy built DLLs to local Steam `BepInEx\plugins\` when requested.
- Validate live API endpoints (`/api/enhanced/globaldepots/catalog`, `/preview`, `/rules`, `/run` in Dry Run then live) against a running game session.
