# Candidate custody

1. Record branch, commit, LFS integrity and editor version. Run both suites and validation from README. Confirm MainMenu and Morning only and review player-only compilation.
2. Build Windows x64 with DemoBuild.BuildWindows. Confirm strict build success and absence of Development, QA panel and forced day controls. Archive report, hash, instructions and complete runtime. Exclude symbols, temporary files and DoNotShip folders.
3. Extract into a fresh directory. Keep executable, UnityPlayer, Mono runtime, crash handler and data together. Run LetHimCook.exe. Test menu, settings, both scenes, first order, pause, return, restart and quit. Check Player.log after exit and capture the candidate hash. Repeat on a second physical PC.
4. Complete [A–J](DEMO_QA_MATRIX.md), [hardware checks](PERFORMANCE_REPORT.md), [human sessions](PLAYTEST_REPORT.md), rights and art review. Require a fresh build and retest after changes. Keep this package private.
5. Only after Windows acceptance, make an isolated WebGL build. Test URP blits, PSX shader variants, texture compression, pointer focus, browser shortcuts, audio unlock and DSP scheduling, heap peak and download size. Confirm HTTP compression headers or decompression fallback, cold first load and reload in two browsers. Check unsupported native and file APIs and ensure index.html is at ZIP root. WebGL remains gated by Windows acceptance. No browser failure is inferred.
6. Review scope decisions and evidence with the team before any public upload, main integration or v1.0.0-release tag. No publication is part of this candidate.

## Trailer edit decision list • recording pending

Use an accepted Windows player, real 1920 × 1080 gameplay at 60 fps, stereo 48 kHz, no QA overlay, private notifications or editor UI. Capture the application only. Use a recorder with a dropped-frame counter. Verify the source cadence and audio sync with a ten-second test. Allow three seconds of handles on each side. Record separate full runs for the archive of both endings. Preserve the uncut three-customer sequence for the defense.

|Time|Real shot|Edit and audio|
|---|---|---|
|00–05|Menu and title|Hold title and click New Game.|
|05–12|Angelo's contract and debt|Let the written demand finish.|
|12–18|Restaurant and first customer|Open on the stack and cut on the ticket.|
|18–28|Chop, fry, plate|Match cuts on hands and ceramic sounds.|
|28–34|Serve at the pass|Hold through payment and cash change.|
|34–41|Alley and scavenging|Cut to footsteps and a dumpster opening.|
|41–48|Police pursuit|Keep the actual escape or arrest visible.|
|48–56|Vincenzo and the cold door|Use the briefing, latch and a short crank shot.|
|56–63|Boiler and ragù|Show the ticket and assembled plate.|
|63–69|Corbo at the counter|Hold for the suspicion change.|
|69–76|Family visit|Use the actual lines about the bakery.|
|76–82|Lorenzo and dread|Let the game supply the sound and image.|
|82–86|Day 7 ledger|Cut before the final answer.|
|86–90|Title and RBS Lite credits|Show 1ABAMA1, Uz0r0 and BobbikMan. Fade out.|

Export 5,400 frames at constant 60 fps, H.264 MP4 with AAC stereo. Verify duration, cadence, text safety, sync and final credits on a second display. Keep real shot timestamps, build hash and cleared audio list with the edit. Do not manufacture missing scenes or interpolate low-frame-rate capture.
