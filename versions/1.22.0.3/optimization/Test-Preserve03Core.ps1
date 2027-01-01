param([Parameter(Mandatory=$true)][string]$GameRoot)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $GameRoot).ProviderPath
function Hash([string]$p){if(!(Test-Path -LiteralPath $p -PathType Leaf)){throw "Missing file: $p"};(Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLowerInvariant()}
function Require([string]$p,[string]$h){if((Hash $p) -ne $h){throw "Preserve03 incompatible dependency: $p"}}
Require (Join-Path $root 'VaM.exe') '9f5959a81214322c8246d4915308bceb06ad23f9675b20b9e88b39e028a93bfd'
Require (Join-Path $root 'UnityPlayer.dll') '29a6b8bc7f71da08556d4f8a35d257f90d09d0d83b9f28b7df5bef3b5efb534b'
$mono=Hash (Join-Path $root 'Mono/EmbedRuntime/mono.dll')
if($mono -notin @('3c4bdfdee7f942d4f04f02f919e7e57d4d3a1bf966e317cd821742f35b775eda','4829439127752424c4ee6d42c3e379337e125a470df51492ae2493455a336201')){throw 'Preserve03 unknown Mono runtime. No core replacement.'}
Require (Join-Path $root 'VaM_Data/Managed/ICSharpCode.SharpZipLib.dll') '40b3d590f95191f3e33e5d00e534fa40f823d9b1bb2a9afe05f139c4e0a3af8d'
$dir=Join-Path $PSScriptRoot 'preserve'
$files=Get-Content -LiteralPath (Join-Path $dir 'files.json') -Raw|ConvertFrom-Json
foreach($n in 'Mono.Cecil.dll','PreserveTypeContract.dll','expected-types.json','Aery.VaM03.MemoryPreserveCandidate.dll'){Require (Join-Path $dir $n) $files.$n}
[Reflection.Assembly]::LoadFrom((Join-Path $dir 'Mono.Cecil.dll'))|Out-Null
[Reflection.Assembly]::LoadFrom((Join-Path $dir 'PreserveTypeContract.dll'))|Out-Null
$record=Get-Content -LiteralPath (Join-Path $dir 'expected-types.json') -Raw|ConvertFrom-Json
$expected=[Collections.Generic.Dictionary[string,string]]::new()
foreach($prop in $record.PSObject.Properties){$expected.Add($prop.Name,[string]$prop.Value)}
$actual=[VaM.Memory.PreserveTypeContract]::Read((Join-Path $root 'VaM_Data/Managed/Assembly-CSharp.dll'))
$count=0
foreach($g in [VaM.Memory.PreserveTypeContract]::Groups.Keys){
 if([VaM.Memory.PreserveTypeContract]::Match($g,$actual,$expected)){$count++;Write-Output "PRESERVE03_MODULE_ELIGIBLE $g"}else{Write-Output "PRESERVE03_MODULE_SKIPPED $g"}
}
if($count -lt 2){throw 'Preserve03: no verified game-dependent module; no files changed.'}
Write-Output "PRESERVE03_CONTRACT_PASS eligible=$count/8 runtime-not-verified=1"
