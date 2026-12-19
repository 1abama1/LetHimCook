# Credits and distribution review

RBS Lite's assigned roles are 1ABAMA1 for systems, design and build engineering, Uz0r0 for environment, characters and technical art, and BobbikMan for writing, horror, inspection and sound. Asset-by-asset authorship remains subject to contributor confirmation.

|Group|Origin and action before public distribution|
|---|---|
|Models, rigs, scenes and texture sheets|Inherited from the supplied project. See [model list](docs/evidence/model-table.md) and [images](docs/evidence/texture-audit.csv). Ask Uz0r0 to link source files and identify any third-party components.|
|Story cast|Original rounded low-poly models, shared atlas and scene-timed character poses created for this demo with [CastBuilder](Assets/Editor/CastBuilder.cs) and [StageGesture](Assets/Scripts/Core/StageGesture.cs). No external mesh or texture source.|
|Cellar, crank and two food meshes|Codex-generated project geometry and materials from CellarArt.cs. Five original menu sprites come from MenuIcons.cs. The grinder body and its materials reuse the existing LOOKOUT asset.|
|Narrative and dialogue|Team design sources, existing project text and new AI-assisted adaptation. BobbikMan to approve final lines and translations.|
|Music and effects|[Every serialized key](docs/evidence/cue-map.md) maps to its source file. Twelve synthesized WAVs (including Skillet, PassBell, DoorBell, MorningStrings, Vespers and Knock) were made for the project with Tools/create_foley.py. All other files predate the candidate. Names including freesound_community, universfield, mrstokes302 and sinneschlosen are clues only. Obtain original creator, URL, license text, retrieval date and proof for each file, or replace it.|
|Video and shaders|The two MP4 files in Assets/VIdeos and the PSX shader sources were already present. Verify source footage and shader redistribution terms with the team.|
|Fonts and packages|Existing TMP assets and examples include Liberation Sans and example fonts. Keep applicable notices from Assets/TextMesh Pro. Check actual build dependencies against Packages/manifest.json and packages-lock.json. No new middleware or downloaded font was introduced.|

Private review only until the team has cleared distribution. No third-party license is inferred from a filename or public repository. Record each decision with path, creator, source, license version, modifications, required credit, evidence location, reviewer and date.
