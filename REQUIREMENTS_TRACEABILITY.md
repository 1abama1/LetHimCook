# Promise register and candidate verification

Reviewed the 17-page Pitch (P), 11-page Blueprint (B), 13-page CP1–2 (C), 12-page CP4 (D), Story & World Template (S), Checkpoint Guide (K) and RBS Lite Art Bible (G). Numbers after PDF letters are pages. G uses numbered sections and K uses checkpoint numbers or headings. Neither Word file stores rendered page boundaries. S uses sections. This avoids inventing pagination. S and C mood boards are direction only.

The [production backlog](PRODUCTION_BACKLOG.md) groups remaining work in priority order. Each row is an acceptance check. Repeated promises share one ID. C = canon, F = flavor, T = technical specification, D = deliverable. Priorities are the work order within each category, P0 before P1 before P2. Unless specified, play checks depend on MainMenu → Morning in both presets, the corresponding Assets/Scripts class and serialized resources. Inspect means source or asset review only. No runtime evidence is implied by INTEGRATED. Where the original differs, see REQUIREMENTS_CONFLICTS. Art checks require a visual comparison and budget report, audio checks require a listening pass, and human gates require signed observations.

**Reading the evidence.** Intake snapshot is Git 02ef6dd. The status below is per grouped acceptance check. RUNTIME_VERIFIED means exercised by production-scene PlayMode tests or the local player within the stated limits. It does not certify an unassisted campaign. INTEGRATED includes wired behavior still awaiting the specified observation. IMPLEMENTED covers authored artifacts. PARTIAL includes deliberately different adaptations awaiting review. BLOCKED records a concrete dependency. See [QA](DEMO_QA_MATRIX.md), [import measurements](ASSET_INVENTORY.md), [audio map](AUDIO_CUE_SHEET.md) and [release gates](RELEASE_CHECKLIST.md) for evidence and outstanding checks. No human sign-off is implied.

