param([ValidateSet('Check','Install','Restore')][string]$Action='Check',[Parameter(Mandatory=$true)][string]$GameRoot,[Parameter(Mandatory=$true)][string]$PackageDir)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $GameRoot).ProviderPath.TrimEnd('\','/')
function PathInRoot([string]$relative){
 $p=[IO.Path]::GetFullPath((Join-Path $root $relative))
 if(!$p.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Unsafe path'}
 for($q=$p;$q -ne $root;$q=Split-Path -Parent $q){if(Test-Path -LiteralPath $q){if((Get-Item -LiteralPath $q -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Reparse target refused $q"}}}
 return $p
}
function Hash([string]$p){if(Test-Path -LiteralPath $p -PathType Leaf){(Get-FileHash -LiteralPath $p).Hash.ToLowerInvariant()}else{$null}}
function Require([string]$p,[string]$h){if((Hash $p) -ne $h){throw "Unknown dependency or restore conflict: $p"}}
Require (PathInRoot 'VaM.exe') '80929e823d8db6d09406fe0674730ff86d272b0fde5ab1bf5c90ed1bd4a31727'
Require (PathInRoot 'UnityPlayer.dll') '0d13b2b805782b22f22b92503ffeb8b7b819302f20b7bb590ea636b670ffa268'
$meta=PathInRoot 'VaMSuiteOptimization/state.json'
$plugin=PathInRoot 'BepInEx/plugins/Aery.VaM13.MemoryPreserveCandidate.dll'
$config=PathInRoot 'BepInEx/config/aery.vam13.memorypreserve.cfg'
$source=Join-Path $PSScriptRoot 'preserve/Aery.VaM13.MemoryPreserveCandidate.dll'
$expected='9da16163c4e877c55afaacb40a5f1dec9724b1ed038fbaf5e2a17041f9028eb5'
Require $source $expected
$state=$null
if(Test-Path -LiteralPath $meta){
 $state=Get-Content -LiteralPath $meta -Raw|ConvertFrom-Json
 if($state.mode -ne 'preserve13' -or $state.gameVersion -ne '1.22.0.13' -or $state.gameRoot -ne $root -or $state.status -notin @('installing','installed','restored')){
  if($Action -eq 'Restore' -or $state.status -ne 'restored'){throw 'Existing incompatible suite transaction; restore first.'}
  $state=$null
 }
}
$power=Join-Path $env:windir 'System32/WindowsPowerShell/v1.0/powershell.exe'
function InvokeChild([string]$script,[string[]]$params){
 & $power -NoProfile -NonInteractive -ExecutionPolicy RemoteSigned -File (Join-Path $PSScriptRoot $script) @params
 if($LASTEXITCODE -ne 0){throw "$script failed: $LASTEXITCODE"}
}
function Save{
 New-Item -ItemType Directory -Path (Split-Path -Parent $meta) -Force|Out-Null
 $stage=$meta+'.'+[guid]::NewGuid().ToString('N')+'.stage'
 [IO.File]::WriteAllText($stage,($state|ConvertTo-Json -Depth 5),[Text.UTF8Encoding]::new($false))
 if(Test-Path -LiteralPath $meta){$previous=$stage+".previous";[IO.File]::Replace($stage,$meta,$previous);Remove-Item -LiteralPath $previous -Force}else{[IO.File]::Move($stage,$meta)}
}
function Bootstrap([string]$operation){
 $a=@('-GameRoot',$root,'-Action',$operation,'-PreserveCore')
 if($operation -eq 'Install'){$a+=@('-AccelerationZip',(Join-Path $PackageDir 'VaM_Load_Acceleration_1.8.26-r5.zip'))}
 InvokeChild 'Install-Bootstrap13Preserve.ps1' $a
}
function GameClosed{foreach($p in Get-Process VaM,VaMSteamVR -ErrorAction SilentlyContinue){if(!$p.Path -or [IO.Path]::GetDirectoryName($p.Path) -eq $root){throw 'Close target game first.'}}}
if($Action -eq 'Restore'){
 if(!$state){throw 'No preserve13 transaction.'};if($state.status -eq 'restored'){Write-Output 'PRESERVE13_RESTORE_PASS already-restored';exit 0}
 GameClosed
 if(Test-Path -LiteralPath $plugin){Require $plugin $expected;Remove-Item -LiteralPath $plugin -Force}
 if(Test-Path -LiteralPath $config){if((Hash $config) -eq $state.configHash){Remove-Item -LiteralPath $config -Force}else{Write-Output 'USER_CONFIG_RETAINED preserve13'}}
 if($state.bootstrapAttempted){Bootstrap 'Restore'}
 $state.status='restored';Save;Write-Output 'PRESERVE13_RESTORE_PASS core untouched';exit 0
}
InvokeChild 'Test-Preserve13Core.ps1' @('-GameRoot',$root)
Bootstrap 'Check'
if($Action -eq 'Check'){Write-Output 'PRESERVE13_CHECK_PASS no core changes';exit 0}
if($state -and $state.status -eq 'installed'){Require $plugin $expected;Write-Output 'PRESERVE13_INSTALL_PASS already-installed';exit 0}
if($state -and $state.status -eq 'installing'){throw 'Interrupted preserve13 transaction; restore first'}
GameClosed
if((Test-Path -LiteralPath $plugin) -or (Test-Path -LiteralPath $config)){throw 'Preserve13 plugin/config already present; no overwrite'}
$core=PathInRoot 'VaM_Data/Managed/Assembly-CSharp.dll';$mono=PathInRoot 'Mono/EmbedRuntime/mono.dll'
$beforeCore=Hash $core;$beforeMono=Hash $mono
$cfgBytes=[Text.Encoding]::ASCII.GetBytes(('[Candidate]'+[Environment]::NewLine+'Enabled = true'+[Environment]::NewLine))
$sha=[Security.Cryptography.SHA256]::Create();try{$cfgHash=[BitConverter]::ToString($sha.ComputeHash($cfgBytes)).Replace('-','').ToLowerInvariant()}finally{$sha.Dispose()}
$state=[pscustomobject]@{schema=1;mode='preserve13';gameVersion='1.22.0.13';gameRoot=$root;coreBefore=$beforeCore;monoBefore=$beforeMono;status='installing';bootstrapAttempted=$true;configHash=$cfgHash}
Save
Bootstrap 'Install'
New-Item -ItemType Directory -Path (Split-Path -Parent $plugin),(Split-Path -Parent $config) -Force|Out-Null
[IO.File]::Copy($source,$plugin,$false);Require $plugin $expected
[IO.File]::WriteAllBytes($config,$cfgBytes);Require $config $cfgHash
Require $core $beforeCore;Require $mono $beforeMono
$state.status='installed';Save;Write-Output 'PRESERVE13_INSTALL_PASS core unchanged; only independently matching memory modules'
