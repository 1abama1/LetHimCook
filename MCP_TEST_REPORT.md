> Historical reference from before the current candidate. Use [the current status](DEMO_STATUS.md) for release decisions.

# Phase II Unity test report

## Environment and tooling

- Unity Editor 6000.3.11f1, branch `feature/full-playable-demo`. Checkout and release scene registration were verified live.
- MCP exposed C# Editor execution, console inspection and camera/scene capture. The C# bridge accessed actual scene objects, serialized fields, Undo, AssetDatabase and Unity Test Framework. Game View captures used Unity ScreenCapture through the bridge. Windows computer-use recovered a blocking save dialog.
- Editor domain reload briefly interrupted MCP discovery. The AI asset generator reported an unrelated entitlement warning. No assets were generated.
- Live scene audit opened MainMenu, Morning, Morning 1, Night 1, Night 2 and NightTest_Adilet_1. Both release scenes had zero missing script components. The live build target was StandaloneWindows64 using the PC URP asset.

## Bugs and integration

| Finding | Cause and change | Evidence |
| --- | --- | --- |
| Validation rejected MainMenu | A rule required a Credits group although the authored menu contains New Game, Settings and Quit. Credits is now validated when authored. | Unity validation succeeds. |
| Boiler and second cutting board could not receive E | Their collider objects used Default, outside the player's interaction mask. Morning now puts both on Interactable. | Live scene validation checks every authored interactable collider against the player mask. |
| One plate spawn was empty | An authored auto-spawn countertop had no prefab. The configurator assigns the shared kitchen plate and links DeliveryCounter to ClientSpawner. | Unity serialized and validated both references. |
| Reputation never changed in Morning | No RestaurantReputation component existed in the scene. Configurator adds it on the systems root. | Three correct services raised the value from 50 to 62. |
| Corbo stayed still and the first route moved with the HUD | The installer lacked waypoints. The initial scene wiring inherited a screen-space Canvas transform. The final five-point route is a world-space scene root. | Physics casts cleared the kitchen obstacles. PlayMode observed arrival near the kitchen spawn and live patrol motion. |
| A customer could hold the queue indefinitely after serving | A new spawn updated the reacting head's state to WalkingToQueue, interrupting its departure. Only waiting and walking queue members now accept queue targets. | First earned-cash run reached $527 before the stall. Added a forced arrival during reaction to the three-order regression. |
| Early PlayMode prologue tests failed before gameplay | The test raycast sampled before overlay layout settled. The harness now waits for the rendered raycast and dispatches a pointer click. | Focus and actual click path verified in PlayMode. |
| Sprint battery rate was unused | Flashlight drained at walking rate in sprint. It now uses the authored sprint rate and caches its action. | Keyboard test verifies flashlight and battery use. |
| Tutorial and order visibility | Bright prep counters washed out the hint and the wall could obscure the world order bubble. Added dark hint backgrounds and a window order callout. | See `Logs/phase2-day1-RestaurantOpen.png` for the pre-polish Game View. |

## Test runs

- Baseline EditMode 7/7. Latest EditMode 10/10, including the three debt boundaries. Report `Logs/demo-smoke-EditMode.xml`.
- Baseline PlayMode 0/6 at the first-frame prologue assertion. After the raycast update, 5/6 passed. After scene integration and the night fixture fix, 6/7 passed. The earned-cash case exposed the queue issue documented above.
- The 6 passing PlayMode checks covered real keyboard inputs, three recipes and the window transaction, one successful night search, duplicate-arrest prevention, Corbo bribes, scene restart, Day 4 and the seven-day unpaid trajectory.
- The assisted unpaid run started and ended each shift with $100, served zero customers and paid zero debt. Stock changed from 15 safe portions on Day 1 to 3 safe and 13 unsafe on Day 7. Paranoia progressed 0, 3, 12, 55, 65, 77 and 92. Reputation stayed at 50. Play Again reset to Day 1 with $100.
- The first paid attempt bought only stock it could afford and used the real customer queue, cupboard, stations and counter. It logged four paid orders before the queue stall. The earlier funded QA ending test reached Day 7 and deducted exactly $3,000.
- After the queue fix the full run passed 6 of 7 cases, including earned and unpaid endings and the deterministic concurrent-arrival case. The keyboard fixture failed when the Game View lost focus. Repaired the fixture by pairing a virtual keyboard and mouse and preserving synthetic input across focus changes. Original full report in `Logs/phase2-seven-day-regression.xml`. The three focused tests passed after the fixture and scene updates. Evidence in `Logs/phase2-targeted-regression.xml`.

