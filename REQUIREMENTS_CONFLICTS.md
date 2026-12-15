# Design decisions against the source set

Source key and pagination limits are in REQUIREMENTS_TRACEABILITY. Decisions below are implementation targets until confirmed in that register. Review means the team should accept the adaptation before claiming the original promise.

|Source conflict|Decision and impact|Review|
|---|---|---|
|C7 and B2 put the game in 1960s Sicily. P2,6 and G2.1 specify Naples.|Use October 1950 in Spaccanapoli. Treat the currency and crime history as fiction.|No|
|B8,10 gives ten days. P2 and G2.5 give seven.|Compress escalation into seven shifts, retaining both modes.|No|
|B4 daily quotas versus G2.3 and K Scope final collection|Track daily pace but debit $3,000 only once on Day 7.|No|
|G5.1 Unity 2022.3 versus project 6000.3.11f1|Keep Unity 6 URP to preserve serialization, APIs and lighting.|No|
|G5.3 separate acts versus MainMenu and Morning|Change state and lighting in Morning. Keep one wallet and queue.|No|
|G5.3–4 isolated hierarchy versus D11 existing folders|Keep file names, existing GUIDs and prefabs. Match current C# classes. No disruptive migration.|No|
|K2 seated eating versus G3.4 hidden dining room|Queue at the pass and show reactions. Seating is implied off screen, no table AI.|Yes|
|P6, S Act 1, G2.5 honest cap of $120 versus K4 achievable debt|Retain a skilled safe path. Make lower throughput fall short. Preserve moral agency and expose the daily shortfall.|Yes, playtest|
|B7 tomato $5 and meat $15 versus flat $9. G2.2 tiny margins|Use specific ingredient prices with arcade payouts. High-value tickets justify extra steps. Keep risk optional.|Yes|
|Original demo inspection Day 3 versus G2.3,2.5|Always visit on Day 5, with additional risk on days 4 or 6 after four illnesses. Retain the kitchen route.|No|
|G2.5 Night 3 versus Day 4 briefing|Resolve the Night 3 struggle once in the transition into Day 4. The merchant disappears before the next alley run.|No|
|One boiler reward versus G2.2,6.1 recurring processing|Four sealed portions total. Use a separate cold room and crank. Scale prep loss to the short shift. Require stove work.|Yes|
|K Decisions two endings versus G2.2,6.3 closure or incarceration|Close storage automatically on transition. Use a recoverable fine so illness cannot end the story early.|Yes|
|Demo $40 versus G2.6 $50 and 1938 Taurasi|Use $50 once per visit. Treat the cellar bottle as narrative stock. A failed offer leaves suspicion intact.|Yes|
|G2.5 Day 4 $800 spike versus G2.1 and P2 $3,000|Include interest in the original threat, no additional debit. Day 4 changes the options, not the debt.|No|
|G2.2,3.3,4 graphic variants versus K Scope implied horror|No anatomy, gore or interactive violence. Use a sealed reserve, off-screen events, sound and color.|No|
|G2.4 family days 3 and 6 versus demo 5 and 6|Move Felicia to 3 and 6. Use the shared French bakery dream from S Flavor and P7. Felicia tastes the sauce per G2.4 and Act III prose.|No|
|G1.4,4 drag and throw versus controller|Retain E and station ownership for reliable keyboard and gamepad play. No mouse-only path.|Yes|
|G3.4 32° orthographic FOV and 45° angles versus existing camera|Preserve authored tracking and projection pending visual review. Orthographic framing uses size.|Yes|
|G2.3 two services and first night on Day 2 versus existing cadence|Use a compressed clock with an opening alley tutorial each day, one continuous service and a Day 7 cutoff.|Yes|
|G1.4,5.1 middleware versus existing managers|Use Unity audio, CampaignNarrative and modal UI to avoid replacing functional systems.|Yes|
|G6.4 and P16 WebGL, trailer, ten testers versus K4 cuts|Prepare Windows first. Ten testers planned. No unapproved cut or release tag.|No|
