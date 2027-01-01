[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$GameRoot,[ValidateSet('Check','Install','Restore')][string]$Action='Check')
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $GameRoot).ProviderPath.TrimEnd('\','/')
$prof=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'transform03-profile.json') -Raw|ConvertFrom-Json
if($prof.version -ne '1.22.0.3' -or $prof.defaultEnabled -ne $false -or $prof.unityDiskModified -ne $false){throw 'Unsupported Transform03 profile.'}
function Sha([string]$p){if(Test-Path -LiteralPath $p -PathType Leaf){(Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLowerInvariant()}}
function RequireHash([string]$p,[string]$expect){if((Sha $p) -ne $expect){throw "Hash mismatch $p"}}
function Child([string]$rel){
 if([IO.Path]::IsPathRooted($rel) -or ($rel -split '[/\\]') -contains '..'){throw 'Unsafe relative path'}
 $p=[IO.Path]::GetFullPath((Join-Path $root $rel));if(!$p.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Path escapes game root'}
 $x=$p;while($x -ne $root){if((Test-Path -LiteralPath $x) -and ((Get-Item -LiteralPath $x -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw "Reparse-point target $x"};$x=Split-Path -Parent $x};return $p
}
RequireHash (Child 'VaM.exe') '9f5959a81214322c8246d4915308bceb06ad23f9675b20b9e88b39e028a93bfd'
RequireHash (Child 'UnityPlayer.dll') '29a6b8bc7f71da08556d4f8a35d257f90d09d0d83b9f28b7df5bef3b5efb534b'
$core=Sha (Child 'VaM_Data/Managed/Assembly-CSharp.dll')
if($core -notin @('6817470f0f82d668461fba2e58ce2a954ab5ae68f0f9da693330ab2cb50fe6bb','bfec3721587603814f277babca2d49e2674a65a6940d44e58c711b318020d89d')){throw 'Unsupported 03 core.'}
$files=[ordered]@{
 'BepInEx/plugins/Aery.Transform03/Aery.Transform03.dll'=@{source='Aery.Transform03.dll';sha='d16272ac8735246392cbb6368c27b79916630479114a12b333950154e924b95a'}
 'BepInEx/plugins/Aery.Transform03/SpanNative.dll.disabled'=@{source='SpanNative.dll.disabled';sha='b366d81eda3b72f3f3e50058cec44bb9363b4b81f28f1015d7522300e89634fc'}
}
foreach($r in $files.Keys){RequireHash (Join-Path $PSScriptRoot $files[$r].source) $files[$r].sha}
$receipt=Child 'VaMSuiteOptimization/transform03-state.json';$tracked=Test-Path -LiteralPath $receipt -PathType Leaf
if($tracked){
 $j=Get-Content -LiteralPath $receipt -Raw|ConvertFrom-Json
 if($j.version -ne '1.22.0.3' -or $j.root -ne $root -or $j.plugin -ne $files['BepInEx/plugins/Aery.Transform03/Aery.Transform03.dll'].sha -or $j.helper -ne $files['BepInEx/plugins/Aery.Transform03/SpanNative.dll.disabled'].sha){throw 'Unknown Transform03 receipt'}
}
$present=0
foreach($r in $files.Keys){
 $dest=Child $r
 if(Test-Path -LiteralPath $dest){if(!$tracked){throw "Untracked existing module $r"};RequireHash $dest $files[$r].sha;$present++}
}
if($Action -eq 'Check'){
 Write-Output "TRANSFORM03_CHECK_PASS payload=$present/2 candidateOnly=1 defaultEnabled=false unityDiskUnchanged=1";exit 0
}
foreach($p in @(Get-Process -ErrorAction SilentlyContinue|Where-Object{$_.ProcessName -in @('VaM','VaMSteamVR')})){
 if(!$p.Path){throw 'Unable to identify active VaM; close normally.'}
 if([string]::Equals([IO.Path]::GetDirectoryName($p.Path).TrimEnd('\'),$root,[StringComparison]::OrdinalIgnoreCase)){throw 'Close this VaM instance before candidate changes.'}
}
if($Action -eq 'Restore'){
 if(!$tracked -and $present -eq 0){Write-Output 'TRANSFORM03_RESTORE_PASS already-absent';exit 0}
 foreach($r in $files.Keys){$dest=Child $r;if(Test-Path -LiteralPath $dest -PathType Leaf){RequireHash $dest $files[$r].sha;Remove-Item -LiteralPath $dest -Force}}
 Write-Output 'TRANSFORM03_RESTORE_PASS noEngineDiskChanges=1';exit 0
}
RequireHash (Child 'BepInEx/core/BepInEx.dll') '3df1208d575a2a7aca799417f496ce135c70da59ed78b597589f0c8191396859'
$cfg=Child 'BepInEx/config/aery.vam03.transformdispatch.cfg'
if(!$tracked -and (Test-Path -LiteralPath $cfg)){throw 'Existing untracked Transform03 config; do not implicitly activate.'}
if(!$tracked){
 New-Item -ItemType Directory -Path (Split-Path -Parent $receipt) -Force|Out-Null
 $j=[ordered]@{version='1.22.0.3';root=$root;plugin=$files['BepInEx/plugins/Aery.Transform03/Aery.Transform03.dll'].sha;helper=$files['BepInEx/plugins/Aery.Transform03/SpanNative.dll.disabled'].sha;candidateOnly=$true}
 $stage=$receipt+'.'+[Guid]::NewGuid().ToString('N')+'.stage'
 [IO.File]::WriteAllText($stage,($j|ConvertTo-Json),[Text.UTF8Encoding]::new($false));[IO.File]::Move($stage,$receipt)
}
# No configuration is written: the plugin's Config.Bind default is false.
foreach($r in $files.Keys){
 $dest=Child $r
 if(Test-Path -LiteralPath $dest){RequireHash $dest $files[$r].sha;continue}
 New-Item -ItemType Directory -Path (Split-Path -Parent $dest) -Force|Out-Null
 $stage=$dest+'.'+[Guid]::NewGuid().ToString('N')+'.stage'
 try{Copy-Item -LiteralPath (Join-Path $PSScriptRoot $files[$r].source) -Destination $stage;RequireHash $stage $files[$r].sha;[IO.File]::Move($stage,$dest);RequireHash $dest $files[$r].sha}
 finally{if(Test-Path -LiteralPath $stage -PathType Leaf){Remove-Item -LiteralPath $stage -Force}}
}
Write-Output 'TRANSFORM03_INSTALL_PASS candidateOnly=1 defaultEnabled=false unityDiskUnchanged=1'

