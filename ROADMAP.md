# VG-Modpack Roadmap

Planned features and milestone history for **VG-Modpack** — spanning the in-game **EchoMonitor** BepInEx mod (`EchoMonitor/`), the **EchoEnhanced** automation companion (`EchoEnhanced/`), the **EchoMonitorBot** Discord companion (`EchoMonitorBot/`), **FleetSkills** (`mods/FleetSkills/`), and upcoming standalone mods (**CustomOutposts**, **Large Microcell Swarm Launcher**).

---

## Completed Milestones

- **Milestone 1 (Complete)** ✅ Core BepInEx 5 mod + embedded HTTP/SSE server + responsive Vanguard Galaxy HUD (Shield/Armor/Hull, Crew/Officers with level deltas, Active Fleet + per-ship Drone/Hangar Bays, Loot with exact rarity colors + substats/aspects + Locked Crates, Ship/Module Blueprints, Faction Rep, Session Timeline with monotonic level-up XP & % to next level).
- **Milestone 2 (Complete)** ✅ Stuck ECHO Detection (Destroyed/Hostile Station dock loop + same-mission/POI Emergency Warp loop) + Web UI Recovery Controls (Warp to Safe Station, Abandon Active Mission, Reset/Toggle ECHO) + Running Mission Log.
- **Milestone 3 (Complete)** ✅ Empire Raid & Siege Detection + Warp to Defend + Standalone .NET 8 Discord Companion Bot (`EchoMonitorBot.exe`) with interactive alert buttons, slash commands, crash vs. clean-exit detection, and `AutoLaunchBot`.
- **Milestone 4 (Complete)** ✅ Empire Activity, Outpost Storage & Refining Monitoring — ≥ 95% outpost storage alerts (with 90% hysteresis), one-click `Move Half Largest Stack → Depot` relief (`POST /api/action/relieve-outpost` + Web UI & Discord buttons), Harmony-hooked session refining/trade/production counters, depot raw/salvage backlog & refined product stockpile tracking, per-station `/depot` viewer, **Empire & Refining** Web UI tab, and `/empire` Discord command.
- **Milestone 6 (Complete — v0.5)** ✅ Fleet Drone Loadouts & Auto-Swapping (`EchoEnhanced`) — Save and apply fleet-wide drone presets via in-game overlay (`Alt+D`), quick-apply hotkeys (`Alt+1` Combat, `Alt+2` Salvage, `Alt+3` Mining), automatic ECHO mission-type drone swapping, and the **Drone Loadouts** Web UI sub-tab.
- **Milestone 7 (Complete — v0.5)** ✅ Auto-Favorite Modules (`EchoEnhanced`) — Hot-reloading JSON rules (`auto_favorite_rules.json`) with rarity, item level, category, name, aspect, and Workshop reroll-aware "N of M" substat matching, Dry Run mode, `Ctrl+F9` rescan, and Web UI rule editor.
- **Milestone 8 (Complete — v0.5)** ✅ Outpost Job Status — Real-time outpost operational state (`Working`, `Idle`, `Upgrading`, `MissingMaterials`, `StorageFull`, `Unset`, `Raided`) and active job tracking (Production, Forge, Refinery, Construction, Upgrade) with progress bars, remaining counts, ETAs, and stalled/paused/awaiting-supplies indicators in the **Empire & Refining** Web UI tab and `/empire` Discord command.
- **Milestone 9 (Complete — v0.5)** ✅ Auto-Sell & Auto-Buy Engines (`EchoEnhanced`) — Rule-based automatic selling of non-favourited equipment (protecting favourites, mission items, and Auto-Favorite matches; includes **Data Fragments** preset and `Ctrl+F10` scan) and automatic store purchasing of unknown blueprints, **Officer Upgrade Items (Usable)**, and qualifying gear (enforcing credit reserve, rep, and level; `Ctrl+F11` scan), with Web UI sub-tabs, visual Rule Editor, and batched Discord SSE alerts.
- **Milestone 10 (Complete — v0.6)** ✅ Auto-Extract Aspects (`EchoEnhanced`) — Web UI **Aspects** tab lists every aspect ECHO has seen drop with current vs. desired quantities; while the autopilot runs, ECHO periodically flies to the nearest Salvage Workshop and extracts aspects from non-favourited Armory gear (lowest item level first) to reach the targets, then resumes normal behaviour. Configurable interval, credit threshold, max item level, max rarity, only-below-player-level, per-visit cap, and max jumps; ships disabled with Dry Run on.
- **Milestone 13 (Complete — v0.6)** ✅ Workshop Credit Tracking (`EchoMonitor` & `EchoMonitorBot`) — Tracks Workshop Credit balance and session deltas in EchoMonitor telemetry, history, and the Web UI HUD Credits KPI card, and includes Workshop Credit balance and session deltas in EchoMonitorBot Session Digest and `/status` Discord embeds.
- **Milestone 14 (Complete — v0.6)** ✅ Dedicated Discord Bot Settings Tab in Web UI (`EchoMonitor` & `EchoMonitorBot`) — Moved Discord Item Alerts out of the Enhanced tab into a dedicated **Discord Bot** tab in the EchoMonitor Web UI configuring all item-detection, game/empire alert, session digest, siege `@mention`, and bot lifecycle settings with live SSE sync to `EchoMonitorBot`.
- **Milestone 15 (Complete — v0.6)** ✅ Cross-System Autopilot (`EchoEnhanced` & `EchoMonitor`) — Breadth-first cross-system POI fallback for Mining, Salvage, and Combat when the current system has no suitable POIs (and ECHO's `No Travel` toggle is off), with configurable max jumps, per-activity toggles, same-sector/discovered-only/skip-hostile safety filters, system level bounds, and a live **Cross-System** sub-tab in the EchoMonitor Web UI.
- **Milestone 16 (Complete — v0.6)** ✅ Artificial "Global Depots" (`EchoEnhanced`, `EchoMonitor` & `EchoMonitorBot`) — Automated galaxy-wide resource consolidation via scheduled and on-demand self-cleaning one-off `CargoRoute`s, per-rule source scopes (`OutsideDestinationNetwork` default, `NpcStationsOnly`, `SpecificSources`, `AllUsableStations` respecting vanilla outpost keep-rules), full vanilla `MaterialSelection`, batch/fee/credit-reserve/destination-fill safeguards with in-flight cargo accounting, a live **Global Depots** Web UI sub-tab with preview and quick one-off sweep, and batched `EchoMonitorBot` Discord alerts.
- **FleetSkills v1 (Complete)** ✅ Fleet Mining Skill Inheritance (`mods/FleetSkills/`) — Extends Commander **Mining** skill tree stat boosts, passive mastery bonuses, and behavioral skills (*Core Bleed*, *Yield Stacks / Resonance Yield*, *Combat Share*) to non-flagship player fleet ships, with BepInEx config toggles (`EnableMiningTree`, `IncludeMiningMastery`, `IncludeMiningBehaviors`, `DebugLogging`). *(Full dual-tree retool tracked in Milestone 20 below.)*

---

## In Progress

### Natural Language Rule Generation (WIP — Backend Only) 🚧
- Core Direct LLM rule-compiler engine (`DirectLlmClient` + `NaturalLanguageRuleEngine`, grounded by the live in-game item/aspect/substat catalog) and `/api/enhanced/nl/rule/parse`, `/confirm`, and `/cancel` HTTP endpoints are included in `v0.5`.
- **Remaining:** Wire up the Web UI prompt/preview/confirm interface in the **ECHO Enhanced** tab and a `/rule` slash command with Confirm/Cancel buttons in `EchoMonitorBot`.

---

## Planned Milestones

### Milestone 5 (Planned — ECHO Enhanced) ⏳ — Freeform ECHO Shopping Instructions
- LLM-parsed shopping tours via Discord or Web UI with route preview, credit cap, and confirmation before execution.

---

### Milestone 11 (Planned — ECHO Enhanced) ⏳ — Automated Exploration (Visit Unvisited Systems)
- Automatically plot and fly routes through unvisited star systems so ECHO can explore, reveal fog-of-war / jumpgates, and discover stations & POIs hands-free.

---

### Milestone 12 (Planned — EchoMonitor) ⏳ — Mission Log Completion Rewards
- Display the rewards received for completing each mission in the Running Mission Log (suggested by Clash_Gamez).

---

### Milestone 17 (Planned — CustomOutposts & EchoMonitor) ⏳ — Custom Outpost Framework & Depot Outpost
- Standalone BepInEx 5 + Harmony mod (`mods/CustomOutposts/`) with an extensible `CustomOutpostRegistry` framework (non-colliding high `PlayerStationType` IDs + vanilla-safe JSON save persistence via `ConstructionYard` fallback and `"customOutpostType"` key so uninstalling never breaks saves).
- **First Custom Outpost Type — Depot Outpost**:
  - Functions as an additional active Supply Depot in `SupplyNetwork` alongside conquered `ConquestStation` depots, using nearest-first export/pull routing with automatic spillover.
  - Configurable T1–T5 progression: storage `500k / 1M / 1.5M / 2M / 3M m³`; sector reach `home sector` (T1–T3), `+1 neighbor sector hop` (T4), `+2 neighbor sector hops` (T5).
  - At T4/T5, serves outposts in neighboring sectors directly and **transitively bridges** with other depots across overlapping relays into a shared regional/galaxy-wide supply network.
  - Standard outpost build/upgrade costs & durations (`Signature Part: Bulkhead`), counts toward the 2-outpost-per-system cap, max 1 Depot Outpost per system; stays active at current tier while upgrading, pauses if raided or toggled off, and redirects incoming convoys if lost/dismantled.
- **UI & Ecosystem Integration**: Native `PlayerStationBuildPopup` card + tier previews, Station Window capacity/connected-sector readout, Empire Outposts & **Empire Depots** tabs, Galaxy Map Supply Depots highlight overlay, and **EchoMonitor** Empire & Refining Web UI visibility.

---

### Milestone 18 (Planned — Standalone Mod) ⏳ — Large Microcell Swarm Launcher
- Standalone BepInEx 5 + Harmony mod adding a **Size 3 (Large) Microcell Swarm Launcher** to complete the weapon line (vanilla only has Size 1 and Size 2; the Size 3 **Plasma Battery** is a twin-barrel Plasma Repeater rather than a missile swarm pod).
- **Visuals & Mechanics**: Clones and scales up the 5-barrel missile pod turret (`MediumMicrocellMissileTurret`) firing homing **Microcell Missiles** using **Plasma Microcell** ammo, with Size 3 scaling for salvo count (`burstAmount` > 20), magazine size (> 100), range, and reload/cooldown balance.
- **Acquisition & Save Safety**: Includes a matching crafting blueprint/recipe, shop/loot table integration, and safe fallback/serialization handling so removing the mod won't break existing saves.

---

### Milestone 19 (Planned — EchoMonitor) ⏳ — Empire & Refining UI Filtering & Collapsible Refining Queues
- Add region/sector and star system filtering on the **Empire & Refining** Web UI tab to quickly find outposts in a specific region or system (suggested by Jacob Evans).
- Allow refining queues on the **Empire & Refining** tab to be collapsed/expanded to save on scrolling (suggested by Jacob Evans).

---

### Milestone 20 (Planned — FleetSkills) ⏳ — Dual Fleet Progression Trees (Empire Doctrine & Wing Commander)
- Full retool of `mods/FleetSkills/` into two complementary, non-competing fleet progression trees (spec: `docs/superpowers/specs/2026-12-08-fleet-skills-retool-design.md`), delivered in two phases:
- **Phase 1 — Empire Doctrine (`EmpireWindow` Tab)**:
  - Powered by **Empire Level (1–20)** at **2 Doctrine Points per level (40 total)** with credit-based respec, points-in-branch tier gating (0 / 5 / 10 / 15 pts), and vanilla-like balance across three branches (**Bastion** for siege defense & station hulls, **Armada** for fleet slots/budget/shipyard discounts/replacements, and **Admiralty** for offensive projection, logistics, and Ship Captain academy).
- **Phase 2 — Wing Commander (`CaptainSkillTree` Tree)**:
  - Native Commander skill tree auto-unlocking at Level 10 with Personal Fleet, earning Mastery XP from active Personal Fleet wingmen and carrier-deployed Hangar Bay fighters (`isCarrierFighter = true`).
  - 11 focused nodes covering personal fleet budget/ships, wingman & hangar fighter combat/defense/warp/logistics, flagship aura synergy, Ship Captain XP, boarding reinforcements, and **Keystone: Commander's Oversight** (inheriting 50% of the Commander's Mining & Salvaging tree stat boosts and special procs on wingmen and hangar fighters lacking a matching Ship Captain).
