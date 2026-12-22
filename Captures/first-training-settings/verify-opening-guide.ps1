$ErrorActionPreference = 'Stop'
$data = 'C:\Program Files\Unity\Hub\Editor\6000.5.1f1\Editor\Data'
$out = Join-Path $PSScriptRoot 'OpeningGuideProbe.exe'
$framework = "$data\MonoBleedingEdge\lib\mono\4.8-api"
$source = 'Assets/_Game/Runtime/Gameplay/Battle'
& "$data\DotNetSdk\dotnet.exe" "$data\DotNetSdk\sdk\8.0.318\Roslyn\bincore\csc.dll" /nologo /noconfig /nostdlib "/reference:$data\NetStandard\ref\2.1.0\netstandard.dll" /reference:Library/ScriptAssemblies/Game.Core.dll "/out:$out" "$source/Assembly/FirstBattleGuideState.cs" "$source/Domain/BattleTeamId.cs" "$source/Domain/TurnState.cs" "$PSScriptRoot/opening-guide-probe.cs"
if ($LASTEXITCODE -ne 0) { exit 2 }
$env:MONO_PATH = (Resolve-Path Library/ScriptAssemblies).Path
& "$data\MonoBleedingEdge\bin\mono.exe" $out
exit $LASTEXITCODE
