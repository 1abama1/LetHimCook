> Historical reference from before the current candidate. Use [the current status](../DEMO_STATUS.md) for release decisions.

# Gameplay overhaul baseline

The checkout was `feature/full-playable-demo` at `26df920`. The TextMesh Pro Liberation Sans fallback font already had an uncommitted change. The build enables `MainMenu` and `Morning`. The campaign teleports between the restaurant and the street inside `Morning`, so its night actors are the production integration targets. The other `Morning` and `Night` scenes are legacy variants or test scenes.

The branch was fast-forwarded to `e82c88c` during implementation. The restored work incorporates the updated legal market, the upstream ingredient quality fields, and the authored salad model. The pre-update tracked changes remain in a local stash.

Unity MCP inspected all six gameplay scenes. It reported no missing scripts. `Morning` had a single instance of each campaign manager. It had two cutting boards, a fryer, a boiler, two officers, a plate dispenser, and the alley forager. There were no NavMesh surfaces, agents, baked navigation assets, or physics materials. AI Navigation 2.0.11 and Input System 1.19.0 were already installed. The two officer routes use markers in parallel street lanes.

The baseline EditMode run passed 10 tests. The existing PlayMode suite covers menu startup, keyboard movement, modal pause, real cooking and delivery, plate ownership, inspection, and the seven-day story. Its cooking helper expects chopping to finish automatically and needs to exercise the new input instead. The baseline console contained one Unity Assistant account warning and zero errors.

## Findings

- The player body interpolates with discrete collision detection and no dedicated low-friction material. Movement uses one acceleration value. Interaction direction follows the smoothed body rotation, and the action independently reruns the prompt search. Several gameplay shortcuts poll the keyboard alongside Input System actions.
- All four cooking stations start the same timer on placement. They have no manual processing or grace period and advertise interaction even when the player's held item cannot be used there. Existing cooked-definition swaps preserve the portion struct and its quality fields. Story batch boiling has its own path and event.
- Existing plate ownership handles dispenser replenishment, serving, and phase cleanup. Preserve the real scene's counter-based assembly path. The `AssemblyStation` component also has its own plate API, but the production scene has no instance of it.
- Officer movement uses straight-line steps and a short obstacle ray. A sprint check reads the player's live position separately from vision. There is no noise event stream or shared alert state. Flashlight detection already exposes a reliable visibility multiplier.
- The forager resets its loot flag at nightfall. Bonus loot repeats the base award, and the delayed death routine can be interrupted by a phase transition. The story already records the alley incident and removes that specific character from subsequent nights.
- The economy tracks authoritative cash, inventory portions, and a transaction history. The morning shop baseline is $9 per generic unit, junk is $8, arrest fines are $35, and the seven-day debt is $3,000. The merchant needs to share those systems and use the actual project ingredients.

## Integrated changes

- `Morning.unity` uses separately configured cutting boards, a fryer, and a boiler with authored surface anchors. The boards animate the existing knife sprite with a restrained impact cue. The stove feedback uses the existing audio system and a URP particle material.
- `Powar.prefab` uses the Player action map and a low-friction capsule material. The body interpolates and uses continuous dynamic collision detection. Movement direction supplies immediate interaction facing while the body rotates at a configurable rate.
- The player validates line of sight, range, action availability, and the facing cone before performing the same primary target selected for the prompt. Processing has its own target. Holding the processing input advances the loaded board, and releasing it, leaving range, or opening a modal pauses it. Partial chopping belongs to the loaded station and is discarded when the unfinished ingredient is collected. The original portion metadata travels with each transfer.
- Stoves process unattended and stay ready during their grace period. A missed grace period yields a ruined portion that can be removed and discarded. The story batch retains its separate timed narrative action. Plates use the existing dispenser, counter and delivery ownership path.
- `Morning Street NavMesh.asset` contains the baked street geometry. Both regular officers and the reserve patrol use NavMesh agents. Sight and heard positions are recorded separately. Officers share a snapshot with nearby colleagues when a chase starts, and search ends on a timer. The campaign tracks global Heat separately from each officer's suspicion.
- The alley NPC owns the trading session, stock, trust and one-time loot flags. The UI uses the existing dialogue font, event system and modal pause. Merchant transactions commit through the economy and retain ingredient quality. The canonical alley event still removes the forager. Existing story flags and the campaign's original combat availability are preserved.
- Daily earnings, purchases, salvage, penalties, operating costs and debt continue to use the same economy ledger. Remaining junk is sold at the close of service, then the operating charge is paid from available cash.

## Controls