- **Save Safety & Config**: Namespaced inline JSON keys (`fleetSkillsDoctrine` / `fleetSkillsWingCommander`) ignored safely by vanilla if uninstalled, soft-cap grandfathering on respec, and BepInEx config for feature toggles, global scale multiplier, and respec cost.

---

### Milestone 21 (Planned — CustomOutposts & EchoMonitor) ⏳ — Officer Academy Outpost
- Second custom outpost type built on `mods/CustomOutposts/` (`CustomOutpostRegistry` + vanilla-safe JSON persistence), serving as the dedicated **Officer & Ship Captain** counterpart to the vanilla Recruitment outpost.
- **Roster & Captain Cap Expansion**:
  - Raises the hardcoded vanilla Officer Roster cap (`200`) and Ship Captain cap (`PersonalShips + 5`) per active Academy, scaling across T1–T5 with configurable empire-wide placement limits (e.g. max 1 per sector / empire cap or diminishing returns) so placement stays strategic.
- **Passive Bench Training**:
  - Unassigned officers and reserve Ship Captains placed in tier-scaled training slots earn passive XP over time (up to a configurable level cap relative to the Commander's level), keeping benched personnel progression-ready without stepping on `FleetSkills` active-duty XP bonuses.
- **Officer Headhunting / Talent Pipeline**:
  - Periodically scouts hireable officer candidates directly at the Academy, with T1–T5 improving rarity odds and unlocking profession-focused searches (Combat, Mining, Salvage, Engineering, etc.) to reduce late-game station-hopping.
- **Retraining & Promotion Services**:
  - Tier-scaled discount on Ship Captain promotion costs (vanilla `2.25×` hire cost), plus timed Academy training jobs using credits/materials for **Skill Retraining** (`OfficerData.RerollSkills`) and high-tier (T4/T5) **Rarity Promotion** (`OfficerData.UpgradeRarity`).
- **UI & Ecosystem Integration**:
  - Native `PlayerStationBuildPopup` card + T1–T5 previews, Station Window Academy operations panel (cap contributions, training slots, headhunting roster, active retraining jobs), Empire Outposts tab integration, and **EchoMonitor** Empire & Refining Web UI visibility.
