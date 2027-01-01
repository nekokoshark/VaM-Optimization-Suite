param([Parameter(Mandatory=$true)][string]$FixtureRoot,[Parameter(Mandatory=$true)][string]$PriorFixtureRoot)
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
$f=[IO.Path]::GetFullPath($FixtureRoot)
if(Test-Path -LiteralPath $f){throw 'Use new fixture directory'}
New-Item -ItemType Directory -Path $f|Out-Null
$utf8=New-Object Text.UTF8Encoding($true)
function Put($path,$text){New-Item -ItemType Directory -Force -Path (Split-Path -Parent $path)|Out-Null;[IO.File]::WriteAllText($path,$text,$utf8)}
function Sha($path){(Get-FileHash -LiteralPath $path).Hash}
function Assert($ok,$message){if(!$ok){throw "FAIL $message"}}
function Child($path,[string[]]$opts){
 $prev=$ErrorActionPreference;$ErrorActionPreference='Continue'
 try{$out=@(& "$env:windir/System32/WindowsPowerShell/v1.0/powershell.exe" -NoProfile -NonInteractive -ExecutionPolicy RemoteSigned -File $path @opts 2>&1);$rc=$LASTEXITCODE}finally{$ErrorActionPreference=$prev}
 [pscustomobject]@{code=$rc;text=($out -join [Environment]::NewLine)}
}
foreach($v in '1.22.0.13','1.22.0.3'){
 $src=if($v -eq '1.22.0.13'){Join-Path $repo 'render'}else{Join-Path $repo "versions/$v/render"}
 $original=[IO.File]::ReadAllText((Join-Path $src 'Launch.ps1'))
 $start=$original.IndexOf('function Quote-RouteArgument');$end=$original.IndexOf('$seen=$false',$start)
 Assert ($start -ge 0 -and $end -gt $start) 'handler anchors'
 $block=$original.Substring($start,$end-$start)
 $block=$block.Replace('$p=[Diagnostics.Process]::Start($psi)','throw (New-Object Reflection.TargetInvocationException ((New-Object ComponentModel.Win32Exception($FixtureError))))')
 $adminStart=$block.IndexOf(' $identity=');$adminEnd=$block.IndexOf(' if($ElevationRetry -or $alreadyAdmin)', $adminStart)
 Assert ($adminStart -ge 0 -and $adminEnd -gt $adminStart) 'identity anchor'
 $block=$block.Substring(0,$adminStart)+' $alreadyAdmin=[bool]$FixtureAdmin'+[Environment]::NewLine+$block.Substring($adminEnd)
 $fixtureScript=Join-Path $f "$v/elevation mock.ps1"
 $mock=@'
param([int]$FixtureError,[switch]$FixtureAdmin,[switch]$ElevationRetry,[switch]$Cancel)
$ErrorActionPreference='Stop'
$root='F:\Fixture Game\'
$Profile='SteamVR-OpenVR';$NoFG=$true;$NoVRS=$false;$Check=$false;$Calibrate=$false
$psi=[pscustomobject]@{FileName='F:\Fixture Game\VaM.exe'}
function Start-Process([string]$FilePath,[string]$ArgumentList,[string]$Verb,[switch]$Wait,[switch]$PassThru){
 if($Verb -ne 'RunAs' -or !$Wait -or !$PassThru -or !$FilePath.EndsWith('powershell.exe')){throw 'BAD_UAC_REQUEST'}
 if(!$ArgumentList.Contains('"-Profile" "SteamVR-OpenVR"') -or !$ArgumentList.Contains('"-VaMRoot" "F:\Fixture Game\\"') -or !$ArgumentList.Contains('"-ElevationRetry" "-NoFG"') -or $ArgumentList.Contains('"-NoVRS"') -or !$ArgumentList.Contains('"-File" "'+$PSCommandPath+'"')){throw "BAD_ARGS: $ArgumentList"}
 Write-Host 'MOCK_UAC_REQUESTED'
 if($Cancel){throw (New-Object ComponentModel.Win32Exception(1223))}
 return [pscustomobject]@{ExitCode=7}
}
'@
 Put $fixtureScript ($mock+[Environment]::NewLine+$block)
 foreach($case in @(
  @{args=@('-FixtureError','740');code=7;asked=$true},
  @{args=@('-FixtureError','740','-Cancel');code=1223;asked=$true},
  @{args=@('-FixtureError','740','-ElevationRetry');code=740;asked=$false},
  @{args=@('-FixtureError','740','-FixtureAdmin');code=740;asked=$false},
  @{args=@('-FixtureError','2');code=1;asked=$false}
 )){
  $x=Child $fixtureScript $case.args
  Assert ($x.code -eq $case.code -and $x.text.Contains('MOCK_UAC_REQUESTED') -eq $case.asked -and !$x.text.Contains('BAD_ARGS') -and !$x.text.Contains('BAD_UAC_REQUEST')) "$v mocked UAC $($case.code) $($x.text)"
 }
 Write-Output "PASS $v normal UAC mock/retry/cancel/non740 (no real elevation)"
 $prior=Join-Path $PriorFixtureRoot $v;$pkg=Join-Path $f "$v/package"
 New-Item -ItemType Directory -Force -Path $pkg|Out-Null
 foreach($name in 'Install-Render.ps1','Launch.ps1','Restore-Render.ps1','Render-Common.ps1','dependencies.json'){Copy-Item -LiteralPath (Join-Path $prior "scripts/$name") -Destination $pkg}
 $cache=Join-Path $prior 'cache'
 function MakeGame($name){
  $root=Join-Path $f "$v/$name"
  foreach($pair in @(@('VaM.exe','fixture exe'),@('UnityPlayer.dll','fixture Unity'),@('VaM_Data/Managed/Assembly-CSharp.dll','fixture core'),@('VaM_Data/Plugins/openvr_api.dll','fixture OpenComposite'))){
   $p=Join-Path $root $pair[0];New-Item -ItemType Directory -Force -Path (Split-Path -Parent $p)|Out-Null;[IO.File]::WriteAllText($p,$pair[1],(New-Object Text.UTF8Encoding($false)))
  }
  return $root
 }
 $root=MakeGame 'legacy-game'
 $oldBat=Join-Path $root 'VaM Suite (VDXR - VRS).bat';$oldLaunch=Join-Path $root 'tools/VaMSuiteRender/Launch.ps1'
 $install=Join-Path $pkg 'Install-Render.ps1';$common=@('-VaMRoot',$root,'-CacheRoot',$cache,'-FixedOnly','-NoFG')
 $x=Child $install ($common+@('-OnlyProfile','VDXR'));Assert ($x.code -eq 0) $x.text
 $oldHash=Sha $oldLaunch;$batHash=Sha $oldBat
 Copy-Item -LiteralPath (Join-Path $src 'Install-Render.ps1') -Destination $pkg -Force
 Copy-Item -LiteralPath (Join-Path $src 'Launch.ps1') -Destination $pkg -Force
 $append=$common+@('-OnlyProfile','SteamVR-OpenVR','-AddCompatibleRoute')
 $x=Child $install $append;Assert ($x.code -eq 0) $x.text
 $newLaunch=Join-Path $root 'tools/VaMSuiteRender/Launch-v053.ps1'
 $newBat=Join-Path $root 'VaM Suite (SteamVR-OpenVR - VRS).bat'
 Assert ((Sha $oldLaunch) -eq $oldHash -and (Sha $oldBat) -eq $batHash -and (Sha $newLaunch) -eq (Sha (Join-Path $src 'Launch.ps1')) -and (Get-Content -LiteralPath $newBat -Raw).Contains('Launch-v053.ps1')) "old and new route bytes"
 $j=Join-Path $root 'tools/VaMSuiteRender/transaction.json';$hash=Sha $j
 $x=Child $install $append;Assert ($x.code -eq 0 -and $x.text.Contains('RENDER_APPEND_NOOP') -and (Sha $j) -eq $hash) $x.text
 $x=Child (Join-Path $pkg 'Restore-Render.ps1') @('-VaMRoot',$root);Assert ($x.code -eq 0 -and !(Test-Path -LiteralPath $oldLaunch) -and !(Test-Path -LiteralPath $newLaunch) -and !(Test-Path -LiteralPath $oldBat) -and !(Test-Path -LiteralPath $newBat)) $x.text
 $root=MakeGame 'fresh-game'
 $x=Child $install @('-VaMRoot',$root,'-CacheRoot',$cache,'-OnlyProfile','VDXR','-FixedOnly','-NoFG')
 Assert ($x.code -eq 0 -and (Sha (Join-Path $root 'tools/VaMSuiteRender/Launch.ps1')) -eq (Sha (Join-Path $src 'Launch.ps1')) -and (Get-Content -LiteralPath (Join-Path $root 'VaM Suite (VDXR - VRS).bat') -Raw).Contains('Launch.ps1')) $x.text
 Write-Output "PASS $v old exact launcher retained, new versioned route append/no-op/restore, fresh localized launcher"
}
Write-Output 'LAUNCH_ELEVATION_AND_APPEND_FIXTURE_PASS'
