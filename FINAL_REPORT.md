# LET HIM COOK! • RBS Lite handoff

> [!NOTE]
> **Historical baseline notice:** The body below preserves the verified pre-overhaul handoff (runtime scene `7e10214`, packaged candidate `LetHimCook-Win64-Candidate.zip`). Subsequent overhaul commits (`238884f`–`78a1ca4`) added staged cast models (`Pasquale`, `Lorenzo`, `Felicia`, `Beatrice`), 10 Timeline cutscenes, nightly checkpoint saves (`CampaignSave`) with backup recovery, knife sharpening and seeded market discounts, PSX post-processing, and refreshed HUD/menus — passing **45/45 EditMode** (`docs/evidence/78a1ca4-EditMode.xml`) and **33/33 PlayMode** (`docs/evidence/78a1ca4-PlayMode.xml`). Phase 1 (`3693e01`) fixed premature story guests/remarks, duplicate inspector finding counts, premature cellar scrutiny, and event listener leaks — passing **56/56 EditMode** and **6/6 targeted PlayMode**. See [FINAL_PRODUCTION_PLAN.md](FINAL_PRODUCTION_PLAN.md) and [FINAL_PRODUCTION_PROGRESS.md](FINAL_PRODUCTION_PROGRESS.md) for current status. A fresh Windows x64 RC rebuild is required to package these newer commits.

**Private Windows candidate. Release acceptance remains open.** Use the [installation guide](README.md) and [rehearsal checklist](DEMO_CHECKLIST.md). The chronological [QA matrix](DEMO_QA_MATRIX.md) separates scene tests, keyboard and mouse evidence, and actual Windows observations.

## What changed

The original desk checkout at 12fa7df had uncommitted work. It remains on codex/preserve-cook-local. The attached cook-release checkout uses feature/full-playable-demo, fast-forwarded to 70ba7d0 before development. Five missing LFS objects were recovered. The baseline passed validation and 15 of 15 EditMode tests. One of 19 PlayMode tests failed because it tried to boil a no-process ingredient. The assisted baseline earned $3,095 before the last expense, leaving $89 after operating costs and payment.

The team can now run a seven-day campaign in the supplied Unity 6000.3.11f1 URP project. MainMenu and Morning are the only enabled scenes. A [six-scene inspection](docs/evidence/scene-inventory.txt) counted 267 and 538 objects respectively, with zero missing scripts and zero null material slots in those two scenes. Three broken references were confined to excluded prototypes. See [architecture](ARCHITECTURE.md) for component ownership.

|Area|Implementation and evidence|
|---|---|
|Cooking and customers|Pasta, tomato sauce and Naples ragù expand the three original orders. Recipes unlock by day and use actual stations. Timed heat, manual chopping, ingredient source, readiness, quantities, stock transfer and one payment per order are covered by scene tests.|
|Freezer and consequences|A gated walk-in replaces the boiler shortcut. The crank takes 4.5 seconds. Four finite parcels provide raw portions that require the stove. Source, hygiene, dread, time cost, illness and income are linked. The reserve test serves a cooked ragù.|
|Night and inspection|The six formerly mixed dumpster lists now separate clean stock from unsafe variants. A build validator checks the definitions. Police and confiscation remain active. Corbo's scheduled visit, station checks and payments draw on the same campaign state. Legacy sandbox incident logic is disabled during the campaign.|
|Narrative|October 1950 in Spaccanapoli. Angelo's 1945 robbery, Lorenzo, Pasquale's claim on the deed and the port route frame the dollar debt. Vincenzo's disappearance is told retrospectively after Night 3. Family demands affect Days 3 and 6. On Day 7 the family survives if the debt is paid. In the unpaid ending their deaths are implied. Both cost the deed.|
|Art and movement|Preserved the kitchen, alley, rigs and original grinder. Added a walk-in shell, parcels, moving crank, pasta and passata meshes. [Import measurements](ASSET_INVENTORY.md) cover 22 FBXs and 92 source images. Dedicated family, boss and Lorenzo rigs, precise contacts and several guest animations remain missing.|
|UI and sound|The ledger, recipe and market displays expose pricing and preparation. Five point-filtered icons address blank entries seen during Windows play. Animated notices, dread feedback, an intensity setting and six synthesized WAVs support the story. [Cue map](AUDIO_CUE_SHEET.md) identifies missing sounds and listening checks.|

## Economy and playability

Starting with $100, full household payments and seven closes require $3,106 in sales net of purchases before extraordinary costs. The original $120 daily income ceiling would prevent honest success. Prices, order pacing, reserve incentive, $18 operating cost and $40 family expense are provisional design decisions. The team should revisit them with blind players.