| Action | Keyboard | Gamepad |
|---|---|---|
| Move | WASD or arrows | Left stick |
| Pick up, place, talk, serve | E | South button |
| Chop | Hold Space | Hold West button |
| Sprint | Shift | Right shoulder |
| Toggle sneak | Ctrl or C | East button |
| Toggle hide | F | Press left stick |
| Toggle flashlight | G | North button |
| Recipe book | R | |
| Inventory | Tab | |
| Day market | B | |
| Pause or close the current overlay | Escape | Start |

## Balance

| Setting | Value |
|---|---|
| Walking, sprint and sneak | 5 m/s, ×1.6, ×0.5 |
| Acceleration and braking | 40 and 55 m/s² |
| Body rotation, analog dead zone, input buffer | 1080°/s, 0.15, 0.12 s |
| Interaction | 1.5 m with a 100° half-angle and 0.16 m selector hysteresis |
| Stove grace period and warning | 5 s by default, with a cue 1.5 s before the end |
| Night Heat bands | Wanted 1 through 5 at Heat 0, 20, 40, 65 and 85 |
| Heat from confirmed chase, alarm, officer-witnessed crime and arrest | 8, 14, 22 and 18 |
| Heat decay and reserve patrol | 0.2/s after 16 s without an increase, 8 after service, reserve at Wanted 3 |
| Initial merchant trust and refusal | 55 and below 20 |
| Merchant stock | 3 listings per night at ordinary trust, with limited quantities and changes by trust |
| Merchant buy prices | Tomato $5, cucumber $4, bun $4, patty $7, vodka $6, battery $5 |
| Merchant quality | Up to 38 points of additional freshness loss, 32% chance of additional contamination capped at 42 |
| Legal market and ingredient resale | $9 per ingredient at the market, $1–$3 per eligible ingredient sold to the merchant |
| Revenue and operating costs | Burger $125, salad $105, vodka $72 before quality adjustments, $6 operating expense each service |
| Junk, fine, and debt | $8 per junk, $35 arrest fine, $3,000 debt |

## Verification

- Unity's demo validator passed after scene integration. EditMode passed 15 of 15 tests. Unity MCP confirmed both regular patrol routes and the reserve route were complete and could reach the street spawn. The two regular routes each had a multi-corner leg around street geometry.
- PlayMode began through the Unity Test Runner. Its log recorded five real deliveries and $532 of revenue during the first assisted campaign shift. The run was stopped before the test runner wrote the full result because the editor process made an unexpected connection to a mining pool. The retained PlayMode XML predates this run and cannot be used as its result.
- After the editor restart, the demo validator and all 15 EditMode tests passed again. The restarted PlayMode run completed the first shift and began the second day. The same suspicious modules appeared in the new editor process during that run, so PlayMode was stopped again. Neither attempt produced a current complete PlayMode report.
- Source and scene changes remain in the workspace. The full PlayMode suite, including the added keyboard and gamepad, cooking, police and merchant scenarios, needs a run in a clean Unity Editor before release.

## Modified project files

| Area | Files |
|---|---|
| Scene and prefab | `Assets/Scenes/Morning.unity`, `Assets/Prefabs/Powar.prefab` |
| Input and player | `InputSystem_Actions.inputactions`, `PlayerController.cs`, `InteractionMarker.cs`, `TopDownCamera.cs`, `FootstepSystem.cs`, `FlashlightController.cs` |
| Kitchen | `CookingStation.cs`, `IngredientData.cs`, `IngredientCabinet.cs`, `IngredientPickup.cs`, `Countertop.cs`, `AssemblyStation.cs`, `Plate.cs`, `PlateDispenser.cs`, `DeliveryCounter.cs` |
| Night | `CopNPC.cs`, `NightNoise.cs`, `Dumpster.cs`, `MurderSystem.cs`, `HomelessNPC.cs`, `NightMerchantStock.cs`, `DA_Homeless.asset` |
| Campaign | `CampaignConfig.cs`, `GameManager.cs`, `NightManager.cs`, `StoryManager.cs`, `InspectorAI.cs`, `PlayerEconomy.cs` |
| UI | `AutoPauseMenu.cs`, `IngredientSelectUI.cs`, `RecipeBookUI.cs`, `ShopUI.cs`, `NightMerchantUI.cs`, `StealthIndicator.cs`, `WorldSpaceBar.cs` |
| New assets | `CookingParticles.mat`, `PlayerSlide.physicMaterial`, `NightMerchantStock.asset`, `Morning Street NavMesh.asset`, with Unity metadata |
| Editor and tests | `DemoConfiguration.cs`, `DemoRulesTests.cs`, `DemoSceneTests.cs` |

The Unity scene references, NavMesh bake, physics material and merchant asset are saved. A full rerun and playtest in a clean editor are the outstanding Unity steps. Running the old prototype scenes is outside the production-scene verification.
