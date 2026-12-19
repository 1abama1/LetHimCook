# Open issues and verification limits

_Updated after overhaul (`78a1ca4`) and Phase 1–2 hardening. Historical pre-overhaul notes remain preserved below where still relevant._

|Area|Reproduction or evidence|Impact and next check|
|---|---|---|
|Resolved in Phase 1 (`3693e01`)|`ClientSpawner.SelectProfile()` leaked `StoryRelated` on Days 1–3; `ClientNPC` remarks ignored story flags; `InspectorAI.RecordFinding()` double-counted `_majorFindings`; premature freezer scrutiny without `grinder_choice`; missing `OnDestroy` listener cleanup in `ClientSpawner` and `NightManager`.|Fixed and covered by EditMode regression tests (`Logs/demo-smoke-EditMode.xml`, 56/56 passed) and targeted PlayMode tests (`Logs/demo-smoke-PlayMode.xml`, 6/6 passed).|
|Interaction targeting|Set a plate beside the fryer. Stand between them after loading a patty. `IContextualInteractable` bonuses now prioritize ready/compatible stations, and `FryerTakesPriorityOverAdjacentPlateAndCleaningRestoresHygiene` passes in PlayMode.|Keep verifying by hand from multiple angles and camera positions during human playtests.|
|Unattended runs|An overnight interruption caused two historical test timeouts. The input driver now measures active frames.|Keep the machine awake for timed tests. Preserve historical failure logs even after reruns.|
|Editor diagnostics|Headless runs with graphics disabled logged render-target allocation failures. Active graphical Editor (`Morning.unity`) shows 0 console errors (2 harmless Shader Graph node-version warnings on initial import).|Do not draw visual conclusions from headless runs. Check graphical Windows player logs separately.|
|Standalone timing|Historical Windows candidate (`7e10214`) showed a D3D12 swap-chain frame stats fallback and DNS warnings reaching Unity cloud endpoints. No blocking gameplay exception was recorded.|Rebuild fresh Windows x64 RC from current HEAD and retest on the reference GPU (D3D11 & D3D12).|
|Prototype references|Morning 1 has a broken player visual reference. Night 1 and Night 2 have a broken choice button reference each.|These scenes remain intentionally excluded from Build Settings.|
|Scope and assets|Dedicated hero models (`Pasquale`, `Lorenzo`, `Felicia`, `Beatrice`), 10 staged cutscenes, nightly saves, and knife sharpening are now implemented. See [FINAL_PRODUCTION_PLAN](FINAL_PRODUCTION_PLAN.md), [cut list](CUT_LIST.md), and [audio map](AUDIO_CUE_SHEET.md).|Confirm inherited asset rights, audio mix/Foley audition, and optional scope items (seating, extra upgrades, WebGL) before public distribution.|
|Campaign saves|Progress resumes at the start of nights 2–7 via `night.json` with `.bak` recovery. Exiting mid-shift returns to the start of that night.|Check forced-exit recovery in both Showcase and Standard presets on the fresh Windows RC.|
|Delivery & external QA|Second computer, reference GPU, external human playtests, trailer capture, GitHub Issues #1–#19 check, and release approvals remain open.|No approval for public release. WebGL packaging awaits Windows RC acceptance.|

Keep the distinction between a playtest observation, a batch diagnostic, and a confirmed gameplay defect in every retest. Use the form in [PLAYTEST_REPORT](PLAYTEST_REPORT.md).
