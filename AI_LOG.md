# Engineering log

- Created `feature/full-playable-demo` at the audited `shah` HEAD, fetched refs, checked branch ancestry and verified Git LFS.
- Traced the scene, prefab and C# connections. Fixed current scene debt overrides, the player visual's orphaned override, the shared fader conflict and the audio object that persisted unrelated game managers between sessions.
- Refactored campaign sequencing, the transaction ledger, ingredient portions, order acceptance and shared modal ownership. Added campaign presets, canonical resolution, scavenging and police state changes, Corbo, a one-time story interaction and paranoia presentation.
- Reused the combined scene, plate workflow, recipes, models, UI assets and PSX rendering. Attached flashlight and footsteps to the existing player prefab.
- Added Editor validation and Windows build entry points, plus EditMode and PlayMode regression tests. Cached-reference compiler checks and static GUID scans ran. The installed Editor rejects headless startup with license error 198, so native import, tests and Windows build remain unverified.
- The five separately named narrative and design attachments were unavailable. The current English story follows the supplied brief. Compare the authored cards and endings against those documents when they are available.
- Human review needs an ordinary seven-day paid run, an unpaid run, confirmation that the inspector and cooking interactions are reachable in the authored layout, both target resolutions, and frame-time measurements.

## Narrative pass

Read all five supplied design references. Moved the story into one asset shared by both presets, restored the canon sequence, and documented the staging and the shared bakery dream.

## Phase II

- Reused the existing feature branch and checked Git LFS. Audited the six authored scenes through the live Unity Editor, repaired Morning using an idempotent scene configurator and revalidated both release scenes.
- Ran the existing test suites and expanded coverage for pointer layout, keyboard movement and overlays, the three core recipes, real window service, the dumpster interaction, debt thresholds and assisted campaign routes.
- Reproduced a long-shift queue lock and fixed the reacting NPC state being overwritten by a concurrent spawn. Verified the five Corbo route segments against the authored kitchen colliders.
- Captured the prologue and service Game View and sampled actual Editor counters. Added a readable window-order callout and contrast for the gameplay hints.

Current results are in [MCP_TEST_REPORT.md](MCP_TEST_REPORT.md).
