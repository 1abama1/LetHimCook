# Runtime and build ownership

Unity 6000.3.11f1, URP, C#, Input System, uGUI and TMP. The release list is MainMenu then Morning. Scene audit details including inactive objects, cameras, components, colliders and importer counts are in [the Unity report](docs/evidence/scene-inventory.txt). Only saved scene data is in that snapshot. Runtime installations require PlayMode checks.

|Owner|Boundary and failure protection|
|---|---|
|MainMenuUI, MainMenuSettingsPanel, CampaignConfig|Choose Showcase or Standard before Morning loads. Settings persist separately from transient campaign state. Both resources share NaplesNarrative and SealedBatch.|
|GameManager|Prologue → NightScavenging → MorningPreparation → RestaurantOpen → DaySummary → StoryEvent and next night, or DebtSettlement → Ending. Acquire ModalPause while changing scenes within the campaign, resetting input and teleporting the rigidbody. IsTransitioning rejects repeated progression.|
|NightManager, NightReturn, Dumpster, HomelessNPC, CopNPC|Reset alley state each night. Keep tonight's acquisitions distinct for arrest. Use the baked patrol and separate noise and sight evidence. The prototype MurderSystem is disabled.|
|PlayerController, IngredientCabinet, IngredientSelectUI|Input binds to one eligible interaction. A selection transfers an actual stack portion. Item definitions are shared assets. Per-portion state includes source, age, preparation, contamination and ruin.|
|CookingStation, Countertop, PlateDispenser, Plate|Passive heat and held manual progress have separate states. Ownership passes between hands, station, counter and plate. DayManager cleans up at closing.|
|ClientSpawner, ClientNPC, RecipeManager, DeliveryCounter|Filter by firstDay and cycle the order sequence. Patience and cadence scale with difficulty. Match multiplicities and processes before committing. Check the active order ID and plate lock before paying. Keep reactions outside the queue.|
|StoryManager, ColdRoom|Briefing event IDs gate the prefab loaded by GameManager from Resources/Campaign. Load and turn belong to the grinder, quantity and completion to StoryManager. A rejected inventory transfer restores the parcel. Leave and disable release the motor.|
|PlayerEconomy, RestaurantReputation, InspectorAI|One wallet records transactions. Apply groceries once per visit, operation costs at close and debt only on settlement. Inspector visits start at opening and end by close.|
|ParanoiaPresentation, TopDownCamera, KitchenScore, AudioManager|Scene-owned URP overrides and silhouette respond to dread. Cached references drive adaptive loops. Music, ambience and effects follow settings.|
|FrameReport|Standalone Windows player only. Local aggregate timing windows during active play. No game-state mutation, network reporting or QA UI.|

## Reproduce

Follow README for both suites. DemoBuild validates the enabled scene order, references, campaign data, player, recipes, station masks, customer settings and cues before the strict Win64 build. ProductionAudit.Inspect opens saved scenes and restores the previous setup. ProductionAudit.Verify also bakes the cellar, runs the sensitivity study and invokes Configure twice. Run it in a clean checkout and review serialized diffs. CampaignStudy.Run writes Logs/balance.csv. The audio generator is Tools/create_foley.py. Keep .meta files with assets and verify large objects with Git LFS.

Tests access Assembly-CSharp through reflection. They combine real Input System events with direct interaction calls and forced phase setup. They cannot certify navigation, perceived difficulty, UI readability or honest income within the clock. See DEMO_QA_MATRIX.
