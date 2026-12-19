# FINAL PRODUCTION PLAN — Let Him Cook!

_Audit baseline: branch `feature/full-playable-demo`, HEAD `403e08e` (latest verified gameplay commit `78a1ca4`), Unity `6000.3.11f1` (URP, PSX aesthetic)._
_Note: `DEMO_STATUS.md`, `KNOWN_ISSUES.md`, and `PRODUCTION_BACKLOG.md` reflect an earlier pre-overhaul snapshot and should be marked historical during Phase 18._

## 1. Confirmed Implemented (verified in source & `78a1ca4` evidence)
- **Campaign & core loop**: 7-day campaign (`CampaignConfig`, `GameManager`, `DayManager`, `NightManager`, `StoryManager`), both Showcase and Standard presets, exact `$3,000` debt threshold, two endings (`ending_paid`, `ending_unpaid`), `MainMenu` and `Morning` production scenes.
- **Cooking & service**: 6 recipes (`Burger`, `Salad`, `Vodka`, `Pasta`, `Tomato Sauce`, `Naples Ragù`), cutting/frying/boiling/assembly, `Plate` lifecycle (`PlateDispenser`, `Countertop`, `DeliveryCounter`), grace periods, ruined/overcooked states, `FoodPresentation`, `KitchenMess` + `KitchenWaste` grime/spill cleaning.
- **Inspector AI (`InspectorAI`)**: NavMesh-driven FSM (`Arrival`, `ChooseTarget`, `Navigate`, `Inspect`, `Investigate`, `Dialogue`, `Evaluate`, `Fine`, `Bribed`, `Leave`, `Recovery`), utility scoring, vision-cone perception, cross-visit history persistence, `$50` bribe & fine handling, `InspectorPanelUI`.
- **Customers (`ClientSpawner`, `ClientNPC`)**: Queueing, 5 profiles (`Normal`, `Impatient`, `Loyal`, `Demanding`, `StoryRelated`), patience/tips/reputation adjustments, wrong-dish feedback, consuming aside so the window never stalls.
- **Night gameplay (`CopNPC`, `Dumpster`, `HomelessNPC`, `NightNoise`, `NightReturn`)**: Stealth/patrol/chase/search/alert-sharing police AI, heat & wanted levels (1–5), dumpsters with daily reset, Vincenzo merchant stall (`NightMerchantStock`, `NightMerchantUI`).
- **Cold room (`ColdRoom`)**: Locked until `grinder_choice`, enter/exit, ambient/fog swap + frost particles + bulb flicker, progress bar, crank animation, cancellation, 4 sealed-portion cap, atmosphere restoration on exit/disable.
- **Cinematics & cast**: All 10 cutscene definitions + Timeline `.playable` assets (`opening_ultimatum`, `day2_pressure`, `night3_vincenzo`, `day4_coldroom`, `inspector_arrival`, `family_visit`, `lorenzo_manifestation`, `day7_settlement`, `ending_paid`, `ending_unpaid`), speaker/reaction shot cuts, `StageGesture`, `AngeloExpression`, models for Angelo, Vincenzo, Corbo, Pasquale, Lorenzo, Felicia, Beatrice.
- **Psychological horror**: `ParanoiaPresentation` 3-act grading (Days 1–2 warm, 3–5 cool/tense, 6–7 desaturated), Lorenzo apparition gated by paranoia > 60 and `HorrorIntensity > 0.25`, low-pass ambience filtering in `AudioManager`.
- **Economy & saves**: `PlayerEconomy` ledger (`ShiftLedger`), `KitchenSupplies` seeded midweek discounts and knife sharpening (`$28`), `CampaignSave` nightly checkpoint with atomic `.tmp` + `File.Replace` backup (`.bak`), validation, corruption recovery, and end-of-campaign cleanup.
- **UI & rendering**: Unified `TrattoriaUI` styling, contextual HUD (`StoryManager`), `DaySummaryUI`, `MainMenuUI`, `MainMenuSettingsPanel`, `ShopUI`, `InventoryUI`, `RecipeBookUI`, PSX fixed-line post-process (`Trattoria print`).
- **Automated baseline (`78a1ca4`)**: 45/45 EditMode tests passed (`docs/evidence/78a1ca4-EditMode.xml`), 33/33 PlayMode tests passed (`docs/evidence/78a1ca4-PlayMode.xml`).
- **Live scene health (`Morning.unity`)**: 2 enabled BuildSettings scenes (`MainMenu`, `Morning`), 1 `AudioListener`, 1 `EventSystem`, baked NavMesh (895 verts / 1227 indices), 0 missing scripts, 0 console errors (2 harmless Shader Graph node-version warnings).

