# LET HIM COOK!

LET HIM COOK! is a single-player restaurant simulator and psychological horror game set in Spaccanapoli, Naples, October 1950. As Angelo Del Cuoco, scavenge at night, cook and serve at the window, and face Señor P. with a $3,000 debt at the end of Day 7.

## Play the Windows candidate

Extract the entire candidate ZIP to a writable folder. Open LetHimCook.exe beside UnityPlayer.dll, LetHimCook_Data and the bundled runtime. Keep the folder together. Start with Showcase and use headphones at a comfortable level. Sessions contain implied death, food contamination, police pursuit and family loss. Settings includes a horror intensity control.

For the evidence and outstanding acceptance gates see [the handoff](FINAL_REPORT.md). Treat older audit and MCP reports as history. This candidate is for local review.

## Open the project

1. Install Git LFS and Unity **6000.3.11f1** with Windows Build Support.
2. From the repository, run `git lfs install`, `git lfs pull` and `git lfs fsck`.
3. Open the repository as a Unity project. Open `Assets/Scenes/MainMenu.unity` and press Play.
4. Choose **New Game**. Showcase is the default. Choose **Settings → Campaign → Standard** for longer shifts.

The game saves locally at the start of nights 2–7, after the briefing and daily expenses. Choose **Play → Continue** to return to that night. The menu shows **Backup** if the latest file cannot be read and an earlier night is available. Starting a new game asks before erasing a checkpoint. Finishing the campaign clears the slot.

On days 2–6 the market offers a one-time $28 knife sharpening. It cuts chopping time by 20%. Check the delivery notice before buying. The bakery and pantry each run one special per campaign, and loading a checkpoint keeps the same schedule.

## Controls

| Input | Action |
| --- | --- |
| WASD / arrows | Move |
| Left Shift | Sprint while stamina lasts |
| Left Ctrl / C | Toggle crouch |
| E | Use the highlighted station, cupboard, dumpster or customer window |
| F | Hide in place and conceal unsafe food at nearby stations |
| G | Toggle the flashlight at night |
| Tab / R | Stock inventory / recipe book |
| B | Open the market during preparation or service |
| Esc | Close an overlay or open pause |
| Hold Space | Work the loaded chopping board while within reach |

For your first burger, take a clean plate from the dispenser, set it on a counter, fry a patty and add it to the plate with a bun. Retrieve the plate and use E at the window when the burger ticket is active. A wrong handoff keeps the plate. For the later recipes see [the kitchen guide](GAME_DESIGN.md).

Search dumpsters and break police line of sight. Return to the alley entrance or wait for dawn. Buy stock and sell salvage at the market. Take ingredients from the kitchen cupboard, process them at the assigned station, and add them to a plate resting on a counter. Take the plate to the service window. View the recipe book for current requirements and payouts. Review the final shift summary and choose whether to pay if you have enough cash.

## Validate, test and build

In Unity, open **Tools → Let Him Cook**. **Configure Demo** repairs known scene bindings and saves Morning. **Validate Demo** checks the release scenes and campaign presets. **Run Demo EditMode Tests** and **Run Demo Smoke Test** write Unity Test Framework XML results under `Logs/`. **Build Windows Demo** validates and builds the Windows x64 player, with a build report at `Logs/windows-demo-build-report.txt`.

For a full run with the installed Unity Hub editor, run these commands from PowerShell at the root of the checkout.

```powershell
./Tools/verify_demo.ps1 -Lane EditMode
./Tools/verify_demo.ps1 -Lane PlayMode
./Tools/verify_demo.ps1 -Lane Build
python Tools/package_windows.py
```

The PlayMode run also captures presentation frames in `Logs/Frames`. Use `-Lane Checkpoint` for a shorter pass over saves, the market, dialogue and horror settings. Test saves use a temporary slot.

For direct editor invocation, set `$unity` to the 6000.3.11f1 Editor on your machine. Close other Editor instances for this project first.

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.11f1\Editor\Unity.exe'
$project = (Get-Location).Path
New-Item -ItemType Directory -Force Logs | Out-Null

Start-Process -WindowStyle Hidden -FilePath $unity -Wait -PassThru -ArgumentList @(
    '-batchmode', '-nographics', '-quit', '-projectPath', ('"{0}"' -f $project),
    '-executeMethod', 'LetHimCook.Editor.DemoBuild.ValidateDemo', '-logFile', 'Logs/demo-validation.log')

Start-Process -WindowStyle Hidden -FilePath $unity -Wait -PassThru -ArgumentList @(
    '-batchmode', '-projectPath', ('"{0}"' -f $project),
    '-runTests', '-testPlatform', 'EditMode', '-testResults', 'Logs/edit-mode.xml', '-logFile', 'Logs/edit-mode.log')

Start-Process -WindowStyle Hidden -FilePath $unity -Wait -PassThru -ArgumentList @(
    '-batchmode', '-projectPath', ('"{0}"' -f $project),
    '-runTests', '-testPlatform', 'PlayMode', '-testResults', 'Logs/play-mode.xml', '-logFile', 'Logs/play-mode.log')

Start-Process -WindowStyle Hidden -FilePath $unity -Wait -PassThru -ArgumentList @(
    '-batchmode', '-quit', '-projectPath', ('"{0}"' -f $project), '-buildTarget', 'Win64',
    '-executeMethod', 'LetHimCook.Editor.DemoBuild.BuildWindows', '-logFile', 'Logs/windows-build.log')
```

After a successful build run `python Tools/package_windows.py` from the repository root to produce the Windows ZIP, checksum and fresh verification extraction. Keep previous candidate hashes separately before repackaging.

A successful build writes `Builds/Windows/LetHimCook-Demo/LetHimCook.exe`. Launch the executable beside its data folder. See [DEMO_STATUS.md](DEMO_STATUS.md) for the current release status and [DEMO_QA_MATRIX.md](DEMO_QA_MATRIX.md) for gameplay coverage.
