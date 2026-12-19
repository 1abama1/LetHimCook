> Historical reference from before the current candidate. Use [the current status](DEMO_STATUS.md) for release decisions.

# LET HIM COOK! repository audit

Baseline `12fa7df36baba51c2a2e6d9ef6f8e25747a5fc7d` on `shah`. The checkout was clean before work. The requested feature branch was created locally. Fetch, LFS pull and LFS fsck completed. `adilet` is an ancestor, with 12 commits exclusive to `shah` and zero exclusive to `adilet`. The PSX additions are already present.

The build settings load MainMenu first and Morning second. Morning combines the kitchen, service window and alley. Morning 1, Night 1, Night 2 and NightTest_Adilet_1 are excluded from the build. Morning carries scene-local systems alongside authored environment and character prefabs. The systems prefab also contains separate defaults. The project pins Unity 6000.3.11f1, URP 17.3.0, AI Navigation 2.0.11, Input System 1.19.0 and Unity Test Framework 1.6.0.

| Priority | Baseline finding | Evidence |
| --- | --- | --- |
| P0 | Unity batch verification blocked by licensing | Editor exits 198 with “No valid Unity Editor license found”. |
| P0 | A recipe match could pay out before a customer accepted the order | RecipeManager mutates currency before DeliveryCounter locates a customer. |
| P0 | Required processing could lose an ingredient or fail to change it | CookingStation takes from the player before validation, and both Patty assets lack a cooked variant. |
| P0 | The old campaign opened a night at the final deadline and declared success without a payment | GameManager and StoryManager share phase transitions, with obsolete serialized three-day values. |
| P0 | Modal owners independently restored the simulation | Shop, StoryManager, pause and ending write the global time scale directly. |
| P1 | Arrest could charge outside the active night and confiscate unrelated spoiled inventory | TriggerArrest charged before validating the phase, and PlayerEconomy selected based on spoilage. |
| P1 | Kitchen cleanup could delete plates as they were being replaced | DayManager reset countertops and then destroyed all plates. |
| P1 | A single shared active recipe interleaved order presentation and economy | RecipeManager had global mutable recipe and ingredient state. |
| P1 | Corbo’s bribe was unreachable from standard player input | InspectorAI did not implement an interaction. |
| P1 | Dialogue coverage was incomplete | The repository contains one authored dialogue asset. |
| P2 | No trusted frame-time or seven-day balance measurements | Baseline build was pre-existing and did not correspond to the new changes. |

Implementation order: stabilize servicing and inventory, establish phase ownership and modal timing, connect night and inspector outcomes, integrate campaign narrative and settlement, then validate scene references and build.

## Integration findings after implementation

- Static GUID scans resolve both enabled scenes and both campaign assets. The removed Morning hold-visual override pointed to f265961c91e838d4a8b805997a4b1f78. Authored ingredient models remain assigned. The disabled scenes and unused HUD_Canvas 1 prefab still contain old unresolved references.
- MainMenu and Morning have no nonempty serialized UnityEvent method names in scene-local YAML. The excluded NightTest_Adilet_1 carries a legacy AddIngredient callback. The active gameplay path uses window order acceptance and runtime phase listeners.
- Morning uses HUD_Canvas 2 and Powar. Customers use NPC1, NPC2 and NPC3, each with ClientNPC. Delivery returns plates to its authored anchor. Morning has a fryer, cutting stations, a boiler, stock cupboard, prep counters, trash cans, two police and six dumpsters. Customer movement uses the authored three-point route. Morning has no baked NavMesh reference.
- The shared AudioManager lived on the root also carrying the campaign managers. Removing scene persistence from that root prevents old managers and listeners from surviving a restart. The previous phase overlay shared a CanvasGroup with ScreenFader. The active scene now gives that group one owner.
- Powar now carries the flashlight and footstep components. The HUD displays the held ingredient name even for a missing optional fallback model.
- The remaining risks are native Editor import and runtime scene verification, encounter pathing in the actual geometry, seven-day balance, presentation, and measured frame time. These are reflected in the checklist.

| Excluded asset | Unresolved GUID at baseline |
| --- | --- |
| Morning 1 | f265961c91e838d4a8b805997a4b1f78 |
| Night 1 and Night 2 | b74afaa400432d34ab791dc6b797e833 |
| NightTest_Adilet_1 | 2d90abb4ffdd80442a2300b29eb6f4e5 |
| HUD_Canvas 1 | 777dbb930fb8dde46b1a18056c1356ab |

Static comparison with the audited commit found no newly unresolved local file IDs in the active scene and prefabs. Unity importer subobjects, collider and Animator behavior await the Editor.

## Phase II live Editor reconciliation

Unity MCP opened all six scenes in `Assets/Scenes`. MainMenu and Morning had zero missing script components. Both release scenes, both campaign assets and the selected Windows target were verified. The four prototype scenes remain outside the build scene list.

Live validation found the optional Credits mismatch, two kitchen colliders outside the player mask, an empty plate-spawn slot, no reputation component and no Inspector waypoints. Morning now has explicit bindings for those gameplay systems. The collider path test identified the island and trash can on the first Corbo route. Five corrected segments passed the sweep. The assisted campaign uncovered a customer reaction interrupted by a concurrent arrival after the fourth sale. Queue targets now apply to queue states and the regression reproduces that arrival timing.

See [DEMO_STATUS.md](DEMO_STATUS.md) and [MCP_TEST_REPORT.md](MCP_TEST_REPORT.md) for the release and regression results.