- Two additional scene-level cases passed. One observed actual police detection and the $35 arrest with a single alley audio loop. The second verified Corbo's patrol, preserved a rejected incomplete plate and exercised sickness, a $0 payout, +12 paranoia and inspector suspicion using a contaminated dish. Evidence in `Logs/phase2-adverse-regression.xml`.

### Earned-cash trajectory after the queue fix

The assisted run used the actual market, cupboard, preparation, customer arrivals and window delivery. Assisted phase controls and direct interaction calls bypassed walking. Cash was earned entirely from orders.

| Day | Opening cash | Purchases | Sales | Closing cash | Orders served | Stock safe / unsafe | Reputation | Paranoia |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | $100 | $0 | $532 | $632 | 5 | 6 / 0 | 70 | 0 |
| 2 | $632 | $81 | $499 | $1,050 | 5 | 7 / 0 | 90 | 3 |
| 3 | $1,050 | $72 | $499 | $1,477 | 5 | 7 / 0 | 100 | 12 |
| 4 | $1,477 | $72 | $499 | $1,904 | 5 | 7 / 0 | 100 | 30 |
| 5 | $1,904 | $72 | $499 | $2,331 | 5 | 7 / 0 | 100 | 40 |
| 6 | $2,331 | $90 | $499 | $2,740 | 5 | 7 / 2 | 100 | 52 |
| 7 | $2,740 | $108 | $499 | $3,131 | 5 | 7 / 6 | 100 | 67 |

The settlement button removed $3,000 once, leaving $131. Play Again returned to Day 1 with $100. Customer losses were outside the test's per-day logging.

## Visual inspection, performance and build

- Captured and viewed the prologue, Day 1 restaurant and order callout at 1920×1080. Evidence in `Logs/phase2-prologue-baseline.png`, `Logs/phase2-day1-RestaurantOpen.png` and `Logs/phase2-final-active-order.png`.
- Measured 82 D3D12 Editor Play Mode frames during a Day 1 shift. Main thread 7.88 ms mean, 6.73–9.64 ms range. GC allocations averaged 14,271 bytes/frame. Reported used memory averaged 3.19 GB for the Editor sampling scope. Draw calls averaged 614 and SetPass calls 31. Render thread time was unavailable in the recorder. GPU timing was unavailable in this sample. No standalone frame-rate result was recorded. Evidence in `Logs/phase2-editor-profile.txt`.
- Day 7 service sample at 1920×1080 and D3D12 measured 76 frames. Mean main thread 9.31 ms, 15,088 B/frame GC allocations, 563 draw calls and 31 SetPass calls. The latest FrameTimingManager sample reported 9.68 ms CPU and 1.03 ms GPU. The scopes differ between days. Evidence in `Logs/phase2-late-editor-profile.txt`.
- The Windows x64 pipeline succeeded on both builds with zero errors and one D3D11 PSX lighting-shader warning. The final build is LetHimCook 0.1.0 by RBS GAMES and uses Direct3D 12 or Direct3D 11. Full report `Logs/windows-demo.buildreport`. The standalone displayed MainMenu and Settings, loaded the prologue, reached the Day 1 market, bought one bun for $9 and entered the kitchen. The player log includes network and D3D12 diagnostic warnings, and showed no managed runtime exception, scene load error or shader error during this run. Evidence in `Logs/phase2-standalone-interactive.log`.

- The final 1280×720 run opened Settings and the prologue, reached the market on dawn, verified the displayed $8 salvage price and bought one bun for $9. The kitchen spawned with a $91 balance. The first customer ran out of patience and the second order reached the window without a sale. The standalone menu also displayed at 1600×900. A pixel-font glyph for `ñ` still renders as a box in the prologue. Standalone log `Logs/phase2-final-player.log`.

## Remaining manual coverage

Run both seven-day routes using normal walking and controls. Verify the menu and all overlays at 1920×1080, 1600×900 and 1280×720. Walk the full police and Corbo routes and observe suspicion, fines, sickness, audio cues and horror effects. Check existing Save/Continue limitation against demo expectations. A second-machine test and standalone profiling are independent acceptance checks.
