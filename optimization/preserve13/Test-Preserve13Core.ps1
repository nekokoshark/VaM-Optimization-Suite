param([Parameter(Mandatory=$true)][string]$GameRoot)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $GameRoot).ProviderPath
function Hash([string]$p){if(!(Test-Path -LiteralPath $p -PathType Leaf)){throw "Missing file: $p"};(Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLowerInvariant()}
function Require([string]$p,[string]$h){if((Hash $p) -ne $h){throw "Preserve13 incompatible dependency: $p"}}
Require (Join-Path $root 'VaM.exe') '80929e823d8db6d09406fe0674730ff86d272b0fde5ab1bf5c90ed1bd4a31727'
Require (Join-Path $root 'UnityPlayer.dll') '0d13b2b805782b22f22b92503ffeb8b7b819302f20b7bb590ea636b670ffa268'
$mono=Hash (Join-Path $root 'Mono/EmbedRuntime/mono.dll')
if($mono -notin @('d4b2d136e59822ee6ebcaa6abdeb65d3ecb0d0a80e05efa0f0790ed3e795fa24','4829439127752424c4ee6d42c3e379337e125a470df51492ae2493455a336201')){throw 'Preserve13 unknown Mono runtime. No core replacement.'}
Require (Join-Path $root 'VaM_Data/Managed/ICSharpCode.SharpZipLib.dll') '40b3d590f95191f3e33e5d00e534fa40f823d9b1bb2a9afe05f139c4e0a3af8d'
$dir=Join-Path $PSScriptRoot 'preserve'
$files=Get-Content -LiteralPath (Join-Path $dir 'files.json') -Raw|ConvertFrom-Json
foreach($n in 'Mono.Cecil.dll','PreserveTypeContract.dll','expected-types.json','Aery.VaM13.MemoryPreserveCandidate.dll'){Require (Join-Path $dir $n) $files.$n}
[Reflection.Assembly]::LoadFrom((Join-Path $dir 'Mono.Cecil.dll'))|Out-Null
[Reflection.Assembly]::LoadFrom((Join-Path $dir 'PreserveTypeContract.dll'))|Out-Null
$record=Get-Content -LiteralPath (Join-Path $dir 'expected-types.json') -Raw|ConvertFrom-Json
$expected=[Collections.Generic.Dictionary[string,string]]::new()
foreach($prop in $record.PSObject.Properties){$expected.Add($prop.Name,[string]$prop.Value)}
$actual=[VaM.Memory.PreserveTypeContract]::Read((Join-Path $root 'VaM_Data/Managed/Assembly-CSharp.dll'))
$count=0
foreach($g in [VaM.Memory.PreserveTypeContract]::Groups.Keys){
 if([VaM.Memory.PreserveTypeContract]::Match($g,$actual,$expected)){$count++;Write-Output "PRESERVE13_MODULE_ELIGIBLE $g"}else{Write-Output "PRESERVE13_MODULE_SKIPPED $g"}
}
if($count -lt 2){throw 'Preserve13: no verified game-dependent module; no files changed.'}
Write-Output "PRESERVE13_CONTRACT_PASS eligible=$count/8 runtime-not-verified=1"
