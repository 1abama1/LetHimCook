# Art Bible production tracker

[Imported FBXs and clips](docs/evidence/model-table.md) list all 22 model files. [Per-mesh report](docs/evidence/scene-inventory.txt) includes bind poses, controllers, root motion, layers, scene transforms and serialized failures. [Texture inventory](docs/evidence/texture-audit.csv) covers source images across Assets, including examples. Import counts do not prove a clip plays, a renderer is visible or a rig deforms correctly.

|Item|Observed in project|Production action|
|---|---|---|
|Angelo|Powar.fbx 2,160 triangles, max 29 bind poses per mesh. Idle, walk, carry variants, cooking and looting clips. Player controller without root motion.|Under 2,500. Check apron separation, staining, contact at work surfaces and feet against the 2,150 / 32 target.|
|Vincenzo|Bomzh1 1,676, alternatives 1,636 and 1,862. Locomotion and idle. No fatal event animation in campaign.|Check hunch and surplus costume. Keep accident off screen.|
|Corbo and patrol|Inspector 2,616 and COP 2,256. Both have check clips. Inspector is installed at runtime.|Over 2,000 by 616 and 256. Reduce hidden geometry in source copies, protecting faces, silhouette, weights and bind pose. Review clipboard, glasses and inspection contact.|
|Customers|Three models, 1,260 / 1,690 / 1,538, walk and idle. Window queue and gameplay reactions.|Missing dedicated eat and sick clips, seated routing and class-specific dialogue.|
|Pasquale, Felicia and Beatrice|Dedicated SK_ prefabs under Assets/Models/StoryCast. Separate head and shoulder pivots, shared 1024² point-filtered atlas.|Review the document, folded linens, rabbit and drawing during the reach poses.|
|Lorenzo|In-world apparition sprite and a separate SK_Lorenzo prefab for the cinematic.|Review the head turn and cigarette silhouette. No recorded whispers.|
|Buildings and street|Three 524-triangle facades, Street 1,234, fence 352. Morning includes six Dumpster components and baked navigation.|Check occlusion under chase, variants, wet treatment, laundry and period dressing.|
|Kitchen|KuhnyaOSNOV 2,558 across 17 meshes. LOOKOUT 14,356 across 153. Morning has four stations, 14 counters, a dispenser, two bins, a cupboard and a pass.|Check per-piece 300–600 budget and 0.5 m grid. Aggregate FBX size is not a per-module comparison.|
|Freezer|PF_Station_Freezer, 5 × 4 m interior, 204-triangle locker shell, 108-triangle door, four 36-triangle parcels. LOOKOUT grinder with 32-triangle moving crank.|Inspect thresholds and labels. Refine metal, frost, gasket, rail, rosemary and condensation. No detailed moving screw.|
|Food|Existing PropGood, PropBad, Bulochki and Salat. New 168-triangle pasta and 132-triangle passata with URP materials.|Review hand and plate offsets. Five new 32² point-filtered icons. Composed ragù mesh still needed.|
|Lighting and shaders|Perspective camera at 60° FOV and serialized 60° kitchen pitch. PSX Fog, Dithering and Pixelation sources. URP dread overrides, cold bulb and existing lighting.|No proof of 45° orthographic staging, exact Kelvin progression, volumetric fog or a unified five-color shader.|
|Texture budgets|77 of 92 sources have power-of-two dimensions. 32 explicitly specify Point, 41 Bilinear and 19 importer default.|Audit in-use atlases, 16-bit platform override, 512 props and 1024 sheets individually. Avoid changing TMP, video and UI importers in bulk.|

## Handoff for Uz0r0

Use 1 Unity unit per metre, scale 1, Y up, −Z forward, feet at origin for characters. Use 1024² point-filtered atlases, 512² props, preview the 16-bit Windows override and retain uncompressed sources. Export SK_ FBX plus PF_ prefabs with in-place clips, root motion off and explicit material slots. The heights below are suggested staging scales. Validate at actual camera distance in Morning before replacing an instance.

|Asset|Silhouette and scale|Clip and placement test|
|---|---|---|
|SK_Pasquale|1.85 m, 1,800 triangles, pinstripes, fedora, ring, separate cane at grip|Idle, demand, deed exchange and exit at service pass. Verify cane contact.|
|SK_Lorenzo|1.8 m, ≤2,000, pristine suit, green eye accent and cigarette silhouette|Idle and vanish in corner and freezer, no colliders, no obstruction of timers. Respect intensity zero.|
|SK_Felicia|1.65 m, ≤2,000, rounded cardigan, floral dress, pinned hair|Deliver linen, taste and recoil for Days 3 and 6. Keep hand clear of counter.|
|SK_Beatrice|1.25 m, ≤2,000, age eight, pinafore, cloth doll|Offer drawing, look to mother, exit. Keep scene modal during visit.|
|Work animation set|Existing skeleton and anchors, 30 fps source|Loop board contact and crank for 4.5 s, blend to carry. Check interruption by pause and close. Add guest discomfort and Corbo inspection gestures.|
|Set finish|Eight non-graphic projection variations, 512² shared atlas. Separate wall and floor normals.|Use #7A0C0C tomato traces, cracked masonry and damp, check depth fighting and readability. Compare day captures with #39454D / #26190B / #215D22 / #B5A091 / #111401 at 60 / 20 / 10 / 7 / 3 as art direction.|

Review mismatched pivots in copies with existing collider outlines visible. Keep GUIDs stable, preserve nav paths and record before/after triangle counts, deformation, imports and draw calls. BobbikMan owns staging cues, 1ABAMA1 owns interaction masks and playback regression.
