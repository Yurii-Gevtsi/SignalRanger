param([Parameter(Mandatory)][string]$Filter,[Parameter(Mandatory)][string]$Label)
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.5.1f1\Editor\Unity.exe'
$log = "C:\Projects\Game\Captures\first-training-settings\$Label.log"
$result = "C:\Projects\Game\Captures\first-training-settings\$Label.xml"
$process = Start-Process -FilePath $unity -ArgumentList @('-batchmode','-projectPath','C:\Projects\Game','-runTests','-testPlatform','EditMode','-testFilter',$Filter,'-testResults',$result,'-logFile',$log) -WindowStyle Hidden -PassThru -Wait
if (Test-Path $result) {
  [xml]$report = Get-Content -LiteralPath $result -Raw
  Write-Output "Unity results: $($report.'test-run'.result), total=$($report.'test-run'.total), failures=$($report.'test-run'.failed)"
  $report.SelectNodes('//test-case/failure/message') | ForEach-Object { Write-Output $_.InnerText }
} else { Get-Content -LiteralPath $log -Tail 35 }
exit $process.ExitCode