The [9,000-run sensitivity study](BALANCING.md) models completed orders. At four per day, median cash was $3,029 for market only, $3,100 for hybrid and $3,145 for reserve use. Respectively 666, 703 and 699 of 1,000 runs covered the debt. At three per day only three runs across all routes qualified. At five, 2,999 qualified. These results omit player navigation and cannot measure human difficulty.

The [assisted scene run](docs/evidence/verify-ledger.txt) processed 35 orders and reached $3,837 before the last fee, $3,819 at collection and $819 after settlement. Its no-sale counterpart reached zero. The tests use shortcuts for setup and progression. Consult the separate input results below for evidence of timing and movement.

## Freezer and inspection checks

Two additional runs reached the Day 4 incident and opened the freezer using E. They processed two parcels per day on Days 4 and 5. Every grind added one inventory portion. The room went from four parcels to zero and automatically returned the player to service both days. Hygiene fell to 44 and dread reached 100. Both attempts reached Corbo at 38% suspicion. In the [funded run](docs/evidence/corbo-bribe.txt) Corbo accepted $50 of $113 and left. The [empty-wallet run](docs/evidence/corbo-refusal.txt) could not end the inspection by offering a bribe. The resulting penalty deducted 10 reputation with no cash available. The reserve ragù delivery is covered separately by the scene test.

## Academic scope

All seven supplied sources were reviewed. The Pitch, Blueprint, CP1–2, CP4, Story & World Template, Checkpoint Guide and Art Bible are indexed in the [requirements register](REQUIREMENTS_TRACEABILITY.md). The [conflict log](REQUIREMENTS_CONFLICTS.md) resolves the year and city, seven versus ten days, collection cadence, production scenes, existing technology and other differences. PDF references use pages. Word sources use identifiable sections where fixed pagination was unavailable.

The register groups repeated promises by acceptance check. It is a working crosswalk, with no independent assurance that every artistic detail is captured. See its status column for the exact IDs with runtime evidence. Counts include one row per distinct ID, all priorities equally. A verified rule establishes only its stated observation. A readiness percentage would conflate authored material, test coverage and approval, so no overall percentage is assigned.

The 169 unique checks break down as follows. Runtime verification is limited to the specific observations in the register.

|Runtime verified|Integrated|Implemented|Partial|Blocked|Not started|Human verified|Approved cuts|
|---:|---:|---:|---:|---:|---:|---:|---:|
|34|33|1|86|13|2|0|0|

## Readiness by area

|Area|Assessment|
|---|---|
|Core gameplay|Playable across seven shifts. Recheck fryer and counter selection with a human.|
|Economy|A 32-order input run paid the debt. Blind pacing in Showcase and Standard remains open.|
|Narrative|The central sequence and choice are integrated. The accident and family scenes rely on text and need staging review.|
|Horror|Escalating pressure and consequences are connected. Verify the perceived progression and accessibility at each intensity.|
|Character assets|Partial. Four named character rigs remain unfulfilled. Patrol and inspector exceed the proposed secondary mesh budget.|
|Environment|Authored street and kitchen retained. The cellar works in scene tests. Finish frost, period details, lighting and occlusion review.|
|UI and UX|Controls and ledger exercised. Check the new artwork at 720p, 900p and 1080p and review typography.|
|Audio|Runtime cues and adaptive layers integrated. Specialist Foley, mix, clearance and faculty listening remain open.|
|Technical stability|See the results and exceptions below. Headless runs do not verify rendering. A full Windows soak remains outstanding.|
|Performance|Earlier standalone Day 1 service averaged 60.02 FPS at 1920 × 1200 with VSync on Intel Graphics. No last-day or reference GTX 1660 certification.|
|Academic requirements|Evidence and tracker prepared. Verify individual authorship, labs, weekly submissions, deviations and external sessions with RBS Lite.|
|Final delivery|Private local package only. External review, second PC, final recording, browser package and release approval remain open.|

## Remaining work and original promise

The playable loop connects service, scavenging, risk, guilt and the family deadline. The proposed seat-and-eat simulation, fully staged events and endings, exact Art Bible finish and complete distribution package remain incomplete. Capital upgrades and mystery cans have no implementation. Persistent saves are optional and absent. The [cut list](CUT_LIST.md) distinguishes permitted fallback scope from decisions still needing consent.

No external participants or approvals were supplied. [Testing materials](PLAYTEST_REPORT.md) are ready for ten real participants, with a three-to-five fallback only after a documented scope decision. 1ABAMA1 should verify both presets and the release hardware. Uz0r0 should review imported budgets, animation and staging. BobbikMan should review the script, horror intensity and mix. Confirm rights in [credits](ASSET_CREDITS.md), rehearse the [defense](DEFENSE_GUIDE.md) and capture actual gameplay. The [90-second timeline](RELEASE_CHECKLIST.md) is a recording plan. No trailer or fabricated footage is included. WebGL waits for Windows acceptance. No public upload, main merge or release tag was performed.