## 2. Partially Implemented / Needs Hardening
- **Contextual bug fixes (addressed in Phase 1)**:
  - `ClientSpawner.SelectProfile()` previously leaked `CustomerProfile.StoryRelated` on Days 1–3 when `sequence % 5 == 0`.
  - `ClientNPC` previously picked from all 4 `StoryRemarks` regardless of story flags (`alley_death`, `batch_processed`, `reserve_served`).
  - `InspectorAI.RecordFinding()` previously incremented `_majorFindings` even for duplicate finding descriptions.
  - `InspectorAI.EvaluateStationAtTarget()` checked `BatchesRemaining < 4` without requiring `grinder_choice`, which could falsely flag the cellar if Corbo visited before Day 4 morning.
  - `ClientSpawner` and `NightManager` subscribed to `GameManager` events without unsubscribing in `OnDestroy()`.
- **Documentation drift**: Root markdown docs (`DEMO_STATUS.md`, `KNOWN_ISSUES.md`, `PRODUCTION_BACKLOG.md`, `FINAL_REPORT.md`, etc.) predate the overhaul commits (`238884f`..`78a1ca4`) and still state that saves, hero models, or cutscenes are missing.
- **Upgrades**: Knife sharpening is implemented and persisted; additional optional upgrades (prep speed, cleaning, storage, workspace, appeal) remain P2.
- **Resolution & gamepad QA**: Need verified matrix across 1024×768–3440×1440 and full menu gamepad navigation.

## 3. Not Implemented / Out of Current Candidate Scope
- WebGL build candidate (awaits Windows RC acceptance).
- Additional optional restaurant upgrades beyond knife sharpening.
- Optional dining room seating (requires scene geometry rework; keep out unless required).
- Optional final features: persistent local achievements, extended credits polish.

## 4. Requires Human / External Verification
- Full manual playthroughs of both endings on a fresh extracted Windows x64 RC (no debug shortcuts).
- Real audio listening pass across all cues, loops, and phase transitions.
- Reference-GPU / second-PC performance capture (D3D11 & D3D12) and long-session memory plateau check.
- External human playtests with questionnaire & consent logs (never fabricate results).
- Trailer capture, itch.io page assets, and inherited asset license/rights verification.
- Current GitHub Issues #1–#19 check (`gh` CLI is not installed in this environment).

## 5. Critical Blockers (P0)
1. **Customer spoiler leak (`ClientSpawner.SelectProfile` + `ClientNPC.SelectStoryRemark`)** — FIXED in Phase 1; pending EditMode verification.
2. **Inspector duplicate violation accounting (`InspectorAI.RecordFinding` + `ReportUnsafeService`)** — FIXED in Phase 1; pending EditMode verification.
3. **Inspector premature freezer scrutiny (`BatchesRemaining < 4` without `grinder_choice`)** — FIXED in Phase 1; pending EditMode verification.
4. **Manager event listener leaks (`ClientSpawner`, `NightManager`)** — FIXED in Phase 1; pending verification.
5. **Fresh post-fix EditMode/PlayMode validation & Windows x64 RC rebuild** — PENDING.
6. **External acceptance gates (human playtest, reference GPU, audio audition, rights sign-off)** — PENDING (required before public release/merge).

## 6. Unmet Academic Requirements & Conflicts
- Confirmed academic traceability remains documented in `REQUIREMENTS_TRACEABILITY.md`, `REQUIREMENTS_CONFLICTS.md`, and `CUT_LIST.md`. Key open items needing team/instructor sign-off:
  - Off-screen vs. staged variations and compressed day/night clocks.
  - Exact typography/UI compromises and inherited asset licensing confirmations.
  - Human playtest evidence, 3-customer uncut clip, and defense rehearsal artifacts.
  - Prototype scenes (`Morning 1`, `Night 1`, `Night 2`) remain intentionally excluded from Build Settings due to legacy broken references.

## 7. Prioritized Roadmap
- **P0**: Phase 1 bug fixes + regression tests (`ClientSpawner`, `ClientNPC`, `InspectorAI`, `NightManager`, null-safety guards in `StoryManager`/`DeliveryCounter`), re-run `ValidateDemo`, EditMode, targeted PlayMode lanes, and rebuild Windows x64 RC.
- **P1**: Audit cooking/interaction/plate edge cases (Phase 2), Inspector 3.0 & Customer AI polish (Phases 3–4), Night & Cold Room verification (Phases 5–6), Horror/Audio/UI resolution checks (Phases 8, 10, 12), Save/Perf verification (Phases 14–15).
- **P2**: Reconcile all root docs with `403e08e`+ (marking older docs historical), optional upgrades/statistics/credits (Phase 19), WebGL candidate after Windows acceptance.
