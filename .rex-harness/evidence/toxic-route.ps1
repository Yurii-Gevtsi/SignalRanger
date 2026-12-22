$ErrorActionPreference="Stop"
$asm=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path Library/ScriptAssemblies/Game.Core.dll)))
$ctx=$asm.GetType('Game.Core.GameSessionContext',$true)
$m=$ctx.GetMethod('ConfigureRaid')
foreach($admin in $false,$true){
  $params=[object[]]::new($m.GetParameters().Length)
  foreach($p in $m.GetParameters()){
    if($p.Name -eq 'toxicRain'){$params[$p.Position]=$true}
    if($p.Name -eq 'adminTest'){$params[$p.Position]=$admin}
  }
  $m.Invoke($null,$params)
  if($ctx::SelectedBattleMode.ToString() -ne 'Raid'){throw 'Wrong mode'}
  if($admin -and $ctx::ToxicRainEnabled){throw 'Admin must start with manual weather'}
  if(!$admin -and !$ctx::ToxicRainEnabled){throw 'Raid lost the selected toxic rain'}
}