For provenance see the [process record](PROCESS_DOCUMENT.md), [AI contribution log](AI_LOG.md), [performance methodology](PERFORMANCE_REPORT.md), [open issues](KNOWN_ISSUES.md) and [exact change inventory](docs/evidence/changed-files.txt).

## Verification and delivery evidence

On the revised scene, the clean import passed [31 of 31 EditMode](docs/evidence/night-EditMode.xml) and [20 of 20 PlayMode](docs/evidence/night-PlayMode.xml), with zero skipped. The full suites ran on the release scene before the later Editor-only control tests were extended. The extended control tests compiled and ran separately. The [QA matrix](DEMO_QA_MATRIX.md) describes the original failures, assisted fixtures and repeat runs. No Unity MCP connection was available. The installed Editor opened and validated the actual project in batch mode.

**Two seven-day Showcase campaigns passed through normal controls.** The Editor runner reads state, plans movement and sends keyboard and mouse events. These sessions use actual game timers and ordinary setup, with no payment grant, forced day transition or shortcut to the ending. The machine had interruptions. The runner ignores long pauses for its own timeout checks. No claim is made about an uninterrupted wall-clock duration, human performance, visuals or sound in these runs.

|Route|Served|Receipts|Stock purchases|Family|Operating|Before debt|After debt|Play Again|
|---|---:|---:|---:|---:|---:|---:|---:|---|
|[Paid](docs/evidence/controls-paid.txt)|32|$4,002|$303|$80|$126|$3,593|$593|Day 1, $100|
|[Unpaid](docs/evidence/controls-unpaid.txt)|0|$0|$0|$40|$60|$0|$0|Day 1, $100|

The paid run sold every recipe including three fresh ragù and first cleared $3,000 on Day 6. Both avoided scavenging and left each night immediately. [Paid ledger](docs/evidence/paid-ledger.csv) and [unpaid ledger](docs/evidence/unpaid-ledger.csv) reconcile against every recorded purchase, receipt, charge and close. A separate [escape](docs/evidence/controls-escape.txt) kept two salvage and a contaminated cucumber. Serving it caused illness, zero payment, −13 reputation and +12 dread. [Arrest](docs/evidence/controls-arrest.txt) confiscated a fresh patty and contaminated bun and charged $35 once.

### Windows x64

All paths are relative to the attached project. The runtime scene revision is **7e10214**. The [complete candidate ZIP](Builds/Windows/LetHimCook-Win64-Candidate.zip) contains 53,402,824 bytes. Extract the entire folder and open LetHimCook/LetHimCook.exe. The unpacked build is also available at Builds/Windows/LetHimCook-Demo/LetHimCook.exe. Generated builds and full local logs are excluded from Git.

The [strict Windows report](docs/evidence/windows-demo-build-report.txt) records 125,234,256 build bytes, zero errors and two warnings. One concerns a zero-iteration shader loop in CustomLighting.hlsl. The other records a skipped cloud symbol upload. The non-development package passed CRC validation and hash comparison of all 184 runtime files. The packaging guard checks for debug panel, forced day and debug spawn identifiers in the managed gameplay assembly. The smoke test used Logs/FinalQA/Builds/Windows/Smoke-s6cz3lz0.

The [SHA-256](docs/evidence/LetHimCook-Win64-Candidate.zip.sha256) is `8d1efc8e20e9700f530f6911bb4ac91101b0fa832b50c8fc6d2d8a7a33458723`.

The graphical player opened Settings, the October 1950 prologue and the timed alley. The morning market displayed both new ingredient icons. Buying one passata changed cash from $100 to $94, the stack from three to four and usable stock from 21 to 22. The game entered prep and service. [Player log excerpts](docs/evidence/windows-candidate.txt) show shutdown and failed DNS lookups for Unity cloud endpoints. The earlier icon build also exited cleanly through the title menu. Full Windows ending verification is outstanding.

### Revision history

|Commit|Work|
|---|---|
|02ef6dd|Original source crosswalk and conflict decisions|
|6589e07|Original score and effects|
|9121bac|Campaign integration, service, household and cellar|
|ae9cf38|System regression coverage and Windows packaging|
|ab5b805|Five menu icons and checks|
|7e10214|Clean and unsafe night tables and validation|
|d930544|Input campaigns, alley cases and ledger reconciliation|
|b8342f0|Four-portion cellar and both inspection control routes|

See [the priority backlog](PRODUCTION_BACKLOG.md) for the follow-up work, and [the inventory](docs/evidence/changed-files.txt) for every tracked file added or changed from 70ba7d0. To obtain the exact handoff commit run `git log -1 --format=%H -- FINAL_REPORT.md` in this checkout.
