# LET HIM COOK! • private review candidate

The current handoff is on **feature/full-playable-demo** in the cook-release worktree (post-`78a1ca4` overhaul + Phase 1–2 hardening commits). The original desk checkout and uncommitted work are separate. For installation and controls use [README](README.md). For live phase tracking see [FINAL_PRODUCTION_PLAN](FINAL_PRODUCTION_PLAN.md) and [FINAL_PRODUCTION_PROGRESS](FINAL_PRODUCTION_PROGRESS.md).

The project now includes two production scenes (`MainMenu`, `Morning`), both campaign presets (`Showcase`, `Standard`), seven days, six recipes, the walk-in cold room, Inspector Corbo with NavMesh/FSM, Vincenzo's stall and police patrols, nightly checkpoint saves (`CampaignSave`) with backup recovery, knife sharpening and seeded market discounts, ten staged cutscenes with character models (`Angelo`, `Vincenzo`, `Corbo`, `Pasquale`, `Lorenzo`, `Felicia`, `Beatrice`), adaptive 3-act horror presentation, updated HUD/menus, the final `$3,000` debt choice, and two endings. Scope exceptions and original commitments remain tracked in [REQUIREMENTS_TRACEABILITY](REQUIREMENTS_TRACEABILITY.md) and [CUT_LIST](CUT_LIST.md).

Baseline pre-Phase-1 evidence (`78a1ca4`): **45/45 EditMode** (`docs/evidence/78a1ca4-EditMode.xml`) and **33/33 PlayMode** (`docs/evidence/78a1ca4-PlayMode.xml`). Phase 1 (`3693e01`) passed **56/56 EditMode** (`Logs/demo-smoke-EditMode.xml`) and **6/6 targeted PlayMode** (`Logs/demo-smoke-PlayMode.xml`). No external human playtest participants have been recorded.

**Hold public release.** Rebuild and smoke-test a fresh Windows x64 candidate from the latest commits, then complete [A–J](DEMO_QA_MATRIX.md), [external sessions](PLAYTEST_REPORT.md), [hardware checks](PERFORMANCE_REPORT.md), rights review, and the [recording plan](RELEASE_CHECKLIST.md). No public upload, merge to `main`, tag, or WebGL build has been made.

> _Historical note:_ The earlier pre-overhaul snapshot (revision `7e10214` / `b8342f0`) reported 31 EditMode / 20 PlayMode tests and listed saves, cutscenes, and named character rigs as absent. Those items have since been implemented and verified in `238884f`–`3693e01`.
