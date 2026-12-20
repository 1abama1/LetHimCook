# Windows frame measurements

The first packaged x64 player ran at 1920 × 1200, PC quality (High in Settings), full screen, VSync 1, D3D12 on a Core Ultra 5 322, Intel Graphics and 15,984 MiB RAM. The observed session used Showcase, entered the alley, bought pasta and allowed the first queue to time out. It did not stress cooking, pursuit or high paranoia. These timings precede the five new menu sprites. They do not certify the target GTX 1660 or a later build.

|Day 1 activity|Frames|Seconds|Mean FPS|Main ms|Render ms|GPU ms|Collections|
|---|---:|---:|---:|---:|---:|---:|---:|
|Alley|2,095|34.956|59.93|3.69|1.47|11.86|1|
|Prep|1,198|19.977|59.97|3.08|1.27|11.77|1|
|Service|7,170|119.466|60.02|3.37|1.36|11.95|4|

[Windows samples](docs/evidence/windows-frames.txt) contain 15-second windows and shorter phase tails from FrameReport. Rates use total sample frames divided by total elapsed seconds. Timings are frame-weighted averages of reported window means and may overlap. The slowest Day 1 window's 99th percentile interval was 16.68 ms, equivalent to 59.96 FPS at that interval. This is not the mean of the slowest 1%. The clock excludes unfocused time, transitions, modals and tiny windows. The 60 FPS target allows 16.67 ms per frame.

Day 1 service windows reported 555–646 draw calls, 30–34 SetPass calls and 554–641 batches, with roughly 154–156 MB of total used memory. Memory here is the Unity counter in decimal MB. The small rise is insufficient evidence about leaks. Allocation and texture-memory counters were unavailable in the non-development player. The final build report attributes 14.7 MB of uncompressed build data to textures. That figure is distinct from resident memory.

The earlier Editor estimates (7.88 / 9.31 ms main, 14–15 KB per frame, 563–614 draws) are historical. The sampled standalone main thread was lower, but workloads and rendering paths differ. The queue raises draw count. This data alone does not justify changing character quality, occlusion, shadows or materials. No before/after optimization gain is claimed.

## Required follow-up

Record 60 seconds each of early and last service on i5 / GTX 1660 at 1920 × 1080 with identical quality, both uncapped and VSync on. Repeat on a second PC. Capture loaded queue, simultaneous burners, pursuit and Corbo, then compare Day 1 and 7 memory after repeated closes. Use the Unity Profiler on a separate diagnostic player for GC allocations, texture residency, physics overlap and linecasts, NPC navigation, Canvas rebuilds, audio DSP, post effects, shadow passes and light counts. Use the Frame Debugger to identify redundant materials, batch breaks and hidden draws. Test a single change per run before retaining any optimization. Never package that diagnostic player.

### Summarize a fresh capture

Save one Player.log per run. Include the exact build revision and test machine with the results. Use the same customer load, burner activity, quality, cap and VSync settings when comparing runs of a workload. Supply separate logs for D3D11 and D3D12 and review their shader diagnostics alongside the build log.

```powershell
python Tools/report_frames.py day1-d3d11.log day1-d3d12.log --workload "Day 1 service, loaded queue and two active burners" --day 1 --phase RestaurantOpen --build-log Editor.log
```

The report defaults to 1920 × 1080 and keeps each capture, day, phase and graphics API separate. It flags groups below 60 sampled seconds and reports the slowest window p99. Timing means use only windows with an available value and are weighted by their frame counts. Counter ranges show the minimum and maximum of the reported window means. Missing statistics appear as JSON null with zero available windows. The build and player diagnostics include matching shader warning and error lines for review. Check the original logs for context.

Use the archived service capture to check the rollup. Its resolution is 1920 × 1200 and the older FrameReport format leaves API unset in the report.

```powershell
python Tools/report_frames.py docs/evidence/windows-frames.txt --workload "Archived Showcase queue timeout" --size 1920x1200 --day 1 --phase RestaurantOpen --build-log docs/evidence/windows-demo-build-report.txt
```

## Rebuilt candidate smoke sample

[Selected final player lines](docs/evidence/windows-candidate.txt) include startup, 1920 × 1200 active windows and shutdown. Two short service windows total 1,264 frames over 21.094 seconds, approximately 59.92 FPS. The Editor tests were also running. This is a smoke observation. The larger table above belongs to the earlier revision. DNS errors for Unity cloud hosts occurred during the final session. No gameplay exception was found in that player log.
