# Production backlog

> [!NOTE]
> **Historical baseline notice:** This backlog reflects the pre-overhaul snapshot (`7e10214` / `b8342f0`). Since then, dedicated hero rigs (`Pasquale`, `Lorenzo`, `Felicia`, `Beatrice`), 10 staged cutscenes, nightly checkpoint saves (`CampaignSave`), knife sharpening, seeded market discounts, PSX grading, and Phase 1 bug fixes (`3693e01`) have landed. Track active release status in [FINAL_PRODUCTION_PLAN.md](FINAL_PRODUCTION_PLAN.md) and [FINAL_PRODUCTION_PROGRESS.md](FINAL_PRODUCTION_PROGRESS.md).

Work from the [169 acceptance checks](REQUIREMENTS_TRACEABILITY.md). Each group below shares a follow-up action. A successful control run covers only the events it logged. Preserve that coverage when closing gaps. Suggested ownership follows the team roles and does not certify individual authorship.

## P0 • acceptance before release

|Register IDs|Owner and work|Evidence to collect|
|---|---|---|
|CORE-001–002, STORY-015–016|BobbikMan and 1ABAMA1 should run the actual Windows candidate to both outcomes with new players.|Uncut clips of setup, settlement, family outcome and fresh restart. Record comprehension separately.|
|CORE-006–007, COOK-001, COOK-009|1ABAMA1 should pause with a held plate, near a burner and during a dialogue. Try the plate next to the fryer from both sides. Close with an ingredient still held.|Prompt and control recovery, one return per unused portion, no stale order, modal, route or music after restart.|
|ECON-001, NIGHT-003–004|Repeat the escape route. Compare crouch, light and noise. Sell retained salvage and verify the next night.|Stock, battery, visibility and one sale for $8 per item. Check that a searched bin reopens only on the next night.|
|NPC-003–004|Uz0r0 should compare a timeout, safe handoff and sick guest at the window.|Queue advances, correct pose and reputation stars, with no overlapping guest or double receipt.|
|QA-001–002, QA-004|Exercise the bin, cellar, stove and service in one continuous session. Repeat high dread at minimum and maximum effect settings. Compare both presets.|Windows video and sound, baseline and late memory samples, timestamps, full test XML and actual player throughput.|

## P1 • original design commitments

|Register IDs|Work and dependency|Exit check|
|---|---|---|
|CORE-008–010, COOK-003, ECON-005–010|1ABAMA1 should review the compressed hours, E-based handoffs, pricing and risk adaptations against the conflict log and blind data.|Record a team decision per difference, then test both clocks and debt boundaries.|
|NIGHT-007–008, STORY-001–014|BobbikMan should review Vincenzo, the incident, family visits and the collector. Approve the off-screen choices or supply new staging.|Read the story in game in order. Verify missing-person continuity, family safety during modal scenes and the link to the deed.|
|FREEZER-002–003, 005, 007 and AUDIT-002–005|The four-portion test passed. Check the exhausted gate on Day 6 and the optional inspection schedule. Resolve the thermometer, wine, closure and storage substitutions.|Retain the two existing Corbo outcomes. Verify a fine with positive cash and that the exhausted room cannot be refilled.|
|NPC-006–007, CHAR-001–011|Uz0r0 should bring inspector and patrol budgets into review, finish gestures, obtain the missing hero rigs and decide the seating scope.|See [character briefs](ASSET_INVENTORY.md). Verify camera silhouettes, contacts, carry offsets and body clearance.|
|ART-001–014, ENV-001–006, PIPE-001–010|Review period dressing, palette, exporter scale, lighting, pivots, materials and platform overrides. Keep original GUIDs.|Comparable captures and import totals by asset. Revalidate navigation and interactions after any geometry edit.|
|HORROR-002–006, AUDIO-001–008, UI-001–004 and 006–007|BobbikMan and 1ABAMA1 should audition the [cue map](AUDIO_CUE_SHEET.md), verify horror accessibility and test text and prompts at each size.|Evidence from display, speaker and headphone checks. Confirm timers stay usable and overlays suppress input.|

## P2 • review and delivery

1. Resolve proposed additional features ECON-012–013 and remaining dressing FREEZER-008–010 and STORY-017–021. Record decisions in [the cut list](CUT_LIST.md).
2. Complete QA-005–008 and PERF-001–002 with actual participants, a second physical PC and target hardware. Keep consent, outcomes and comparison logs.
3. Close TEAM-001–006 with individual attribution, source and license records, actual weekly work, the three-customer clip and a defense rehearsal.
4. Follow RELEASE-002–004 in [release order](RELEASE_CHECKLIST.md). Keep Windows primary. Browser packaging waits for Windows acceptance. Capture real footage, clear rights and require an explicit release decision before publication or tagging.
