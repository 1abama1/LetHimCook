# Let Him Cook! — itch.io draft

### Short description

Scavenge after dark and run a cramped Naples kitchen by day. You have seven shifts to pay a $3,000 debt.

## Page copy

**Naples, October 1950.** Angelo Del Cuoco has until the end of Day 7 to pay Señor P. He has a service window, a stack of clean plates and whatever he can bring home before dawn.

After dark, search the alleys for supplies and slip out of sight when a patrol comes close. Buy what you're missing at the morning market. Then open the window. Chop, fry and plate to order while you keep an eye on the tickets, your stock and the cash drawer.

Inspector Corbo watches the kitchen. At home, your family is waiting. Over seven shifts, the meals you serve and the choices you make will shape what happens when Señor P. comes to collect.

A single-player restaurant simulator and psychological horror game from **RBS Lite**. The Windows demo includes the seven-day campaign. Choose Showcase for shorter shifts or Standard for a longer service. Horror intensity can be adjusted in Settings.

### Content note

Implied death, family loss, police pursuit and food contamination.

### Windows setup

Extract the entire ZIP into one folder and open `LetHimCook.exe`. Keep the executable alongside the bundled files.

### Team

- 1ABAMA1 — systems, design and build engineering
- Uz0r0 — environment, characters and technical art
- BobbikMan — writing, horror, inspection and sound

## Footage and screenshots

Capture from an accepted Windows build and record its full commit and ZIP SHA-256 with the source footage. Use the [90-second edit decision list](../RELEASE_CHECKLIST.md#trailer-edit-decision-list--recording-pending) for the shot order. Record the original game audio with each clip. Keep enough footage before and after each action for the cut, especially around dialogue and the pass bell.

Pick four 1920 × 1080 stills from the same build.

1. **Lunch service.** Show an active ticket, a plated dish and the pass in one frame.
2. **After closing.** Frame Angelo, a searchable crate and the patrol's light with enough space to read the route past them.
3. **Inspection.** Show Corbo watching an occupied workstation. Keep the inspection cue in frame.
4. **Family visit.** Find a two-shot with readable faces and subtitles. Keep the conversation clear of ending spoilers.

Use the lunch service still first. If a shot needs a caption to explain what is happening, pick a clearer frame. Keep the page in draft while reviewers check the images, credits and build.

## Delivery record

Keep one row per trailer shot or screenshot with its export filename, source clip, source in and out timecodes, and the scene or action. Include the accepted ZIP hash, video hash and the required credits from the [asset review](../ASSET_CREDITS.md). Clear distribution for the assets and audio that appear in the final export.

Check picture and audio with:

```powershell
ffprobe -v error -count_frames -show_entries 'format=duration:stream=codec_name,codec_type,width,height,r_frame_rate,avg_frame_rate,nb_read_frames,sample_rate,channels' -of json LetHimCook-Trailer.mp4
```

Accept H.264 at 1920 × 1080 with 5,400 decoded frames at 60 fps, AAC stereo at 48 kHz and a 90-second picture. Play it through on a second display with sound to check sync, subtitle legibility, cuts and credits. Record reviewer approval before publishing.

### Status

Storefront copy and capture plan prepared. Video and screenshots require an accepted Windows candidate and a capture session.