|ID|Priority|Source|Class|Required observation / acceptance|Implementation and dependency|Verification or gap|Status|
|---|---|---|---|---|---|---|---|
|CORE-001|P0|P2–5 C5–6,11 B1–5 G1 K Scope|C|Single player arcade management and psychological horror for mature audiences|GameManager + StoryManager|Inspect and run full campaign|INTEGRATED|
|CORE-002|P0|P2–5 C5–6,11 B1–5 G1 K Scope|C|Timed kitchen, capital and stock decisions affect family survival|GameManager + StoryManager|Inspect and run full campaign|INTEGRATED|
|CORE-003|P0|P2–5 C5–6,11 B1–5 G1 K Scope|C|Seven playable days with night, market, preparation, service and summary|GameManager + StoryManager|Both normal-control Showcase campaigns and assisted scene campaigns reached settlement.|RUNTIME_VERIFIED|
|CORE-004|P0|P2–5 C5–6,11 B1–5 G1 K Scope|C|One final $3000 settlement after Day 7|GameManager + StoryManager|Control and scene runs confirmed payment once, refusal by insufficient funds and restart.|RUNTIME_VERIFIED|
|CORE-005|P0|B4,8,10 G2.3 K Scope|T|Day and night transitions retain inventory and money|GameManager + ModalPause|Both ResolveCampaign routes, see day ledger and closing assertions|RUNTIME_VERIFIED|
|CORE-006|P0|B4,8,10 G2.3 K Scope|T|Modal dialogue freezes player and service|GameManager + ModalPause|Pause, summary, menu and wallet reset exercised. Inspect all nested panels and retained flags|INTEGRATED|
|CORE-007|P0|B4,8,10 G2.3 K Scope|T|Restart and menu reset all campaign state|GameManager + ModalPause|Play Again at $100 on Day 1 passed twice. Scene tests cover return to menu. Audit every remaining flag.|INTEGRATED|
|CORE-008|P1|G2.3,2.5|C|08:00 contract and 20:00 collection|StoryManager + GameManager|ClockMinute starts prep at 08:00. Day 7 closes at 20:00. Confirm the collection card and clock together on screen.|INTEGRATED|
|CORE-009|P1|G2.3,2.5|C|23:00–03:00 scavenging|StoryManager + GameManager|ClockMinute and NaplesNarrative. Check local time against actual transitions|INTEGRATED|
|CORE-010|P1|G2.3,2.5|C|11:30–15:00 and 18:00–22:00 service|GameManager|HUD skips the interval. One continuous service and earlier Day 7 close|PARTIAL|
|COOK-001|P0|G1.3,1.4,4 B4,10 P16|T|Movement, sprint stamina, stealth and prompt accuracy|Powar + PlayerController|GameKeyboard and control runs use walking, sprint, turns and contextual prompts. Adjacent fryer and plate selection needs human review.|INTEGRATED|
|COOK-002|P0|G1.3,1.4,4 B4,10 P16|T|Physics pickup, carry and station snapping|Powar + PlayerController|ThreeWindowOrders, SaladModel, TenOrders and assisted campaigns|RUNTIME_VERIFIED|
|COOK-003|P1|G1.4,4|T|Raycast drag, drop and throw|PlayerController|Replaced with E and placement, confirm equivalence|PARTIAL|
|COOK-004|P0|G1.3,4,6.1 B4–7,10 K Scope|T|Acquire and store portions with provenance|IngredientCabinet, CookingStation, Plate, Countertop, DeliveryCounter|ThreeWindowOrders, SaladModel, TenOrders and assisted campaigns|RUNTIME_VERIFIED|
|COOK-005|P0|G1.3,4,6.1 B4–7,10 K Scope|T|Chop manually and retain progress while paused|IngredientCabinet, CookingStation, Plate, Countertop, DeliveryCounter|CuttingBoardUsesSpace plus interrupted processing|RUNTIME_VERIFIED|
|COOK-006|P0|G1.3,4,6.1 B4–7,10 K Scope|T|Fry with timer, ready feedback and burn state|IngredientCabinet, CookingStation, Plate, Countertop, DeliveryCounter|PassiveStoves with Patty and Pasta, overcook and rejected plating|RUNTIME_VERIFIED|
|COOK-007|P0|G1.3,4,6.1 B4–7,10 K Scope|T|Boil with timer and grace window|IngredientCabinet, CookingStation, Plate, Countertop, DeliveryCounter|PassiveStoves with Patty and Pasta, overcook and rejected plating|RUNTIME_VERIFIED|
|COOK-008|P0|G1.3,4,6.1 B4–7,10 K Scope|T|Assemble on a clean plate and reject incorrect quantities|IngredientCabinet, CookingStation, Plate, Countertop, DeliveryCounter|ThreeWindowOrders, SaladModel, TenOrders and assisted campaigns|RUNTIME_VERIFIED|
|COOK-009|P0|G1.3,4,6.1 B4–7,10 K Scope|T|Complete delivery once and return unused stock after closing|IngredientCabinet, CookingStation, Plate, Countertop, DeliveryCounter|Duplicate service and close tested. Audit every leftover stack independently|INTEGRATED|
|COOK-010|P0|G1.3,4,6.1 B4–7,10 K Scope|T|Serve Burger, Salad and Vodka|IngredientCabinet, CookingStation, Plate, Countertop, DeliveryCounter|ThreeWindowOrders, SaladModel, TenOrders and assisted campaigns|RUNTIME_VERIFIED|
|COOK-011|P1|G1.3,2.5,6.1 P16|C|Boil semolina pasta|Morning RecipeManager + Recipe_Pasta / Recipe_Salsa|AssistedSevenDays processes the expanded rotation and checks actual receipts|RUNTIME_VERIFIED|
|COOK-012|P1|G1.3,2.5,6.1 P16|C|Prepare tomato sauce|Morning RecipeManager + Recipe_Pasta / Recipe_Salsa|AssistedSevenDays processes the expanded rotation and checks actual receipts|RUNTIME_VERIFIED|
|COOK-013|P1|G1.3,2.5,6.1 P16|C|Serve signature Neapolitan ragù from fresh or risky mince|Recipe_Ragu, ColdRoom, RecipeManager|Control run sold three fresh ragù. ReserveMakesOneRiskyRaguAndTriggersConsequences covers the other source.|RUNTIME_VERIFIED|
|ECON-001|P0|B3–8 G2.2–5 K Decisions|C|Market purchases cost money, junk brings cash|PlayerEconomy + RecipeManager|Price, shopping and ledger tested. Confirm salvage sale manually|INTEGRATED|
|ECON-002|P0|B3–8 G2.2–5 K Decisions|C|Quality ages and contaminated stock changes payout|PlayerEconomy + RecipeManager|Late campaign aging, CorboPatrols and contaminated delivery|RUNTIME_VERIFIED|
|ECON-003|P0|B3–8 G2.2–5 K Decisions|C|No premature debt or duplicate settlement|PlayerEconomy + RecipeManager|DaySevenUnpaid, AssistedSevenDays, EditMode exact thresholds and repeat guard|RUNTIME_VERIFIED|
|ECON-004|P0|B3–8 G2.2–5 K Decisions|C|Patron sickness reduces reputation and income|PlayerEconomy + RecipeManager|Late campaign aging, CorboPatrols and contaminated delivery|RUNTIME_VERIFIED|
|ECON-005|P1|G2.2–5 B5,7–8|C|Honest income near $120 versus $428.57 daily need and 65% food cost|Showcase and Standard|Model safe and risky routes and compare actual runs|PARTIAL|
|ECON-006|P1|G2.2–5 B5,7–8|C|Tomato $5 and meat $15, free risky dumpster goods|IngredientData, ShopUI + Dumpster|Shop prices serialized. Verify scavenged variants in alley|INTEGRATED|
|ECON-007|P1|G2.2–5 B5,7–8|C|Zero cost story unit, margin rises from $2.50 to $8|RecipeManager, InspectorAI, ClientSpawner|See BALANCING. Reputation affects cadence and safe payout. Story premium and audit odds adapted|PARTIAL|
|ECON-008|P1|G2.2–5 B5,7–8|C|Increasing cost pressure including proposed $800 interest|RecipeManager, InspectorAI, ClientSpawner|See BALANCING. Reputation affects cadence and safe payout. Story premium and audit odds adapted|PARTIAL|
|ECON-009|P1|G2.2–5 B5,7–8|C|Reputation changes tolerance and tips|RecipeManager, InspectorAI, ClientSpawner|See BALANCING. Reputation affects cadence and safe payout. Story premium and audit odds adapted|PARTIAL|
|ECON-010|P1|G2.2–5 B5,7–8|C|Customer poisoning accumulates 20% suspicion risk|RecipeManager, InspectorAI, ClientSpawner|See BALANCING. Reputation affects cadence and safe payout. Story premium and audit odds adapted|PARTIAL|
|ECON-011|P1|G2.4|C|Felicia collects $40 on days 3 and 6|PlayerEconomy|Campaign ledger reflects full and capped household collections. EditMode guards duplicates|RUNTIME_VERIFIED|
|ECON-012|P2|B5–7|T|Capital purchases upgrades|ShopUI + Dumpster|Confirm cut or design|NOT_STARTED|
|ECON-013|P2|B5–7|T|Unlabelled mystery cans carry critical risk|ShopUI + Dumpster|Confirm cut or design|NOT_STARTED|
|NIGHT-001|P0|B6–8,10 C11 G4,6.1 P16|T|One timed search per dumpster per night|NightManager, Dumpster, CopNPC, FlashlightController|NightLootIsAwardedOnce and LivePoliceArrest|RUNTIME_VERIFIED|
|NIGHT-002|P0|B6–8,10 C11 G4,6.1 P16|T|Fresh and spoiled loot plus salvage|NightManager, Dumpster, CopNPC, FlashlightController|Control arrest run found a fresh patty and contaminated bun. Escape retained a cucumber and two salvage.|RUNTIME_VERIFIED|
|NIGHT-003|P0|B6–8,10 C11 G4,6.1 P16|T|Flashlight cone and battery|NightManager, Dumpster, CopNPC, FlashlightController|Run escape, arrest and next-night reset|INTEGRATED|
|NIGHT-004|P0|B6–8,10 C11 G4,6.1 P16|T|Noise, vision and stealth change pursuit|NightManager, Dumpster, CopNPC, FlashlightController|StreetPolice tests sight versus noise. Both normal-input trials reached Chase. Check crouch detection separately.|INTEGRATED|
|NIGHT-005|P0|B6–8,10 C11 G4,6.1 P16|T|Arrest ends search, fines once and takes tonight’s haul|NightManager, Dumpster, CopNPC, FlashlightController|Arrest trial restored stock to 21 and deducted $35 once. See controls-arrest.|RUNTIME_VERIFIED|
|NIGHT-006|P0|B6–8,10 C11 G4,6.1 P16|T|Return to restaurant before or at dawn|NightManager, Dumpster, CopNPC, FlashlightController|Return via the entrance with E in control runs. The first standalone session also reached the morning market at dawn.|RUNTIME_VERIFIED|
|NIGHT-007|P1|G2.3–5|C|Vincenzo competes for the same food on Night 3|HomelessNPC + DA_Homeless|AlleyMerchant and ResolveCampaign cover trade and disappearance. Struggle told retrospectively|PARTIAL|
|NIGHT-008|P1|G2.3–5|C|Avoidance or confrontation leads to controlled incident|HomelessNPC + DA_Homeless|AlleyMerchant and ResolveCampaign cover trade and disappearance. Struggle told retrospectively|PARTIAL|
|FREEZER-001|P1|G2.2,4,6.1 P16|C|Walk-in cold storage, latch and story gate|PF_Station_Freezer, ColdRoom + StoryManager|Two Day 4 and Day 5 inspection trials entered with E and returned at opening.|RUNTIME_VERIFIED|
|FREEZER-002|P1|G2.2,4,6.1 P16|C|Four finite batches, no renewal|ColdRoom + StoryManager|Each inspector trial consumed two portions per day. Four to zero across Days 4 and 5. Verify persistence after Day 5 separately.|RUNTIME_VERIFIED|
|FREEZER-003|P1|G2.2,4,6.1 P16|C|Sequential E processing for 4.5 seconds|ColdRoom + CampaignConfig|Two E prompts per portion in the Corbo input runs. Grind and prep penalty together consumed about 6.5 seconds each.|RUNTIME_VERIFIED|
|FREEZER-004|P1|G2.2,4,6.1 P16|C|Separate grinder crank and output|PF_Station_Freezer, ColdRoom + StoryManager|Four outputs checked against actual stock counts on each inspection route.|RUNTIME_VERIFIED|
|FREEZER-005|P1|G2.2,4,6.1 P16|C|15 paranoia per batch and 30 second prep penalty|StoryManager.FinishGrinding|+15 tested. Additional penalty is 10% of prep instead of 30 s|PARTIAL|
|FREEZER-006|P1|G2.2,4,6.1 P16|C|Serve processed output after stove|RecipeManager + SealedBatch|ReserveMakesOneRiskyRaguAndTriggersConsequences checks a processed reserve order and dread.|RUNTIME_VERIFIED|
|FREEZER-007|P1|G2.2,4,6.1 P16|C|Unsafe exposure before opening risks incarceration|GameManager + InspectorAI|Forced return at opening and financial penalty replace incarceration|PARTIAL|
|FREEZER-008|P2|G2.2|F|Steel groan and condensation|CellarArt, AudioManager, ParanoiaPresentation|Frost panels, rail, latch and written Lorenzo line. Missing condensation, herbs, reflection and voice|PARTIAL|
|FREEZER-009|P2|G2.2|F|Rosemary, rail, hooks and frost|CellarArt, AudioManager, ParanoiaPresentation|Frost panels, rail, latch and written Lorenzo line. Missing condensation, herbs, reflection and voice|PARTIAL|
|FREEZER-010|P2|G2.2|F|Lorenzo reflection and sarcastic whisper|CellarArt, AudioManager, ParanoiaPresentation|Frost panels, rail, latch and written Lorenzo line. Missing condensation, herbs, reflection and voice|PARTIAL|
|NPC-001|P0|K2 B7,10 G2.3,4,6.2|T|Enter, order, wait with patience|ClientSpawner + ClientNPC|Window, reaction concurrency and ten consecutive orders|RUNTIME_VERIFIED|
|NPC-002|P0|K2 B7,10 G2.3,4,6.2|T|Correct meal pays and frees window|ClientSpawner + ClientNPC|Window, reaction concurrency and ten consecutive orders|RUNTIME_VERIFIED|
|NPC-003|P0|K2 B7,10 G2.3,4,6.2|T|Bad meal or timeout causes dissatisfaction|ClientSpawner + ClientNPC|Rejection and illness exercised. Review timeout and visual feedback|INTEGRATED|
|NPC-004|P0|K2 B7,10 G2.3,4,6.2|T|Sickness reaction and star loss|ClientSpawner + ClientNPC|Rejection and illness exercised. Review timeout and visual feedback|INTEGRATED|
|NPC-005|P0|K2 B7,10 G2.3,4,6.2|T|Reacting and leaving clients cannot rejoin queue|ClientSpawner + ClientNPC|Window, reaction concurrency and ten consecutive orders|RUNTIME_VERIFIED|
|NPC-006|P1|K2 G2.3,3.4|T|Sit, eat, then leave|NPC1–3 + service window|Observe consumption at pass and review seating cut|PARTIAL|
|NPC-007|P1|K2 G2.3,3.4|T|Diverse laborers and clerks with dynamic dialogue|NPC1–3 + service window|Observe consumption at pass and review seating cut|PARTIAL|
|AUDIT-001|P1|G2.3–6,6.3 P16 K3|C|Day 5 audit commissioned by Pasquale|InspectorAI|Day 5 patrol reached with E in both inspection trials. Pasquale text reviewed separately.|RUNTIME_VERIFIED|
|AUDIT-002|P1|G2.3–6,6.3 P16 K3|C|Random Day 4–6 inspection after more than three sick patrons|InspectorAI|CorboSchedule covers probability boundaries. Live random extra visit pending|INTEGRATED|
|AUDIT-003|P1|G2.3–6,6.3 P16 K3|C|Check cleanliness and temperature at counters|InspectorAI|Hygiene and burnt stations tracked. No separate thermometer simulation|PARTIAL|
|AUDIT-004|P1|G2.3–6,6.3 P16 K3|C|Timed $50 and 1938 Taurasi offer skips freezer|InspectorAI|Normal inputs at 38% suspicion. $113 to $63 and departure, $0 leaves Corbo present. Wine is dialogue only.|PARTIAL|
|AUDIT-005|P1|G2.3–6,6.3 P16 K3|C|Failure risks closure and produces visible consequence|InspectorAI|At hygiene 44 the unaffordable offer led to a fine at $0 and a 10-point reputation loss. No closure.|PARTIAL|
|STORY-001|P1|S History P2,6–8 G2.1–6|C|October 1950 Spaccanapoli and basement Trattoria del Cuoco|NaplesNarrative, StoryManager + EndingScreen|NaplesNarrative and briefing code reviewed. Outcome states exercised. Verify final text and timing visually|INTEGRATED|
|STORY-002|P1|S History P2,6–8 G2.1–6|C|Postwar shortages, weak lira and Camorra dollar contracts|NaplesNarrative, StoryManager + EndingScreen|NaplesNarrative and briefing code reviewed. Outcome states exercised. Verify final text and timing visually|INTEGRATED|
|STORY-003|P1|S History P2,6–8 G2.1–6|C|1945 driver and planner Angelo flees with proceeds as Lorenzo dies|NaplesNarrative, StoryManager + EndingScreen|NaplesNarrative and briefing code reviewed. Outcome states exercised. Verify final text and timing visually|INTEGRATED|
|STORY-004|P1|S History P2,6–8 G2.1–6|C|He buys restaurant and starts family with Felicia and Beatrice|NaplesNarrative + CampaignNarrative|See GAME_DESIGN and CUT_LIST for condensed text, missing details and absent bespoke staging|PARTIAL|
|STORY-005|P1|S History P2,6–8 G2.1–6|C|Pasquale returns for heist principal and interest|NaplesNarrative, StoryManager + EndingScreen|NaplesNarrative and briefing code reviewed. Outcome states exercised. Verify final text and timing visually|INTEGRATED|
|STORY-006|P1|S History P2,6–8 G2.1–6|C|Strategic aqueduct to port explains compulsory deed transfer|NaplesNarrative + CampaignNarrative|See GAME_DESIGN and CUT_LIST for condensed text, missing details and absent bespoke staging|PARTIAL|
|STORY-007|P1|S History P2,6–8 G2.1–6|C|Corbo colludes under pressure and assumes contraband|NaplesNarrative, StoryManager + EndingScreen|NaplesNarrative and briefing code reviewed. Outcome states exercised. Verify final text and timing visually|INTEGRATED|
|STORY-008|P1|S History P2,6–8 G2.1–6|C|Nino and Il Gufo act on Pasquale’s order to intimidate merchants|NaplesNarrative, StoryManager + EndingScreen|NaplesNarrative and briefing code reviewed. Outcome states exercised. Verify final text and timing visually|INTEGRATED|
|STORY-009|P1|P5–8 S Acts and Relationships G2.4–5,6.3 K3|C|Act I honest work and desperation, first scavenging|StoryManager|See GAME_DESIGN and CUT_LIST for condensed text, missing details and absent bespoke staging|PARTIAL|
|STORY-010|P1|P5–8 S Acts and Relationships G2.4–5,6.3 K3|C|Act II illness, fatal accident over food and concealment|StoryManager|See GAME_DESIGN and CUT_LIST for condensed text, missing details and absent bespoke staging|PARTIAL|
|STORY-011|P1|P5–8 S Acts and Relationships G2.4–5,6.3 K3|C|Deliberate subsequent choice with consequences|NaplesNarrative, StoryManager + EndingScreen|NaplesNarrative and briefing code reviewed. Outcome states exercised. Verify final text and timing visually|INTEGRATED|
|STORY-012|P1|P5–8 S Acts and Relationships G2.4–5,6.3 K3|C|Act III two family conversations and Day 6 hygiene check|NaplesNarrative, StoryManager + EndingScreen|NaplesNarrative and briefing code reviewed. Outcome states exercised. Verify final text and timing visually|INTEGRATED|
|STORY-013|P1|P5–8 S Acts and Relationships G2.4–5,6.3 K3|C|Beatrice blocks inappropriate actions during visit|NaplesNarrative, StoryManager + EndingScreen|NaplesNarrative and briefing code reviewed. Outcome states exercised. Verify final text and timing visually|INTEGRATED|
|STORY-014|P1|P5–8 S Acts and Relationships G2.4–5,6.3 K3|C|Final high-pressure service, debt choice and distinct scenes|StoryManager|See GAME_DESIGN and CUT_LIST for condensed text, missing details and absent bespoke staging|PARTIAL|
|STORY-015|P0|P8 S Act 3 G2.5,6.3 K Decisions|C|Paid loses deed, family survives|NaplesNarrative, StoryManager + EndingScreen|NaplesNarrative and briefing code reviewed. Outcome states exercised. Verify final text and timing visually|INTEGRATED|
|STORY-016|P0|P8 S Act 3 G2.5,6.3 K Decisions|C|Unpaid returns home to discover family dead|NaplesNarrative, StoryManager + EndingScreen|NaplesNarrative and briefing code reviewed. Outcome states exercised. Verify final text and timing visually|INTEGRATED|
|STORY-017|P2|G2.1–6 P7 S Flavor|F|Paris pamphlet and French phrasebook, dream of Lyon bakery|NaplesNarrative|See GAME_DESIGN and CUT_LIST for condensed text, missing details and absent bespoke staging|PARTIAL|
|STORY-018|P2|G2.1–6 P7 S Flavor|F|Clean linens, sauce tasting, gold tooth and drawing|NaplesNarrative|See GAME_DESIGN and CUT_LIST for condensed text, missing details and absent bespoke staging|PARTIAL|
|STORY-019|P2|G2.1–6 P7 S Flavor|F|Gossiping neighbors and noon gesture|NaplesNarrative|See GAME_DESIGN and CUT_LIST for condensed text, missing details and absent bespoke staging|PARTIAL|
|STORY-020|P2|G2.1–6 P7 S Flavor|F|Robbery guilt, purist memories and Lorenzo’s taunts|NaplesNarrative|See GAME_DESIGN and CUT_LIST for condensed text, missing details and absent bespoke staging|PARTIAL|
|STORY-021|P2|G2.1–6 P7 S Flavor|F|Rainy homecoming or collapse in empty kitchen|NaplesNarrative|See GAME_DESIGN and CUT_LIST for condensed text, missing details and absent bespoke staging|PARTIAL|
|HORROR-001|P1|G2.2,2.4–5,6.2 S Rules P16 K3|T|Unsafe choices, pressure and illness raise paranoia|StoryManager|Day ledger, unsafe service and grinder assertions|RUNTIME_VERIFIED|
|HORROR-002|P1|G2.2,2.4–5,6.2 S Rules P16 K3|T|Vignette, desaturation and color changes|ParanoiaPresentation|URP runtime overrides wired. Compare early and late captures|INTEGRATED|
|HORROR-003|P1|G2.2,2.4–5,6.2 S Rules P16 K3|T|Chromatic fringe, twitching shadows, UI distortion|ParanoiaPresentation|Check threshold and reduced intensity|PARTIAL|
|HORROR-004|P1|G2.2,2.4–5,6.2 S Rules P16 K3|T|Lorenzo at corners above 60% and during processing|ParanoiaPresentation|Threshold tested. 2D silhouette and written lines, no unique character rig|PARTIAL|
|HORROR-005|P1|G2.2,2.4–5,6.2 S Rules P16 K3|T|Stamina, movement and hand control deteriorate|ParanoiaPresentation|Check threshold and reduced intensity|PARTIAL|
|HORROR-006|P1|G2.2,2.4–5,6.2 S Rules P16 K3|T|Brief station interference, false timers and late collapse|ParanoiaPresentation|Check threshold and reduced intensity|PARTIAL|
|ART-001|P1|G3.1 S Palette C9–10 B9|T|Slate #39454D 60%, dark brown #26190B 20%, green #215D22 10%, taupe #B5A091 7%, olive #111401 3%|PSX renderer + URP|Compare frames to palette intent|PARTIAL|
|ART-002|P1|G3.1 S Palette C9–10 B9|T|Five-color hybrid HLSL shader|PSX renderer + URP|Compare frames to palette intent|PARTIAL|
|ART-003|P1|G3.1 S Palette C9–10 B9|T|Chunky pixelated PSX characters, jitter, rough environments|PSX renderer + URP|Compare frames to palette intent|PARTIAL|
|ART-004|P1|G3.3–6 S Motifs C9 D4–6,10 P9–11,14|F|Bright kitchen surrounded by claustrophobic tenements|Street + LOOKOUT|Review screenshots against supplied sheets|PARTIAL|
|ART-005|P1|G3.3–6 S Motifs C9 D4–6,10 P9–11,14|F|Rot, crates, grain sacks, drums and migrating rubbish|Street + LOOKOUT|Review screenshots against supplied sheets|PARTIAL|
|ART-006|P1|G3.3–6 S Motifs C9 D4–6,10 P9–11,14|F|Glossy crimson #7A0C0C sauce drips and tile decals|Street + LOOKOUT|Review screenshots against supplied sheets|PARTIAL|
|ART-007|P1|G3.3–6 S Motifs C9 D4–6,10 P9–11,14|F|Threatening cutlery silhouettes|Street + LOOKOUT|Review screenshots against supplied sheets|PARTIAL|
|ART-008|P1|G3.3–6 S Motifs C9 D4–6,10 P9–11,14|F|1948 posters, masonry, rain, laundry|Street + LOOKOUT|Review screenshots against supplied sheets|PARTIAL|
|ART-009|P1|G3.3–6 S Motifs C9 D4–6,10 P9–11,14|F|Angular threats and soft rounded vulnerable figures|Street + LOOKOUT|Review screenshots against supplied sheets|PARTIAL|
|ART-010|P1|G2.5,3.4 B9|T|Orthographic 45° pitch and yaw, tight bounds, unseen dining room|NightManager + TopDownCamera|Inspect framing and exposure in both phases|PARTIAL|
|ART-011|P1|G2.5,3.4 B9|T|2700K amber versus cold mist|NightManager + TopDownCamera|Inspect framing and exposure in both phases|PARTIAL|
|ART-012|P1|G2.5,3.4 B9|T|4000K sickly fluorescent wash and elongated shadows|NightManager + TopDownCamera|Inspect framing and exposure in both phases|PARTIAL|
|ART-013|P1|G2.5,3.4 B9|T|Monochrome finale and 0.15 olive fill|NightManager + TopDownCamera|Inspect framing and exposure in both phases|PARTIAL|
|ART-014|P1|G2.5,3.4 B9|T|Station spotlights, burner flicker and volumetric fog|NightManager + TopDownCamera|Inspect framing and exposure in both phases|PARTIAL|
|CHAR-001|P1|G2.4,4 D8 P9,12 S Characters K2|T|Pear-shaped Angelo, clogs and separate stained apron, 2150 tris and 32 bones|Powar, COP, Bomzh, NPCs, inspektor|Check rigs and compare silhouettes with artist|PARTIAL|
|CHAR-002|P1|G2.4,4 D8 P9,12 S Characters K2|T|Hunched Vincenzo in surplus clothes with idle and walk, 1950 tris|Powar, COP, Bomzh, NPCs, inspektor|Check rigs and compare silhouettes with artist|PARTIAL|
|CHAR-003|P1|G2.4,4 D8 P9,12 S Characters K2|T|Corbo with glasses, thermometer and clipboard|Powar, COP, Bomzh, NPCs, inspektor|Check rigs and compare silhouettes with artist|PARTIAL|
|CHAR-004|P1|G2.4,4 D8 P9,12 S Characters K2|T|Police patrol and chase animations|Powar, COP, Bomzh, NPCs, inspektor|Check rigs and compare silhouettes with artist|PARTIAL|
|CHAR-005|P1|G2.4,4 D8 P9,12 S Characters K2|T|Customers idle, walk, eat and react|Powar, COP, Bomzh, NPCs, inspektor|Check rigs and compare silhouettes with artist|PARTIAL|
|CHAR-006|P1|G2.4,4 D8 P9,12 S Characters K2|T|Angelo locomotion and chopping, lifting and grinding|Powar, COP, Bomzh, NPCs, inspektor|Check rigs and compare silhouettes with artist|PARTIAL|
|CHAR-007|P1|G2.4,4 D8 P12 K2|T|Pasquale in pinstripes with ring, fedora and detached cane, 1800 tris|Missing named hero rigs|Uz0r0 handoff|BLOCKED|
|CHAR-008|P1|G2.4,4 D8 P12 K2|T|Lorenzo in pristine 1940s suit, green eyes and cigarette|Missing named hero rigs|Uz0r0 handoff|BLOCKED|
|CHAR-009|P1|G2.4,4 D8 P12 K2|T|Felicia in cardigan, floral dress and pinned hair|Missing named hero rigs|Uz0r0 handoff|BLOCKED|
|CHAR-010|P1|G2.4,4 D8 P12 K2|T|Beatrice age eight in pinafore with cloth doll|Missing named hero rigs|Uz0r0 handoff|BLOCKED|
|CHAR-011|P1|G2.4,4 D8 P12 K2|T|Boss, family and specter staging animations|Missing named hero rigs|Uz0r0 handoff|BLOCKED|
|ENV-001|P1|G4 D6,9–10 P11,13–14|T|Six 450-triangle modular kitchen pieces|KuhnyaOSNOV, LOOKOUT, Street|Inspect imported meshes vs tracker|PARTIAL|
|ENV-002|P1|G4 D6,9–10 P11,13–14|T|280-triangle reflective kitchen prop with 512 map|KuhnyaOSNOV, LOOKOUT, Street|Inspect imported meshes vs tracker|PARTIAL|
|ENV-003|P1|G4 D6,9–10 P11,13–14|T|1200-triangle grinder, animated screw and trigger|CellarArt + PF_Station_Freezer|Baked room, steel latch and turning crank with LOOKOUT grinder. See ASSET_INVENTORY|PARTIAL|
|ENV-004|P1|G4 D6,9–10 P11,13–14|T|Freezer room shell and door|CellarArt + PF_Station_Freezer|Baked room, steel latch and turning crank with LOOKOUT grinder. See ASSET_INVENTORY|PARTIAL|
|ENV-005|P1|G4 D6,9–10 P11,13–14|T|Wet cobbles, tenements, debris and three dumpster variants|KuhnyaOSNOV, LOOKOUT, Street|Inspect imported meshes vs tracker|PARTIAL|
|ENV-006|P1|G4 D6,9–10 P11,13–14|T|Eight projection decals with non-graphic treatment|KuhnyaOSNOV, LOOKOUT, Street|Inspect imported meshes vs tracker|PARTIAL|
|UI-001|P1|G3.2,4,6.4 D5,9 P10,13 K2|T|Ledger menu, pause, controls, settings and credits|HUD_Canvas 2, StoryManager, GameHUD, ShopUI|Review every panel at 720p, 900p and 1080p|PARTIAL|
|UI-002|P1|G3.2,4,6.4 D5,9 P10,13 K2|T|Money, reputation, stamina, crouch and time indicators|HUD_Canvas 2, StoryManager, GameHUD, ShopUI|Ledger clock, tickets, prompts and shop integrated. Check 720p through 1080p|INTEGRATED|
|UI-003|P1|G3.2,4,6.4 D5,9 P10,13 K2|T|Order tickets and patience, debt progress and countdown|HUD_Canvas 2, StoryManager, GameHUD, ShopUI|Ledger clock, tickets, prompts and shop integrated. Check 720p through 1080p|INTEGRATED|
|UI-004|P1|G3.2,4,6.4 D5,9 P10,13 K2|T|Inventory, condition, prompts and recipe help|HUD_Canvas 2, StoryManager, GameHUD, ShopUI|Ledger clock, tickets, prompts and shop integrated. Check 720p through 1080p|INTEGRATED|
|UI-005|P1|G3.2,4,6.4 D5,9 P10,13 K2|T|Day ledger and settlement|HUD_Canvas 2, StoryManager, GameHUD, ShopUI|Summary totals, raycast target and both settlement paths asserted|RUNTIME_VERIFIED|
|UI-006|P1|G3.2,4,6.4 D5,9 P10,13 K2|T|Fedora Noir or Bodoni display, IM Fell or Cormorant body, Special Elite or Olivetti HUD|HUD_Canvas 2, StoryManager, GameHUD, ShopUI|Review every panel at 720p, 900p and 1080p|PARTIAL|
|UI-007|P1|G3.2,4,6.4 D5,9 P10,13 K2|T|Typewriter clicks, ticket tear, register ding and tally|HUD_Canvas 2, StoryManager, GameHUD, ShopUI|Review every panel at 720p, 900p and 1080p|PARTIAL|
|AUDIO-001|P1|G1.4,4,6.2 D9 P13,16 K2–3|T|Walk, sprint and crouch|AudioManager + FootstepSystem|See AUDIO_CUE_SHEET for shared samples. Mixer and audibility review pending|INTEGRATED|
|AUDIO-002|P1|G1.4,4,6.2 D9 P13,16 K2–3|T|Chop, fry, simmer, plates and impact|AudioManager + FootstepSystem|See AUDIO_CUE_SHEET for shared samples. Mixer and audibility review pending|INTEGRATED|
|AUDIO-003|P1|G1.4,4,6.2 D9 P13,16 K2–3|T|Grinder, freezer and off-screen movement|AudioManager + FootstepSystem|Listen for transitions, volume changes and duplicate loops|PARTIAL|
|AUDIO-004|P1|G1.4,4,6.2 D9 P13,16 K2–3|T|Money, customer and UI feedback|AudioManager + FootstepSystem|See AUDIO_CUE_SHEET for shared samples. Mixer and audibility review pending|INTEGRATED|
|AUDIO-005|P1|G1.4,4,6.2 D9 P13,16 K2–3|T|Spatial alley and kitchen sound|AudioManager + FootstepSystem|Listen for transitions, volume changes and duplicate loops|PARTIAL|
|AUDIO-006|P1|G1.4,4,6.2 D9 P13,16 K2–3|T|Burner, drips, ballast, clock and cellar|AudioManager + FootstepSystem|Listen for transitions, volume changes and duplicate loops|PARTIAL|
|AUDIO-007|P1|G1.4,4,6.2 D9 P13,16 K2–3|T|Heartbeat, violin dissonance and pressure-sensitive distortion|AudioManager + FootstepSystem|Listen for transitions, volume changes and duplicate loops|PARTIAL|
|AUDIO-008|P1|G1.4,4,6.2 D9 P13,16 K2–3|T|Dialogue bleeps, church bells every three hours|AudioManager + FootstepSystem|Listen for transitions, volume changes and duplicate loops|PARTIAL|
|PIPE-001|P1|G1,5.1–4 D11 P15|T|Unity 2022.3 URP, C# and IDE|ProjectSettings, Packages, Assets|Inspect repository and artist handoff|PARTIAL|
|PIPE-002|P1|G1,5.1–4 D11 P15|T|Blender 3.6, Substance 9.1 and Photoshop 2024|ProjectSettings, Packages, Assets|Inspect repository and artist handoff|PARTIAL|
|PIPE-003|P1|G1,5.1–4 D11 P15|T|Ink or Fungus, FMOD 2.02 and Audacity 3.4|ProjectSettings, Packages, Assets|Inspect repository and artist handoff|PARTIAL|
|PIPE-004|P1|G1,5.1–4 D11 P15|T|Git 2.42 Enterprise and LFS for binary art and audio|ProjectSettings, Packages, Assets|Inspect repository and artist handoff|PARTIAL|
|PIPE-005|P1|G1,5.1–4 D11 P15|T|Isolated _Project tree and three Act scenes|ProjectSettings, Packages, Assets|Inspect repository and artist handoff|PARTIAL|
|PIPE-006|P1|G1,5.1–4 D11 P15|T|SM_, SK_, PF_, M_, PM_, T_ with A N ORM, SFX_, MUS_, SCR_, SH_ naming|ProjectSettings, Packages, Assets|Inspect repository and artist handoff|PARTIAL|
|PIPE-007|P1|G5.2|T|1 unit per metre, FBX scale 1, -Z forward Y up|Importer settings|Measure source and imported geometry|PARTIAL|
|PIPE-008|P1|G5.2|T|Bottom center pivot on 0.5 m grid, tools at grip and characters at feet|Importer settings|Measure source and imported geometry|PARTIAL|
|PIPE-009|P1|G5.2|T|Budgets 2500 player, 2000 secondary, 1500 machinery, 300–600 modules, 100–350 props|Importer settings|Measure source and imported geometry|PARTIAL|
|PIPE-010|P1|G5.2|T|Power of two 1024 atlases, 512 props, point filter and 16-bit|Importer settings|Measure source and imported geometry|PARTIAL|
|QA-001|P0|G6.1–3 P16 K2–4|D|Week 1 bin to freezer to stove|DemoRulesTests + DemoSceneTests|Full XML and ordinary control evidence required|PARTIAL|
|QA-002|P0|G6.1–3 P16 K2–4|D|Week 2 high paranoia alters sound and picture|DemoRulesTests + DemoSceneTests|Full XML and ordinary control evidence required|PARTIAL|
|QA-003|P0|G6.1–3 P16 K2–4|D|Week 3 both resolutions at deadline|DemoRulesTests + DemoSceneTests|Both seven-day routes reached an ending and restarted via ordinary controls. See DEMO_QA_MATRIX.|RUNTIME_VERIFIED|
|QA-004|P0|G6.1–3 P16 K2–4|D|Week 4 full regression and balance|DemoRulesTests + DemoSceneTests|31 rule and 20 scene tests passed. 9,000 simulations and two real-time control runs. Human balance review pending.|PARTIAL|
|QA-005|P2|G6.4–5 P16 K3–4|D|Ten blind tests, minimum three to five if cut|External lab|PLAYTEST_REPORT prepared. Real participants, instructor or second PC required|BLOCKED|
|QA-006|P2|G6.4–5 P16 K3–4|D|45-minute lab cohort and weekly testing|External lab|PLAYTEST_REPORT prepared. Real participants, instructor or second PC required|BLOCKED|
|QA-007|P2|G6.4–5 P16 K3–4|D|Two-hour animation lab and faculty audio review|External lab|PLAYTEST_REPORT prepared. Real participants, instructor or second PC required|BLOCKED|
|QA-008|P2|G6.4–5 P16 K3–4|D|Second machine launch|External lab|PLAYTEST_REPORT prepared. Real participants, instructor or second PC required|BLOCKED|
|PERF-001|P2|G6.4–5 P16|T|Stable 60 fps on i5 and GTX 1660|Windows player|Reference rig and traces|BLOCKED|
|PERF-002|P2|G6.4–5 P16|T|Assess batching, atlasing, occlusion and draw calls|Windows player|FrameReport and texture/import audit. Need draw breakdown and comparable target profiles|PARTIAL|
|RELEASE-001|P0|G6.4 P16 K4|D|Non-development Windows x64 with data and download package|DemoBuild|Rebuilt x64 ZIP, 184 runtime hashes, extracted launch, Settings, purchase, service and shutdown log. Second PC tracked separately.|RUNTIME_VERIFIED|
|RELEASE-002|P2|G6.4 P16 K4|D|Itch.io WebGL archive|Windows acceptance|After acceptance only|BLOCKED|
|RELEASE-003|P2|G6.4 P16 K4|D|1080p60 real 90-second trailer|Windows acceptance|After acceptance only|BLOCKED|
|RELEASE-004|P2|G6.4 P16 K4|D|Final v1.0.0-release tag and main integration|Windows acceptance|After acceptance only|BLOCKED|
|TEAM-001|P2|G1.4,4,6 K Decisions,2–4,Weekly C4 D2–11|D|Systems prototype, one-page loop and technical spec|GAME_DESIGN + ARCHITECTURE|System loop and architecture supplied. Ownership review pending|IMPLEMENTED|
|TEAM-002|P2|G1.4,4,6 K Decisions,2–4,Weekly C4 D2–11|D|Environment blockout, hero props, asset list and Art Bible|RBS Lite|Inventory, dialogue assets and cue sheet present. Remaining art, rights and final script review pending|PARTIAL|
|TEAM-003|P2|G1.4,4,6 K Decisions,2–4,Weekly C4 D2–11|D|Script, dialogue tables and sound cue sheet|RBS Lite|Inventory, dialogue assets and cue sheet present. Remaining art, rights and final script review pending|PARTIAL|
|TEAM-004|P2|G1.4,4,6 K Decisions,2–4,Weekly C4 D2–11|D|Recording of three customers and both endings|RBS Lite|See PROCESS_DOCUMENT and DEFENSE_GUIDE. Human recording, presentation and weekly evidence pending|PARTIAL|
|TEAM-005|P2|G1.4,4,6 K Decisions,2–4,Weekly C4 D2–11|D|Process, AI log, cut list and defense without notes|RBS Lite|See PROCESS_DOCUMENT and DEFENSE_GUIDE. Human recording, presentation and weekly evidence pending|PARTIAL|
|TEAM-006|P2|G1.4,4,6 K Decisions,2–4,Weekly C4 D2–11|D|Thursday links, own-account commits and weekly playtests|RBS Lite|See PROCESS_DOCUMENT and DEFENSE_GUIDE. Human recording, presentation and weekly evidence pending|PARTIAL|
