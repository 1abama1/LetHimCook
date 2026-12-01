# Demo checklist

PASS indicates completed verification for the stated check. NOT RUN indicates runtime validation is pending. BLOCKED indicates a current dependency prevents the check.

| Check | Status | Evidence or steps |
| --- | --- | --- |
| Base commit and feature branch | PASS | Clean `shah` at `12fa7df` before branching. |
| Fetch and Git LFS | PASS | Fetch and pull completed. `git lfs fsck` passed. |
| C# compilation against cached Unity references | PASS | Roslyn compiled runtime scripts and the verification source. |
| Tracked GUIDs in enabled scene text | PASS | MainMenu and Morning reference known asset GUIDs. |
| Campaign profile fields and schedules | PASS | Both assets contain seven entries and resolvable GUIDs in the checkout. |
| Editor import and full scene validation | PASS | Live Unity 6000.3.11f1 validated both scenes and campaign presets with the saved Morning bindings. |
| EditMode test execution | PASS | 10/10 including $2,999, $3,000 and $3,500 debt cases. |
| PlayMode test execution | PASS ACROSS RUNS | Full run 6/7 with both endings passing. Subsequent focused runs passed 3/3 input, queue and bribe cases and 2/2 live arrest and contamination cases. |
| Unity Editor startup smoke test | PASS | New Game, prologue Continue, Day 1 alley, morning market and kitchen preparation. Menu video played after re-encoding. |
| A · Complete restaurant shift | PASS (assisted) | Three core recipes paid through the serving window. Seven assisted shifts each served five orders. |
| B · Police escape and arrest | PARTIAL PASS | Live CopNPC detection and arrest, one-time deduction and loot confiscation passed. Player-driven escape remains open. |
| C · Fresh versus risky food | PASS (controlled) | Correct orders paid full value. The incomplete plate was preserved. Contaminated service triggered sickness and a $0 payout. |
| D · Corbo | PARTIAL PASS | Actual roster arrival, movement, contamination suspicion and bribe outcomes passed. Manual fine and departure timing remain open. |
| E · Narrative and paranoia | PASS (assisted) | Seven briefings, Day 4 forager removed, the one-time boiler interaction and recorded paranoia progression. Manual presentation check pending. |
| F · Natural paid ending | NOT RUN | The assisted route earned $3,131 across 35 orders and paid $3,000. Player-controlled completion remains open. |
| G · Natural unpaid ending | NOT RUN | The assisted path completed at $100 and reset after Play Again. A normal-controls run remains open. |
| H · Restart and return to menu | PASS (assisted) | New Game and Play Again reset tested across both endings. |
| Accessibility and UI resolution sweep | PARTIAL PASS | Key screens inspected at 1920×1080 and 1280×720. The 1600×900 menu launched. Full inventory, pause and ending layout checks at all three resolutions remain open. |
| Windows x64 executable | PASS | Final StandaloneWindows64 succeeded with zero errors and one PSX shader warning. See Logs/windows-demo-build-report.txt. |
| Windows launch and second computer | PARTIAL PASS | Final standalone passed 1280×720 startup, Settings, prologue, night, market and service. Second-machine smoke remains open. |
| Editor frame profiling | PASS | 82 Day 1 frames and 76 Day 7 frames measured in Editor Play Mode. See MCP_TEST_REPORT.md. |
| AudioMixer routing and PSX intensity setting | NOT RUN | Existing audio sources and PSX settings are in use. Dedicated mixer routing and a PSX slider are pending. |
| Save and Continue | MISSING | The current design starts a fresh campaign from New Game or Play Again. |

See [README.md](README.md) for commands. The F10 QA panel is useful for edge cases. Natural acceptance runs use normal gameplay.
