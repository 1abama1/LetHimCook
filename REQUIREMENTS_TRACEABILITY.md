# Promise register and implementation backlog

Reviewed the 17-page Pitch (P), 11-page Blueprint (B), 13-page CP1–2 (C), 12-page CP4 (D), Story & World Template (S), Checkpoint Guide (K) and RBS Lite Art Bible (G). Numbers after PDF letters are pages. G uses numbered sections and K uses checkpoint numbers or headings. Neither Word file stores rendered page boundaries. S uses sections. This avoids inventing pagination. S and C mood boards are direction only.

Each row is an acceptance check. Repeated promises share one ID. C = canon, F = flavor, T = technical specification, D = deliverable. Priorities are the work order within each category, P0 before P1 before P2. Unless specified, play checks depend on MainMenu → Morning in both presets, the corresponding Assets/Scripts class and serialized resources. Inspect means source or asset review only. No runtime evidence is implied by INTEGRATED. Where the original differs, see REQUIREMENTS_CONFLICTS. Art checks require a visual comparison and budget report, audio checks require a listening pass, and human gates require signed observations.

|ID|Priority|Source|Class|Required observation / acceptance|Implementation and dependency|Verification or gap|Status|
|---|---|---|---|---|---|---|---|
|CORE-001|P0|P2–5 C5–6,11 B1–5 G1 K Scope|C|Single player arcade management and psychological horror for mature audiences|GameManager + StoryManager|Inspect and run full campaign|INTEGRATED|
|CORE-002|P0|P2–5 C5–6,11 B1–5 G1 K Scope|C|Timed kitchen, capital and stock decisions affect family survival|GameManager + StoryManager|Inspect and run full campaign|INTEGRATED|
|CORE-003|P0|P2–5 C5–6,11 B1–5 G1 K Scope|C|Seven playable days with night, market, preparation, service and summary|GameManager + StoryManager|Inspect and run full campaign|INTEGRATED|
|CORE-004|P0|P2–5 C5–6,11 B1–5 G1 K Scope|C|One final $3000 settlement after Day 7|GameManager + StoryManager|Inspect and run full campaign|INTEGRATED|
|CORE-005|P0|B4,8,10 G2.3 K Scope|T|Day and night transitions retain inventory and money|GameManager + ModalPause|Check both presets, restart and paused clocks|INTEGRATED|
|CORE-006|P0|B4,8,10 G2.3 K Scope|T|Modal dialogue freezes player and service|GameManager + ModalPause|Check both presets, restart and paused clocks|INTEGRATED|
|CORE-007|P0|B4,8,10 G2.3 K Scope|T|Restart and menu reset all campaign state|GameManager + ModalPause|Check both presets, restart and paused clocks|INTEGRATED|
|CORE-008|P1|G2.3,2.5|C|08:00 contract and 20:00 collection|GameManager|Compressed phases lack civilian schedule|PARTIAL|
|CORE-009|P1|G2.3,2.5|C|23:00–03:00 scavenging|GameManager|Compressed phases lack civilian schedule|PARTIAL|
|CORE-010|P1|G2.3,2.5|C|11:30–15:00 and 18:00–22:00 service|GameManager|Compressed phases lack civilian schedule|PARTIAL|
|COOK-001|P0|G1.3,1.4,4 B4,10 P16|T|Movement, sprint stamina, stealth and prompt accuracy|Powar + PlayerController|Keyboard adaptation, test movement and alignment|INTEGRATED|
|COOK-002|P0|G1.3,1.4,4 B4,10 P16|T|Physics pickup, carry and station snapping|Powar + PlayerController|Keyboard adaptation, test movement and alignment|INTEGRATED|
|COOK-003|P1|G1.4,4|T|Raycast drag, drop and throw|PlayerController|Replaced with E and placement, confirm equivalence|PARTIAL|
|COOK-004|P0|G1.3,4,6.1 B4–7,10 K Scope|T|Acquire and store portions with provenance|IngredientCabinet, CookingStation, Plate, Countertop, DeliveryCounter|Exercise valid and invalid orders through window|INTEGRATED|
|COOK-005|P0|G1.3,4,6.1 B4–7,10 K Scope|T|Chop manually and retain progress while paused|IngredientCabinet, CookingStation, Plate, Countertop, DeliveryCounter|Exercise valid and invalid orders through window|INTEGRATED|
|COOK-006|P0|G1.3,4,6.1 B4–7,10 K Scope|T|Fry with timer, ready feedback and burn state|IngredientCabinet, CookingStation, Plate, Countertop, DeliveryCounter|Exercise valid and invalid orders through window|INTEGRATED|
|COOK-007|P0|G1.3,4,6.1 B4–7,10 K Scope|T|Boil with timer and grace window|IngredientCabinet, CookingStation, Plate, Countertop, DeliveryCounter|Exercise valid and invalid orders through window|INTEGRATED|
|COOK-008|P0|G1.3,4,6.1 B4–7,10 K Scope|T|Assemble on a clean plate and reject incorrect quantities|IngredientCabinet, CookingStation, Plate, Countertop, DeliveryCounter|Exercise valid and invalid orders through window|INTEGRATED|
|COOK-009|P0|G1.3,4,6.1 B4–7,10 K Scope|T|Complete delivery once and return unused stock after closing|IngredientCabinet, CookingStation, Plate, Countertop, DeliveryCounter|Exercise valid and invalid orders through window|INTEGRATED|
|COOK-010|P0|G1.3,4,6.1 B4–7,10 K Scope|T|Serve Burger, Salad and Vodka|IngredientCabinet, CookingStation, Plate, Countertop, DeliveryCounter|Exercise valid and invalid orders through window|INTEGRATED|
|COOK-011|P1|G1.3,2.5,6.1 P16|C|Boil semolina pasta|Recipes + Ingredients|Serve each via production market and plate|NOT_STARTED|
|COOK-012|P1|G1.3,2.5,6.1 P16|C|Prepare tomato sauce|Recipes + Ingredients|Serve each via production market and plate|NOT_STARTED|
|COOK-013|P1|G1.3,2.5,6.1 P16|C|Serve signature Neapolitan ragù from fresh or risky mince|Recipes + Ingredients|Serve each via production market and plate|NOT_STARTED|
|ECON-001|P0|B3–8 G2.2–5 K Decisions|C|Market purchases cost money, junk brings cash|PlayerEconomy + RecipeManager|Check transaction ledger against sales|INTEGRATED|
|ECON-002|P0|B3–8 G2.2–5 K Decisions|C|Quality ages and contaminated stock changes payout|PlayerEconomy + RecipeManager|Check transaction ledger against sales|INTEGRATED|
|ECON-003|P0|B3–8 G2.2–5 K Decisions|C|No premature debt or duplicate settlement|PlayerEconomy + RecipeManager|Check transaction ledger against sales|INTEGRATED|
|ECON-004|P0|B3–8 G2.2–5 K Decisions|C|Patron sickness reduces reputation and income|PlayerEconomy + RecipeManager|Check transaction ledger against sales|INTEGRATED|
|ECON-005|P1|G2.2–5 B5,7–8|C|Honest income near $120 versus $428.57 daily need and 65% food cost|Showcase and Standard|Model safe and risky routes and compare actual runs|PARTIAL|
|ECON-006|P1|G2.2–5 B5,7–8|C|Tomato $5 and meat $15, free risky dumpster goods|Showcase and Standard|Model safe and risky routes and compare actual runs|PARTIAL|
|ECON-007|P1|G2.2–5 B5,7–8|C|Zero cost story unit, margin rises from $2.50 to $8|Showcase and Standard|Model safe and risky routes and compare actual runs|PARTIAL|
|ECON-008|P1|G2.2–5 B5,7–8|C|Increasing cost pressure including proposed $800 interest|Showcase and Standard|Model safe and risky routes and compare actual runs|PARTIAL|
|ECON-009|P1|G2.2–5 B5,7–8|C|Reputation changes tolerance and tips|Showcase and Standard|Model safe and risky routes and compare actual runs|PARTIAL|
|ECON-010|P1|G2.2–5 B5,7–8|C|Customer poisoning accumulates 20% suspicion risk|Showcase and Standard|Model safe and risky routes and compare actual runs|PARTIAL|
|ECON-011|P1|G2.4|C|Felicia collects $40 on days 3 and 6|PlayerEconomy|Check ledger on both mornings|NOT_STARTED|
|ECON-012|P2|B5–7|T|Capital purchases upgrades|ShopUI + Dumpster|Confirm cut or design|NOT_STARTED|
|ECON-013|P2|B5–7|T|Unlabelled mystery cans carry critical risk|ShopUI + Dumpster|Confirm cut or design|NOT_STARTED|
|NIGHT-001|P0|B6–8,10 C11 G4,6.1 P16|T|One timed search per dumpster per night|NightManager, Dumpster, CopNPC, FlashlightController|Run escape, arrest and next-night reset|INTEGRATED|
|NIGHT-002|P0|B6–8,10 C11 G4,6.1 P16|T|Fresh and spoiled loot plus salvage|NightManager, Dumpster, CopNPC, FlashlightController|Run escape, arrest and next-night reset|INTEGRATED|
|NIGHT-003|P0|B6–8,10 C11 G4,6.1 P16|T|Flashlight cone and battery|NightManager, Dumpster, CopNPC, FlashlightController|Run escape, arrest and next-night reset|INTEGRATED|
|NIGHT-004|P0|B6–8,10 C11 G4,6.1 P16|T|Noise, vision and stealth change pursuit|NightManager, Dumpster, CopNPC, FlashlightController|Run escape, arrest and next-night reset|INTEGRATED|
|NIGHT-005|P0|B6–8,10 C11 G4,6.1 P16|T|Arrest ends search, fines once and takes tonight’s haul|NightManager, Dumpster, CopNPC, FlashlightController|Run escape, arrest and next-night reset|INTEGRATED|
|NIGHT-006|P0|B6–8,10 C11 G4,6.1 P16|T|Return to restaurant before or at dawn|NightManager, Dumpster, CopNPC, FlashlightController|Run escape, arrest and next-night reset|INTEGRATED|
|NIGHT-007|P1|G2.3–5|C|Vincenzo competes for the same food on Night 3|HomelessNPC + DA_Homeless|Merchant exists, check timing-based rivalry|PARTIAL|
|NIGHT-008|P1|G2.3–5|C|Avoidance or confrontation leads to controlled incident|HomelessNPC + DA_Homeless|Merchant exists, check timing-based rivalry|PARTIAL|
|FREEZER-001|P1|G2.2,4,6.1 P16|C|Walk-in cold storage, latch and story gate|SealedBatch + StoryManager|One boiler action at intake, demonstrate full route|PARTIAL|
|FREEZER-002|P1|G2.2,4,6.1 P16|C|Four finite batches, no renewal|SealedBatch + StoryManager|One boiler action at intake, demonstrate full route|PARTIAL|
|FREEZER-003|P1|G2.2,4,6.1 P16|C|Sequential E processing for 4.5 seconds|SealedBatch + StoryManager|One boiler action at intake, demonstrate full route|PARTIAL|
|FREEZER-004|P1|G2.2,4,6.1 P16|C|Separate grinder crank and output|SealedBatch + StoryManager|One boiler action at intake, demonstrate full route|PARTIAL|
|FREEZER-005|P1|G2.2,4,6.1 P16|C|15 paranoia per batch and 30 second prep penalty|SealedBatch + StoryManager|One boiler action at intake, demonstrate full route|PARTIAL|
|FREEZER-006|P1|G2.2,4,6.1 P16|C|Serve processed output after stove|SealedBatch + StoryManager|One boiler action at intake, demonstrate full route|PARTIAL|
|FREEZER-007|P1|G2.2,4,6.1 P16|C|Unsafe exposure before opening risks incarceration|SealedBatch + StoryManager|One boiler action at intake, demonstrate full route|PARTIAL|
|FREEZER-008|P2|G2.2|F|Steel groan and condensation|Environment and audio|Check set dressing|NOT_STARTED|
|FREEZER-009|P2|G2.2|F|Rosemary, rail, hooks and frost|Environment and audio|Check set dressing|NOT_STARTED|
|FREEZER-010|P2|G2.2|F|Lorenzo reflection and sarcastic whisper|Environment and audio|Check set dressing|NOT_STARTED|
|NPC-001|P0|K2 B7,10 G2.3,4,6.2|T|Enter, order, wait with patience|ClientSpawner + ClientNPC|Observe queue under concurrent spawn|INTEGRATED|
|NPC-002|P0|K2 B7,10 G2.3,4,6.2|T|Correct meal pays and frees window|ClientSpawner + ClientNPC|Observe queue under concurrent spawn|INTEGRATED|
|NPC-003|P0|K2 B7,10 G2.3,4,6.2|T|Bad meal or timeout causes dissatisfaction|ClientSpawner + ClientNPC|Observe queue under concurrent spawn|INTEGRATED|
|NPC-004|P0|K2 B7,10 G2.3,4,6.2|T|Sickness reaction and star loss|ClientSpawner + ClientNPC|Observe queue under concurrent spawn|INTEGRATED|
|NPC-005|P0|K2 B7,10 G2.3,4,6.2|T|Reacting and leaving clients cannot rejoin queue|ClientSpawner + ClientNPC|Observe queue under concurrent spawn|INTEGRATED|
|NPC-006|P1|K2 G2.3,3.4|T|Sit, eat, then leave|NPC1–3 + service window|Observe consumption at pass and review seating cut|PARTIAL|
|NPC-007|P1|K2 G2.3,3.4|T|Diverse laborers and clerks with dynamic dialogue|NPC1–3 + service window|Observe consumption at pass and review seating cut|PARTIAL|
|AUDIT-001|P1|G2.3–6,6.3 P16 K3|C|Day 5 audit commissioned by Pasquale|InspectorAI|Walk route and test adverse conditions|PARTIAL|
|AUDIT-002|P1|G2.3–6,6.3 P16 K3|C|Random Day 4–6 inspection after more than three sick patrons|InspectorAI|Walk route and test adverse conditions|PARTIAL|
|AUDIT-003|P1|G2.3–6,6.3 P16 K3|C|Check cleanliness and temperature at counters|InspectorAI|Walk route and test adverse conditions|PARTIAL|
|AUDIT-004|P1|G2.3–6,6.3 P16 K3|C|Timed $50 and 1938 Taurasi offer skips freezer|InspectorAI|Walk route and test adverse conditions|PARTIAL|
|AUDIT-005|P1|G2.3–6,6.3 P16 K3|C|Failure risks closure and produces visible consequence|InspectorAI|Walk route and test adverse conditions|PARTIAL|
|STORY-001|P1|S History P2,6–8 G2.1–6|C|October 1950 Spaccanapoli and basement Trattoria del Cuoco|NaplesNarrative + CampaignNarrative|Read all seven briefings in context|PARTIAL|
|STORY-002|P1|S History P2,6–8 G2.1–6|C|Postwar shortages, weak lira and Camorra dollar contracts|NaplesNarrative + CampaignNarrative|Read all seven briefings in context|PARTIAL|
|STORY-003|P1|S History P2,6–8 G2.1–6|C|1945 driver and planner Angelo flees with proceeds as Lorenzo dies|NaplesNarrative + CampaignNarrative|Read all seven briefings in context|PARTIAL|
|STORY-004|P1|S History P2,6–8 G2.1–6|C|He buys restaurant and starts family with Felicia and Beatrice|NaplesNarrative + CampaignNarrative|Read all seven briefings in context|PARTIAL|
|STORY-005|P1|S History P2,6–8 G2.1–6|C|Pasquale returns for heist principal and interest|NaplesNarrative + CampaignNarrative|Read all seven briefings in context|PARTIAL|
|STORY-006|P1|S History P2,6–8 G2.1–6|C|Strategic aqueduct to port explains compulsory deed transfer|NaplesNarrative + CampaignNarrative|Read all seven briefings in context|PARTIAL|
|STORY-007|P1|S History P2,6–8 G2.1–6|C|Corbo colludes under pressure and assumes contraband|NaplesNarrative + CampaignNarrative|Read all seven briefings in context|PARTIAL|
|STORY-008|P1|S History P2,6–8 G2.1–6|C|Nino and Il Gufo act on Pasquale’s order to intimidate merchants|NaplesNarrative + CampaignNarrative|Read all seven briefings in context|PARTIAL|
|STORY-009|P1|P5–8 S Acts and Relationships G2.4–5,6.3 K3|C|Act I honest work and desperation, first scavenging|StoryManager|Inspect transitions, verify family restrictions|PARTIAL|
|STORY-010|P1|P5–8 S Acts and Relationships G2.4–5,6.3 K3|C|Act II illness, fatal accident over food and concealment|StoryManager|Inspect transitions, verify family restrictions|PARTIAL|
|STORY-011|P1|P5–8 S Acts and Relationships G2.4–5,6.3 K3|C|Deliberate subsequent choice with consequences|StoryManager|Inspect transitions, verify family restrictions|PARTIAL|
|STORY-012|P1|P5–8 S Acts and Relationships G2.4–5,6.3 K3|C|Act III two family conversations and Day 6 hygiene check|StoryManager|Inspect transitions, verify family restrictions|PARTIAL|
|STORY-013|P1|P5–8 S Acts and Relationships G2.4–5,6.3 K3|C|Beatrice blocks inappropriate actions during visit|StoryManager|Inspect transitions, verify family restrictions|PARTIAL|
|STORY-014|P1|P5–8 S Acts and Relationships G2.4–5,6.3 K3|C|Final high-pressure service, debt choice and distinct scenes|StoryManager|Inspect transitions, verify family restrictions|PARTIAL|
|STORY-015|P0|P8 S Act 3 G2.5,6.3 K Decisions|C|Paid loses deed, family survives|EndingScreen + PlayerEconomy|Earn both outcomes and restart|INTEGRATED|
|STORY-016|P0|P8 S Act 3 G2.5,6.3 K Decisions|C|Unpaid returns home to discover family dead|EndingScreen + PlayerEconomy|Earn both outcomes and restart|INTEGRATED|
|STORY-017|P2|G2.1–6 P7 S Flavor|F|Paris pamphlet and French phrasebook, dream of Lyon bakery|NaplesNarrative|Compare dialogue and staging|PARTIAL|
|STORY-018|P2|G2.1–6 P7 S Flavor|F|Clean linens, sauce tasting, gold tooth and drawing|NaplesNarrative|Compare dialogue and staging|PARTIAL|
|STORY-019|P2|G2.1–6 P7 S Flavor|F|Gossiping neighbors and noon gesture|NaplesNarrative|Compare dialogue and staging|PARTIAL|
|STORY-020|P2|G2.1–6 P7 S Flavor|F|Robbery guilt, purist memories and Lorenzo’s taunts|NaplesNarrative|Compare dialogue and staging|PARTIAL|
|STORY-021|P2|G2.1–6 P7 S Flavor|F|Rainy homecoming or collapse in empty kitchen|NaplesNarrative|Compare dialogue and staging|PARTIAL|
|HORROR-001|P1|G2.2,2.4–5,6.2 S Rules P16 K3|T|Unsafe choices, pressure and illness raise paranoia|ParanoiaPresentation|Check threshold and reduced intensity|PARTIAL|
|HORROR-002|P1|G2.2,2.4–5,6.2 S Rules P16 K3|T|Vignette, desaturation and color changes|ParanoiaPresentation|Check threshold and reduced intensity|PARTIAL|
|HORROR-003|P1|G2.2,2.4–5,6.2 S Rules P16 K3|T|Chromatic fringe, twitching shadows, UI distortion|ParanoiaPresentation|Check threshold and reduced intensity|PARTIAL|
|HORROR-004|P1|G2.2,2.4–5,6.2 S Rules P16 K3|T|Lorenzo at corners above 60% and during processing|ParanoiaPresentation|Check threshold and reduced intensity|PARTIAL|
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
|ENV-003|P1|G4 D6,9–10 P11,13–14|T|1200-triangle grinder, animated screw and trigger|KuhnyaOSNOV, LOOKOUT, Street|Inspect imported meshes vs tracker|PARTIAL|
|ENV-004|P1|G4 D6,9–10 P11,13–14|T|Freezer room shell and door|KuhnyaOSNOV, LOOKOUT, Street|Inspect imported meshes vs tracker|PARTIAL|
|ENV-005|P1|G4 D6,9–10 P11,13–14|T|Wet cobbles, tenements, debris and three dumpster variants|KuhnyaOSNOV, LOOKOUT, Street|Inspect imported meshes vs tracker|PARTIAL|
|ENV-006|P1|G4 D6,9–10 P11,13–14|T|Eight projection decals with non-graphic treatment|KuhnyaOSNOV, LOOKOUT, Street|Inspect imported meshes vs tracker|PARTIAL|
|UI-001|P1|G3.2,4,6.4 D5,9 P10,13 K2|T|Ledger menu, pause, controls, settings and credits|HUD_Canvas 2, StoryManager, GameHUD, ShopUI|Review every panel at 720p, 900p and 1080p|PARTIAL|
|UI-002|P1|G3.2,4,6.4 D5,9 P10,13 K2|T|Money, reputation, stamina, crouch and time indicators|HUD_Canvas 2, StoryManager, GameHUD, ShopUI|Review every panel at 720p, 900p and 1080p|PARTIAL|
|UI-003|P1|G3.2,4,6.4 D5,9 P10,13 K2|T|Order tickets and patience, debt progress and countdown|HUD_Canvas 2, StoryManager, GameHUD, ShopUI|Review every panel at 720p, 900p and 1080p|PARTIAL|
|UI-004|P1|G3.2,4,6.4 D5,9 P10,13 K2|T|Inventory, condition, prompts and recipe help|HUD_Canvas 2, StoryManager, GameHUD, ShopUI|Review every panel at 720p, 900p and 1080p|PARTIAL|
|UI-005|P1|G3.2,4,6.4 D5,9 P10,13 K2|T|Day ledger and settlement|HUD_Canvas 2, StoryManager, GameHUD, ShopUI|Review every panel at 720p, 900p and 1080p|PARTIAL|
|UI-006|P1|G3.2,4,6.4 D5,9 P10,13 K2|T|Fedora Noir or Bodoni display, IM Fell or Cormorant body, Special Elite or Olivetti HUD|HUD_Canvas 2, StoryManager, GameHUD, ShopUI|Review every panel at 720p, 900p and 1080p|PARTIAL|
|UI-007|P1|G3.2,4,6.4 D5,9 P10,13 K2|T|Typewriter clicks, ticket tear, register ding and tally|HUD_Canvas 2, StoryManager, GameHUD, ShopUI|Review every panel at 720p, 900p and 1080p|PARTIAL|
|AUDIO-001|P1|G1.4,4,6.2 D9 P13,16 K2–3|T|Walk, sprint and crouch|AudioManager + FootstepSystem|Listen for transitions, volume changes and duplicate loops|PARTIAL|
|AUDIO-002|P1|G1.4,4,6.2 D9 P13,16 K2–3|T|Chop, fry, simmer, plates and impact|AudioManager + FootstepSystem|Listen for transitions, volume changes and duplicate loops|PARTIAL|
|AUDIO-003|P1|G1.4,4,6.2 D9 P13,16 K2–3|T|Grinder, freezer and off-screen movement|AudioManager + FootstepSystem|Listen for transitions, volume changes and duplicate loops|PARTIAL|
|AUDIO-004|P1|G1.4,4,6.2 D9 P13,16 K2–3|T|Money, customer and UI feedback|AudioManager + FootstepSystem|Listen for transitions, volume changes and duplicate loops|PARTIAL|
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
|QA-003|P0|G6.1–3 P16 K2–4|D|Week 3 both resolutions at deadline|DemoRulesTests + DemoSceneTests|Full XML and ordinary control evidence required|PARTIAL|
|QA-004|P0|G6.1–3 P16 K2–4|D|Week 4 full regression and balance|DemoRulesTests + DemoSceneTests|Full XML and ordinary control evidence required|PARTIAL|
|QA-005|P2|G6.4–5 P16 K3–4|D|Ten blind tests, minimum three to five if cut|External lab|Requires participants and hardware|BLOCKED|
|QA-006|P2|G6.4–5 P16 K3–4|D|45-minute lab cohort and weekly testing|External lab|Requires participants and hardware|BLOCKED|
|QA-007|P2|G6.4–5 P16 K3–4|D|Two-hour animation lab and faculty audio review|External lab|Requires participants and hardware|BLOCKED|
|QA-008|P2|G6.4–5 P16 K3–4|D|Second machine launch|External lab|Requires participants and hardware|BLOCKED|
|PERF-001|P2|G6.4–5 P16|T|Stable 60 fps on i5 and GTX 1660|Windows player|Reference rig and traces|BLOCKED|
|PERF-002|P2|G6.4–5 P16|T|Assess batching, atlasing, occlusion and draw calls|Windows player|Reference rig and traces|BLOCKED|
|RELEASE-001|P0|G6.4 P16 K4|D|Non-development Windows x64 with data and download package|DemoBuild|Build and smoke|PARTIAL|
|RELEASE-002|P2|G6.4 P16 K4|D|Itch.io WebGL archive|Windows acceptance|After acceptance only|BLOCKED|
|RELEASE-003|P2|G6.4 P16 K4|D|1080p60 real 90-second trailer|Windows acceptance|After acceptance only|BLOCKED|
|RELEASE-004|P2|G6.4 P16 K4|D|Final v1.0.0-release tag and main integration|Windows acceptance|After acceptance only|BLOCKED|
|TEAM-001|P2|G1.4,4,6 K Decisions,2–4,Weekly C4 D2–11|D|Systems prototype, one-page loop and technical spec|RBS Lite|Team evidence and rehearsal|PARTIAL|
|TEAM-002|P2|G1.4,4,6 K Decisions,2–4,Weekly C4 D2–11|D|Environment blockout, hero props, asset list and Art Bible|RBS Lite|Team evidence and rehearsal|PARTIAL|
|TEAM-003|P2|G1.4,4,6 K Decisions,2–4,Weekly C4 D2–11|D|Script, dialogue tables and sound cue sheet|RBS Lite|Team evidence and rehearsal|PARTIAL|
|TEAM-004|P2|G1.4,4,6 K Decisions,2–4,Weekly C4 D2–11|D|Recording of three customers and both endings|RBS Lite|Team evidence and rehearsal|PARTIAL|
|TEAM-005|P2|G1.4,4,6 K Decisions,2–4,Weekly C4 D2–11|D|Process, AI log, cut list and defense without notes|RBS Lite|Team evidence and rehearsal|PARTIAL|
|TEAM-006|P2|G1.4,4,6 K Decisions,2–4,Weekly C4 D2–11|D|Thursday links, own-account commits and weekly playtests|RBS Lite|Team evidence and rehearsal|PARTIAL|
