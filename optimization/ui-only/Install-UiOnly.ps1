param([ValidateSet('Check','Install','Restore')][string]$Action='Check',[ValidateSet('03','13')][string]$Version,[Parameter(Mandatory=$true)][string]$GameRoot,[Parameter(Mandatory=$true)][string]$PackageDir)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $GameRoot).ProviderPath.TrimEnd('\','/')
function RootPath([string]$relative){
 $p=[IO.Path]::GetFullPath((Join-Path $root $relative))
 if(!$p.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Unsafe UI target'}
 for($q=$p;$q -ne $root;$q=Split-Path -Parent $q){if(Test-Path -LiteralPath $q){if((Get-Item -LiteralPath $q -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Reparse target refused: $q"}}}
 return $p
}
function Hash([string]$p){if(Test-Path -LiteralPath $p -PathType Leaf){(Get-FileHash -LiteralPath $p).Hash.ToLowerInvariant()}else{$null}}
function Require([string]$p,[string]$h){if((Hash $p) -ne $h){throw "UI-only checksum/restore conflict: $p"}}
$journal=RootPath 'VaMSuiteUIOnly/state.json'
$payload=Join-Path $PSScriptRoot ("Quest3TriggerUI"+$Version+".ui-only.dll")
$lock=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'ui-payload-lock.json') -Raw|ConvertFrom-Json
Require $payload $lock.$Version
$state=$null
if(Test-Path -LiteralPath $journal){
 $state=Get-Content -LiteralPath $journal -Raw|ConvertFrom-Json
 if($state.root -ne $root -or $state.version -ne $Version -or $state.status -notin @('installing','installed','restored')){throw 'UI-only transaction belongs to another game/version.'}
}
$power=Join-Path $env:windir 'System32/WindowsPowerShell/v1.0/powershell.exe'
function Child([string]$script,[string[]]$args1){
 & $power -NoProfile -NonInteractive -ExecutionPolicy RemoteSigned -File (Join-Path $PSScriptRoot $script) @args1
 if($LASTEXITCODE -ne 0){throw "$script failed $LASTEXITCODE"}
}
function Bootstrap([string]$op){
 $a=@('-Action',$op,'-Version',$Version,'-GameRoot',$root,'-Payload',$payload)
 if($op -eq 'Install'){$a+=@('-AccelerationZip',(Join-Path $PackageDir 'VaM_Load_Acceleration_1.8.26-r5.zip'))}
 Child 'Install-UiBootstrap.ps1' $a
}
function Save{
 New-Item -ItemType Directory -Path (Split-Path -Parent $journal) -Force|Out-Null
 $temp=$journal+'.'+[guid]::NewGuid().ToString('N')+'.stage'
 [IO.File]::WriteAllText($temp,($state|ConvertTo-Json -Depth 6),[Text.UTF8Encoding]::new($false))
 if(Test-Path -LiteralPath $journal){$prev=$temp+'.previous';[IO.File]::Replace($temp,$journal,$prev);Remove-Item -LiteralPath $prev -Force}else{[IO.File]::Move($temp,$journal)}
}
function Closed{foreach($proc in Get-Process VaM,VaMSteamVR -ErrorAction SilentlyContinue){if(!$proc.Path -or [IO.Path]::GetDirectoryName($proc.Path) -eq $root){throw 'Close target game before UI-only changes.'}}}
$ui='BepInEx/plugins/Quest3TriggerUI/'
$allowed=@(($ui+'Quest3TriggerUI.HotLoader.dll'),($ui+'Quest3TriggerUI.payload.dll.disabled'),($ui+'ui-compatibility.receipt'))
$dict=@('pinyin_dict.txt','pinyin_fuzzy.txt','pinyin_initials.txt','pinyin_syllables.txt')
$allowed+=@($dict|ForEach-Object{$ui+$_})
$allowed+=@('BepInEx/plugins/SteamVaM/SteamVaM.dll','BepInEx/plugins/PicoVaM/PicoVaM.dll')
$allowed+=@('tools/VaMSuiteUIOnly/Launch-UiOnly.ps1','VaM Suite UI (VR).bat','VaM Suite UI (Desktop).bat')
if($Action -eq 'Restore'){
 if(!$state){throw 'No UI-only transaction'}
 if($state.status -eq 'restored'){Write-Output 'UI_ONLY_RESTORE_PASS already-restored';exit 0}
 Closed
 $seen=@{}
 foreach($row in @($state.files)){
  if(!$row){continue}
  if($row.path -cnotin $allowed -or $row.sha256 -notmatch '^[a-f0-9]{64}$' -or $seen.ContainsKey($row.path)){throw 'Invalid UI-only transaction entry'}
  $seen[$row.path]=$true;$dest=RootPath $row.path
  if(Test-Path -LiteralPath $dest){Require $dest $row.sha256}
 }
 foreach($row in @($state.files)){if($row){$dest=RootPath $row.path;if(Test-Path -LiteralPath $dest){Remove-Item -LiteralPath $dest -Force}}}
 if($state.bootstrapAttempted){Bootstrap 'Restore'}
 $state.status='restored';Save;Write-Output 'UI_ONLY_RESTORE_PASS Assembly-CSharp and Mono untouched';exit 0
}
$result=& (Join-Path $PSScriptRoot 'Check-UiOnly.ps1') -Version $Version -GameRoot $root -Payload $payload
Bootstrap 'Check'
if($Action -eq 'Check'){Write-Output "UI_ONLY_CHECK_PASS headAllowed=$($result.headAllowed)";exit 0}
if($state -and $state.status -eq 'installed'){
 if((Hash (RootPath 'VaM_Data/Managed/Assembly-CSharp.dll')) -ne $state.coreBefore -or (Hash (RootPath 'Mono/EmbedRuntime/mono.dll')) -ne $state.monoBefore){throw 'Core changed since UI-only compatibility install; restore then reinstall.'}
 foreach($row in @($state.files)){Require (RootPath $row.path) $row.sha256}
 Write-Output 'UI_ONLY_INSTALL_PASS already-installed';exit 0
}
if($state -and $state.status -eq 'installing'){throw 'Interrupted UI-only transaction; restore first.'}
Closed
foreach($n in $allowed){if(Test-Path -LiteralPath (RootPath $n)){throw "Existing UI/bridge detected; do not overwrite: $n"}}
$acc=Join-Path $PackageDir 'VaM_Load_Acceleration_1.8.26-r5.zip';$q3=Join-Path $PackageDir 'Quest3TriggerUI_v4.6.302.zip'
Require $acc '7cc671305d8dcdda069298b6f9456c3398150914ee4acd42de2213d2690d81a4'
Require $q3 $lock.dictionaryZip
$state=[pscustomobject]@{root=$root;version=$Version;status='installing';coreBefore=$result.coreSha.ToLowerInvariant();monoBefore=$result.monoSha.ToLowerInvariant();headAllowed=$result.headAllowed;bootstrapAttempted=$true;files=@()}
Save;Bootstrap 'Install'
$work=Join-Path (Split-Path -Parent $journal) ('build-'+[guid]::NewGuid().ToString('N'));New-Item -ItemType Directory -Path $work|Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem
function Stage([string]$zip,[string]$entry,[string]$output,[string]$expected){
 $z=[IO.Compression.ZipFile]::OpenRead($zip)
 try{$e=$z.GetEntry($entry);if(!$e){throw "Missing archive entry $entry"};$i=$e.Open();$o=[IO.File]::Create($output);try{$i.CopyTo($o)}finally{$i.Dispose();$o.Dispose()}}finally{$z.Dispose()}
 Require $output $expected
}
function Put([string]$relative,[string]$source,[string]$expected){
 if($relative -cnotin $allowed){throw "Unexpected UI installation path: $relative"}
 Require $source $expected;$dest=RootPath $relative
 if(Test-Path -LiteralPath $dest){throw "Unexpected existing UI file: $relative"}
 $state.files=@($state.files)+[pscustomobject]@{path=$relative;sha256=$expected};Save
 New-Item -ItemType Directory -Path (Split-Path -Parent $dest) -Force|Out-Null
 [IO.File]::Copy($source,$dest,$false);Require $dest $expected
}
$hot=Join-Path $work 'hot.dll';Stage $acc ('VaMAcceleration/payload/'+$ui+'Quest3TriggerUI.HotLoader.dll') $hot $lock.hot
Put ($ui+'Quest3TriggerUI.HotLoader.dll') $hot $lock.hot
Put ($ui+'Quest3TriggerUI.payload.dll.disabled') $payload $lock.$Version
foreach($n in $dict){$tmp=Join-Path $work $n;Stage $q3 ($ui+$n) $tmp $lock.dictionaries.$n;Put ($ui+$n) $tmp $lock.dictionaries.$n}
$receipt=Join-Path $work 'receipt';[IO.File]::WriteAllLines($receipt,@('VaMSuiteUIOnly1',$result.coreSha,$result.monoSha, $(if($result.headAllowed){'head=allowed'}else{'head=disabled'})),[Text.Encoding]::ASCII)
Put ($ui+'ui-compatibility.receipt') $receipt (Hash $receipt)
$inputs=Join-Path $work 'input';Child 'Build-InputBridge.ps1' @('-GameRoot',$root,'-OutputDir',$inputs,'-Profile','Both')
foreach($n in 'SteamVaM','PicoVaM'){$f=Join-Path $inputs ($n+'.dll');Put "BepInEx/plugins/$n/$n.dll" $f (Hash $f)}
$launch=Join-Path $PSScriptRoot 'Launch-UiOnly.ps1';Put 'tools/VaMSuiteUIOnly/Launch-UiOnly.ps1' $launch (Hash $launch)
foreach($tag in 'VR','Desktop'){
 $bat=Join-Path $work ($tag+'.bat')
 $mode=if($tag -eq 'Desktop'){' -Desktop'}else{''}
 @('@echo off','setlocal',('powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0tools\VaMSuiteUIOnly\Launch-UiOnly.ps1"'+$mode+' %*'),'if errorlevel 1 pause')|Set-Content -LiteralPath $bat -Encoding Ascii
 Put ("VaM Suite UI ($tag).bat") $bat (Hash $bat)
}
Require (RootPath 'VaM_Data/Managed/Assembly-CSharp.dll') $state.coreBefore
Require (RootPath 'Mono/EmbedRuntime/mono.dll') $state.monoBefore
$state.status='installed';Save;Write-Output "UI_ONLY_INSTALL_PASS headAllowed=$($state.headAllowed) core unchanged; no GC/native rendering modules installed"
