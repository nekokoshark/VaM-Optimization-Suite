param(
 [ValidateSet('Check','Install','Restore')][string]$Action='Check',
 [Parameter(Mandatory=$true)][string]$GameRoot,
 [ValidateSet('VDXR','PSP-SteamVR','PICOXR')][string]$Profile='PSP-SteamVR',
 [string]$PackageDir=(Join-Path $PSScriptRoot 'packages'),
 [switch]$Offline,
 [switch]$BC7,
 [switch]$AllowExternalCache,
 [switch]$SkipPerformance
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2
# The upstream loading package already contains Memory and Quest3TriggerUI.
# Never run their standalone installers on top. Never use r8's incompatible bootstrap in this pinned combination.
$lock=(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'dependencies.lock.json') -Raw|ConvertFrom-Json).optimization
$root=(Resolve-Path -LiteralPath $GameRoot).Path.TrimEnd('\','/')
function Sha([string]$Path){if(Test-Path -LiteralPath $Path -PathType Leaf){return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()};return $null}
function Child([string]$Base,[string]$Rel){
 if([IO.Path]::IsPathRooted($Rel) -or ($Rel -split '[/\\]') -contains '..'){throw "Unsafe relative path: $Rel"}
 $baseFull=[IO.Path]::GetFullPath($Base).TrimEnd('\','/')
 $p=[IO.Path]::GetFullPath((Join-Path $baseFull ($Rel -replace '/', [IO.Path]::DirectorySeparatorChar)))
 if(-not $p.StartsWith($baseFull+'\',[StringComparison]::OrdinalIgnoreCase)){throw "Path escaped root: $Rel"};return $p
}
function NoReparse([string]$Path,[string]$Base){
 $x=$Path
 while($x -ne $Base){
  if(Test-Path -LiteralPath $x){$item=Get-Item -LiteralPath $x -Force;if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Reparse-point target refused: $x"}}
  $parent=Split-Path -Parent $x;if(-not $parent -or $parent -eq $x){throw 'Root boundary mismatch'};$x=$parent
 }
}
function Stopped {
 foreach($p in @(Get-Process VaM,VaMSteamVR -ErrorAction SilentlyContinue)){
  if(-not $p.Path){throw 'VaM process path unavailable; exit game.'}
  if($p.Name -eq 'VaM' -or $p.Path.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'GAME_RUNNING: exit VaM normally. No processes killed.'}
 }
}
function Archive($dep){
 New-Item -ItemType Directory -Path $PackageDir -Force|Out-Null
 $p=Join-Path $PackageDir $dep.filename
 if(Test-Path -LiteralPath $p){
  if((Sha $p) -ne $dep.sha256){throw "Existing archive hash mismatch: $p. Move it aside manually."};return $p
 }
 if($Offline){throw "Missing official offline archive: $($dep.filename)"}
 $tmp=$p+'.download-'+[guid]::NewGuid().ToString('N')
 & curl.exe --fail --location --connect-timeout 20 --retry 2 --max-time 1200 --output $tmp $dep.url
 if($LASTEXITCODE -ne 0 -or (Sha $tmp) -ne $dep.sha256){throw "Official download failed or hash mismatch. Partial download: $tmp"}
 Move-Item -LiteralPath $tmp -Destination $p
 return $p
}
function Extract([string]$Archive,[string]$Destination){
 Add-Type -AssemblyName System.IO.Compression.FileSystem
 New-Item -ItemType Directory -Path $Destination|Out-Null
 $z=[IO.Compression.ZipFile]::OpenRead($Archive)
 try {
  foreach($e in $z.Entries){
   $n=$e.FullName
   if($n.EndsWith('/')){continue}
   $p=Child $Destination $n
   if($e.Length -gt 500MB){throw 'Unexpected large ZIP entry'}
   $folder=Split-Path -Parent $p;New-Item -ItemType Directory -Path $folder -Force|Out-Null
   [IO.Compression.ZipFileExtensions]::ExtractToFile($e,$p,$false)
  }
 }finally{$z.Dispose()}
}
function Get-StateFolders([string]$Area){
 $path=Join-Path $root "$Area\backups"
 if(Test-Path -LiteralPath $path){@(Get-ChildItem -LiteralPath $path -Directory | Where-Object {Test-Path -LiteralPath (Join-Path $_.FullName 'state.json')} | Select-Object -ExpandProperty FullName | Sort-Object)}
}
function New-StateFolder($Before,$Area){
 $after=@(Get-StateFolders $Area);$new=@($after|Where-Object{$_ -notin $Before})
 if($new.Count -gt 1){throw "Multiple new upstream transactions: $Area"}
 if($new.Count -eq 1){return $new[0]};return $null
}
function Status([string]$Folder){if($Folder){return (Get-Content -LiteralPath (Join-Path $Folder 'state.json') -Raw|ConvertFrom-Json).status};return $null}
function Save-Suite($State){
 $p=Join-Path $root 'VaMSuiteOptimization\state.json'
 New-Item -ItemType Directory -Path (Split-Path -Parent $p) -Force|Out-Null
 $temp=$p+'.tmp'
 $State|ConvertTo-Json -Depth 10|Set-Content -LiteralPath $temp -Encoding UTF8
 Move-Item -LiteralPath $temp -Destination $p -Force
}
function Invoke-Acc([string]$Mode){
 $args1=@((Join-Path $acc 'VaMAcceleration\tools\installer.py'),$Mode,'--root',$root)
 if(-not $BC7 -and $Mode -eq 'install'){$args1+='--no-bc7'}
 & (Join-Path $acc 'VaMAcceleration\runtime\python\python.exe') -u @args1
 if($LASTEXITCODE -ne 0){throw "Acceleration $Mode failed ($LASTEXITCODE). See upstream log."}
}
function Invoke-Perf([string]$Mode,[string]$Backup){
 $args1=@('-NoProfile','-ExecutionPolicy','RemoteSigned','-File',(Join-Path $perf 'tools\Install-Performance.ps1'),'-Action',$Mode,'-GameRoot',$root)
 if($Backup){$args1+=@('-BackupPath',$Backup)}
 & powershell.exe @args1
 if($LASTEXITCODE -ne 0){throw "Performance $Mode failed ($LASTEXITCODE)."}
}
function Restore-Acc($State){
 if(-not $State.accBackup -or (Status $State.accBackup) -eq 'restored'){return}
 $pending=@(Get-StateFolders 'VaMAcceleration'|Where-Object{(Status $_) -ne 'restored'}|Sort-Object)
 if(-not $pending.Count -or $pending[-1] -ne $State.accBackup){throw 'A newer or foreign acceleration transaction exists. Restore in correct order, manually.'}
 Invoke-Acc 'restore'
 if((Status $State.accBackup) -ne 'restored'){throw 'Acceleration restore status not restored'}
}
function Restore-Perf($State){
 if(-not $State.perfBackup -or (Status $State.perfBackup) -eq 'restored'){return}
 if((Status $State.perfBackup) -ne 'installed'){throw 'Unexpected Performance transaction status; inspect upstream state before restoration.'}
 $pending=@(Get-StateFolders 'VaMPerformance'|Where-Object{(Status $_) -ne 'restored'}|Sort-Object)
 if(-not $pending.Count -or $pending[-1] -ne $State.perfBackup){throw 'A newer or foreign performance transaction exists. Restore in correct order, manually.'}
 Invoke-Perf 'Restore' $State.perfBackup
 if((Status $State.perfBackup) -ne 'restored'){throw 'Performance restore status not restored'}
}
function Restore-Adapters($State){
 if(-not $State.PSObject.Properties['adapters']){return}
 foreach($a in @($State.adapters)){
  if(-not $a.created){continue}
  $p=Child $root $a.path;NoReparse $p $root
  $actual=Sha $p
  if($actual -and $actual -ne $a.sha256){throw "Input bridge changed since installation: $($a.path)"}
 }
 foreach($a in @($State.adapters)){
  if(-not $a.created){continue}
  $p=Child $root $a.path
  if(Test-Path -LiteralPath $p -PathType Leaf){Stopped;Remove-Item -LiteralPath $p}
 }
}
function Install-Adapters($State){
 $build=Join-Path $stage 'compiled-input-bridges'
 & powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File (Join-Path $PSScriptRoot 'Build-InputBridge.ps1') -GameRoot $root -OutputDir $build
 if($LASTEXITCODE -ne 0){throw 'Local input bridge compilation failed'}
 foreach($t in @(@{dll='SteamVaM.dll';path='BepInEx/plugins/SteamVaM/SteamVaM.dll';reference='cec27eb9af1fea81e4c8e54b5b2456ca1e8784b270b64825c3ba9c966cbb9a4c'},@{dll='PicoVaM.dll';path='BepInEx/plugins/PicoVaM/PicoVaM.dll';reference='c00ed4d4d800b36539a170197729dff4689cbd469f7a9669895c5d7cb3ceec84'})){
  $dst=Child $root $t.path;NoReparse $dst $root
  $before=Sha $dst;$src=Join-Path $build $t.dll;$digest=Sha $src
  if(-not $digest){throw 'Input bridge output missing'}
  if($before){
   $known=$before -eq $t.reference -or $before -eq $digest
   $State.adapters+=@([pscustomobject]@{path=$t.path;sha256=$before;created=$false;known=$known})
   Save-Suite $State
   if(-not $known){Write-Warning "Existing input bridge differs; retained without activating automatically: $($t.path)"}
   continue
  }
  # Record the exact created-file hash before copying, so recovery can remove only our own file.
  $State.adapters+=@([pscustomobject]@{path=$t.path;sha256=$digest;created=$true;known=$true})
  Save-Suite $State
  Stopped;New-Item -ItemType Directory -Path (Split-Path -Parent $dst) -Force|Out-Null
  Copy-Item -LiteralPath $src -Destination $dst
  if((Sha $dst) -ne $digest){throw "Bridge copy hash mismatch: $($t.path)"}
 }
}

function Stage-QuestData{
 $q3archive=Archive $lock.quest3Data
 $q3Stage=Join-Path $stage 'q3-data'
 New-Item -ItemType Directory -Path $q3Stage|Out-Null
 $z=[IO.Compression.ZipFile]::OpenRead($q3archive)
 try{
  foreach($d in $lock.quest3Data.files){
   $e=$z.GetEntry($d.path);if(-not $e){throw "Missing expected dictionary: $($d.path)"}
   $p=Child $q3Stage $d.path
   New-Item -ItemType Directory -Path (Split-Path -Parent $p) -Force|Out-Null
   [IO.Compression.ZipFileExtensions]::ExtractToFile($e,$p,$false)
   if((Sha $p) -ne $d.sha256){throw "Dictionary checksum mismatch: $($d.path)"}
  }
 }finally{$z.Dispose()}
 Write-Output 'QUEST3_DATA_PASS 4 dictionaries only; no extra DLLs.'
}
function Install-QuestData($State){
 foreach($d in $lock.quest3Data.files){
  $src=Child (Join-Path $stage 'q3-data') $d.path;$dst=Child $root $d.path
  NoReparse $dst $root
  if(Test-Path -LiteralPath $dst){Write-Output "Existing dictionary retained: $($d.path)";continue}
  if((Sha $src) -ne $d.sha256){throw "Staged dictionary mismatch: $($d.path)"}
  $State.adapters+=@([pscustomobject]@{path=$d.path;sha256=$d.sha256;created=$true;known=$true})
  Save-Suite $State
  Stopped;New-Item -ItemType Directory -Path (Split-Path -Parent $dst) -Force|Out-Null
  Copy-Item -LiteralPath $src -Destination $dst
  if((Sha $dst) -ne $d.sha256){throw "Dictionary copy hash mismatch: $($d.path)"}
 }
}

# Work only in the deliberately selected game installation. Check/reject unexpected file versions before modifications.
if(-not(Test-Path -LiteralPath (Join-Path $root 'VaM.exe') -PathType Leaf)){throw 'VaM.exe not found'}
if((Sha (Join-Path $root 'UnityPlayer.dll')) -ne $lock.unityPlayerSha256){throw 'Unsupported UnityPlayer build'}
Stopped
if((Get-Item -LiteralPath $root -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'VaM root cannot be a reparse point'}
NoReparse (Join-Path $root 'VaMSuiteOptimization') $root
NoReparse (Join-Path $root 'VaMAcceleration\backups') $root
NoReparse (Join-Path $root 'VaMPerformance\backups') $root
$packagePaths=@{}; $packagePaths.acc=Archive $lock.acceleration; $packagePaths.perf=Archive $lock.performance
$stage=Join-Path $PackageDir ('stage-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage|Out-Null
$acc=Join-Path $stage 'acc';$perf=Join-Path $stage 'perf'
Extract $packagePaths.acc $acc
Extract $packagePaths.perf $perf
$am=Get-Content -LiteralPath (Join-Path $acc 'VaMAcceleration\components.json') -Raw|ConvertFrom-Json
$pm=Get-Content -LiteralPath (Join-Path $perf 'VaMPerformance\payload.json') -Raw|ConvertFrom-Json
$common=@{}
foreach($p in $am.patches.PSObject.Properties){$common[$p.Name]=$p.Value[0].target}
foreach($p in $am.payload.PSObject.Properties){
 if((Sha (Child (Join-Path $acc 'VaMAcceleration\payload') $p.Name)) -ne $p.Value){throw "Damaged Acc payload: $($p.Name)"}
 $common[$p.Name]=$p.Value
}
$overlap=0
foreach($p in $pm.files){
 if((Sha (Child (Join-Path $perf 'VaMPerformance\payload') $p.path)) -ne $p.sha256){throw "Damaged Performance payload: $($p.path)"}
 if($common.ContainsKey($p.path)){if($common[$p.path] -ne $p.sha256){throw "Shared-file conflict: $($p.path)"};$overlap++}
 NoReparse (Child $root $p.path) $root
}
if($overlap -ne 16){throw "Expected 16 same-hash shared files, got $overlap"}
foreach($p in $am.patches.PSObject.Properties){NoReparse (Child $root $p.Name) $root}
foreach($p in $am.payload.PSObject.Properties){NoReparse (Child $root $p.Name) $root}
Write-Output "DEPENDENCY_PASS: Acc+Memory+Quest3TriggerUI once, Performance separate, shared identical=$overlap"
$stateFile=Join-Path $root 'VaMSuiteOptimization\state.json'
if($Action -eq 'Restore'){
 if(-not(Test-Path -LiteralPath $stateFile)){throw 'No suite transaction to restore'}
 $state=Get-Content -LiteralPath $stateFile -Raw|ConvertFrom-Json
 if($state.gameRoot -ne $root){throw 'Suite backup root mismatch'}
 if($state.status -eq 'restored'){Write-Output 'SUITE_RESTORE_PASS already restored';exit 0}
 Restore-Adapters $state
 Restore-Perf $state
 Restore-Acc $state
 $state.status='restored';Save-Suite $state
 Write-Output 'SUITE_RESTORE_PASS. Existing VR route installations were not changed.';exit 0
}
# Replace the pinned Quest3TriggerUI component only after verifying the upstream archive.
# Restore continues to use the original transaction journal; no parallel hotloader is installed.
$qfix=$lock.quest3Compatibility
$qrel=$qfix.path
$qentry=$am.payload.PSObject.Properties[$qrel]
if(-not $qentry -or $qentry.Value -ne $qfix.baseSha256 -or $common[$qrel] -ne $qfix.baseSha256){throw 'Quest3 compatibility base hash mismatch'}
if(@($pm.files|Where-Object{$_.path -eq $qrel}).Count -ne 0){throw 'Quest3 compatibility target overlaps Performance payload'}
$qsrc=Child $PSScriptRoot $qfix.file
if((Sha $qsrc) -ne $qfix.sha256){throw 'Quest3 compatibility overlay hash mismatch'}
$qdest=Child (Join-Path $acc 'VaMAcceleration\payload') $qrel
if((Sha $qdest) -ne $qfix.baseSha256){throw 'Quest3 compatibility staged base mismatch'}
Copy-Item -LiteralPath $qsrc -Destination $qdest -Force
if((Sha $qdest) -ne $qfix.sha256){throw 'Quest3 compatibility copy failed'}
$qentry.Value=$qfix.sha256
$common[$qrel]=$qfix.sha256
$am|ConvertTo-Json -Depth 30|Set-Content -LiteralPath (Join-Path $acc 'VaMAcceleration\components.json') -Encoding UTF8
Write-Output "QUEST3_UIASSIST_COMPAT_PASS revision=$($qfix.revision); original acceleration archive unchanged."

# Upstream Acc installer always prepares caches and may apply its known, hash-matched Naturalis package edits.
# Default NO BC7; external cache requires an explicit flag.
$prefs=Join-Path $root 'prefs.json';$cache='Cache'
if(Test-Path -LiteralPath $prefs){$j=Get-Content -LiteralPath $prefs -Raw|ConvertFrom-Json;if($j.PSObject.Properties['cacheFolder'] -and $j.cacheFolder){$cache=$j.cacheFolder}}
if(-not[IO.Path]::IsPathRooted($cache)){$cache=Join-Path $root $cache}
$cache=[IO.Path]::GetFullPath($cache)
if(-not $cache.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase) -and -not $AllowExternalCache){throw "External cache ($cache). Use -AllowExternalCache only after approving the existing target cache path."}
if($cache.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase)){NoReparse $cache $root}
NoReparse (Join-Path $root 'AddonPackages') $root
# Fresh game installations may omit this optional performance component. The pinned
# Performance archive contains the complete file matching the acceleration patch target.
# Convert only this absent file to a staged payload so the upstream transaction handles
# installation, backup and removal on restore. Never accept an unknown existing DLL.
$skin='PerformancePatches/SkinMeshPartDLL.dll'
$skinTarget=Child $root $skin
if(-not(Test-Path -LiteralPath $skinTarget)){
 $skinPatch=$am.patches.PSObject.Properties[$skin]
 if(-not $skinPatch){throw 'Missing locked SkinMesh patch specification'}
 $expect=$skinPatch.Value[0].target
 $donors=@($pm.files|Where-Object{$_.path -eq $skin -and $_.sha256 -eq $expect})
 if($donors.Count -ne 1 -or $expect -ne $common[$skin]){throw 'Missing exact SkinMesh payload donor'}
 $source=Child (Join-Path $perf 'VaMPerformance\payload') $skin
 if((Sha $source) -ne $expect){throw 'SkinMesh payload donor hash mismatch'}
 $dest=Child (Join-Path $acc 'VaMAcceleration\payload') $skin
 New-Item -ItemType Directory -Path (Split-Path -Parent $dest) -Force|Out-Null
 Copy-Item -LiteralPath $source -Destination $dest
 if((Sha $dest) -ne $expect){throw 'Staged SkinMesh hash mismatch'}
 $am.patches.PSObject.Properties.Remove($skin)
 $am.payload|Add-Member -NotePropertyName $skin -NotePropertyValue $expect
 $am|ConvertTo-Json -Depth 30|Set-Content -LiteralPath (Join-Path $acc 'VaMAcceleration\components.json') -Encoding UTF8
 Write-Output 'SKINMESH_STAGE_PASS: missing optional file is staged from verified Performance payload; original game untouched in check.'
}
foreach($p in $am.patches.PSObject.Properties){
 $sha=Sha (Child $root $p.Name);$allowed=@($p.Value|ForEach-Object{$_.base;$_.target})
 if($sha -notin $allowed){throw "Unsupported game base: $($p.Name) $sha"}
}
foreach($p in $am.payload.PSObject.Properties){
 $sha=Sha (Child $root $p.Name)
 if($sha -and $sha -ne $p.Value){throw "Existing differing component: $($p.Name), choose a clean target or restore its existing version first."}
}
foreach($p in $pm.files){
 if($SkipPerformance -or $common.ContainsKey($p.path) -or $p.preserveExisting){continue}
 $sha=Sha (Child $root $p.path)
 if($sha -and $sha -ne $p.sha256){throw "Existing differing component: $($p.path)"}
}
Stage-QuestData
Invoke-Acc 'check'
Write-Output "OPTIMIZATION_CHECK_PASS profile=$Profile no-game-write=1 runtime-not-tested=1"
if($Action -eq 'Check'){exit 0}
if(Test-Path -LiteralPath $stateFile){
 $old=Get-Content -LiteralPath $stateFile -Raw|ConvertFrom-Json
 if($old.status -ne 'restored'){throw 'A suite transaction is already installed or incomplete; restore first.'}
}
$state=[pscustomobject]@{gameRoot=$root;profile=$Profile;performance=(-not $SkipPerformance);status='installing';accBackup=$null;perfBackup=$null;adapters=@();started=(Get-Date -Format o)}
$ab=@(Get-StateFolders 'VaMAcceleration');$pb=@(Get-StateFolders 'VaMPerformance')
Save-Suite $state
try{
 Invoke-Acc 'install'
 $state.accBackup=New-StateFolder $ab 'VaMAcceleration';Save-Suite $state
 if(-not $state.accBackup -or (Status $state.accBackup) -ne 'complete'){throw 'Missing complete Acc transaction'}
 foreach($p in $pm.files){if($common.ContainsKey($p.path) -and (Sha (Child $root $p.path)) -ne $p.sha256){throw "Shared file differs after Acc: $($p.path)"}}
 if(!$SkipPerformance){
  Invoke-Perf 'Install' ''
  $state.perfBackup=New-StateFolder $pb 'VaMPerformance';Save-Suite $state
  if($state.perfBackup -and (Status $state.perfBackup) -ne 'installed'){throw 'Performance transaction incomplete'}
 }
 foreach($p in $lock.coreTarget.PSObject.Properties){if($SkipPerformance -and !$common.ContainsKey($p.Name)){continue};if((Sha (Child $root $p.Name)) -ne $p.Value){throw "Post-install core mismatch: $($p.Name)"}}
 foreach($p in $am.payload.PSObject.Properties){if((Sha (Child $root $p.Name)) -ne $p.Value){throw "Post-install Acc payload mismatch: $($p.Name)"}}
 Install-QuestData $state
 Install-Adapters $state
 $state.status='installed';Save-Suite $state
 Write-Output "SUITE_INSTALL_PASS profile=$Profile"
 Write-Output 'Use Launch-Optimization.ps1 in this package to prepare/check the selected local VR runtime. Core installation does not change runtime settings.'
}catch{
 $why=$_.Exception.Message
 try{
  if(-not $state.accBackup){$state.accBackup=New-StateFolder $ab 'VaMAcceleration'}
  if(!$SkipPerformance -and -not $state.perfBackup){$state.perfBackup=New-StateFolder $pb 'VaMPerformance'}
  Save-Suite $state
  Restore-Adapters $state
  Restore-Perf $state
  Restore-Acc $state
  $state.status='restored';Save-Suite $state
 }catch{$state.status='rollback-pending';Save-Suite $state;Write-Warning "Rollback pending: $($_.Exception.Message)"}
 throw $why
}

