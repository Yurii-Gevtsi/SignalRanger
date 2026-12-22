$ErrorActionPreference="Stop"
$asm = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path Library/ScriptAssemblies/Game.Core.dll)))
$ctx=$asm.GetType('Game.Core.GameSessionContext',$true)
$method=$ctx.GetMethod('ConfigureRaid')
foreach($admin in $false,$true){
  $a=[object[]]::new($method.GetParameters().Length)
  foreach($p in $method.GetParameters()){
    if($p.Name -eq 'fireRain'){$a[$p.Position]=$true}
    if($p.Name -eq 'adminTest'){$a[$p.Position]=$admin}
  }
  $method.Invoke($null,$a)
  if($ctx::SelectedBattleMode.ToString() -ne "Raid"){throw 'Expected Raid'}
  if($ctx::FireRainEnabled -ne (!$admin)){throw "Expected regular raid to honor fire rain and admin to wait for manual trigger. Admin=$admin, actual=$($ctx::FireRainEnabled)"}
}
