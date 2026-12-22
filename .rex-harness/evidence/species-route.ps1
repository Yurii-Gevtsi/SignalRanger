$ErrorActionPreference="Stop"
$asm=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path Library/ScriptAssemblies/Game.Core.dll)))
$ctx=$asm.GetType('Game.Core.GameSessionContext',$true)
$ctx::AdminModeEnabled=[Func[bool]]{return $true}
$m=$ctx.GetMethod('ConfigureRaid')
foreach($admin in $false,$true){
  $params=[object[]]::new($m.GetParameters().Length)
  foreach($p in $m.GetParameters()){if($p.Name -eq 'adminTest'){$params[$p.Position]=$admin}}
  $ctx::SelectDroid("robot")
  $m.Invoke($null,$params)
  if($ctx::IsAdminTestRaid -ne $admin){throw "Invalid setup"}
  if(!$admin -and $ctx::AdminRaidPartner){throw "Standard raid received partner"}
  if($admin -and $ctx::AdminRaidPartner -ne "alien"){throw "Robot lacks alien partner in admin raid"}
  $ctx::SelectDroid("alien")
  if($admin -and $ctx::AdminRaidPartner -ne "robot"){throw "Alien lacks robot partner"}
}
