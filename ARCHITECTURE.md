# Architecture

| System | Owns |
| --- | --- |
| CampaignConfig | Preset timings, starting stock, difficulty, debt contract, story schedule and asset references |
| GameManager | Day number, phase timer, transitions, teleportation and arrest gate |
| StoryManager | Story flags, paranoia, service statistics and campaign panels |
| ModalPause | Ownership of simulation time by active overlays |
| PlayerEconomy | Integer cash, transaction history, ingredient stacks, salvage and debt settlement |
| RestaurantReputation | Campaign reputation, service changes and penalties on Morning's systems root |
| IngredientData / IngredientPortion | Authored definition / individual runtime freshness, contamination, processing and origin |
| ClientSpawner / ClientNPC | Window queue / order identifier, recipe, patience and reaction |
| RecipeManager | Recipe match, food evaluation and acceptance transaction |
| NightManager / DayManager | Phase lighting and activation / kitchen cleanup and tutorial markers |
| InspectorAI / CopNPC | Inspection and patrol states |
| ParanoiaPresentation | URP overrides, apparition and alley ambience filtering |

The MainMenu scene selects a preset and loads Morning. Morning has one GameManager. The state order is Prologue → Night Scavenging → Preparation → Service → Day Summary. An intermediate day opens the next story event before the next night. The final summary leads directly into Debt Settlement and Ending. Transitions acquire a pause owner, use real-time fades and release ownership after the next playable state is ready. Arrest claims the transition before applying its effects. Restart loads Morning as a fresh scene.

A portion moves from a stock stack into player hands, into a processor or onto a counter, and into a plate. Processing stamps the required activity on that portion and keeps its freshness and contamination. The window checks the current NPC's order ID and eligibility, matches the exact list, commits the NPC, clears the plate and posts one sale. The shared recipe value is limited to presentation for legacy UI.

The window references the scene's order queue. The kitchen countertops act as prep and assembly surfaces. Corbo uses the kitchen waypoints assigned on the GameManager. The scene configurator repairs the known plate, interaction layer, reputation and route bindings. The validator checks the scene list, required components and serialized gameplay references in both release scenes. The Windows build uses the validated scene list. The debug panel is compiled for the Editor and development builds.
