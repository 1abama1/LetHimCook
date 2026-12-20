# Windows / Unity Hub. Run one lane at a time against this checkout.
[CmdletBinding()]
param(
    [ValidateSet("EditMode", "Checkpoint", "Freezer", "Service", "Presentation", "Capture", "Regression", "Campaign", "PlayMode", "Build")]
    [string] $Lane = "Freezer",
    [string] $Editor
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$version = ((Get-Content "$root/ProjectSettings/ProjectVersion.txt" -First 1) -split " ")[1]
if (!$Editor) { $Editor = "$env:ProgramFiles/Unity/Hub/Editor/$version/Editor/Unity.exe" }
if (!(Test-Path -LiteralPath $Editor)) { throw "Unity $version missing at $Editor" }
$filters = @{
    Checkpoint = @(
        "ContinueRestoresTheNightWithoutReplayingBillsOrAgingStock"
        "ParanoiaGradesThreeActsAndDismissesLorenzoWhenBlocked"
        "AllTenCinematicsPlayOnceSkipSafelyAndRestoreControl"
        "MarketSeparatesSpoiledStockAndShowsThePriceBeforeBuying"
    )
    Freezer = @(
        "CustomerProfilesConsumeAndExhaustedFreezerChainThroughControls"
        "ReserveMakesOneRiskyRaguAndTriggersConsequences"
        "TenOrdersDuringOneShiftDoNotAccumulatePlatesOrDuplicatePayments"
    )
    Service = @(
        "FryerTakesPriorityOverAdjacentPlateAndCleaningRestoresHygiene"
        "Inspector2UsesNavMeshObservationDialogueAndRecovery"
        "AllSixDishesStayAboveThePlateOnTheCounterAndInHand"
        "RawPattyCannotCombineWithBunUntilFried"
        "CorboPatrolsTheKitchenAndContaminatedServiceHasConsequences"
    )
    Presentation = @(
        "AllTenCinematicsPlayOnceSkipSafelyAndRestoreControl"
        "DispenserKeyboardReturnAndPausedSummaryUseTheRealScene"
        "CookingLoopKeepsItsSourceUnderLoadAndStopsAtDayClose"
        "LivePoliceArrestAndNightAmbienceUseActualSceneSystems"
        "MarketSeparatesSpoiledStockAndShowsThePriceBeforeBuying"
    )
    Campaign = @(
        "DaySevenUnpaidCannotStartAnotherNight"
        "AssistedSevenDaysEarnAndPayTheDebt"
        "NightLootIsAwardedOnceAndArrestIsChargedOnce"
    )
}
$filters.Capture = $filters.Presentation + @(
    "DaylightMovesAcrossTheKitchenAndKeepsThePassInView"
    "NightStreetHasDistinctSourcesAndARegularBeat"
    "VincenzoTendsHisStockAndTurnsToMeetThePlayer"
    "GameKeyboardMovesPlayerAndControlsPauseCrouchAndLight"
    "NotebookPagesStayReadableAndLongStockListsScroll"
    "ThreeWindowOrdersCookAndPayThroughTheRealDeliveryCounter"
    "DaySevenUnpaidCannotStartAnotherNight"
    "AssistedSevenDaysEarnAndPayTheDebt"
    "ParanoiaGradesThreeActsAndDismissesLorenzoWhenBlocked"
)
$filters.Regression = $filters.Freezer + $filters.Service + $filters.Presentation
$stamp = Get-Date -Format "yyyyMMdd-HHmmss-fff"
New-Item -ItemType Directory -Path "$root/Logs" -Force | Out-Null
$prefix = "$root/Logs/$Lane-$stamp"
$arguments = "-batchmode -projectPath `"$root`" -logFile `"$prefix.log`""
if ($Lane -eq "Build") {
    $arguments += " -quit -executeMethod LetHimCook.Editor.DemoBuild.BuildWindows"
} else {
    $platform = if ($Lane -eq "EditMode") { "EditMode" } else { "PlayMode" }
    $arguments += " -runTests -testPlatform $platform -testResults `"$prefix.xml`""
    if ($filters.ContainsKey($Lane)) {
        $filter = $filters[$Lane] -join ";"
        $arguments += " -testFilter `"$filter`""
    }
}
Write-Output "Unity $version / $Lane / $prefix.log"
if ($Lane -in "Capture", "Checkpoint", "PlayMode") { $arguments += " -captureDemoFrames" }
if ($Lane -eq "Capture") { $arguments += " -captureLayoutMatrix" }
$proc = Start-Process -FilePath $Editor -WindowStyle Hidden -ArgumentList $arguments -PassThru
$proc.WaitForExit()
if ($proc.ExitCode -ne 0) { throw "Unity exited with $($proc.ExitCode). See $prefix.log" }
if ($Lane -eq "Build") {
    if (!(Select-String -LiteralPath "$prefix.log" -SimpleMatch "Windows x64 build written to")) { throw "Build was not confirmed" }
    return
}
[xml] $report = Get-Content -Raw -LiteralPath "$prefix.xml"
$run = $report.'test-run'
if (!$run -or $run.result -ne "Passed" -or [int]$run.passed -eq 0) { throw "No successful run in $prefix.xml" }
if ($filters.ContainsKey($Lane)) {
    $passed = $report.SelectNodes("//test-case[@result='Passed']") | ForEach-Object { $_.name }
    foreach ($name in $filters[$Lane]) {
        if ($name -notin $passed) { throw "Missing passing test $name in $prefix.xml" }
    }
}
Write-Output "$($run.passed) passed / $prefix.xml"
