param([string]$Mode = 'PlayMode', [string]$Filter = 'Game.Tests.PlayMode.RewardsScreenTests.TasksAndLoginRewardsAreUsableThroughTheMenu', [string]$Label = 'tasks-hub-run')
$ErrorActionPreference = 'Stop'
if ($env:GAME_TASKS_TEST_REPORT_LABEL) { $Label = $env:GAME_TASKS_TEST_REPORT_LABEL }
$root = 'C:/Projects/Game'
$project = Join-Path $root 'Logs/TasksHubQA'
$editor = 'C:/Program Files/Unity/Hub/Editor/6000.5.1f1/Editor/Unity.exe'
$evidence = if ($env:GAME_TASKS_TEST_CAPTURE_DIR) { $env:GAME_TASKS_TEST_CAPTURE_DIR } else { Join-Path $root 'output/tasks-hub-unity' }
$report = Join-Path $root ("Logs/" + $Label + ".xml")
$log = Join-Path $root ("Logs/" + $Label + ".log")
New-Item -ItemType Directory -Path $project -Force | Out-Null
New-Item -ItemType Directory -Path $evidence -Force | Out-Null
foreach ($folder in @('Assets','Packages','ProjectSettings','Library/PackageCache')) {
    $source = Join-Path $root $folder
    $destination = Join-Path $project $folder
    & robocopy.exe $source $destination /E /MT:12 /R:1 /W:1 /NFL /NDL /NJH /NJS /NC /NS | Out-Null
    if ($LASTEXITCODE -gt 7) { throw "Copy of $folder failed: $LASTEXITCODE" }
}
$settingsPath = Join-Path $project 'ProjectSettings/ProjectSettings.asset'
$settings = [System.IO.File]::ReadAllText($settingsPath)
$settings = [regex]::Replace($settings, '(?m)^  productName: .+$', '  productName: Signal Ranger Tasks QA')
[System.IO.File]::WriteAllText($settingsPath, $settings, [System.Text.UTF8Encoding]::new($false))
# A previously generated asset may not belong to the next run's code snapshot.
$initialReport = if (Test-Path -LiteralPath $report) { (Get-Item -LiteralPath $report).LastWriteTimeUtc } else { [datetime]::MinValue }
$env:GAME_REWARDS_CAPTURE_DIR = $evidence
$arguments = @('-batchmode','-force-d3d11','-job-worker-count','4','-projectPath',$project.Replace('\','/'),
    '-runTests','-testPlatform',$Mode,'-testFilter',$Filter,'-testResults',$report.Replace('\','/'),'-logFile',$log.Replace('\','/'))
$process = Start-Process -FilePath $editor -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
if (!(Test-Path -LiteralPath $report) -or (Get-Item -LiteralPath $report).LastWriteTimeUtc -le $initialReport) {
    Get-Content -LiteralPath $log -Tail 24
    throw "Unity exited $($process.ExitCode) without fresh test results."
}
[xml]$xml = Get-Content -LiteralPath $report -Raw
$case = $xml.SelectSingleNode("//test-case[@fullname='$Filter']")
if (!$case) { throw "Unity report contains no result for the requested test." }
$case.GetAttribute('result')
if ($case.GetAttribute('result') -ne 'Passed') {
    $case.failure.message
    $case.failure.'stack-trace'
    exit 1
}
exit 0
