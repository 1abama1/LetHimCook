# LET HIM COOK!

LET HIM COOK! is a single-player restaurant simulator and psychological horror game set in early-1950s Naples. As Angelo Del Cuoco, scavenge at night, cook and serve at the window, and face Señor P. with a $3,000 debt at the end of Day 7.

## Open the project

1. Install Git LFS and Unity **6000.3.11f1** with Windows Build Support.
2. From the repository, run `git lfs install`, `git lfs pull` and `git lfs fsck`.
3. Open the repository as a Unity project. Open `Assets/Scenes/MainMenu.unity` and press Play.
4. Choose **New Game**. Showcase is the default. Choose **Settings → Campaign → Standard** for longer shifts.

Campaigns start fresh from New Game or Play Again. Local saves and Continue are currently unavailable.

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
| F10 | QA panel in the Editor and development builds |

Search dumpsters and break police line of sight. Return to the alley entrance or wait for dawn. Buy stock and sell salvage at the market. Take ingredients from the kitchen cupboard, process them at the assigned station, and add them to a plate resting on a counter. Take the plate to the service window. View the recipe book for current requirements and payouts. Review the final shift summary and choose whether to pay if you have enough cash.

## Validate, test and build

In Unity, open **Tools → Let Him Cook**. **Configure Demo** repairs known scene bindings and saves Morning. **Validate Demo** checks the release scenes and campaign presets. **Run Demo EditMode Tests** and **Run Demo Smoke Test** write Unity Test Framework XML results under `Logs/`. **Build Windows Demo** validates and builds the Windows x64 player, with a build report at `Logs/windows-demo-build-report.txt`.

From PowerShell at the repository root, set `$unity` to the 6000.3.11f1 Editor on your machine. Close other Editor instances for this project first.

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.11f1\Editor\Unity.exe'
$project = (Get-Location).Path
New-Item -ItemType Directory -Force Logs | Out-Null

Start-Process -FilePath $unity -Wait -PassThru -ArgumentList @(
    '-batchmode', '-nographics', '-quit', '-projectPath', ('"{0}"' -f $project),
    '-executeMethod', 'LetHimCook.Editor.DemoBuild.ValidateDemo', '-logFile', 'Logs/demo-validation.log')

Start-Process -FilePath $unity -Wait -PassThru -ArgumentList @(
    '-batchmode', '-nographics', '-projectPath', ('"{0}"' -f $project),
    '-runTests', '-testPlatform', 'EditMode', '-testResults', 'Logs/edit-mode.xml', '-logFile', 'Logs/edit-mode.log')

Start-Process -FilePath $unity -Wait -PassThru -ArgumentList @(
    '-batchmode', '-nographics', '-projectPath', ('"{0}"' -f $project),
    '-runTests', '-testPlatform', 'PlayMode', '-testResults', 'Logs/play-mode.xml', '-logFile', 'Logs/play-mode.log')

Start-Process -FilePath $unity -Wait -PassThru -ArgumentList @(
    '-batchmode', '-quit', '-projectPath', ('"{0}"' -f $project), '-buildTarget', 'Win64',
    '-executeMethod', 'LetHimCook.Editor.DemoBuild.BuildWindows', '-logFile', 'Logs/windows-build.log')
```

A successful build writes `Builds/Windows/LetHimCook-Demo/LetHimCook.exe`. Launch the executable beside its data folder. See [DEMO_STATUS.md](DEMO_STATUS.md) for the current release status and [DEMO_QA_MATRIX.md](DEMO_QA_MATRIX.md) for gameplay coverage.
