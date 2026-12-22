param([Parameter(Mandatory)][string]$Label)
$ErrorActionPreference = 'Stop'
$base = 'Library/Bee/artifacts/1300b0aE.dag'
$out = Join-Path $PSScriptRoot $Label
New-Item -ItemType Directory -Path $out -Force | Out-Null
$data = 'C:\Program Files\Unity\Hub\Editor\6000.5.1f1\Editor\Data'
foreach($assembly in @('Game.Core','Game.Gameplay','Game.UI','Game.App','Game.Tests.EditMode')) {
    $rsp = Join-Path $out "$assembly.rsp"
    $content = Get-Content -LiteralPath "$base/$assembly.rsp"
    $adjusted = foreach ($line in $content) {
        if ($line -match '^-(out|refout):"[^"]+/([^"/]+)"$') {
            "-$($Matches[1]):`"$out/$($Matches[2])`""
        } elseif ($line -match '^-r:"[^"]+/(Game\.[^"/]+\.ref\.dll)"$' -and (Test-Path -LiteralPath "$out/$($Matches[1])")) {
            "-r:`"$out/$($Matches[1])`""
        } else {
            $line
        }
    }
    $adjusted | Set-Content -LiteralPath $rsp -Encoding utf8NoBOM
    Write-Output "Compiling $assembly"
    & "$data\DotNetSdk\dotnet.exe" "$data\DotNetSdk\sdk\8.0.318\Roslyn\bincore\csc.dll" /nologo "@$rsp"
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
